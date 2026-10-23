using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using UnityEngine;
namespace Ecology.Editor
{
    public static class OptimizationChecks
    {
        static void Check(bool yes,string reason){if(!yes)throw new Exception(reason);}
        public static object Rules()
        {
            var random=new System.Random(7421);float F()=> (float)random.NextDouble();var contacts=new List<LegContact>();var work=new ContactWorkspace(24);float maxError=0;
            for(int trial=0;trial<160;trial++){
                contacts.Clear();int count=trial%25;for(int i=0;i<count;i++)contacts.Add(new LegContact{point=new Vector3(F()-.5f,0,F()-.5f),hip=new Vector3(F()-.5f,.5f,F()-.5f),knee=new Vector3(F()-.5f,.25f,F()-.5f),normal=new Vector3(F()*.1f,1,F()*.1f),friction=.2f+F(),maxNormal=F()*20,maxHipTorque=F()*10,maxKneeTorque=F()*10});
                var target=new Vector3(F()*2,20,F()*2);var moment=new Vector3(F(),F(),F());var reference=ReferenceWrenchSolver.Solve(contacts,Vector3.up*.4f,target,moment,.5f,60);var result=ContactWrenchSolver.SolveInto(work,contacts,Vector3.up*.4f,target,moment,.5f,60);
                maxError=Mathf.Max(maxError,(reference.force-result.force).magnitude,(reference.moment-result.moment).magnitude,Mathf.Abs(reference.residual-result.residual));for(int i=0;i<count;i++)maxError=Mathf.Max(maxError,(reference.forces[i]-result.forces[i]).magnitude);
            }
            Check(maxError<1e-5f,"Cached solver changes contact forces");
            contacts.Clear();for(int i=0;i<8;i++)contacts.Add(new LegContact{point=new Vector3(Mathf.Cos(i),0,Mathf.Sin(i))*.4f,hip=Vector3.up*.5f,knee=Vector3.up*.25f,normal=Vector3.up,friction=.6f,maxNormal=10,maxHipTorque=3,maxKneeTorque=3});
            for(int i=0;i<10;i++)ContactWrenchSolver.SolveInto(work,contacts,Vector3.up*.4f,Vector3.up*20,Vector3.zero,.5f,60);
            int initialGrowths=work.bufferGrowths;var clock=Stopwatch.StartNew();long allocation=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<2000;i++)ContactWrenchSolver.SolveInto(work,contacts,Vector3.up*.4f,Vector3.up*20,Vector3.zero,.5f,60);long optimizedBytes=GC.GetAllocatedBytesForCurrentThread()-allocation;clock.Stop();double optimizedMs=clock.Elapsed.TotalMilliseconds;
            clock.Restart();allocation=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<2000;i++)ReferenceWrenchSolver.Solve(contacts,Vector3.up*.4f,Vector3.up*20,Vector3.zero,.5f,60);long referenceBytes=GC.GetAllocatedBytesForCurrentThread()-allocation;clock.Stop();double referenceMs=clock.Elapsed.TotalMilliseconds;Check(work.bufferGrowths==initialGrowths,"Solver hot path reallocates buffers");
            float legacyError=0;for(int i=0;i<10000;i++){var p=new Vector2((F()-.5f)*1024,(F()-.5f)*1024);legacyError=Mathf.Max(legacyError,Mathf.Abs(Simulation.Height(p)-Simulation.LegacyHeight(p)));}Check(legacyError==0,"Legacy height cache changes geometry");
            var a=new Simulation(20261013,TerrainGeometry.CurrentVersion);var b=new Simulation(20261014,TerrainGeometry.CurrentVersion);float difference=0;int mountains=0,water=0,trees=0;foreach(var c in a.state.creatures)Check(a.GroundHeight(c.position)>.3f&&a.state.grass[VegetationField.Index(c.position)]>4,"New world spawns on unsuitable ground");
            foreach(var c in a.state.creatures){int cell=VegetationField.Index(c.position);var q=new FoodQuote{accessible=true,kind=FoodKind.Grass,cell=cell,point=c.position,stock=1,rawRate=.01f,efficiency=.5f,confidence=1};q=a.ScoreFood(c,q);Check(q.accessible&&q.travelCost==0,"Stationary food planning uses another map altitude");}
            for(int i=0;i<VegetationField.Count;i++){var p=VegetationField.Center(i);float h=a.GroundHeight(p);difference+=Mathf.Abs(h-b.GroundHeight(p));if(h>12)mountains++;if(h<0)water++;if(ResourcePatch.At(i,a.state).leaves>0)trees++;}
            Check(difference>1000&&mountains>200&&water>200&&trees>50,"New map lacks seed variation or habitat diversity");
            var restored=new Simulation(JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(a.state)));Check(restored.state.terrainVersion==2&&restored.GroundHeight(new Vector2(21,37))==a.GroundHeight(new Vector2(21,37)),"Save loses new map version");
            var old=new Simulation(20261013,0).state.Snapshot();old.realismRevision=0;var legacy=new Simulation(JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(old)));Check(legacy.state.terrainVersion==0&&legacy.GroundHeight(new Vector2(21,37))==Simulation.LegacyHeight(new Vector2(21,37)),"Old save is moved to new geography");
            var report=new{passed=true,solverMaxForceError=maxError,optimizedMs,referenceMs,optimizedBytes,referenceBytes,gcCounterAvailable=referenceBytes>0,bufferReallocations=work.bufferGrowths-initialGrowths,legacyHeightError=legacyError,newSeedMeanDifference=difference/VegetationField.Count,mountainCells=mountains,waterCells=water,treeCells=trees,oldSaveGeometryPreserved=true,newMapSaved=true,localFoodHasNoTravelCost=true};
            File.WriteAllText("Validation/optimization-rules.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
        }
        public static object ObservationMap()
        {
            var d=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();if(!UnityEditor.EditorApplication.isPlaying||d?.simulation==null)throw new Exception("Map check requires an initialized Play session");
            d.paused=true;var original=d.simulation;var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;var build=typeof(EcologyDemo).GetMethod("BuildObservationMap",flags);var field=typeof(EcologyDemo).GetField("mapTexture",flags);
            try{
                d.simulation=new Simulation(20261013,0);build.Invoke(d,null);var texture=(Texture2D)field.GetValue(d);var legacy=texture.GetPixels();
                d.simulation=new Simulation(20261013,2);build.Invoke(d,null);var current=((Texture2D)field.GetValue(d)).GetPixels();int changed=0;for(int i=0;i<legacy.Length;i++)if(legacy[i]!=current[i])changed++;
                Check(changed>1000,"Minimap retains the previous terrain version");build.Invoke(d,null);Check(ReferenceEquals(texture,field.GetValue(d)),"Minimap refresh unnecessarily replaces its texture");
                d.simulation=new Simulation(20261014,2);build.Invoke(d,null);var other=((Texture2D)field.GetValue(d)).GetPixels();int changedSeed=0;for(int i=0;i<other.Length;i++)if(other[i]!=current[i])changedSeed++;Check(changedSeed>1000,"Minimap retains the previous seed");
                var report=new{passed=true,versionChangedPixels=changed,seedChangedPixels=changedSeed,textureReused=true};File.WriteAllText("Validation/optimization-observation-map.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
            }finally{d.simulation=original;build.Invoke(d,null);}
        }
        public static object Streaming()
        {
            if(!UnityEditor.EditorApplication.isPlaying)throw new Exception("Streaming checks require Play mode");
            var d=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();d.paused=true;var world=new WorldState{seed=20261013};VegetationField.Initialize(world);var c=new Creature{id=1,genome=new Genome{size=.3f},position=new Vector2(210,210)};world.creatures.Add(c);
            var root=new GameObject("Isolated terrain streaming check");var stream=new TerrainStream(root.transform,new[]{d.grass,d.sand,d.rock},null);
            try{
                stream.Update(world,new Vector3(210,0,210),20);for(int i=0;i<100;i++)stream.Update(world,new Vector3(210,0,210),20);Check(stream.planningPasses==1&&stream.planningSkips==100,"Unchanged tile coverage is repeatedly rebuilt");
                c.position+=Vector2.right*32;stream.Update(world,new Vector3(210,0,210),20);var key=new Vector2Int(Mathf.FloorToInt(c.position.x/32),Mathf.FloorToInt(c.position.y/32));for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)Check(stream.tiles.ContainsKey(key+new Vector2Int(x,z)),"Crossing creature loses physical terrain");
                world.terrainVersion=2;world.terrain=null;stream.Update(world,new Vector3(210,0,210),20);Physics.SyncTransforms();float error=0;
                var collider=stream.tiles[key].GetComponent<MeshCollider>();for(int i=0;i<60;i++){var p=new Vector2(key.x*32+.3f+i%10*3,key.y*32+.5f+i/10*5);if(!collider.Raycast(new Ray(new Vector3(p.x,100,p.y),Vector3.down),out var hit,200))throw new Exception("New map collider missing");error=Mathf.Max(error,Mathf.Abs(hit.point.y-TerrainGeometry.For(world).Height(p)));}
                Check(error<.001f,"Planner terrain disagrees with physical triangles");var report=new{passed=true,planningSkips=stream.planningSkips,planningPasses=stream.planningPasses,physicalTerrainReady=true,newMapColliderHeightError=error};File.WriteAllText("Validation/optimization-streaming.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
            }finally{stream.Dispose();UnityEngine.Object.DestroyImmediate(root);}
        }
    }
}
