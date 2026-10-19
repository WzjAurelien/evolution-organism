using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
namespace Ecology.Editor
{
    public static class BodyPlanChecks
    {
        static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
        static Genome Gene()=>new Genome{size=.42f,width=1,length=1,bodyDepth=1,speed=1,sense=12,metabolism=1,hue=.4f};
        static Genome Form(int index)
        {
            var g=Gene();BodyPlan.Neutral(g);
            if(index==0){g.sections[2].radiusX=.35f;g.sections[2].radiusY=.45f;}
            if(index==1){g.sections[3].radiusX=1.3f;g.sections[3].radiusY=1.35f;g.sections[2].radiusX=.55f;g.sections[2].radiusY=.55f;}
            if(index==2){g.length=1.6f;foreach(var s in g.sections)s.radiusY*=.5f;g.sections[1].radiusX=1.35f;}
            BodyPlan.Invalidate(g);return g;
        }
        public static object Rules()
        {
            var camera=new ObservationCamera{zoom=2,yaw=0};camera.Pan(new Vector2(100,0),1000);Check(Mathf.Abs(camera.focus.x+14.4f)<.001f,"Close pan minimum not applied");
            camera.focus=Vector3.zero;camera.panSensitivity=4;camera.Pan(new Vector2(100,0),1000);Check(Mathf.Abs(camera.focus.x+57.6f)<.001f,"Pan sensitivity not applied");
            var sim=new Simulation(20261013);uint rng=sim.state.rng;var parent=sim.state.creatures[0].genome;var samples=sim.PreviewDescendants(parent,sim.state.creatures[1].genome);Check(sim.state.rng==rng,"Preview consumed ecology RNG");
            int shaped=0;var hashes=new HashSet<int>();foreach(var g in samples){BodyPlan.Validate(g);if(BodyPlan.Expressed(g)){
                shaped++;var mesh=BodyPlan.Surface(g);Check(mesh.vertexCount==2145,"Unbounded body mesh");int hash=17;foreach(var v in mesh.vertices){Check(float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z),"Invalid axial vertices");unchecked{hash=hash*31+v.GetHashCode();}}hashes.Add(hash);UnityEngine.Object.DestroyImmediate(mesh);
            }}
            Check(shaped>=2&&hashes.Count>=2,"Inheritance pipeline produced no distinct axial silhouettes");
            var neutral=Gene();BodyPlan.Neutral(neutral);Check(Mathf.Abs(BodyPlan.Measure(neutral).volume-1)<.1f,"Neutral profile imposes an activation mass jump");
            var waist=Form(0);var heavy=Form(1);Check(Simulation.MassScale(heavy)>Simulation.MassScale(waist)*1.2f,"Silhouette has no mass cost");Check(BodyPlan.Measure(waist).strength<BodyPlan.Measure(heavy).strength,"Narrow connection has no strength consequence");
            var saved=JsonUtility.FromJson<WorldState>(File.ReadAllText("Validation/history/pre-stability-world.json"));int count=saved.creatures.Count;var migrated=new Simulation(saved);Check(migrated.state.version==9&&migrated.state.creatures.Count==count,"Old world migration lost creatures");foreach(var c in migrated.state.creatures)Check(!BodyPlan.Expressed(c.genome),"Migration rewrote adult body genes");
            string json=JsonUtility.ToJson(samples[0]);var restored=JsonUtility.FromJson<Genome>(json);Check(restored.sections.Count==samples[0].sections.Count,"Profile save lost sections");
            var report=new RuleReport{passed=true,shapedSamples=shaped,distinctMeshes=hashes.Count,legacyPopulation=count,nearPanMetres=14.4f,waistMass=Simulation.MassScale(waist),heavyMass=Simulation.MassScale(heavy)};
            Directory.CreateDirectory("Validation");File.WriteAllText("Validation/bodyplan-rules.json",JsonUtility.ToJson(report,true));return report;
        }
        [Serializable] class RuleReport{public bool passed;public int shapedSamples,distinctMeshes,legacyPopulation;public float nearPanMetres,waistMass,heavyMass;}
        [Serializable] class PhysicalCase{public int form,colliders;public float mass,centerZ,forward,work,height;public double error;}
        [Serializable] class PhysicalReport{public PhysicalCase[] cases;}
        public static object Physical()
        {
            var demo=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();demo.paused=true;
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;var blob=(Mesh)typeof(EcologyDemo).GetField("blobMesh",flags).GetValue(demo);var sphere=(Mesh)typeof(EcologyDemo).GetField("sphereMesh",flags).GetValue(demo);
            var root=new GameObject("axial body dynamics fixture");root.transform.position=new Vector3(350,80,350);root.AddComponent<BoxCollider>().size=new Vector3(80,1,80);Physics.SyncTransforms();var cases=new List<PhysicalCase>();
            try{for(int i=0;i<3;i++){
                var g=Form(i);var c=new Creature{id=1,genome=g,position=new Vector2(350,350),goal=new Vector2(350,365),bodyHeight=80.5f+BodyPlan.BellyDepth(g)+.03f,energy=12,generation=1,age=120};
                var state=new WorldState{seed=123,rng=123,nextId=2,injectedEnergy=12};state.creatures.Add(c);var sim=new Simulation(state){externalMotion=true};
                var view=PhysicsCreature.Create(c,root.transform,blob,sphere,demo.slime,demo.dark,demo.light,true);int colliders=0;foreach(var collider in view.GetComponentsInChildren<Collider>())if(collider.enabled)colliders++;
                Check(colliders==6,"Body still uses one spherical collider");Check(Mathf.Abs(view.body.mass-Simulation.MassScale(g))<.001f,"Physics and tissue mass disagree");
                float centerZ=view.body.centerOfMass.z;if(i==1)Check(centerZ>.015f,"Front enlargement does not shift center of mass");
                Physics.SyncTransforms();for(int tick=0;tick<1000;tick++){c.age+=.02f;view.Read(c);view.Drive(c,sim,.02f,c.age);Physics.Simulate(.02f);}
                view.Read(c);sim.AssertInvariants();Check(float.IsFinite(c.bodyHeight)&&c.bodyHeight>80,"Axial body dynamics invalid");
                cases.Add(new PhysicalCase{form=i,colliders=colliders,mass=view.body.mass,centerZ=centerZ,forward=c.position.y-350,work=c.work,height=c.bodyHeight-80.5f,error=sim.EnergyError()});view.Retire();UnityEngine.Object.DestroyImmediate(view.gameObject);
            }}finally{UnityEngine.Object.DestroyImmediate(root);}
            File.WriteAllText("Validation/bodyplan-physical.json",JsonUtility.ToJson(new PhysicalReport{cases=cases.ToArray()},true));return "Three axial silhouettes simulated with actual compound-body PhysX";
        }
    }
}
