using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace Ecology
{
    // Explicit isolated mechanics test. Optional paid external energy supply is reported, never used in the ecology.
    public sealed class RuntimeFlightCheck:MonoBehaviour
    {
        public static string Path=>RuntimeEcologyCheck.Argument("-ecology-flight-check");
        [Serializable] public class Case
        {
            public string name;public Genome genome;public float mass,capacity,maxHeight,endHeight,airborneSeconds,stableAirSeconds,maxTilt,maxSpeed,energySpent,remainingEnergy,externalEnergy,damage,meanHeight,rmsTilt,horizontalProgress,goalDistance,maxDescentSpeed;public bool supplied;
        }
        [Serializable] public class Report {public string scenario;public float dt,seconds,attitudeGain,rateGain,metabolism,mountHeight;public bool passed,allFinite=true;public double energyError;public List<Case> cases=new List<Case>();}
        static Genome Gene(int i)
        {
            var g=FlightExamples.Gene(i==1?1:i==2?2:0);
            if(i==4){g.wings.RemoveAt(1);g.wings[0].along=0;}
            if(i==5){g.wings[1].phase=Mathf.PI*4/3;var w=g.wings[0].Copy();w.innovation=3;w.along=0;w.phase=Mathf.PI*2/3;g.wings.Add(w);}
            if(i==6){g.wings[0].paired=false;g.wings[0].side=-1;g.wings.RemoveAt(1);}
            if(i==7){g.wings[0].along=.7f;g.wings[1].along=.5f;}
            if(float.TryParse(RuntimeEcologyCheck.Argument("-ecology-flight-metabolism"),NumberStyles.Float,CultureInfo.InvariantCulture,out float metabolism))g.metabolism=metabolism;
            if(float.TryParse(RuntimeEcologyCheck.Argument("-ecology-flight-mount-height"),NumberStyles.Float,CultureInfo.InvariantCulture,out float mount))foreach(var w in g.wings)w.height=mount;
            return g;
        }
        IEnumerator Start()
        {
            var d=GetComponent<EcologyDemo>();d.paused=true;Application.targetFrameRate=-1;
            float dt=float.TryParse(RuntimeEcologyCheck.Argument("-ecology-flight-dt"),NumberStyles.Float,CultureInfo.InvariantCulture,out float step)?step:.01f;
            float seconds=float.TryParse(RuntimeEcologyCheck.Argument("-ecology-flight-seconds"),NumberStyles.Float,CultureInfo.InvariantCulture,out float length)?length:40;
            bool supplied=Array.IndexOf(Environment.GetCommandLineArgs(),"-ecology-flight-supply")>=0;
            float landAt=float.TryParse(RuntimeEcologyCheck.Argument("-ecology-flight-landing-at"),NumberStyles.Float,CultureInfo.InvariantCulture,out float landing)?landing:float.PositiveInfinity;
            float gain=float.TryParse(RuntimeEcologyCheck.Argument("-ecology-flight-angle-gain"),NumberStyles.Float,CultureInfo.InvariantCulture,out float kp)?kp:64,rate=float.TryParse(RuntimeEcologyCheck.Argument("-ecology-flight-rate-gain"),NumberStyles.Float,CultureInfo.InvariantCulture,out float kd)?kd:8;
            var report=new Report{scenario=float.IsFinite(landAt)?"commanded-landing":supplied?"externally-supplied-mechanics":"finite-fuel",dt=dt,seconds=seconds,attitudeGain=gain,rateGain=rate,metabolism=Gene(0).metabolism,mountHeight=Gene(0).wings[0].height};var sim=FlightExamples.World();var views=new List<PhysicsCreature>();
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;var blob=(Mesh)typeof(EcologyDemo).GetField("blobMesh",flags).GetValue(d);var sphere=(Mesh)typeof(EcologyDemo).GetField("sphereMesh",flags).GetValue(d);
            var scene=SceneManager.CreateScene("Isolated flight verification",new CreateSceneParameters(LocalPhysicsMode.Physics3D));var physics=scene.GetPhysicsScene();var root=new GameObject("Flight verification");SceneManager.MoveGameObjectToScene(root,scene);
            const float floor=1000;var platform=GameObject.CreatePrimitive(PrimitiveType.Cube);platform.transform.SetParent(root.transform);platform.transform.position=new Vector3(2040,floor-.1f,2040);platform.transform.localScale=new Vector3(240,.2f,240);
            var trace=new System.Text.StringBuilder("seconds,case,height,tilt,speed,upForce,power,energy,stroke,pitch,bodyPitch,bodyRoll,omegaX,omegaZ\n");var heightSum=new double[8];var tiltSum=new double[8];int measured=0;
            for(int i=0;i<8;i++){
                var g=Gene(i);var position=new Vector3(2000+i*8,floor+BodyPlan.BellyDepth(g)+.04f,2000);
                var c=FlightExamples.Animal(g,i+1,position,sim,floor+2,30,i!=3);
                var view=PhysicsCreature.Create(c,root.transform,blob,sphere,d.slime,d.dark,d.light,true);view.flightRig.GroundHeight=_=>floor;view.flightRig.attitudeGain=gain;view.flightRig.rateGain=rate;views.Add(view);
                report.cases.Add(new Case{name=new[]{"four-balanced","undersized","overweight","empty-energy","two-central","six-balanced","single-sided","front-heavy"}[i],genome=g.Copy(),mass=view.body.mass,capacity=Simulation.CapacityForGenome(g),supplied=supplied&&i!=3});
            }
            for(int tick=0;tick<Mathf.RoundToInt(seconds/dt);){
                double deadline=Time.realtimeSinceStartupAsDouble+.1;
                do{
                    for(int i=0;i<8;i++){
                        var c=sim.state.creatures[i];var v=views[i];var r=report.cases[i];
                        if(r.supplied){float next=Simulation.CapacityForGenome(c.genome)*.95f;double injected=(double)next-c.energy;sim.state.injectedEnergy+=injected;r.externalEnergy+=(float)injected;c.energy=next;}
                        if(tick*dt>=landAt){c.flightRequested=false;c.goal=new Vector2(v.body.position.x,v.body.position.z);c.goalHeight=floor+BodyPlan.BellyDepth(c.genome)+.05f;}
                        FlightExamples.Drive(v,c,sim,dt,floor);
                    }
                    physics.Simulate(dt);sim.state.time+=dt;
                    bool record=tick%Math.Max(1,Mathf.RoundToInt(.05f/dt))==0;
                    for(int i=0;i<8;i++){
                        var c=sim.state.creatures[i];var v=views[i];var r=report.cases[i];float h=v.body.position.y-floor-BodyPlan.BellyDepth(c.genome),tilt=Vector3.Angle(v.body.rotation*Vector3.up,Vector3.up);
                        if(!float.IsFinite(h)||!float.IsFinite(tilt)||!float.IsFinite(v.body.linearVelocity.magnitude))report.allFinite=false;
                        r.maxHeight=Mathf.Max(r.maxHeight,h);r.endHeight=h;r.horizontalProgress=v.body.position.z-2000;r.goalDistance=(new Vector2(2000+i*8,2030)-new Vector2(v.body.position.x,v.body.position.z)).magnitude;r.maxTilt=Mathf.Max(r.maxTilt,tilt);if(h>.1f)r.maxDescentSpeed=Mathf.Max(r.maxDescentSpeed,-v.body.linearVelocity.y);r.maxSpeed=Mathf.Max(r.maxSpeed,v.body.linearVelocity.magnitude);if(h>.2f){r.airborneSeconds+=dt;if(tilt<30)r.stableAirSeconds+=dt;}r.energySpent=c.energySpent;r.remainingEnergy=c.energy;r.damage=c.wingDamage;
                        if(tick*dt>3){heightSum[i]+=h;tiltSum[i]+=tilt*tilt;}
                        if(record){var w=c.wingJoints[0];trace.AppendFormat(CultureInfo.InvariantCulture,"{0:F3},{1},{2:F4},{3:F3},{4:F3},{5:F4},{6:F4},{7:F4},{8:F4},{9:F4},{10:F3},{11:F3},{12:F3},{13:F3}\n",tick*dt,i,h,tilt,v.body.linearVelocity.magnitude,c.aeroUpForce,c.flightPower,c.energy,w.stroke,w.pitch,v.body.rotation.eulerAngles.x,v.body.rotation.eulerAngles.z,v.body.angularVelocity.x,v.body.angularVelocity.z);}
                    }
                    if(tick*dt>3)measured++;tick++;
                }while(tick<Mathf.RoundToInt(seconds/dt)&&Time.realtimeSinceStartupAsDouble<deadline);
                yield return null;
            }
            for(int i=0;i<8;i++){report.cases[i].meanHeight=(float)(heightSum[i]/Math.Max(1,measured));report.cases[i].rmsTilt=(float)Math.Sqrt(tiltSum[i]/Math.Max(1,measured));}
            report.energyError=sim.EnergyError();report.passed=report.allFinite&&Math.Abs(report.energyError)<.001&&report.cases[0].airborneSeconds>seconds*.7f&&report.cases[0].stableAirSeconds>seconds*.65f&&report.cases[0].maxTilt<70&&report.cases[0].meanHeight>.7f&&report.cases[0].horizontalProgress>15&&report.cases[0].goalDistance<5&&report.cases[1].maxHeight<.25f&&report.cases[2].maxHeight<.25f&&report.cases[3].maxHeight<.25f;
            if(float.IsFinite(landAt))report.passed=report.allFinite&&Math.Abs(report.energyError)<.001&&report.cases[0].airborneSeconds>landAt*.6f&&report.cases[0].maxHeight>.7f&&report.cases[0].endHeight<.15f&&report.cases[0].maxDescentSpeed<2&&report.cases[0].remainingEnergy>.05f;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));File.WriteAllText(Path,JsonUtility.ToJson(report,true));File.WriteAllText(Path+".csv",trace.ToString());
            foreach(var v in views){v.Retire();Destroy(v.gameObject);}Destroy(root);yield return null;SceneManager.UnloadSceneAsync(scene);Application.Quit(0);
        }
    }
}
