using System;
using System.IO;
using System.Reflection;
using UnityEngine;
namespace Ecology.Editor
{
    public static class Release18Checks
    {
        static void Require(bool value,string message){if(!value)throw new Exception(message);}
        static long GrazingAllocation()
        {
            var world=new Simulation(20261013,TerrainGeometry.CurrentVersion);
            var graze=(Action<float>)Delegate.CreateDelegate(typeof(Action<float>),world,typeof(Simulation).GetMethod("GrazeAll",BindingFlags.Instance|BindingFlags.NonPublic));
            for(int i=0;i<50;i++)graze(.1f);
            long before=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<500;i++)graze(.1f);long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
            world.AssertInvariants();Require(bytes==0,"Warmed grazing allocates "+bytes+" bytes");return bytes;
        }
        public static object Rules()
        {
            Directory.CreateDirectory("Validation/development-v18");
            string folder=Path.Combine(Path.GetTempPath(),"evolution-v18-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);string path=Path.Combine(folder,"world.json");
            var sim=new Simulation(20261013,TerrainGeometry.CurrentVersion);uint rng=sim.state.rng;double energy=sim.EnergyError();
            EvolutionEvidence.Initialize(sim.state,false);Require(sim.state.rng==rng&&Math.Abs(sim.EnergyError()-energy)<1e-9,"Observations change ecology or RNG");
            WorldSave.Write(sim.state.Snapshot(),path);sim.Step();WorldSave.Write(sim.state.Snapshot(),path);
            var loaded=WorldSave.Read(path,out bool recovered);Require(!recovered&&Math.Abs(loaded.time-.1)<1e-6,"Primary roundtrip failed");
            Require(loaded.creatures[0].matureGenome==null&&Simulation.InheritedGenome(loaded.creatures[0]).size==sim.state.creatures[0].genome.size,"Save changes inherited adult blueprint");
            var legacyGhost=JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(sim.state));Require(GenomeValidation.EmptyBlueprint(legacyGhost.creatures[0].matureGenome),"Legacy null-blueprint fixture is not exercised");var migratedGhost=new Simulation(legacyGhost);Require(migratedGhost.state.creatures[0].matureGenome==null&&Simulation.InheritedGenome(migratedGhost.state.creatures[0]).size==sim.state.creatures[0].genome.size,"Legacy zero blueprint overrides live genes");
            var resumed=new Simulation(loaded);var cross=typeof(Simulation).GetMethod("Cross",BindingFlags.Instance|BindingFlags.NonPublic);
            object[] parents={sim.state.creatures[0],sim.state.creatures[1],null},resumedParents={resumed.state.creatures[0],resumed.state.creatures[1],null},legacyParents={migratedGhost.state.creatures[0],migratedGhost.state.creatures[1],null};
            string inherited=JsonUtility.ToJson(cross.Invoke(sim,parents));Require(inherited==JsonUtility.ToJson(cross.Invoke(resumed,resumedParents))&&inherited==JsonUtility.ToJson(cross.Invoke(migratedGhost,legacyParents))&&sim.state.rng==resumed.state.rng&&sim.state.rng==migratedGhost.state.rng,"Save/resume changes offspring or random stream");
            Require(File.Exists(path+".bak"),"Previous valid world not retained");File.WriteAllText(path,"{\"version\":9,");
            loaded=WorldSave.Read(path,out recovered);Require(recovered&&loaded.creatures.Count==32&&loaded.time==0,"Corrupt primary not recovered from prior save");
            byte[] goodBackup=File.ReadAllBytes(path+".bak");WorldSave.Write(sim.state.Snapshot(),path);
            Require(Convert.ToBase64String(File.ReadAllBytes(path+".bak"))==Convert.ToBase64String(goodBackup),"Corrupt primary replaced valid backup");
            byte[] sameLengthCorrupt=File.ReadAllBytes(path);var timestamp=File.GetLastWriteTimeUtc(path);sameLengthCorrupt[sameLengthCorrupt.Length-1]=(byte)'!';File.WriteAllBytes(path,sameLengthCorrupt);File.SetLastWriteTimeUtc(path,timestamp);
            WorldSave.Write(sim.state.Snapshot(),path);Require(Convert.ToBase64String(File.ReadAllBytes(path+".bak"))==Convert.ToBase64String(goodBackup),"Digest cache trusts a same-size same-time corrupt primary");
            var broken=sim.state.Snapshot();broken.creatures[0].energy=float.NaN;byte[] primary=File.ReadAllBytes(path);bool rejected=false;
            try{WorldSave.Write(broken,path);}catch(Exception){rejected=true;}Require(rejected&&Convert.ToBase64String(primary)==Convert.ToBase64String(File.ReadAllBytes(path)),"Invalid save overwrote valid data");
            broken=sim.state.Snapshot();broken.creatures[0].genome.size=float.NaN;rejected=false;try{WorldSave.Write(broken,path);}catch(Exception){rejected=true;}Require(rejected,"Nonfinite body geometry entered a save");
            string next=WorldSession.FreshPath(path);WorldSave.Write(sim.state.Snapshot(),next);WorldSession.Select(path,next);Require(WorldSession.Resolve(path)==next,"New world does not resume on restart");
            File.WriteAllText(path+".session","../other.json");Require(WorldSession.Resolve(path)==path,"Session marker accepts directory traversal");
            File.WriteAllText(path,"bad");File.WriteAllText(path+".bak","bad");rejected=false;try{WorldSave.Read(path,out _);}catch(InvalidDataException){rejected=true;}Require(rejected&&File.ReadAllText(path)=="bad","Unreadable worlds are replaced automatically");
            var a=sim.state.creatures[0];var b=sim.state.creatures[1];
            // Use an actual founder's safe local land, with the second parent at that site too.
            b.position=a.position;Require(BirthSite.TryFind(sim,a.genome,a,b,out var site),"No safe birth site near a founder habitat");
            foreach(var c in sim.state.creatures){float gap=a.genome.size*Mathf.Max(a.genome.width,a.genome.length)+c.genome.size*Mathf.Max(c.genome.width,c.genome.length)+.08f;Require((c.position-site).sqrMagnitude>=gap*gap,"Birth site overlaps an existing body");}
            Require(sim.GroundHeight(site)>.3f,"Birth site is underwater");
            var child=a.Snapshot();child.id=1000;child.mother=a.id;child.father=b.id;child.age=0;child.children=0;child.matureGenome=child.genome.Copy();child.growthScale=.82f;a.children++;b.children++;
            EvolutionEvidence.Birth(sim.state,child,a,b);var record=EvolutionEvidence.Find(sim.state,1000);Require(!record.imported&&!record.adultReached,"Birth is incorrectly mature or imported");
            EvolutionEvidence.Mature(sim.state,child);EvolutionEvidence.Mature(sim.state,child);Require(EvolutionEvidence.Find(sim.state,a.id).matureChildren==1,"Maturity counted twice");
            var grandchild=child.Snapshot();grandchild.id=1001;grandchild.mother=child.id;grandchild.father=b.id;child.children=1;b.children++;
            EvolutionEvidence.Birth(sim.state,grandchild,child,b);Require(EvolutionEvidence.Find(sim.state,a.id).breedingChildren==1,"Grandparent does not observe child's first reproduction");
            var snapshot=sim.state.Snapshot();EvolutionEvidence.Find(snapshot,1000).change="changed";Require(record.change!="changed","Snapshots share life records");
            EvolutionEvidence.Death(sim.state,child,"energy");Require(!record.Alive&&record.cause=="energy","Death is not recorded");
            for(int i=0;i<700;i++){var c=child.Snapshot();c.id=2000+i;EvolutionEvidence.Birth(sim.state,c,a,b);EvolutionEvidence.Death(sim.state,c,"test");}
            Require(sim.state.lifeRecords.Count==EvolutionEvidence.Capacity&&EvolutionEvidence.Find(sim.state,a.id)!=null,"Life history grows without bound or evicts live founders");
            Require(!EcologyDemo.InWorldViewport(new Vector2(800,980),1600,1000,false)&&!EcologyDemo.InWorldViewport(new Vector2(800,20),1600,1000,false)&&!EcologyDemo.InWorldViewport(new Vector2(800,500),1600,1000,true)&&EcologyDemo.InWorldViewport(new Vector2(800,500),1600,1000,false),"UI input reaches world camera");
            var camera=new ObservationCamera{focus=new Vector3(25,0,40),zoom=4,yaw=0};var origin=camera.focus;camera.Translate(Vector2.up,1);Require(camera.focus.z>origin.z&&camera.focus.x==origin.x,"Keyboard camera direction is wrong");camera.Rotate(new Vector2(2000,2000));Require(camera.pitch>=8&&camera.pitch<=88,"Camera enters ground");
            camera.zoom=1.3f;camera.Release();Require(camera.zoom<2,"Releasing close follow jumps away");camera.Zoom(1);Require(camera.zoom<1.69f,"Close zoom moves in the wrong direction");
            var bookmark=new ObservationBookmark{focus=new Vector3(15,4,22),yaw=80,pitch=24,zoom=3,selected=10,tab=2};sim.state.observation=bookmark;
            var viewCopy=sim.state.Snapshot();viewCopy.observation.zoom=80;Require(sim.state.observation.zoom==3,"Snapshot shares camera bookmark");
            var roundTrip=JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(sim.state));Require(roundTrip.observation.Valid&&roundTrip.observation.tab==2&&roundTrip.observation.focus==bookmark.focus,"Save loses observation bookmark");
            long grazingAllocation=GrazingAllocation();
            var resourceWorld=new Simulation(20261013,TerrainGeometry.CurrentVersion).state;int resourceCell=VegetationField.Index(resourceWorld.creatures[0].position);
            LocalGrass.Get(resourceWorld,resourceCell);LocalGrass.Consume(resourceWorld,resourceCell,0,LocalGrass.Stock(resourceWorld,resourceCell,0)*.5);resourceWorld.grass[resourceCell]=0;foreach(double stock in resourceWorld.grassPatches[0].stock)resourceWorld.grass[resourceCell]+=stock;
            resourceWorld.time=140;string beforeMap=JsonUtility.ToJson(resourceWorld);var projected=new float[VegetationField.Count];ResourceOverview.Grass(resourceWorld,projected);Require(JsonUtility.ToJson(resourceWorld)==beforeMap,"Resource map mutates food, energy or knowledge");
            for(int cell=0;cell<projected.Length;cell++){VegetationField.Regrow(resourceWorld,cell);Require(Math.Abs(projected[cell]-resourceWorld.grass[cell])<.0001,"Resource overlay differs from actual recovery");}
            var report=new{passed=true,atomicSave=true,recoveryBackup=true,invalidSaveRejected=true,corruptPrimaryDoesNotEraseBackup=true,sameSizeSameTimeCorruptionRejected=true,sessionResume=true,noPathTraversal=true,noSilentReset=true,nullAdultBlueprintPreserved=true,legacyEmptyBlueprintRepaired=true,offspringAndRngMatchAfterResume=true,nonOverlappingBirth=true,lifeMilestones=true,noFakeImportedHistory=true,snapshotIsolation=true,historyCapacity=EvolutionEvidence.Capacity,retired=sim.state.retiredLifeRecords,uiInputIsolation=true,observationResume=true,readOnlyFoodOverlay=true,overlayMatchesRecovery=true,warmedGrazingCalls=500,warmedGrazingAllocatedBytes=grazingAllocation,energyError=energy};
            File.WriteAllText("Validation/development-v18/product-rules.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));Directory.Delete(folder,true);return report;
        }
        public static object Regression(){Rules();V17Checks.Rules();return new{passed=true};}
        public static object ObservationCaches()
        {
            var d=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();if(!Application.isPlaying||d?.simulation==null)throw new Exception("Observation cache check requires Play mode");d.paused=true;
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;var type=typeof(EcologyDemo);var map=type.GetMethod("BuildObservationMap",flags);var resource=type.GetField("mapResources",flags);bool previous=(bool)resource.GetValue(d);string before=WorldSave.Encode(d.simulation.state);
            foreach(string name in new[]{"mapTerrainColors","mapColors"})type.GetField(name,flags).SetValue(d,Array.Empty<Color>());
            type.GetField("mapGrass",flags).SetValue(d,Array.Empty<float>());map.Invoke(d,null);
            Require(((Color[])type.GetField("mapTerrainColors",flags).GetValue(d)).Length==VegetationField.Count,"Map cache not repaired after reload");
            resource.SetValue(d,!previous);map.Invoke(d,null);resource.SetValue(d,previous);map.Invoke(d,null);Require(WorldSave.Encode(d.simulation.state)==before,"Map mode modifies running world");
            var report=new{passed=true,emptyHotReloadBuffersRecovered=true,resourceMapReadOnly=true};File.WriteAllText("Validation/development-v18/observation-cache.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
        }
        public static void BuildValidated(){Regression();DemoTools.Build();}
    }
}
