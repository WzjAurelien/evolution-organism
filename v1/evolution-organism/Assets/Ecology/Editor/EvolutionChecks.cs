using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
namespace Ecology.Editor
{
    public static class EvolutionChecks
    {
        static void Check(bool yes,string text){if(!yes)throw new Exception(text);}
        static Creature Animal(int id,Genome g,Vector2 p)=>new Creature{id=id,genome=g,position=p,goal=p+Vector2.up*15,energy=12,generation=1,age=120,distance=3,plantEaten=4,mobilityAverage=.03f};
        static Simulation Fixture(params Creature[] animals)
        {
            var state=new WorldState{seed=20261013,rng=123,nextId=animals.Length+1};
            foreach(var c in animals){state.creatures.Add(c);state.injectedEnergy+=c.energy;}
            return new Simulation(state);
        }
        static Genome Gene()=>new Genome{size=.42f,speed=1,sense=12,metabolism=1,hue=.35f};
        public static object Rules()
        {
            var a=Animal(1,Gene(),Vector2.zero);var b=Animal(2,Gene(),Vector2.right*.3f);var sim=Fixture(a,b);
            for(int i=0;i<40;i++)sim.Step();Check(sim.state.births==1,"Timed initial birth failed");
            Check(a.cooldown>Simulation.RecoverySeconds-1&&b.cooldown>Simulation.RecoverySeconds-1&&a.mateTarget==0&&b.mateTarget==0,"Both parents must recover and clear mate targets");
            for(int i=0;i<100;i++)sim.Step();Check(sim.state.births==1,"Immediate repeat birth");
            // Clock expiry alone cannot admit a stationary parent that has not earned food again.
            a.cooldown=b.cooldown=0;a.energy=b.energy=12;a.position=Vector2.zero;b.position=Vector2.right*.3f;
            var eligible=typeof(Simulation).GetMethod("CanMate",BindingFlags.Instance|BindingFlags.NonPublic);
            Check(!(bool)eligible.Invoke(sim,new object[]{a}),"No foraging/activity recovery gate");
            var birth=typeof(Simulation).GetMethod("TryBirth",BindingFlags.Instance|BindingFlags.NonPublic);
            a.genome.size=b.genome.size=.28f;a.energy=b.energy=.5f;birth.Invoke(sim,new object[]{a,b});
            Check(a.cooldown==60&&b.cooldown==60,"Failed birth must cool down both parents");
            var crowdA=Animal(1,Gene(),Vector2.zero);var crowdB=Animal(2,Gene(),Vector2.right*.3f);
            crowdA.cooldown=crowdB.cooldown=100;crowdA.goal=crowdA.position;crowdB.goal=crowdB.position;
            var crowd=Fixture(crowdA,crowdB);crowd.Step();
            Check(crowdA.goal.x<0&&crowdB.goal.x>.3f,"Grazers failed to separate");
            var cross=typeof(Simulation).GetMethod("Cross",BindingFlags.Instance|BindingFlags.NonPublic);
            int expressed=0;float depthsMin=2,depthsMax=0,taperMin=1,taperMax=-1;
            var parent=Animal(1,Gene(),Vector2.zero);var mate=Animal(2,Gene(),Vector2.one);
            for(int generation=0;generation<200;generation++){
                object[] args={parent,mate,null};var child=(Genome)cross.Invoke(sim,args);
                foreach(var leg in child.appendages)Check(leg.length>0&&float.IsFinite(leg.phase),"Invalid inherited morphology");
                if(child.LimbCount>0)expressed++;depthsMin=Mathf.Min(depthsMin,child.bodyDepth);depthsMax=Mathf.Max(depthsMax,child.bodyDepth);taperMin=Mathf.Min(taperMin,child.taper);taperMax=Mathf.Max(taperMax,child.taper);
                parent.genome=mate.genome;mate.genome=child;
            }
            Check(expressed>0&&depthsMax-depthsMin>.025f&&taperMax-taperMin>.025f,"Heritable body diversity absent");
            Directory.CreateDirectory("Validation");File.WriteAllText("Validation/evolution-v10-rules.json",JsonUtility.ToJson(new RuleReport{passed=true,expressed=expressed,depthRange=depthsMax-depthsMin,taperRange=taperMax-taperMin},true));
            return "Recovery, failed birth, separation, paired development and shape inheritance passed";
        }
        [Serializable] class RuleReport{public bool passed;public int expressed;public float depthRange,taperRange;}
        [Serializable] public class MotionReport{public string kind;public float distance,footTravel,work,meanSpeed,supportRatio,forwardProgress;public Vector2 endpoint;public int contactFrames,elevatedFrames;public float finalHeight;}
        public static object Motion()
        {
            if(!UnityEditor.EditorApplication.isPlaying)throw new InvalidOperationException("Physical checks require running Play mode");var d=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();d.paused=true;
            var reports=new List<MotionReport>();
            var ground=new GameObject("Validation flat ground");var collider=ground.AddComponent<BoxCollider>();collider.size=new Vector3(80,1,80);ground.transform.position=new Vector3(350,80,350);
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;Mesh blob=(Mesh)typeof(EcologyDemo).GetField("blobMesh",flags).GetValue(d),sphere=(Mesh)typeof(EcologyDemo).GetField("sphereMesh",flags).GetValue(d);
            var original=Physics.simulationMode;Physics.simulationMode=SimulationMode.Script;
            try{for(int kind=0;kind<5;kind++){
                var g=Gene();if(kind>0)g.appendages.Add(new Appendage{innovation=1,paired=true,along=-.65f,height=-.4f,length=.26f,thickness=.045f});
                if(kind>=2)g.appendages.Add(new Appendage{innovation=2,paired=true,along=.65f,height=-.4f,length=.26f,thickness=.045f,phase=Mathf.PI});
                if(kind==3){g.size=.9f;g.density=1.4f;foreach(var leg in g.appendages)leg.length=.55f;}
                var c=Animal(kind+1,g,new Vector2(340+kind*6,350));c.bodyHeight=80.5f+g.size*.75f;
                if(kind>=2)c.bodyHeight=80.5f+.26f*.83f+g.size*.4f+.06f;
                if(kind==4)c.bodyHeight=80.5f+g.size*.75f;
                if(kind==3)c.bodyHeight=80.5f+.55f*.83f+g.size*.4f+.07f;
                var sim=Fixture(c);sim.externalMotion=true;
                var view=PhysicsCreature.Create(c,ground.transform,blob,sphere,d.slime,d.dark,d.light,true);Physics.SyncTransforms();
                int contactFrames=0,elevatedFrames=0;Vector2 start=c.position;float travel=0;
                for(int i=0;i<1500;i++){c.age+=.02f;view.Read(c);view.Drive(c,sim,.02f,c.age);Physics.Simulate(.02f);view.Present(c,c.age,false);if(view.contactRig.grounded>0)contactFrames++;if(view.contactRig.walkingActive&&c.bodyHeight>80.5f+g.size*.75f+.04f)elevatedFrames++;travel+=c.actualSpeed*.02f;}
                view.Read(c);sim.AssertInvariants();reports.Add(new MotionReport{kind=new[]{"slime","two-foot assist","four-foot walk","overweight four-foot","four-foot belly start"}[kind],distance=(c.position-start).magnitude,forwardProgress=c.position.y-start.y,endpoint=c.position-start,meanSpeed=travel/30,footTravel=view.contactRig.footTravel,work=c.work,supportRatio=view.contactRig.supportRatio,contactFrames=contactFrames,elevatedFrames=elevatedFrames,finalHeight=c.bodyHeight-80.5f});
                view.Retire();UnityEngine.Object.DestroyImmediate(view.gameObject);
            }}finally{Physics.simulationMode=original;UnityEngine.Object.DestroyImmediate(ground);}
            File.WriteAllText("Validation/evolution-v5-motion.json",JsonUtility.ToJson(new MotionReports{cases=reports.ToArray()},true));
            Check(reports[1].footTravel>.1f&&reports[1].contactFrames>20,"Assist feet do not swing/contact");
            Check(reports[2].footTravel>.1f&&reports[2].contactFrames>20&&reports[2].forwardProgress>reports[0].forwardProgress*1.5f,"Walking has no measured advantage or no swing");
            Check(reports[3].supportRatio<1&&reports[3].distance<reports[2].distance,"Heavy morphology evades support tradeoff");
            Check(reports[4].elevatedFrames>100&&reports[4].forwardProgress>.5f&&reports[4].footTravel>.1f,"Walker cannot rise from belly contact");
            return "Actual PhysX locomotion compared across four morphologies";
        }
        [Serializable] class MotionReports{public MotionReport[] cases;}
        static EcologyDemo demo;static MethodInfo advance;static int stepsLeft,maxProfiles;static double maxCluster;
        public static void StartEcology(int steps=18000)
        {
            demo=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();demo.paused=true;demo.ResetWorld();stepsLeft=steps;maxCluster=0;maxProfiles=0;
            advance=typeof(EcologyDemo).GetMethod("Advance",BindingFlags.Instance|BindingFlags.NonPublic);UnityEditor.EditorApplication.update+=Tick;
        }
        static void Tick()
        {
            try{
                for(int i=0;i<30&&stepsLeft>0;i++,stepsLeft--){
                    advance.Invoke(demo,null);int profileCount=0;foreach(var animal in demo.simulation.state.creatures)if(BodyPlan.Expressed(animal.genome))profileCount++;
                    if(profileCount>maxProfiles){if(maxProfiles==0)File.WriteAllText("Validation/evolution-v10-first-profile-state.json",JsonUtility.ToJson(demo.simulation.state));maxProfiles=profileCount;}
                }
                demo.simulation.AssertInvariants();int cluster=0;foreach(var c in demo.simulation.state.creatures){int count=0;foreach(var other in demo.simulation.state.creatures)if((c.position-other.position).sqrMagnitude<4)count++;cluster=Math.Max(cluster,count);}maxCluster=Math.Max(maxCluster,cluster);
                if(stepsLeft>0)return;
                var s=demo.simulation.state;int limbs=0,profiles=0;foreach(var c in s.creatures){if(c.genome.LimbCount>0)limbs++;if(BodyPlan.Expressed(c.genome))profiles++;}
                File.WriteAllText("Validation/evolution-v10-ecology-smoke.json",JsonUtility.ToJson(new EcologyReport{time=s.time,alive=s.creatures.Count,births=s.births,deaths=s.deaths,generation=s.highestGeneration,mutations=s.structuralMutations,limbedAlive=limbs,profiledAlive=profiles,peakProfiledAlive=maxProfiles,maxWithin2m=(int)maxCluster,minParentBirthInterval=MinBirthInterval(s),energyError=demo.simulation.EnergyError()},true));
                File.WriteAllText("Validation/evolution-v10-smoke-state.json",JsonUtility.ToJson(s));UnityEditor.EditorApplication.update-=Tick;
            }catch(Exception error){UnityEditor.EditorApplication.update-=Tick;File.WriteAllText("Validation/evolution-v10-smoke-error.txt",error.ToString());}
        }
        static double MinBirthInterval(WorldState s){double result=double.MaxValue;var last=new Dictionary<int,double>();foreach(var b in s.recentBirths)foreach(int id in new[]{b.mother,b.father}){if(last.TryGetValue(id,out double time))result=Math.Min(result,b.time-time);last[id]=b.time;}return result==double.MaxValue?0:result;}
        [Serializable] class EcologyReport{public double time,energyError,minParentBirthInterval;public int alive,births,deaths,generation,mutations,limbedAlive,profiledAlive,peakProfiledAlive,maxWithin2m;}
    }
}
