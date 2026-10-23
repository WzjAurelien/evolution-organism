using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace Ecology
{
    // Explicit controlled morphology trials. These animals never enter a player's population.
    public static class MorphologyTrial
    {
        [Serializable] public sealed class Case
        {
            public string name;public int legs;public float mass,maintenance,walkMetres,walkWork,footTravel,foodWalking,foodResting,restCost,restEnergyChange,restMinMouthHeight=1000,maxTilt,remainingEnergy,simulatedSeconds,resumeWalkMetres,resumeFootTravel;public bool died;public double energyError;
        }
        [Serializable] public sealed class Report {public bool passed,fullContactPhysics=true,noExternalFuel=true;public float dt=.02f,walkingSeconds=40,restingSeconds=120;public bool productionPoseCadence=true;public List<Case> cases=new List<Case>();}
        public static Genome Gene(int index,bool longStance=false)
        {
            var g=new Genome{size=.32f,width=1,length=1,density=.95f,muscle=1.6f,metabolism=.8f,speed=1,sense=5,trophicBias=1,fiberDigest=.9f};
            if(index==1)g.appendages.Add(new Appendage{innovation=1,paired=true,along=0,height=0,length=.04f,thickness=.025f});
            if(index>=2)for(int i=0;i<(index==3?12:2);i++)g.appendages.Add(new Appendage{innovation=i+1,paired=true,along=index==3?-.7f+i*.12f:i==0?-.55f:.55f,height=0,length=index==3?.2f:longStance?.65f:.4f,thickness=index==3?.08f:.05f,phase=i*Mathf.PI});
            return g;
        }
        public static Report Run(EcologyDemo demo,bool requireFeeding=true,bool stationary=false)
        {
            var report=new Report{walkingSeconds=stationary?0:40};int walkTicks=stationary?0:2000;const int seed=20261021;var search=new WorldState{seed=seed,terrainVersion=TerrainGeometry.CurrentVersion,resourceRevision=1};int cell=0;
            while(cell<VegetationField.Count){var r=ResourcePatch.At(cell,search);if(r.grass>12&&r.leaves==0&&r.groundHeight>2&&r.groundHeight<6&&r.slope<.06f)break;cell++;}
            if(cell>=VegetationField.Count)throw new Exception("No shared grass habitat for morphology trial");var origin=VegetationField.Center(cell);
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;var blob=(Mesh)typeof(EcologyDemo).GetField("blobMesh",flags).GetValue(demo);var sphere=(Mesh)typeof(EcologyDemo).GetField("sphereMesh",flags).GetValue(demo);
            for(int variant=0;variant<4;variant++){
                var scene=SceneManager.CreateScene("Morphology foraging trial / "+Guid.NewGuid().ToString("N"),new CreateSceneParameters(LocalPhysicsMode.Physics3D));var physics=scene.GetPhysicsScene();var root=new GameObject("Controlled physical feeding comparison");SceneManager.MoveGameObjectToScene(root,scene);Mesh mesh=null;PhysicsCreature view=null;
                try{
                    var sim=FlightExamples.World();sim.state.seed=seed;sim.state.terrainVersion=TerrainGeometry.CurrentVersion;sim.state.resourceRevision=1;VegetationField.Initialize(sim.state);
                    const int side=97;var vertices=new Vector3[side*side];var indices=new int[(side-1)*(side-1)*6];int at=0;
                    for(int z=0;z<side;z++)for(int x=0;x<side;x++){var p=origin+new Vector2((x-48)*.5f,(z-48)*.5f);vertices[z*side+x]=new Vector3(p.x,stationary?sim.GroundHeight(origin):sim.GroundHeight(p),p.y);if(x==side-1||z==side-1)continue;int a=z*side+x;indices[at++]=a;indices[at++]=a+side;indices[at++]=a+1;indices[at++]=a+1;indices[at++]=a+side;indices[at++]=a+side+1;}
                    mesh=new Mesh{vertices=vertices,triangles=indices};root.AddComponent<MeshCollider>().sharedMesh=mesh;
                    var g=Gene(variant,stationary);var c=FlightExamples.Animal(g,1,new Vector3(origin.x,sim.GroundHeight(origin)+BodyPlan.BellyDepth(g)+.04f,origin.y),sim,0,5);c.flightRequested=false;c.age=120;c.decisionTimer=c.cooldown=100000;c.terrain=sim.Terrain;c.action="受控行走";
                    if(variant==2&&stationary)c.bodyHeight=sim.GroundHeight(origin)+.65f*.83f+.0675f;
                    view=PhysicsCreature.Create(c,root.transform,blob,sphere,demo.slime,demo.dark,demo.light,true);Physics.SyncTransforms();
                    var r=new Case{name=new[]{"bare","unreachable-stubs",stationary?"long-four-leg-grazer":"four-leg-walker","heavy-24-legs"}[variant],legs=g.LimbCount,mass=view.body.mass,maintenance=sim.MaintenancePerSecond(c)};report.cases.Add(r);Vector2 start=c.position;double rawAtRest=0;float costAtRest=0,energyAtRest=0;
                    for(int tick=0;tick<walkTicks+6000;tick++){
                        if(tick%5==0)view.Read(c);
                        if(tick==walkTicks){r.walkMetres=(c.position-start).magnitude;r.walkWork=c.work;r.footTravel=view.contactRig.footTravel;r.foodWalking=(float)c.rawConsumed;rawAtRest=c.rawConsumed;costAtRest=c.energySpent;energyAtRest=c.energy;c.goal=c.position;c.navigation=null;
                            var mouth=sim.Mouth(c);int here=VegetationField.Index(new Vector2(mouth.x,mouth.z));c.plantTarget=c.foodPlanCell=here;c.plantKind=c.foodPlanKind=0;c.foodPlanSlot=LocalGrass.Slot(here,new Vector2(mouth.x,mouth.z));c.foodPlanPoint=c.position;c.foodPlanHeight=.18f;c.foodPlanUntil=c.age+10000;c.action="草地生活";}
                        if(tick%5==0){sim.Step();if(sim.Find(c.id)==null){r.died=true;break;}}
                        view.Drive(c,sim,.02f,tick*.02f);physics.Simulate(.02f);if(tick%5==4)view.Read(c);r.simulatedSeconds=(tick+1)*.02f;r.maxTilt=Mathf.Max(r.maxTilt,Vector3.Angle(view.body.rotation*Vector3.up,Vector3.up));
                        if(tick>=walkTicks){var mouth=view.body.position+view.body.rotation*Simulation.MouthOffset(c.genome);r.restMinMouthHeight=Mathf.Min(r.restMinMouthHeight,mouth.y-sim.GroundHeight(new Vector2(mouth.x,mouth.z)));}
                    }
                    if(r.simulatedSeconds<report.walkingSeconds){r.walkMetres=(c.position-start).magnitude;r.walkWork=c.work;r.footTravel=view.contactRig.footTravel;r.foodWalking=(float)c.rawConsumed;}
                    r.foodResting=r.simulatedSeconds>=report.walkingSeconds?(float)(c.rawConsumed-rawAtRest):0;r.restCost=r.simulatedSeconds>=report.walkingSeconds?c.energySpent-costAtRest:0;r.restEnergyChange=r.simulatedSeconds>=report.walkingSeconds?c.energy-energyAtRest:0;if(stationary&&variant==2&&!r.died){
                        var resumeFrom=c.position;float feetBefore=view.contactRig.footTravel;c.foodPlanUntil=0;c.goal=c.position+Vector2.up*3;c.navigation=null;c.action="取食后恢复行走";
                        for(int tick=0;tick<1000;tick++){if(tick%5==0)view.Read(c);if(tick%5==0){sim.Step();if(sim.Find(c.id)==null){r.died=true;break;}}view.Drive(c,sim,.02f,(6000+tick)*.02f);physics.Simulate(.02f);if(tick%5==4)view.Read(c);r.simulatedSeconds+=.02f;}
                        r.resumeWalkMetres=(c.position-resumeFrom).magnitude;r.resumeFootTravel=view.contactRig.footTravel-feetBefore;
                    }
                    r.remainingEnergy=c.energy;r.energyError=sim.EnergyError();sim.AssertInvariants();
                }finally{if(view){view.Retire();UnityEngine.Object.DestroyImmediate(view.gameObject);}UnityEngine.Object.DestroyImmediate(root);if(mesh)UnityEngine.Object.DestroyImmediate(mesh);SceneManager.UnloadSceneAsync(scene);}
            }
            var bare=report.cases[0];var stubs=report.cases[1];var walker=report.cases[2];var heavy=report.cases[3];
            report.passed=heavy.maintenance>bare.maintenance&&(stationary||bare.walkMetres>.2f&&walker.footTravel>.1f&&stubs.walkMetres<walker.walkMetres);
            foreach(var r in report.cases)report.passed&=Math.Abs(r.energyError)<.001;
            if(requireFeeding)report.passed&=walker.foodResting>.01f&&walker.restMinMouthHeight<=.45f&&walker.restMinMouthHeight>=-.1f&&(!stationary||walker.resumeWalkMetres>.2f&&walker.resumeFootTravel>.1f);
            return report;
        }
    }
}
