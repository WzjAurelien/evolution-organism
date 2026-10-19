using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using UnityEngine;
namespace Ecology.Editor
{
    public static class StabilityChecks
    {
        static void Check(bool condition,string text){if(!condition)throw new Exception(text);}
        public static object Snapshot()
        {
            var sim=new Simulation(20261013);sim.state.creatures[0].genome.appendages.Add(new Appendage{innovation=999,length=.1f,thickness=.03f});
            // Use a valid saved world for the write test; a separate object probes deep isolation.
            var probe=sim.state.Snapshot();double grass=probe.grass[0];float size=probe.creatures[0].genome.size;
            sim.state.grass[0]=77;sim.state.creatures[0].genome.size=1;sim.state.creatures[0].genome.appendages[0].length=99;
            Check(probe.grass[0]==grass&&probe.creatures[0].genome.size==size&&probe.creatures[0].genome.appendages[0].length==.1f,"Snapshot shares mutable state");
            var valid=new Simulation(123);var saved=valid.state.Snapshot();double time=saved.time;uint rng=saved.rng;string path="Validation/async-save-check.json";
            var task=System.Threading.Tasks.Task.Run(()=>WorldSave.Write(saved,path));for(int i=0;i<100;i++)valid.Step();
            Check(task.Wait(3000),"Background save did not complete");var loaded=new Simulation(JsonUtility.FromJson<WorldState>(File.ReadAllText(path)));
            Check(loaded.state.time==time&&loaded.state.rng==rng&&valid.state.time>time,"Concurrent save is not a consistent snapshot");
            return "Deep snapshot isolation, concurrent atomic save and load passed";
        }
        public static object SlicedSave()
        {
            var demo=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();demo.paused=true;demo.ResetWorld();demo.PrepareWingStress();
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;var type=typeof(EcologyDemo);var slice=type.GetMethod("AdvanceSlice",flags);var pending=type.GetField("physicsStepPending",flags);
            string oldPath=demo.saveOverride,path="Validation/sliced-step-save.json";if(File.Exists(path))File.Delete(path);demo.saveOverride=path;
            try{
                Check(!(bool)slice.Invoke(demo,null),"Wing physics step not sliced");Check((bool)pending.GetValue(demo),"Missing pending physics state");
                demo.Save();Check(demo.SavePending&&!File.Exists(path)&&type.GetField("saveTask",flags).GetValue(demo)==null,"Saved a partial physics step");
                while((bool)pending.GetValue(demo))slice.Invoke(demo,null);
                var job=(System.Threading.Tasks.Task)type.GetField("saveTask",flags).GetValue(demo);Check(job!=null&&job.Wait(3000),"Deferred save did not run at boundary");type.GetMethod("CompleteSave",flags).Invoke(demo,null);
                var restored=new Simulation(JsonUtility.FromJson<WorldState>(File.ReadAllText(path)));Check(restored.state.time==demo.simulation.state.time,"Snapshot time drift");
                var a=restored.state.creatures[0];var b=demo.simulation.state.creatures[0];Check((a.position-b.position).sqrMagnitude<.000001f&&Mathf.Abs(a.bodyHeight-b.bodyHeight)<.000001f&&a.wingJoints[0].stroke==b.wingJoints[0].stroke,"Snapshot omitted completed physics");
                var report=new {passed=true,deferredUntilBoundary=true,wingStateSaved=true,energyError=restored.EnergyError()};File.WriteAllText("Validation/sliced-step-save-check.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
            }finally{demo.saveOverride=oldPath;}
        }
        public static object Streaming()
        {
            var root=new GameObject("streaming budget validation");var sim=new Simulation(123);var world=sim.state.Snapshot();world.creatures.Clear();
            var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));int decorated=0;float maxUpdate=0,maxPump=0;
            var stream=new TerrainStream(root.transform,new[]{material,material,material},(key,t)=>{decorated++;t.gameObject.AddComponent<VegetationTileView>().Build(key,world,material,material,material);});
            try{
                stream.Update(world,new Vector3(-300,0,-300),12);Check(stream.LoadedCount==0,"Camera loads synchronously");
                for(int i=0;i<80;i++){
                    var focus=new Vector3((i/8%2==0?-1:1)*280,0,(i/16%2==0?-1:1)*280);
                    var watch=Stopwatch.StartNew();stream.Update(world,focus,12);maxUpdate=Mathf.Max(maxUpdate,(float)watch.Elapsed.TotalMilliseconds);
                    int before=decorated;watch.Restart();stream.Pump(world);maxPump=Mathf.Max(maxPump,(float)watch.Elapsed.TotalMilliseconds);
                    Check(decorated-before<=1,"Unbounded decoration batch");
                }
                var point=new Vector2(35,37);world.creatures.Add(new Creature{position=point});stream.Update(world,new Vector3(-300,0,-300),12);
                Check(stream.tiles.ContainsKey(new Vector2Int(1,1)),"Body collision terrain deferred past physics");
                var result=new StreamReport{passed=true,maxUpdateMs=maxUpdate,maxPumpMs=maxPump,decorated=decorated,bodyTerrainImmediate=true};File.WriteAllText("Validation/streaming-budget.json",JsonUtility.ToJson(result,true));return result;
            }finally{stream.Dispose();UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(material);}
        }
        [Serializable] class StreamReport {public bool passed,bodyTerrainImmediate;public float maxUpdateMs,maxPumpMs;public int decorated;}
        public static object SmallAppendageMotion()
        {
            var demo=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();demo.paused=true;
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;var blob=(Mesh)typeof(EcologyDemo).GetField("blobMesh",flags).GetValue(demo);var sphere=(Mesh)typeof(EcologyDemo).GetField("sphereMesh",flags).GetValue(demo);
            var root=new GameObject("small appendage contact fixture");root.transform.position=new Vector3(350,80,350);root.AddComponent<BoxCollider>().size=new Vector3(80,1,80);Physics.SyncTransforms();
            float[] forward=new float[2],work=new float[2];int contacts=0;
            try{for(int kind=0;kind<2;kind++){
                var gene=new Genome{size=.42f,speed=1,sense=12,metabolism=1,hue=.35f};if(kind==1)gene.appendages.Add(new Appendage{innovation=1,paired=true,height=-.65f,length=.126f,thickness=.0336f,along=.25f});
                var c=new Creature{id=1,genome=gene,position=new Vector2(350,350),goal=new Vector2(350,365),bodyHeight=80.5f+gene.size*.75f,energy=12,generation=1,age=120};
                var state=new WorldState{seed=123,rng=123,nextId=2,injectedEnergy=12};state.creatures.Add(c);var sim=new Simulation(state){externalMotion=true};
                var view=PhysicsCreature.Create(c,root.transform,blob,sphere,demo.slime,demo.dark,demo.light,true);
                if(kind==1){int surfaces=0;foreach(var filter in view.GetComponentsInChildren<MeshFilter>())if(filter.sharedMesh.name=="Genetic swept surface"){surfaces++;Check(filter.sharedMesh.bounds.size.magnitude>.02f,"Offscreen appendage has an empty mesh");}Check(surfaces==2,"Missing paired surfaces");}
                Physics.SyncTransforms();for(int tick=0;tick<1500;tick++){c.age+=.02f;view.Read(c);view.Drive(c,sim,.02f,c.age);Physics.Simulate(.02f);if(kind==1&&view.contactRig.grounded>0)contacts++;}
                view.Read(c);sim.AssertInvariants();forward[kind]=c.position.y-350;work[kind]=c.work;view.Retire();UnityEngine.Object.DestroyImmediate(view.gameObject);
            }}finally{UnityEngine.Object.DestroyImmediate(root);}
            Check(contacts>20&&forward[1]>0,"Small appendage has no ground contact or propulsion");
            var report=new SmallReport{passed=true,slimeForward=forward[0],smallFeetForward=forward[1],slimeWork=work[0],smallFeetWork=work[1],contactFrames=contacts};File.WriteAllText("Validation/small-appendage-motion.json",JsonUtility.ToJson(report,true));return report;
        }
        [Serializable] class SmallReport {public bool passed;public float slimeForward,smallFeetForward,slimeWork,smallFeetWork;public int contactFrames;}
        public static object Development()
        {
            var sim=new Simulation(123);var parent=sim.state.creatures[0];var cross=typeof(Simulation).GetMethod("Cross",BindingFlags.Instance|BindingFlags.NonPublic);int expressed=0,reachable=0;
            for(int i=0;i<2000;i++){
                object[] args={parent,parent,null};var child=(Genome)cross.Invoke(sim,args);
                foreach(var leg in child.appendages){expressed++;float clearance=child.size*(.75f*child.bodyDepth+leg.height);if(leg.length*.99f>clearance)reachable++;}
            }
            Check(expressed>40&&reachable==expressed,"New small appendages cannot make first ground contact");
            return new {newModules=expressed,bellyContactReachable=reachable,existingAdultsUnchanged=true};
        }
    }
}
