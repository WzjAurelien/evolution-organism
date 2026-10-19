using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
namespace Ecology.Editor
{
    public static class ShapeChecks
    {
        static void Check(bool yes,string message){if(!yes)throw new Exception(message);}
        static Genome Body()=>new Genome{size=.42f,width=1,length=1,bodyDepth=1,density=1,muscle=1,speed=1,sense=12,metabolism=1,hue=.4f};
        static Appendage Shape(int i)
        {
            var a=new Appendage{innovation=1,paired=true,along=.5f,height=-.35f,length=.5f,thickness=.055f};
            if(i==1){a.tipRatio=.25f;a.bulge=.7f;a.rootFlare=1.7f;}
            if(i==2){a.aspect=2.5f;a.sectionPower=3.7f;a.footWidth=1.7f;a.footLength=1.6f;}
            if(i==3){a.curvature=.3f;a.upperFraction=.35f;a.bulge=1.6f;a.tipRatio=.7f;}
            if(i==4){a.sectionPower=1.2f;a.aspect=.45f;a.tipRatio=.35f;a.footLength=2;}
            if(i==5){a.upperFraction=.67f;a.rootFlare=2.2f;a.tipRatio=1.05f;a.bulge=1.5f;a.footWidth=2;}
            return a;
        }
        public static object Rules()
        {
            Directory.CreateDirectory("Validation");var root=new GameObject("shape validation");var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            try{
                var report=new Report{passed=true,variants=6,genes=9};var meshHashes=new HashSet<int>();
                for(int i=0;i<6;i++){
                    var g=Body();var a=Shape(i);var surface=new LimbSurface(root.transform,a,g,1,material,new MaterialPropertyBlock());
                    Vector3 hip=BodyMorphology.Socket(g,a,1),knee=hip+new Vector3(.02f,-.18f,.13f),foot=hip+new Vector3(.01f,-.36f,.02f);
                    surface.Update(hip,knee,foot,Vector3.up);var vertices=surface.mesh.vertices;int hash=17;
                    foreach(var v in vertices){Check(float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z),"Nonfinite surface");unchecked{hash=hash*31+v.GetHashCode();}}
                    meshHashes.Add(hash);Check(surface.mesh.vertexCount==325&&surface.mesh.triangles.Length==1728,"Unbounded mesh topology");
                    var before=vertices[120];surface.Update(hip,knee+Vector3.forward*.05f,foot+Vector3.forward*.06f,Vector3.up);Check((surface.mesh.vertices[120]-before).magnitude>.001f,"Skin did not deform with joints");
                    Check(root.GetComponentsInChildren<MeshRenderer>().Length==i+1,"Limb still built from separate joint spheres");surface.Dispose();
                }
                Check(meshHashes.Count==6,"Shape genes generated identical geometry");
                var thin=Shape(0);thin.thickness=.1f;var broad=thin.Copy();broad.bulge=1.8f;broad.rootFlare=2;broad.footWidth=2;
                Check(AppendageShape.Mass(broad)>AppendageShape.Mass(thin)*1.3f,"Shape volume has no tissue cost");
                var weak=thin.Copy();weak.aspect=2.8f;weak.curvature=.25f;Check(AppendageShape.WeakAxis(weak)<.6f,"No weak axis/bending cost");
                var sim=new Simulation(20261013);var aParent=new Creature{genome=Body()};var bParent=new Creature{genome=Body()};aParent.genome.appendages.Add(Shape(0));bParent.genome.appendages.Add(Shape(0));
                var cross=typeof(Simulation).GetMethod("Cross",BindingFlags.Instance|BindingFlags.NonPublic);var values=new HashSet<string>();
                for(int i=0;i<100;i++){
                    object[] args={aParent,bParent,null};var child=(Genome)cross.Invoke(sim,args);
                    var organ=child.appendages.Find(x=>x.innovation==1);if(organ==null)continue;
                    Check(Mathf.Abs(organ.upperFraction-.5f)<=.0351f&&Mathf.Abs(organ.rootFlare-1.3f)<=.1001f&&Mathf.Abs(organ.curvature)<=.0351f,"Nonstructural mutation jumps too far");
                    values.Add(JsonUtility.ToJson(organ));
                }
                Check(values.Count>30,"Shape did not vary across offspring");report.uniqueOffspring=values.Count;
                var saved=JsonUtility.FromJson<WorldState>(File.ReadAllText("Validation/evolution-v5-final-state.json"));int count=saved.creatures.Count;var migrated=new Simulation(saved);
                Check(migrated.state.version==9&&migrated.state.creatures.Count==count,"Migration lost population");
                foreach(var c in migrated.state.creatures)foreach(var organ in c.genome.appendages)Check(organ.aspect==1&&organ.upperFraction==.5f&&organ.sectionPower==2,"Missing legacy shape defaults");
                var restored=new Simulation(JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(migrated.state)));
                for(int i=0;i<20;i++){migrated.Step();restored.Step();}migrated.AssertInvariants();restored.AssertInvariants();
                Check(migrated.state.rng==restored.state.rng&&migrated.state.births==restored.state.births,"Shape save-resume diverged");
                report.migratedPopulation=count;report.energyError=migrated.EnergyError();File.WriteAllText("Validation/shape-v6-rules.json",JsonUtility.ToJson(report,true));return report;
            }finally{UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(material);}
        }
        [Serializable] class Report{public bool passed;public int variants,genes,uniqueOffspring,migratedPopulation;public double energyError;}
        [Serializable] class Motion {public int variant;public float forward,work,height,footTravel;public double energyError;}
        [Serializable] class Motions {public Motion[] cases;}
        public static object PhysicalVariants()
        {
            var demo=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();demo.paused=true;
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;var blob=(Mesh)typeof(EcologyDemo).GetField("blobMesh",flags).GetValue(demo);var sphere=(Mesh)typeof(EcologyDemo).GetField("sphereMesh",flags).GetValue(demo);
            var ground=new GameObject("shape motion fixture");ground.transform.position=new Vector3(350,80,350);ground.AddComponent<BoxCollider>().size=new Vector3(80,1,80);Physics.SyncTransforms();
            var reports=new List<Motion>();
            try{for(int i=0;i<6;i++){
                var g=Body();var a=Shape(i);var b=a.Copy();b.along=-.6f;b.innovation=2;b.phase=Mathf.PI;g.appendages.Add(a);g.appendages.Add(b);
                var c=new Creature{id=1,genome=g,position=new Vector2(350,350),bodyHeight=80.5f+g.size*.75f,energy=12,age=120};c.goal=c.position+Vector2.up*10;
                var state=new WorldState{seed=20261013,rng=123,nextId=2,injectedEnergy=12};state.creatures.Add(c);var sim=new Simulation(state){externalMotion=true};
                var view=PhysicsCreature.Create(c,ground.transform,blob,sphere,demo.slime,demo.dark,demo.light,true);Physics.SyncTransforms();
                for(int tick=0;tick<600;tick++){c.age+=.02f;view.Read(c);view.Drive(c,sim,.02f,c.age);sim.Charge(c,sim.MaintenancePerSecond(c)*.02f);Physics.Simulate(.02f);}
                view.Read(c);sim.AssertInvariants();reports.Add(new Motion{variant=i,forward=c.position.y-350,work=c.work,height=c.bodyHeight-80.5f,footTravel=view.contactRig.footTravel,energyError=sim.EnergyError()});
                Check(c.bodyHeight>80&&float.IsFinite(c.work)&&c.work>0,"Invalid shape dynamics");view.Retire();UnityEngine.Object.DestroyImmediate(view.gameObject);
            }}finally{UnityEngine.Object.DestroyImmediate(ground);}
            File.WriteAllText("Validation/shape-v6-physical.json",JsonUtility.ToJson(new Motions{cases=reports.ToArray()},true));return "Six inherited shapes simulated with actual PhysX; adverse morphologies retained as outcomes";
        }
        public static void Gallery()
        {
            Check(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null,"Graphics-capable Editor required");
            DemoTools.CreateScene();var demo=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();demo.enabled=false;
            var root=new GameObject("shape gallery");var original=Physics.simulationMode;Physics.simulationMode=SimulationMode.Script;
            var make=typeof(EcologyDemo).GetMethod("MakeBlob",BindingFlags.Instance|BindingFlags.NonPublic);var blob=(Mesh)make.Invoke(demo,new object[]{false});var sphere=(Mesh)make.Invoke(demo,new object[]{true});
            var ground=GameObject.CreatePrimitive(PrimitiveType.Cube);ground.transform.localScale=new Vector3(20,.1f,15);ground.transform.position=new Vector3(2.2f,-.05f,1.3f);ground.GetComponent<Renderer>().sharedMaterial=demo.rock;
            var g0=Body();var w=new WorldState{seed=20261013,rng=123};var sim=new Simulation(w);
            for(int i=0;i<6;i++){
                var g=Body();g.hue=.38f+i*.075f;var front=Shape(i);var back=front.Copy();back.along=-.6f;back.innovation=2;g.appendages.Add(front);g.appendages.Add(back);
                var c=new Creature{id=i+1,genome=g,position=new Vector2(i%3*2.2f,i/3*2.6f),bodyHeight=.65f,energy=12,age=50};c.goal=c.position+Vector2.up*10;
                var view=PhysicsCreature.Create(c,root.transform,blob,sphere,demo.slime,demo.dark,demo.light,true);view.body.isKinematic=true;view.Drive(c,sim,.02f,1);view.contactRig.Present();
            }
            var camera=Camera.main;camera.rect=new Rect(0,0,1,1);camera.orthographic=true;camera.orthographicSize=3.05f;camera.transform.position=new Vector3(6.3f,5.8f,9);camera.transform.LookAt(new Vector3(2.2f,.35f,1.3f));
            camera.backgroundColor=new Color(.045f,.065f,.085f);camera.clearFlags=CameraClearFlags.SolidColor;
            var rt=new RenderTexture(1600,1000,24);rt.Create();camera.targetTexture=rt;
            var request=new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest{destination=rt};RenderPipeline.SubmitRenderRequest(camera,request);
            var active=RenderTexture.active;RenderTexture.active=rt;var texture=new Texture2D(1600,1000,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1600,1000),0,0);texture.Apply();
            Directory.CreateDirectory("Validation");File.WriteAllBytes("Validation/shape-v6-gallery.png",texture.EncodeToPNG());RenderTexture.active=active;camera.targetTexture=null;rt.Release();
            Physics.simulationMode=original;UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(ground);UnityEngine.Object.DestroyImmediate(blob);UnityEngine.Object.DestroyImmediate(sphere);UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(texture);
            // Gallery is a fixture only; restore the clean production scene before saving/building.
            DemoTools.CreateScene();Debug.Log("SHAPE_GALLERY_COMPLETE");
        }
    }
}
