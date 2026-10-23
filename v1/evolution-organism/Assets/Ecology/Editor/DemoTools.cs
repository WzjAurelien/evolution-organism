using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEditor.Build.Reporting;

namespace Ecology.Editor
{
    public static class DemoTools
    {
        public const string ScenePath="Assets/Scenes/EcologyDemo.unity";
        static Material Material(string name,Color color,float smoothness=.15f)
        {
            string path="Assets/Ecology/Materials/"+name+".mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m) {m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
            m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",smoothness);m.enableInstancing=true;EditorUtility.SetDirty(m);return m;
        }
        static Material Habitat(string name)
        {
            var m=Material(name,Color.white);m.shader=Shader.Find("Ecology/Habitat");m.SetColor("_BaseColor",Color.white);return m;
        }
        [MenuItem("Tools/Ecology/Create Demo Scene")]
        public static void CreateScene()
        {
            if(EditorApplication.isPlaying)throw new Exception("Stop Play mode first.");
            Directory.CreateDirectory("Assets/Ecology/Materials"); AssetDatabase.Refresh();
            // Most habitat meshes are created/deformed at runtime; retain the SRP batcher
            // without registering this changing population in the GPU resident cache.
            var pipeline=AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.RenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if(pipeline){var settings=new SerializedObject(pipeline);var resident=settings.FindProperty("m_GPUResidentDrawerMode");if(resident!=null){resident.intValue=0;settings.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(pipeline);}}
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var demo=new GameObject("Ecology Demo / continuous world").AddComponent<EcologyDemo>();
            demo.uiFont=AssetDatabase.LoadAssetAtPath<Font>("Assets/Ecology/Fonts/NotoSansCJKsc-Regular.otf");
            if(!demo.uiFont)throw new Exception("Bundled Chinese font not imported.");
            demo.grass=Habitat("Meadow");
            demo.sand=Habitat("Sand");
            demo.rock=Habitat("Stone");
            demo.water=Material("Sea",new Color(.12f,.36f,.41f),.65f);
            demo.water.shader=Shader.Find("Ecology/Water");
            demo.trunk=Material("Bark",new Color(.31f,.23f,.18f));
            demo.foliage=Habitat("Canopy");
            demo.slime=Material("Slime skin",new Color(.4f,.85f,.65f),.34f);
            demo.slime.shader=Shader.Find("Ecology/Organism");
            demo.foodMaterial=Material("Meat",new Color(.68f,.22f,.19f),.25f);
            demo.dark=Material("Face markings",new Color(.045f,.12f,.15f),.4f);
            demo.light=Material("Accent",new Color(.71f,.96f,.83f),.3f);
            var cameraObject=new GameObject("Main Camera");cameraObject.tag="MainCamera";
            var cam=cameraObject.AddComponent<Camera>();
            cam.transform.position=new Vector3(27,27,-32);cam.transform.LookAt(Vector3.zero);
            cam.orthographic=true;cam.orthographicSize=21;
            cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.45f,.62f,.66f);
            cam.farClipPlane=600;
            var sun=new GameObject("Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.3f;sun.color=new Color(1,.94f,.82f);
            sun.transform.rotation=Quaternion.Euler(48,-35,0);sun.shadows=LightShadows.Soft;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.55f,.68f,.76f);RenderSettings.ambientEquatorColor=new Color(.44f,.50f,.46f);RenderSettings.ambientGroundColor=new Color(.25f,.29f,.22f);
            PlayerSettings.companyName="Zijin";PlayerSettings.productName="Evolution Organism Demo";PlayerSettings.bundleVersion="0.20.0";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone,"com.zijin.evolutionorganism.demo");
            // On the tested macOS 27 / Unity 6000.6 combination the Metal display
            // callback can stall for >1s while the main thread is idle. Keep the
            // timer-driven player loop; the native A/B fixture retains both results.
            var playerSettingsObject=typeof(PlayerSettings).GetMethod("GetSerializedObject",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
            if(playerSettingsObject==null)throw new Exception("Player settings serialization unavailable");
            var playerSettings=(SerializedObject)playerSettingsObject.Invoke(null,null);var metalLink=playerSettings.FindProperty("metalUseMetalDisplayLink");
            if(metalLink==null)throw new Exception("MetalDisplayLink setting unavailable");
            metalLink.boolValue=false;playerSettings.ApplyModifiedPropertiesWithoutUndo();
            PlayerSettings.runInBackground=true;PlayerSettings.defaultScreenWidth=1440;PlayerSettings.defaultScreenHeight=900;
            PlayerSettings.fullScreenMode=FullScreenMode.Windowed;PlayerSettings.resizableWindow=true;
            PlayerSettings.SetArchitecture(UnityEditor.Build.NamedBuildTarget.Standalone,1);
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene,ScenePath);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            Selection.activeGameObject=demo.gameObject;
        }

        [Serializable] public class Validation
        {
            public bool initialLimbsAbsent, twoParents, saveResumeMatches, variableAppendages;
            public int births,deaths,alive,maxGeneration,structuralMutations;
            public double energyError;
            public float simulatedSeconds;
        }
        public static Validation Validate()
        {
            var sim=new Simulation(20261013);
            var result=new Validation {initialLimbsAbsent=true,twoParents=true};
            foreach(var c in sim.state.creatures)if(c.genome.LimbCount!=0)result.initialLimbsAbsent=false;
            for(int i=0;i<24000;i++) {sim.Step();if(i%100==0)sim.AssertInvariants();}
            sim.AssertInvariants();
            foreach(var record in sim.state.recentBirths)
                if(record.mother<=0 || record.father<=0 || record.mother==record.father || record.mother>=record.id || record.father>=record.id) result.twoParents=false;
            string saved=JsonUtility.ToJson(sim.state);
            var restored=new Simulation(JsonUtility.FromJson<WorldState>(saved));
            for(int i=0;i<250;i++){sim.Step();restored.Step();}
            result.saveResumeMatches=sim.state.rng==restored.state.rng && sim.state.births==restored.state.births && sim.state.creatures.Count==restored.state.creatures.Count;
            for(int i=0;i<sim.state.creatures.Count && result.saveResumeMatches;i++)
            {
                var a=sim.state.creatures[i];var b=restored.state.creatures[i];
                if(a.id!=b.id || a.genome.LimbCount!=b.genome.LimbCount || (a.position-b.position).sqrMagnitude>.000001f || Mathf.Abs(a.energy-b.energy)>.00001f) result.saveResumeMatches=false;
            }
            // A schema check independent of demo's initial ecology: there are no four-limb slots.
            var many=new Genome();for(int i=0;i<9;i++)many.appendages.Add(new Appendage {innovation=i+1,paired=false,length=.2f,thickness=.06f});
            result.variableAppendages=many.LimbCount==9 && many.Copy().LimbCount==9;
            result.births=sim.state.births;result.deaths=sim.state.deaths;result.alive=sim.state.creatures.Count;
            result.maxGeneration=sim.state.highestGeneration;result.structuralMutations=sim.state.structuralMutations;
            result.energyError=sim.EnergyError();result.simulatedSeconds=(float)sim.state.time;
            if(!result.initialLimbsAbsent || !result.twoParents || !result.saveResumeMatches || !result.variableAppendages || result.births<5 || result.alive==0 || result.maxGeneration<3 || result.structuralMutations==0)
                throw new Exception("Demo validation failed: "+JsonUtility.ToJson(result));
            Directory.CreateDirectory("Validation"); File.WriteAllText("Validation/demo-validation.json",JsonUtility.ToJson(result,true));
            return result;
        }
        [MenuItem("Tools/Ecology/Build macOS Demo")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new Exception("Stop Play mode before building.");
            CreateScene();
            if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().Length!=3)
                throw new Exception("Build scene must contain only controller, camera and light; runtime objects must not be serialized.");
            Directory.CreateDirectory("Builds");
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {scenes=new[]{ScenePath},
                locationPathName="Builds/EvolutionOrganismDemo.app",target=BuildTarget.StandaloneOSX,options=BuildOptions.CleanBuildCache});
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Build failed: "+report.summary.result);
            Directory.CreateDirectory("Validation");
            File.WriteAllText("Validation/build.txt",$"Result: {report.summary.result}\nBytes: {report.summary.totalSize}\nErrors: {report.summary.totalErrors}\nWarnings: {report.summary.totalWarnings}\nDuration: {report.summary.totalTime}\n");
        }
    }
}
