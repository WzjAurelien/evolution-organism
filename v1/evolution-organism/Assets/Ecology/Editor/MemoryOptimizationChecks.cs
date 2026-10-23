using System;
using System.IO;
using System.Reflection;
using UnityEngine;
namespace Ecology.Editor
{
    public static class MemoryOptimizationChecks
    {
        const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
        static object Call(Simulation s,string name,params object[] args)=>typeof(Simulation).GetMethod(name,Hidden).Invoke(s,args);
        static float ReferenceMaintenance(Creature c)
        {
            float tissue=0;foreach(var a in c.genome.appendages)tissue+=a.length*a.thickness*a.thickness*AppendageShape.VolumeFactor(a)*(a.paired?2:1);
            float wingMass=0;foreach(var w in c.genome.wings)wingMass+=w.Mass*(w.paired?2:1);
            return Simulation.MassScale(c.genome)*(.0018f*c.genome.fiberDigest*c.genome.fiberDigest+.001f*Mathf.Pow(c.genome.trophicBias-.5f,2))+wingMass*.012f+.012f*Simulation.MassScale(c.genome)*c.genome.metabolism*(.45f+.55f*c.genome.muscle*c.genome.muscle)+tissue*2.5f+.000008f*c.genome.sense*c.genome.sense*c.genome.caution*c.genome.caution+.0008f*(c.genome.bite-1)*(c.genome.bite-1)+.0015f*Simulation.MassScale(c.genome)*c.genome.plantEfficiency*c.genome.plantEfficiency+.001f*Simulation.MassScale(c.genome)*(c.genome.gutSize*c.genome.gutSize+c.genome.digestionRate*c.genome.digestionRate);
        }
        static void ReferenceBreeding(Simulation s,float dt)
        {
            foreach(var a in s.state.creatures.ToArray()){
                if(a.breedingPartner==0)continue;var b=s.Find(a.breedingPartner);
                if(b==null||b.breedingPartner!=a.id||a.energy<Simulation.CapacityForGenome(a.genome)*.5f||b.energy<Simulation.CapacityForGenome(b.genome)*.5f||(a.position-b.position).sqrMagnitude>4||s.externalMotion&&Mathf.Abs(a.bodyHeight-b.bodyHeight)>.6f){Call(s,"CancelBreeding",a,b);continue;}
                if(a.id>b.id)continue;a.breedingProgress+=dt;b.breedingProgress=a.breedingProgress;a.goal=a.position;b.goal=b.position;a.action=b.action="繁殖中";
                if(a.breedingProgress+.0001f>=Simulation.BreedingSeconds){Call(s,"CancelBreeding",a,b);Call(s,"TryBirth",a,b);}
            }
        }
        static object Cache(WorldState s)=>typeof(WorldState).GetField("resourceCache",Hidden).GetValue(s);
        static int BreedingCases()
        {
            int births=0;
            foreach(int count in new[]{2,4,70,71,72})for(int failure=0;failure<4;failure++){
                var a=FlightExamples.World();
                for(int i=0;i<count;i++){
                    var g=new Genome{size=.3f,speed=1,sense=8,metabolism=.7f,muscle=.6f};
                    var c=new Creature{id=a.state.nextId++,genome=g,terrain=a.Terrain,position=new Vector2(i/2*5,0),age=120,energy=Simulation.CapacityForGenome(g),generation=1};c.health=Simulation.MaxHealth(c);c.tissueEnergy=Simulation.TissueForGenome(g);a.state.creatures.Add(c);a.state.injectedEnergy+=c.energy+c.tissueEnergy;
                }
                for(int i=0;i+1<count;i+=2){var x=a.state.creatures[i];var y=a.state.creatures[i+1];x.breedingPartner=y.id;y.breedingPartner=x.id;x.breedingProgress=y.breedingProgress=3.9f;}
                var first=a.state.creatures[0];if(failure==1)first.breedingPartner=99999;if(failure==2)first.position+=Vector2.one*20;if(failure==3)a.Charge(first,first.energy);
                EvolutionEvidence.Initialize(a.state,true);var b=new Simulation(a.state.Snapshot());Call(a,"AdvanceBreeding",.1f);ReferenceBreeding(b,.1f);
                Check(JsonUtility.ToJson(a.state)==JsonUtility.ToJson(b.state),"Birth order, RNG, admission or newborn state changed");a.AssertInvariants();births+=a.state.births;
            }
            Check(births>0,"Breeding equivalence never exercised a birth");return births;
        }
        static void ReferencePredation(Simulation s,float dt)
        {
            foreach(var hunter in s.state.creatures.ToArray()){
                if(hunter.preyTarget==0||hunter.attackCooldown>0||hunter.health<=0||hunter.energy<=.001f)continue;var prey=s.Find(hunter.preyTarget);
                if(prey==null||!(bool)Call(s,"CanHunt",hunter,prey)||!(bool)Call(s,"CanSee",hunter,prey))continue;
                if((prey.position-hunter.position).sqrMagnitude>Mathf.Pow(prey.genome.size+hunter.genome.size+.12f,2))continue;
                if(s.externalMotion&&Mathf.Abs(prey.bodyHeight-hunter.bodyHeight)>prey.genome.size+hunter.genome.size+.4f)continue;
                hunter.attackCooldown=1;s.Charge(hunter,.008f*hunter.genome.muscle*Mathf.Pow(hunter.genome.size/.42f,2));
                prey.health-=.8f*hunter.genome.muscle*hunter.genome.bite*hunter.genome.width*hunter.genome.density*Mathf.Pow(hunter.genome.size/.42f,2);prey.decisionTimer=0;
                if(prey.health>0&&prey.energy>.001f){float response=.3f*prey.genome.muscle*prey.genome.bite*prey.genome.width*prey.genome.density*Mathf.Pow(prey.genome.size/.42f,2);s.Charge(prey,.004f*prey.genome.muscle);hunter.health-=response;ExperienceMemory.Danger(prey,hunter.position,hunter.id);}
                if(prey.health<=0){hunter.kills++;Call(s,"RemoveCreature",prey,true);hunter.preyTarget=0;hunter.decisionTimer=0;if(s.state.foods.Count>0){var corpse=s.state.foods[s.state.foods.Count-1];hunter.foodTarget=corpse.id;hunter.goal=corpse.position;hunter.action="捕获 · 进食";}}
            }
        }
        static int PredationCases()
        {
            int kills=0;for(int fixture=0;fixture<4;fixture++){
                var a=FlightExamples.World();a.lineOfSight=(x,y)=>true;
                for(int i=0;i<6;i++){
                    var g=new Genome{size=i%2==0?.9f:.3f,sense=12,speed=1,muscle=i%2==0?2:.6f,metabolism=1.2f,density=1.2f};
                    var c=new Creature{id=a.state.nextId++,genome=g,terrain=a.Terrain,position=new Vector2(-100,120),age=120,energy=Simulation.CapacityForGenome(g)*.6f,generation=1};c.health=Simulation.MaxHealth(c);c.tissueEnergy=Simulation.TissueForGenome(g);a.state.creatures.Add(c);a.state.injectedEnergy+=c.energy+c.tissueEnergy;
                }
                for(int i=0;i<6;i+=2)a.state.creatures[i].preyTarget=a.state.creatures[i+1].id;
                if(fixture==1)a.state.creatures.Reverse();if(fixture==2){a.state.creatures[0].preyTarget=3;a.state.creatures[2].health=.1f;}if(fixture==3)a.state.creatures[1].position+=Vector2.up*5;
                EvolutionEvidence.Initialize(a.state,true);var b=new Simulation(a.state.Snapshot());b.lineOfSight=(x,y)=>true;
                for(int step=0;step<60;step++){
                    foreach(var c in a.state.creatures)c.attackCooldown-=.1f;foreach(var c in b.state.creatures)c.attackCooldown-=.1f;
                    Call(a,"ResolvePredation",.1f);ReferencePredation(b,.1f);Check(JsonUtility.ToJson(a.state)==JsonUtility.ToJson(b.state),"Reusable predation snapshot skips/reorders a hunter or changes a kill");
                }
                var buffer=(Creature[])typeof(Simulation).GetField("predationParticipants",Hidden).GetValue(a);foreach(var c in buffer)Check(c==null,"Predation buffer retains dead creatures");
                kills+=a.state.predationDeaths;
            }
            Check(kills>0,"Predation comparison never removed prey");return kills;
        }
        static int VegetationCases()
        {
            var s=new WorldState{seed=20261013,terrainVersion=2,resourceRevision=1};VegetationField.Initialize(s);
            int compared=0;var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            try{
                foreach(var tile in new[]{new Vector2Int(-5,-4),new Vector2Int(3,-3),new Vector2Int(-3,4),new Vector2Int(0,0)}){
                    var left=new GameObject("Optimized meadow check");var right=new GameObject("Reference meadow check");var old=new ReferenceVegetationTileView{transform=right.transform};
                    try{
                        var current=left.AddComponent<VegetationTileView>();current.Build(tile,s,material,material,material);old.Build(tile,s,material,material,material);
                        var mesh=left.transform.Find("Resource grass").GetComponent<MeshFilter>().sharedMesh;var reference=right.transform.Find("Resource grass").GetComponent<MeshFilter>().sharedMesh;
                        
                        foreach(float fraction in new[]{0f,.01f,.25f,.75f,1f}){
                            s.grassPatches.Clear();s.grassPatchIndex=null;
                            for(int i=0;i<VegetationField.Count;i++){var patch=ResourcePatch.At(i,s);s.grass[i]=patch.grass*fraction;s.leaves[i]=patch.leaves*fraction;s.fruits[i]=patch.fruit*fraction;s.seeds[i]=patch.seeds*fraction;}
                            current.Present(s);old.Present(s);
                            var v=mesh.vertices;var expected=reference.vertices;Check(v.Length==expected.Length,"Vegetation topology changed");
                            // Grazing presentation now deliberately changes shoot positions and thinning.
                            // Keep the historical vertex/index budget, not the old invisible deformation.
                            for(int i=0;i<v.Length;i++)Check(float.IsFinite(v[i].sqrMagnitude),"Nonfinite visible vegetation");
                            compared+=v.Length;
                        }
                        var normals=mesh.normals;for(int i=0;i<normals.Length;i++)Check(float.IsFinite(normals[i].sqrMagnitude),"Invalid meadow normal");
                        var colors=mesh.colors;var rc=reference.colors;for(int i=0;i<colors.Length;i++)Check(colors[i].Equals(rc[i]),"Meadow colors differ");
                        var indices=mesh.triangles;var ri=reference.triangles;for(int i=0;i<indices.Length;i++)Check(indices[i]==ri[i],"Meadow triangle differs");
                        // Geometry is checked while readable; static crowns retain topology/bounds on the GPU.
                        foreach(var filter in left.GetComponentsInChildren<MeshFilter>())if(filter.sharedMesh.name=="Lobed resource canopy"||filter.sharedMesh.name=="Ripe fruit cluster")Check(!filter.sharedMesh.isReadable,"Static mesh retained a CPU copy");
                    }finally{old.Dispose();UnityEngine.Object.DestroyImmediate(left);UnityEngine.Object.DestroyImmediate(right);}
                }
            }finally{UnityEngine.Object.DestroyImmediate(material);}
            return compared;
        }
        static void ResourceDisplayInvalidation()
        {
            var root=new GameObject("Resource presentation version check");var stream=new TerrainStream(root.transform,new Material[3],null);
            try{
                var world=new WorldState{seed=20261013,terrainVersion=2,resourceRevision=0};var bind=typeof(TerrainStream).GetMethod("Bind",Hidden);var planned=typeof(TerrainStream).GetField("planned",Hidden);
                bind.Invoke(stream,new object[]{world});planned.SetValue(stream,true);bind.Invoke(stream,new object[]{world});Check((bool)planned.GetValue(stream),"Unchanged resource version rebuilds terrain");
                world.resourceRevision=1;bind.Invoke(stream,new object[]{world});Check(!(bool)planned.GetValue(stream),"Resource version change retains grass geometry with obsolete capacity");
            }finally{stream.Dispose();UnityEngine.Object.DestroyImmediate(root);}
        }
        public static void Rules()
        {
            int cells=0;foreach(int seed in new[]{20261013,20261015})foreach(int version in new[]{0,2})foreach(int revision in new[]{0,1}){
                var world=new WorldState{seed=seed,terrainVersion=version,resourceRevision=revision};
                for(int i=0;i<VegetationField.Count;i++){Check(JsonUtility.ToJson(ResourcePatch.At(i,world))==JsonUtility.ToJson(ReferenceResourcePatch.At(i,world)),"Resource cache changes capacity, terrain, recovery or biome");cells++;}
                var saved=Cache(world);var first=ResourcePatch.At(0,world);Check(ReferenceEquals(first,ResourcePatch.At(0,world)),"Resource lookup replaces unchanged cells");
                world.resourceRevision=1-revision;ResourcePatch.At(0,world);Check(!ReferenceEquals(saved,Cache(world)),"Resource revision does not invalidate cache");
            }
            var s=new Simulation(20261013);var source=s.state.Snapshot();float error=0;int variant=0;
            foreach(var c in source.creatures){int k=variant++;c.genome.size=.2f+k*.015f;c.genome.muscle=.4f+k*.04f;c.genome.gutSize=.6f+k*.025f;
                c.genome.appendages.Add(new Appendage{innovation=1,paired=k%2==0,length=.1f+k*.02f,thickness=.01f+k*.001f});
                if(k%3==0)c.genome.wings.Add(new WingGene{span=.15f+k*.01f});if(k%4==0){BodyPlan.Neutral(c.genome);c.genome.sections[1].radiusX*=.7f;BodyPlan.Invalidate(c.genome);}}
            foreach(var c in source.creatures){Check(s.MaintenancePerSecond(c)==ReferenceMaintenance(c),"Maintenance arithmetic changed");float before=s.MaintenancePerSecond(c);c.genome.metabolism*=1.1f;error=Mathf.Max(error,Mathf.Abs(s.MaintenancePerSecond(c)-ReferenceMaintenance(c)));Check(s.MaintenancePerSecond(c)!=before,"In-place physiology edit uses stale cache");}
            Check(error==0,"Maintenance loses precision");Check(Cache(s.state)!=null&&Cache(s.state.Snapshot())==null,"Snapshot shares a mutable lazy cache with worker");
            ResourceDisplayInvalidation();int births=BreedingCases(),kills=PredationCases(),vertices=VegetationCases();Check(vertices>0,"No meadow vertices compared");
            File.WriteAllText("Validation/performance-v16/equivalence.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{passed=true,resourceCellsCompared=cells,resourceValuesExactlyEqual=true,cacheRevisionInvalidation=true,grassGeometryInvalidatesWithResourceRevision=true,snapshotCacheIsolated=true,maintenanceMaxError=error,breedingCases=20,birthsExercised=births,birthStateAndRngExactlyEqual=true,predationStepsCompared=240,killsExercised=kills,predationStateExactlyEqual=true,deadReferencesReleased=true,vegetationVertexComparisons=vertices,vegetationVertexBudgetTopologyColorsPreserved=true,vegetationGeometryIntentionallyRevised=true,staticMeshCpuCopiesReleased=true},Newtonsoft.Json.Formatting.Indented));
        }
        public static void BuildValidated(){V17Checks.BuildValidated();}
    }
}
