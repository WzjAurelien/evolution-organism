using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace Ecology.Editor
{
    // Controlled renderer fixture; never edits a player's world or food ledger.
    public static class GrassVisualChecks
    {
        const string Folder="Validation/grass-visual";
        static void Check(bool yes,string message){if(!yes)throw new Exception(message);}
        static int Start(VegetationTileView view,int cell)
        {
            var cells=(System.Collections.IEnumerable)typeof(VegetationTileView).GetField("cells",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(view);
            foreach(var c in cells)if((int)c.GetType().GetField("index").GetValue(c)==cell)return (int)c.GetType().GetField("start").GetValue(c);
            throw new Exception("Grazing cell missing from mesh");
        }
        static Simulation World(out Creature animal,out int cell,out int slot)
        {
            var sim=FlightExamples.World();sim.state.terrainVersion=TerrainGeometry.CurrentVersion;sim.state.resourceRevision=1;VegetationField.Initialize(sim.state);
            cell=0;while(cell<VegetationField.Count){var r=ResourcePatch.At(cell,sim.state);if(r.grass>8&&r.leaves==0&&r.groundHeight>2&&r.groundHeight<6&&r.slope<.25f)break;cell++;}
            Check(cell<VegetationField.Count,"No meadow fixture");var p=VegetationField.Center(cell);var g=new Genome{size=.28f,trophicBias=1,fiberDigest=.9f,speed=1};
            animal=new Creature{id=1,genome=g,terrain=sim.Terrain,position=p,goal=p,energy=1,health=2,age=120,actualSpeed=.08f,bodyHeight=sim.Terrain.Height(p)+BodyPlan.BellyDepth(g)};
            animal.tissueEnergy=Simulation.TissueForGenome(g);sim.state.creatures.Add(animal);sim.state.injectedEnergy+=animal.energy+animal.tissueEnergy;
            var quote=sim.QuoteFood(animal,cell,FoodKind.Grass,true);Check(quote.accessible,"Animal cannot contact test grass");slot=quote.grassSlot;return sim;
        }
        public static object Rules()
        {
            Directory.CreateDirectory(Folder);var sim=World(out var c,out int cell,out int slot);var s=sim.state;var p=VegetationField.Center(cell);var root=new GameObject("Grass renderer regression");var material=new Material(Shader.Find("Ecology/Habitat"));
            using(var cover=new GrassCover())try{
                var view=root.AddComponent<VegetationTileView>();view.Build(new Vector2Int(Mathf.FloorToInt(p.x/32),Mathf.FloorToInt(p.y/32)),s,material,material,material);
                var mesh=root.transform.Find("Resource grass").GetComponent<MeshFilter>().sharedMesh;var full=mesh.vertices;int first=Start(view,cell)+slot*9;cover.Refresh(s,true);Check(cover.At(cell,slot)==255,"Full patch isn't green");
                double before=LocalGrass.Stock(s,cell,slot);sim.Graze(c,1000);Check(LocalGrass.Stock(s,cell,slot)<1e-6&&c.rawConsumed>0,"Actual grazing failed to empty patch");
                string saved=WorldSave.Encode(s);view.Present(s);cover.Refresh(s,true);Check(saved==WorldSave.Encode(s),"Rendering alters world/save/energy");
                var empty=mesh.vertices;Check(empty.Length==full.Length,"Grazing changes mesh vertex budget");float movement=0;
                for(int i=first;i<first+9;i++)movement+=(full[i]-empty[i]).sqrMagnitude;
                Check(movement>.01f,"Eating leaves grass model unchanged");for(int b=0;b<3;b++)Check((empty[first+b*3]-empty[first+b*3+2]).sqrMagnitude<1e-8f,"Empty shoot still has height");
                Check(cover.At(cell,slot)==0&&cover.At(cell,(slot+1)%16)==255,"One grazed patch changes neighboring cover");
                int adjacent=Start(view,cell)+(slot+1)%16*9;for(int i=adjacent;i<adjacent+9;i++)Check(full[i]==empty[i],"Eating deforms adjacent grass");
                int uploads=cover.uploads;cover.Refresh(s,true);Check(cover.uploads==uploads,"Unchanged mask uploaded again");
                s.time=ResourcePatch.At(cell,s).grassTime;saved=WorldSave.Encode(s);view.Present(s);cover.Refresh(s,true);byte projected=cover.At(cell,slot);
                Check(projected>=229&&projected<=230&&WorldSave.Encode(s)==saved,"Read-only 90 percent recovery differs from food model");
                var grown=mesh.vertices;float revival=0;for(int i=first;i<first+9;i++)revival+=(grown[i]-empty[i]).sqrMagnitude;Check(revival>.01f,"Recovered food leaves grass model empty");
                VegetationField.Regrow(s,cell);cover.Refresh(s,true);Check(cover.At(cell,slot)==projected,"Committing lazy recovery changes visible food");sim.AssertInvariants();
                s.seasonalClimate=true;s.vegetationTime[cell]=s.time;double old=LocalGrass.Stock(s,cell,slot);LocalGrass.Consume(s,cell,slot,old);s.grass[cell]-=old;s.spentEnergy+=old;s.time+=300;cover.Refresh(s,true);byte seasonal=cover.At(cell,slot);VegetationField.Regrow(s,cell);cover.Refresh(s,true);Check(cover.At(cell,slot)==seasonal,"Seasonal grass projection disagrees with recovery");sim.AssertInvariants();
                var fresh=new WorldState{seed=s.seed,terrainVersion=s.terrainVersion,resourceRevision=s.resourceRevision};VegetationField.Initialize(fresh);cover.Refresh(fresh,true);Check(cover.At(cell,slot)==255,"Same-seed replacement retains consumed grass");
                Check(material.GetFloat("_GrazingSurface")==0,"Grass source material becomes bare soil");
                var report=new{passed=true,actualGrazingChangesMesh=true,emptyShootsCollapsed=true,adjacentPatchUnchanged=true,patchMetres=LocalGrass.Size,readOnlyRenderer=true,recovery90Percent=projected/255f,seasonalRecoveryMatches=true,sameSeedReload=true,unchangedMaskSkipsUpload=true,unchangedVertexCount=full.Length,maskBytes=GrassCover.Side*GrassCover.Side,energyError=sim.EnergyError(),consumed=before};
                File.WriteAllText(Folder+"/rules.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
            }finally{UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(material);}
        }
        static Simulation fixture;static Creature grazer;static int fixtureCell,fixtureSlot;static TerrainStream stream;static Scene fixtureScene;static Scene previousScene;static Material material;
        public static object PrepareCapture()
        {
            CleanupCapture();fixture=World(out grazer,out fixtureCell,out fixtureSlot);previousScene=SceneManager.GetActiveScene();fixtureScene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(fixtureScene);
            var root=new GameObject("Isolated grazing visual fixture");material=new Material(Shader.Find("Ecology/Habitat"));
            stream=new TerrainStream(root.transform,new[]{material,material,material},(tile,parent)=>parent.gameObject.AddComponent<VegetationTileView>().Build(tile,fixture.state,material,material,material));
            var p=LocalGrass.Center(fixtureCell,fixtureSlot);float h=fixture.Terrain.Height(p);var focus=new Vector3(p.x,h,p.y);stream.Update(fixture.state,focus,8);for(int i=0;i<60;i++)stream.Pump(fixture.state);
            var cam=new GameObject("GrassVisualCamera").AddComponent<Camera>();cam.orthographic=true;cam.orthographicSize=4.8f;cam.transform.position=focus+new Vector3(5,6,-6);cam.transform.LookAt(focus);cam.farClipPlane=70;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.45f,.62f,.66f);
            SceneManager.SetActiveScene(previousScene);return new{cell=fixtureCell,slot=fixtureSlot,camera=cam.name};
        }
        public static void EatCapture(){fixture.Graze(grazer,1000);PresentCapture();}
        public static void RecoverCapture(){fixture.state.time=ResourcePatch.At(fixtureCell,fixture.state).grassTime;PresentCapture();}
        static void PresentCapture(){stream.PresentResources(fixture.state);foreach(var pair in stream.tiles)pair.Value.GetComponent<VegetationTileView>()?.Present(fixture.state);}
        public static void CleanupCapture(){if(stream!=null){stream.Dispose();stream=null;}if(fixtureScene.IsValid()&&fixtureScene.isLoaded)EditorSceneManager.CloseScene(fixtureScene,true);if(material)UnityEngine.Object.DestroyImmediate(material);fixture=null;}
    }
}
