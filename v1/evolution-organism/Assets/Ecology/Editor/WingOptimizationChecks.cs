using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace Ecology.Editor
{
    public static class WingOptimizationChecks
    {
        static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
        // Historical v16 bit-for-bit controller comparison. v17 intentionally changes control; use V17Checks plus native mechanics checks.
        public static void Rules()
        {
            var random=new System.Random(161016);float F()=>(float)random.NextDouble();float maxError=0;
            for(int i=0;i<4000;i++){
                var shape=new WingShape{span=.04f+F()*2.3f,rootChord=.025f+F(),tipChord=F(),sweepDegrees=F()*120-60,camber=F()*.24f-.12f,efficiency=.3f+F()*.65f,stallDegrees=8+F()*17};var polar=WingAerodynamics.Prepare(shape);
                Vector3 v=new Vector3(F()*40-20,F()*40-20,F()*40-20),wind=new Vector3(F(),F(),F()),point=new Vector3(F(),F(),F()),center=new Vector3(F(),F(),F());var rotation=Quaternion.Euler(F()*360,F()*360,F()*360);
                var old=ReferenceWingAerodynamics.Evaluate(shape,v,wind,rotation,point,center);var current=WingAerodynamics.EvaluatePrepared(polar,v,wind,rotation,point,center);
                maxError=Mathf.Max(maxError,(old.force-current.force).magnitude,(old.moment-current.moment).magnitude,Mathf.Abs(old.lift-current.lift),Mathf.Abs(old.drag-current.drag),Mathf.Abs(old.cl-current.cl),Mathf.Abs(old.cd-current.cd));
                Check(old.force.Equals(current.force)&&old.moment.Equals(current.moment)&&old.lift==current.lift&&old.drag==current.drag&&old.angle==current.angle&&old.cl==current.cl&&old.cd==current.cd,"Prepared geometry changes the wing polar: "+Newtonsoft.Json.JsonConvert.SerializeObject(new {i,oldForce=new[]{old.force.x,old.force.y,old.force.z},newForce=new[]{current.force.x,current.force.y,current.force.z},oldCl=old.cl,newCl=current.cl,oldCd=old.cd,newCd=current.cd,error=maxError}));
            }
            bool invalid=false;try{WingAerodynamics.EvaluatePrepared(default,Vector3.one,Vector3.zero,Quaternion.identity,Vector3.zero,Vector3.zero);}catch(ArgumentException){invalid=true;}Check(invalid,"Uninitialized polar bypasses validation");
            var shader=Shader.Find("Universal Render Pipeline/Lit");var material=new Material(shader);int physicsSteps=0;float poseError=0;
            var previous=Physics.simulationMode;Physics.simulationMode=SimulationMode.Script;
            try{
                for(int fixture=0;fixture<4;fixture++){
                    var root=new GameObject("Collider-free wing equivalence check");var sa=SceneManager.GetActiveScene();var sb=sa;
                    FlightRig rig=null;ReferenceFlightRig reference=null;
                    try{
                        var ga=FlightExamples.Gene(fixture%3);if(fixture==3){ga.wings[0].paired=false;ga.wings[0].side=-1;ga.wings[1].along=-.6f;ga.wings[1].strokePlane=37;ga.wings[1].dihedral=25;}
                        var ca=new Creature{genome=ga,energy=Simulation.CapacityForGenome(ga),position=Vector2.zero,bodyHeight=8,goal=Vector2.up*10,goalHeight=10,flightRequested=true,turnEfficiency=1};var cb=ca.Snapshot();
                        Rigidbody Body(Scene s){var go=new GameObject("Wing body");go.transform.SetParent(root.transform,false);go.transform.position=Vector3.up*8;var rb=go.AddComponent<Rigidbody>();rb.mass=Simulation.MassScale(ga);rb.centerOfMass=new Vector3(0,.01f,.02f);rb.inertiaTensor=new Vector3(.02f,.03f,.04f);return rb;}
                        var a=Body(sa);var b=Body(sb);rig=new FlightRig(a,ca,material,null){GroundHeight=_=>-1000};reference=new ReferenceFlightRig(b,cb,material,null){GroundHeight=_=>-1000};var simA=FlightExamples.World();var simB=FlightExamples.World();
                        for(int step=0;step<200;step++){
                            ca.position=new Vector2(a.position.x,a.position.z);cb.position=new Vector2(b.position.x,b.position.z);
                            // Active air loads, passive ground loads and the energy-free counterexample.
                            if(step==100)ca.flightRequested=cb.flightRequested=false;if(step==150)ca.energy=cb.energy=0;
                            rig.Drive(ca,simA,.01f,step>=100);reference.Drive(cb,simB,.01f,step>=100);Physics.Simulate(.01f);physicsSteps++;
                            poseError=Mathf.Max(poseError,(a.position-b.position).magnitude,(a.linearVelocity-b.linearVelocity).magnitude,(a.angularVelocity-b.angularVelocity).magnitude);
                            Check(a.position.Equals(b.position)&&a.rotation.Equals(b.rotation)&&a.linearVelocity.Equals(b.linearVelocity)&&a.angularVelocity.Equals(b.angularVelocity),"Cached wing rig changes physical motion");
                            Check(ca.energy==cb.energy&&ca.work==cb.work&&ca.aeroUpForce==cb.aeroUpForce&&ca.aeroDrag==cb.aeroDrag&&ca.wingDamage==cb.wingDamage,"Cached wing rig changes energy, forces or damage");
                            Check(JsonUtility.ToJson(ca)==JsonUtility.ToJson(cb),"Wing actuator or physiology state diverges");
                        }
                        Check(a.position!=Vector3.up*8&&a.linearVelocity!=Vector3.zero,"Equivalence fixture did not actually advance PhysX");
                    }finally{rig?.Dispose();reference?.Dispose();UnityEngine.Object.DestroyImmediate(root);}
                }
            }finally{Physics.simulationMode=previous;UnityEngine.Object.DestroyImmediate(material);}
            File.WriteAllText("Validation/performance-v16/wing-equivalence.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{passed=true,polarCases=4000,maxForceOrMomentError=maxError,fullRigPhysicsSteps=physicsSteps,physicsActuallyAdvanced=true,maxPhysicalStateError=poseError,energyAndJointStateExactlyEqual=true,activePassiveEmptyEnergy=true,asymmetricWingFixture=true},Newtonsoft.Json.Formatting.Indented));
        }
    }
}
