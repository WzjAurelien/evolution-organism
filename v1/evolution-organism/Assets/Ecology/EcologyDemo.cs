using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ecology
{
    public partial class EcologyDemo : MonoBehaviour
    {
        public int seed=20261013;
        [NonSerialized] public bool cohesiveFounders=true;
        [NonSerialized] public bool calibratedMeadow=true;
        public Material grass, sand, rock, water, trunk, foliage, slime, foodMaterial, dark, light;
        public Font uiFont;
        [NonSerialized] public Simulation simulation;
        public bool paused;
        public float simulationSpeed=4;
        public int selectedId;
        public string status="从无附肢 slime 开始";
        public bool follow;
        public float zoom=30;
        public string SavePath => saveOverride??Path.Combine(Application.persistentDataPath,"ecology-demo-v9"+(Application.isEditor?"-editor":"")+".json");
        string ExistingSave(){if(sandboxMode)return WorldSave.Exists(SavePath)?SavePath:PreviewCapture.Source;if(previewMode&&PreviewCapture.Source!=null)return PreviewCapture.Source;if(WorldSave.Exists(SavePath))return SavePath;foreach(int v in new[]{8,7,6,5}){string prior=SavePath.Replace("-v9","-v"+v);if(WorldSave.Exists(prior))return prior;}return null;}
        Transform environment, population, foodRoot;
        Camera cameraView;
        float accumulator, autosave, uiTimer, terrainTimer;
        bool physicsStepPending,deferredSave,deferredLoad;int physicsSubstep,physicsSubsteps;float physicsDt;
        public readonly ObservationCamera observer=new ObservationCamera();
        TerrainStream terrainStream;
        string idQuery="";
        int lastBirthNotice;
        Texture2D heart;
        GUIStyle floating;
        class BirthNotice {public Vector3 point;public string text;public float born;}
        readonly List<BirthNotice> notices=new List<BirthNotice>();
        Vector3 cameraFocus;
        Font font;
        [NonSerialized] GUIStyle title, label, muted, accent, button, small, input;
        readonly Dictionary<int,PhysicsCreature> views=new Dictionary<int,PhysicsCreature>();
        readonly Dictionary<int,Transform> foodViews=new Dictionary<int,Transform>();
        readonly List<int> retired=new List<int>();
        readonly HashSet<int> liveFoodIds=new HashSet<int>();
        string[] summary;
        Mesh blobMesh, sphereMesh;
        Vector2 agentScroll;
        bool ready;Simulation viewWorld;int viewedRevision=-1;
        bool previewMode,stressMode,sandboxMode;
        SimulationMode previousPhysicsMode;
        bool expandGenes, expandOrgans, expandWings,expandMemories;
        readonly HashSet<int> expandedOrgans=new HashSet<int>();
        Vector2 propertyScroll;
        float telemetryTimer;
        System.Threading.Tasks.Task saveTask;bool saveAgain;
        Texture2D normalButton, hoverButton;
        bool saveProtected,loadFailed;string recoveryMessage;

        void Start()
        {
            Application.runInBackground=true;observer.panSensitivity=PlayerPrefs.GetFloat("ecology.panSensitivity.v2",1);
            QualitySettings.vSyncCount=0; Application.targetFrameRate=Application.isFocused?60:20;
            previousPhysicsMode=Physics.simulationMode;Physics.simulationMode=SimulationMode.Script;
            cameraView=Camera.main;
            blobMesh=MakeBlob();
            sphereMesh=MakeBlob(true);
            bool automated=Array.Exists(Environment.GetCommandLineArgs(),a=>a.StartsWith("-ecology-",StringComparison.Ordinal));
            sandboxMode=RuntimeEcologyCheck.Argument("-ecology-world")!=null;
            if(sandboxMode)saveOverride=Path.GetFullPath(RuntimeEcologyCheck.Argument("-ecology-world"));
            if(!automated&&!Application.isEditor){string recent=WorldSession.Recent();if(recent!=null){sandboxMode=true;saveOverride=recent;}}
#if UNITY_EDITOR
            string editorValidationWorld=UnityEditor.SessionState.GetString("Ecology.ValidationWorld","");
            if(!string.IsNullOrEmpty(editorValidationWorld)){sandboxMode=true;saveOverride=Path.GetFullPath(editorValidationWorld);}
#endif
            stressMode=RuntimeStress.Path!=null;previewMode=sandboxMode||RuntimeMorphologyCheck.Path!=null||PreviewCapture.Path!=null||stressMode||RuntimeEcologyCheck.Path!=null||RuntimeFlightCheck.Path!=null||RuntimeNavigationCheck.Path!=null;
            if(stressMode)saveOverride=RuntimeStress.Path+".world.json";
            if(RuntimeEcologyCheck.Path!=null){
                saveOverride=RuntimeEcologyCheck.Path+".world.json";paused=true;
                if(int.TryParse(RuntimeEcologyCheck.Argument("-ecology-check-seed"),out int checkSeed))seed=checkSeed;
                var args=Environment.GetCommandLineArgs();cohesiveFounders=Array.IndexOf(args,"-ecology-check-legacy-spawn")<0;calibratedMeadow=Array.IndexOf(args,"-ecology-check-legacy-resources")<0;
            }
            if(RuntimeMorphologyCheck.Path!=null){saveOverride=RuntimeMorphologyCheck.Path+".world.json";paused=true;}
            if(RuntimeFlightCheck.Path!=null){saveOverride=RuntimeFlightCheck.Path+".world.json";paused=true;}
            if(RuntimeNavigationCheck.Path!=null){saveOverride=RuntimeNavigationCheck.Path+".world.json";paused=true;}
            if(!previewMode||sandboxMode){sessionRoot=SavePath;saveOverride=WorldSession.Resolve(sessionRoot);}
            if(sandboxMode&&!Application.isEditor&&!Application.isBatchMode&&PreviewCapture.Path==null&&!stressMode&&RuntimeEcologyCheck.Path==null&&RuntimeFlightCheck.Path==null&&RuntimeNavigationCheck.Path==null)WorldSession.RememberInteractive(sessionRoot);
            BuildEnvironment();
            // Load directly: constructing a disposable new world first duplicates meshes, physics and caches.
            bool freshCheck=(RuntimeEcologyCheck.Path!=null||RuntimeFlightCheck.Path!=null||RuntimeNavigationCheck.Path!=null||RuntimeMorphologyCheck.Path!=null)&&PreviewCapture.Source==null;
            if(automated&&!previewMode){Debug.LogError("Unsupported ecology automation mode; refusing to open the formal world.");Application.Quit(2);return;}
            if(freshCheck||!TryLoadWorld()){
                bool failure=loadFailed;string reason=recoveryMessage;
                if(failure&&automated&&!sandboxMode){Debug.LogError("Validation input could not be loaded: "+reason);Application.Quit(2);return;}
                ResetWorld();
                if(failure){saveProtected=true;paused=true;recoveryMessage=reason;status="存档保护中 · 原文件未覆盖";}
            }
            heart=new Texture2D(64,64,TextureFormat.RGBA32,false);
            for(int y=0;y<64;y++)for(int x=0;x<64;x++){float a=(x-31.5f)/24,b=(y-28f)/24;float q=a*a+b*b-1;heart.SetPixel(x,y,q*q*q-a*a*b*b*b<=0?new Color(1,.32f,.5f):Color.clear);}heart.Apply();
            font=uiFont ? uiFont : Font.CreateDynamicFontFromOSFont("Arial",18);
            var charset=Resources.Load<TextAsset>("EcologyUiCharset");
            if(charset)foreach(int size in new[]{14,15,16,17})font.RequestCharactersInTexture(charset.text,size,FontStyle.Normal);
            // Large text has a small fixed vocabulary. Avoid rasterizing the entire inspector alphabet at 28px.
            font.RequestCharactersInTexture("0123456789.# ×/\n诞生繁殖秒",18,FontStyle.Normal);
            font.RequestCharactersInTexture("EVOLAB0123456789# ·存活代生命档案个体观察生态报告遗传轮廓预览飞行试验场存档保护创建独立新世界这个",28,FontStyle.Normal);
            ready=true;BuildObservationMap();
            if(PreviewCapture.Path!=null){paused=true;gameObject.AddComponent<PreviewCapture>();}
            if(stressMode)gameObject.AddComponent<RuntimeStress>();
            if(RuntimeFlightCheck.Path!=null)gameObject.AddComponent<RuntimeFlightCheck>();
            if(RuntimeNavigationCheck.Path!=null)gameObject.AddComponent<RuntimeNavigationCheck>();
            if(RuntimeEcologyCheck.Path!=null)gameObject.AddComponent<RuntimeEcologyCheck>();
            if(RuntimeMorphologyCheck.Path!=null)gameObject.AddComponent<RuntimeMorphologyCheck>();
        }
        public void ResetWorld()
        {
            if(SavePending){status="请等待保存完成后再创建世界";return;}
            // Explicit rebuilding gets a separate file; the previous world remains recoverable.
            if(ready){if(sessionRoot==null)sessionRoot=SavePath;saveOverride=WorldSession.FreshPath(sessionRoot);sandboxMode=true;saveProtected=false;loadFailed=false;}
            physicsStepPending=deferredSave=deferredLoad=false;simulation=new Simulation(seed,TerrainGeometry.CurrentVersion,cohesiveFounders,calibratedMeadow) {externalMotion=true,lineOfSight=PhysicsSight}; selectedId=simulation.state.creatures[0].id;
            var habitat=simulation.InitialHabitat(0);
            accumulator=0;income.Clear();follow=false;observer.following=false;observer.focus=new Vector3(habitat.x,0,habitat.y);zoom=30;observer.zoom=zoom;notices.Clear();lastBirthNotice=simulation.state.nextId-1;ClearViews();
            terrainStream.Update(simulation.state,observer.focus,zoom);
            status="新世界：草、树叶、果实与种子，32 只 slime"; RefreshViews();PresentVegetation();
            if(ready)BuildObservationMap();
        }
        GameObject Shape(string name,PrimitiveType type,Vector3 position,Vector3 scale,Transform parent,Material material,bool keepCollider=false)
        {
            var g=GameObject.CreatePrimitive(type); g.name=name; g.transform.SetParent(parent);
            g.transform.localPosition=position; g.transform.localScale=scale;
            if(type==PrimitiveType.Sphere && sphereMesh)g.GetComponent<MeshFilter>().sharedMesh=sphereMesh;
            if(material) g.GetComponent<Renderer>().sharedMaterial=material;
            if(name.StartsWith("Food") || name=="Face marking" || name=="Glint")
                g.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            if(!keepCollider){g.GetComponent<Collider>().enabled=false;Destroy(g.GetComponent<Collider>());}
            return g;
        }
        void BuildEnvironment()
        {
            environment=new GameObject("Island / terrain and vegetation").transform; environment.SetParent(transform);
            terrainStream=new TerrainStream(environment,new[]{grass,sand,rock},DecorateTile);
            Shape("Sea",PrimitiveType.Cube,new Vector3(0,-.1f,0),new Vector3(1500,.12f,1500),environment,water);
            population=new GameObject("Living population").transform; population.SetParent(transform);
            foodRoot=new GameObject("Renewable food").transform; foodRoot.SetParent(transform);
        }
        void DecorateTile(Vector2Int key,Transform tile)
        { tile.gameObject.AddComponent<VegetationTileView>().Build(key,simulation.state,foliage,trunk,foliage); }
        bool PhysicsSight(Creature a,Creature b)
        {
            Vector3 start=new Vector3(a.position.x,a.bodyHeight+a.genome.size*.35f,a.position.y);
            Vector3 end=new Vector3(b.position.x,b.bodyHeight+b.genome.size*.35f,b.position.y),delta=end-start;
            return !Physics.Raycast(start,delta.normalized,delta.magnitude,~(1<<9),QueryTriggerInteraction.Ignore);
        }
        void PresentVegetation()
        { terrainStream.PresentResources(simulation.state);foreach(var tile in terrainStream.tiles.Values)tile.GetComponent<VegetationTileView>()?.Present(simulation.state); }
        Mesh MakeBlob(bool round=false)
        {
            int rings=round?8:20,slices=round?12:32;
            var vertices=new Vector3[(rings+1)*(slices+1)]; var triangles=new List<int>(); var uv=new Vector2[vertices.Length];
            for(int y=0;y<=rings;y++) for(int x=0;x<=slices;x++)
            {
                float a=y*Mathf.PI/rings,b=x*Mathf.PI*2/slices, radial=Mathf.Sin(a);
                float yy=Mathf.Cos(a); if(!round)yy=yy<-.45f?-.45f+(yy+.45f)*.32f:yy;
                float bulge=round?1:1+.07f*Mathf.Sin(b*3)*radial;
                vertices[y*(slices+1)+x]=new Vector3(radial*Mathf.Cos(b)*bulge,yy,radial*Mathf.Sin(b)*bulge);
                uv[y*(slices+1)+x]=new Vector2(x/(float)slices,y/(float)rings);
                if(y<rings && x<slices)
                { int i=y*(slices+1)+x,j=i+slices+1; triangles.Add(i);triangles.Add(i+1);triangles.Add(j);triangles.Add(i+1);triangles.Add(j+1);triangles.Add(j); }
            }
            var mesh=new Mesh {name="Rounded slime body",vertices=vertices,uv=uv}; mesh.SetTriangles(triangles,0);mesh.RecalculateNormals(); return mesh;
        }
        void ClearViews()
        {
            viewWorld=null;viewedRevision=-1;
            foreach(var v in views.Values) if(v) {v.Retire();Destroy(v.gameObject);}
            views.Clear(); foreach(var f in foodViews.Values) if(f) Destroy(f.gameObject); foodViews.Clear();
        }
        void RefreshViews()
        {
            if(viewWorld==simulation&&viewedRevision==simulation.presentationRevision)return;
            viewWorld=simulation;viewedRevision=simulation.presentationRevision;
            retired.Clear();
            foreach(var id in views.Keys) if(simulation.Find(id)==null) retired.Add(id);
            foreach(var id in retired) { views[id].Retire();Destroy(views[id].gameObject); views.Remove(id); }
            foreach(var c in simulation.state.creatures)
            {
                PhysicsCreature v;
                if(views.TryGetValue(c.id,out var prior)&&prior.bodyRevision!=c.bodyRevision){prior.Retire();Destroy(prior.gameObject);views.Remove(c.id);}
                if(!views.TryGetValue(c.id,out v)) {
                    v=MakeSlime(c);views[c.id]=v;
                    if(c.mother>0 && c.id>lastBirthNotice){notices.Add(new BirthNotice{point=v.body.position,text=$"诞生 #{c.id}\n#{c.mother} × #{c.father}",born=Time.unscaledTime});if(notices.Count>12)notices.RemoveAt(0);}
                    lastBirthNotice=Math.Max(lastBirthNotice,c.id);
                }

            }
            retired.Clear();
            liveFoodIds.Clear();foreach(var food in simulation.state.foods)liveFoodIds.Add(food.id);
            foreach(var id in foodViews.Keys) if(!liveFoodIds.Contains(id)) retired.Add(id);
            foreach(var id in retired) { Destroy(foodViews[id].gameObject); foodViews.Remove(id); }
            foreach(var f in simulation.state.foods)
            {
                if(foodViews.ContainsKey(f.id)) continue;
                var p=f.position;
                var berry=Shape("Food "+f.id,PrimitiveType.Sphere,new Vector3(p.x,simulation.GroundHeight(p)+.1f,p.y),new Vector3(.4f,.2f,.4f),foodRoot,foodMaterial);
                foodViews[f.id]=berry.transform;
            }
        }
        void PresentViews()
        {
            foreach(var c in simulation.state.creatures)if(views.TryGetValue(c.id,out var view))view.Present(c,c.age,selectedId==c.id,cameraView);
        }
        PhysicsCreature MakeSlime(Creature c)
            => PhysicsCreature.Create(c,population,blobMesh,sphereMesh,slime,dark,light,true);

        void BeginAdvance()
        {
            foreach(var c in simulation.state.creatures)if(views.TryGetValue(c.id,out var view))view.Read(c);
            double ecologyStarted=Time.realtimeSinceStartupAsDouble;simulation.Step();performance.ecologyMs+=(float)((Time.realtimeSinceStartupAsDouble-ecologyStarted)*1000);performance.ecologySteps++;terrainStream.Update(simulation.state,observer.focus,zoom);RefreshViews();
            bool wingsPresent=false;foreach(var c in simulation.state.creatures)if(c.genome.WingCount>0&&(c.flightRequested||c.flightEffort>.05f||c.bodyHeight-simulation.GroundHeight(c.position)-BodyPlan.BellyDepth(c.genome)>.3f)){wingsPresent=true;break;}
            physicsSubsteps=wingsPresent?10:5;physicsDt=Simulation.StepSeconds/physicsSubsteps;physicsSubstep=0;physicsStepPending=true;
        }
        bool AdvanceSlice()
        {
            if(saveProtected)return true;
            try{return AdvancePhysicsSlice();}
            catch(Exception error){
                if(previewMode&&!sandboxMode)throw; // QA must fail loudly rather than masquerading as progress.
                paused=true;saveProtected=true;physicsStepPending=deferredSave=deferredLoad=false;accumulator=0;
                recoveryMessage="模拟已暂停，防止异常状态覆盖上次有效存档。"+error.Message;status="模拟保护中 · 可读取上次存档";Debug.LogException(error);return true;
            }
        }
        bool AdvancePhysicsSlice()
        {
            if(!physicsStepPending)BeginAdvance();
            double driveStarted=Time.realtimeSinceStartupAsDouble;
            foreach(var c in simulation.state.creatures)if(views.TryGetValue(c.id,out var view))view.Drive(c,simulation,physicsDt,(float)(simulation.state.time%(Math.PI*2/Math.Max(.01f,c.genome.speed*4)))+physicsSubstep*physicsDt);
            performance.driveMs+=(float)((Time.realtimeSinceStartupAsDouble-driveStarted)*1000);double physicsStarted=Time.realtimeSinceStartupAsDouble;
            Physics.Simulate(physicsDt);performance.physicsMs+=(float)((Time.realtimeSinceStartupAsDouble-physicsStarted)*1000);physicsSubstep++;
            if(physicsSubstep<physicsSubsteps)return false;
            foreach(var c in simulation.state.creatures)if(views.TryGetValue(c.id,out var view))view.Read(c);
            physicsStepPending=false;
            if(deferredSave){deferredSave=false;Save();}else if(deferredLoad){deferredLoad=false;Load();}
            return true;
        }
        void FinishPendingStep(){while(physicsStepPending)AdvanceSlice();}
        void Advance(){FinishPendingStep();do{}while(!AdvanceSlice());}
        void Update()
        {
            if(!ready) return;
            TickFlightLab();
            SustainSimulationActivity();double updateStarted=Time.realtimeSinceStartupAsDouble;performance.BeginFrame();
            CompleteSave();
            if(!paused&&!saveProtected)accumulator=Mathf.Min(accumulator+Mathf.Min(Time.unscaledDeltaTime,.25f)*simulationSpeed,simulationSpeed*.5f);
            if(!paused||physicsStepPending){
                double started=Time.realtimeSinceStartupAsDouble;int slices=0;
                while((physicsStepPending||!paused&&accumulator>=Simulation.StepSeconds)&&slices++<600){
                    if(AdvanceSlice())accumulator=Mathf.Max(0,accumulator-Simulation.StepSeconds);
                    double budget=simulationSpeed>=16?(Application.isFocused?.020:.035):.010;if(Time.realtimeSinceStartupAsDouble-started>budget)break;
                }
            }
            RefreshViews();PresentViews();InputAndCamera();
            double streamingStarted=Time.realtimeSinceStartupAsDouble;terrainStream.Pump(simulation.state);
            performance.maxStreamingMs=Mathf.Max(performance.maxStreamingMs,(float)((Time.realtimeSinceStartupAsDouble-streamingStarted)*1000));
            terrainTimer-=Time.unscaledDeltaTime;if(terrainTimer<=0){terrainStream.Update(simulation.state,observer.focus,zoom);terrainTimer=.5f;}
            notices.RemoveAll(n=>Time.unscaledTime-n.born>3);
            uiTimer-=Time.unscaledDeltaTime;
            if(uiTimer<=0) { UpdateSummary();ObserveIncome();uiTimer=.3f; }
            autosave+=Time.unscaledDeltaTime;
            if(autosave>=60 && (!previewMode||sandboxMode)) { Save();autosave=0; }
            telemetryTimer+=Time.unscaledDeltaTime;
            performance.maxUpdateMs=Mathf.Max(performance.maxUpdateMs,(float)((Time.realtimeSinceStartupAsDouble-updateStarted)*1000));
            ObserveThroughput();
            if(telemetryTimer>=5){WriteTelemetry();performance.ResetWindow();telemetryTimer=0;}
        }
        public void SearchAndLock(string query)
        {
            if(!int.TryParse(query.Trim().TrimStart('#'),out int id) || id<1){status="请输入有效的生物编号";return;}
            var c=simulation.Find(id);if(c==null){var record=EvolutionEvidence.Find(simulation.state,id);if(record!=null){selectedId=id;showEcologyReport=false;inspectorTab=2;clearSearchFocus=true;searchHasFocus=false;if(follow)ReleaseFollow();status=$"打开 #{id} 的生命档案";}else status=id<simulation.state.nextId?$"#{id} 已死亡，详细记录已超出保留范围":$"找不到 #{id}";return;}
            showEcologyReport=false;clearSearchFocus=true;searchHasFocus=false;
            selectedId=id;follow=true;observer.following=true;zoom=Mathf.Min(zoom,5);observer.zoom=zoom;
            observer.focus=new Vector3(c.position.x,c.bodyHeight,c.position.y);status=$"已锁定 #{id}";
        }
        public void ReleaseFollow()
        {
            observer.focus=cameraFocus;observer.zoom=zoom;observer.Release();follow=false;zoom=observer.zoom;
        }
        public void WorldOverview(){follow=false;observer.following=false;observer.focus=Vector3.zero;zoom=Simulation.WorldExtent/Mathf.Max(.3f,Screen.width*(ViewRight-ViewLeft)/Screen.height)*1.1f;observer.zoom=zoom;observer.yaw=0;observer.pitch=65;}
        void InputAndCamera()
        {
            observer.zoom=zoom;observer.following=follow;
            var mouse=Mouse.current;
            HandleObserverKeys();
            if(mouse!=null){Vector2 p=mouse.position.ReadValue();if(ObserverInputAllowed(p)){
                observer.Zoom(mouse.scroll.ReadValue().y);zoom=observer.zoom;
                if(mouse.middleButton.isPressed){if(follow)ReleaseFollow();observer.Pan(mouse.delta.ReadValue(),Screen.height);}
                if(mouse.rightButton.isPressed)observer.Rotate(mouse.delta.ReadValue());
                if(mouse.leftButton.wasPressedThisFrame && Physics.Raycast(cameraView.ScreenPointToRay(p),out var hit,5000)){
                    clearSearchFocus=true;searchHasFocus=false;
                    var view=hit.collider.GetComponentInParent<PhysicsCreature>();var body=hit.collider.attachedRigidbody;
                    for(int i=0;view==null && body!=null && i<3;i++){view=body.GetComponent<PhysicsCreature>();var joint=body.GetComponent<HingeJoint>();body=joint?joint.connectedBody:null;}
                    if(view){selectedId=view.id;showEcologyReport=false;searchHasFocus=false;}
                    else {float nearest=hit.distance;var ray=cameraView.ScreenPointToRay(p);foreach(var candidate in views.Values){
                        if(candidate.skin.GetComponent<Renderer>().bounds.IntersectRay(ray,out float depth) && depth<nearest){nearest=depth;selectedId=candidate.id;}
                        if(candidate.contactRig!=null && candidate.contactRig.Hit(ray,ref nearest))selectedId=candidate.id;
                        if(candidate.flightRig!=null&&candidate.flightRig.Hit(ray,ref nearest))selectedId=candidate.id;
                    }}
                }
            }}
            var c=simulation.Find(selectedId);
            if(follow && c!=null)observer.focus=Vector3.Lerp(observer.focus,new Vector3(c.position.x,c.bodyHeight,c.position.y),Mathf.Min(1,Time.unscaledDeltaTime*6));
            else if(follow)ReleaseFollow();
            observer.focus.y=Mathf.Max(Mathf.Max(0,simulation.GroundHeight(new Vector2(observer.focus.x,observer.focus.z)))+.4f,follow && c!=null?c.bodyHeight:0);
            cameraFocus=observer.focus;cameraView.transform.position=observer.Position(simulation.GroundHeight);
            cameraView.transform.LookAt(cameraFocus);cameraView.orthographic=true;cameraView.orthographicSize=zoom;
            cameraView.farClipPlane=Mathf.Max(1500,Vector3.Distance(cameraFocus,cameraView.transform.position)+zoom*5+100);
            cameraView.rect=new Rect(ViewLeft,0,ViewRight-ViewLeft,1);
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogColor=cameraView.backgroundColor;
            float cameraDistance=Vector3.Distance(cameraFocus,cameraView.transform.position);
            RenderSettings.fogStartDistance=cameraDistance+zoom*2;RenderSettings.fogEndDistance=cameraDistance+Mathf.Max(140,zoom*7);
        }
        bool Project(Vector3 point,float scale,out Vector2 ui)
        {
            var p=cameraView.WorldToScreenPoint(point);ui=new Vector2(p.x/scale,(Screen.height-p.y)/scale);
            return p.z>0 && p.x>Screen.width*ViewLeft+20 && p.x<Screen.width*ViewRight-20 && p.y>40 && p.y<Screen.height-50;
        }
        void DrawLifeEvents(float scale)
        {
            foreach(var c in simulation.state.creatures)if(c.breedingPartner!=0 && Project(new Vector3(c.position.x,c.bodyHeight+c.genome.size+.4f,c.position.y),scale,out var ui)){
                float size=32+Mathf.Sin(Time.unscaledTime*8)*3;GUI.DrawTexture(new Rect(ui.x-size/2,ui.y-size,size,size),heart);
                GUI.Label(new Rect(ui.x-100,ui.y+3,200,28),$"繁殖 {c.breedingProgress:F1} / {Simulation.BreedingSeconds:F0} 秒",floating);
            }
            foreach(var n in notices){float t=Time.unscaledTime-n.born;if(Project(n.point+Vector3.up*(.8f+t*.25f),scale,out var ui)){
                GUI.color=new Color(1,1,1,Mathf.Clamp01(3-t));GUI.Label(new Rect(ui.x-110,ui.y-45-Mathf.Sin(Mathf.Min(t,1)*Mathf.PI)*12,220,55),n.text,floating);GUI.color=Color.white;
            }}
        }
        void UpdateSummary()
        {
            var s=simulation.state;int changed=0,max=0;
            foreach(var c in s.creatures) { if(c.genome.LimbCount>0)changed++;max=Math.Max(max,c.genome.LimbCount); }
            summary=new[]{ $"存活 {s.creatures.Count}    肉块 {s.foods.Count}",$"出生 {s.births}    死亡 {s.deaths}",
                $"谱系 {s.highestGeneration}    捕获 {s.predationDeaths}",$"草食 {s.plantConsumed:F1}    肉食 {s.meatConsumed:F1}",$"附肢个体 {changed}    最多附肢 {max}", $"精细地形 {terrainStream.LoadedCount} / 1024 块", $"能量账本误差 {simulation.EnergyError():F4}" };
        }
        public void Save()
        {
            if(saveProtected){status="读取失败保护中 · 请重试读取或创建独立新世界";return;}
            if(simulation==null||previewMode&&!stressMode&&!sandboxMode)return;
            if(physicsStepPending){deferredSave=true;status="本物理步结束后保存";return;}
            if(saveTask!=null){saveAgain=true;status="正在保存最新世界";return;}
            try{
                // Clone only plain state on the main thread. Serialize/write an isolated snapshot.
                double started=Time.realtimeSinceStartupAsDouble;var snapshot=CaptureWorld();string path=SavePath;
                performance.maxSnapshotMs=Mathf.Max(performance.maxSnapshotMs,(float)((Time.realtimeSinceStartupAsDouble-started)*1000));
                string root=sessionRoot;saveTask=System.Threading.Tasks.Task.Run(()=>{WorldSave.Write(snapshot,path);if(WorldSession.IsFork(root,path))WorldSession.Select(root,path);});status="正在后台保存";
            }catch(Exception error){status="保存失败："+error.Message;Debug.LogError(status);}
        }
        void CompleteSave()
        {
            if(saveTask==null||!saveTask.IsCompleted)return;
            try{saveTask.GetAwaiter().GetResult();status="已保存当前世界";}
            catch(Exception error){status="保存失败："+error.Message;Debug.LogError(status);}
            saveTask=null;if(saveAgain){saveAgain=false;Save();}
        }
        public void Load()
        {
            if(SavePending){status="保存尚未完成，请稍后读取";return;}
            if(physicsStepPending){deferredLoad=true;status="本物理步结束后读取";return;}
            TryLoadWorld();
        }
        bool TryLoadWorld()
        {
            try
            {
                string source=ExistingSave();
                if(source==null||!WorldSave.Exists(source)) {status="还没有存档";return false;}
                var saved=WorldSave.Read(source,out bool recovered);
                var loaded=new Simulation(saved) {externalMotion=true,lineOfSight=PhysicsSight};
                simulation=loaded;income.Clear();notices.Clear();lastBirthNotice=simulation.state.nextId-1;terrainStream.Update(simulation.state,observer.focus,zoom);ClearViews();RefreshViews();accumulator=0;
                selectedId=simulation.state.creatures.Count>0?simulation.state.creatures[0].id:0;
                RestoreObservation(saved.observation);
                saveProtected=loadFailed=false;status=recovered?"主存档损坏 · 已从上次有效备份恢复":"已恢复基因、资源、亲缘和随机状态";BuildObservationMap();UpdateSummary();return true;
            }
            catch(Exception e) {loadFailed=true;recoveryMessage=e.Message;status="读取失败："+e.Message;Debug.LogWarning(status);return false;}
        }
        int guiRepaintCount,lastGuiRepaintFrame;
        [Serializable] class RuntimeStatus
        {
            public double time;
            public int frame, population, births, deaths, physicsBodies, selected;
            public bool following;
            public bool paused, focused,protectedWorld;
            public int terrainTiles;
            public double energyError;
            public long allocatedBytes;
            public float maxFrameMs,maxUpdateMs,maxStreamingMs,maxSnapshotMs,requestedRate,actualRate,ecologyMs,driveMs,physicsMs;public int ecologySteps,moving,movingIntent,sleeping,grassPatchCells;public int format,guiRepaints,lastGuiRepaintFrame;public bool operatingActivityActive;
            public int timingFrames,framesOver100Ms;public bool saving;
        }
        public void WriteTelemetry()
        {
            if(simulation==null||previewMode&&!stressMode&&!sandboxMode)return;
            int moving=0,movingIntent=0,sleeping=0;foreach(var c in simulation.state.creatures){if(LocomotionIntent.Moving(c))movingIntent++;if(c.actualSpeed>.015f)moving++;if(views.TryGetValue(c.id,out var view)&&view.body.IsSleeping())sleeping++;}
            var s=new RuntimeStatus{ecologyMs=performance.ecologyMs,driveMs=performance.driveMs,physicsMs=performance.physicsMs,ecologySteps=performance.ecologySteps,moving=moving,movingIntent=movingIntent,sleeping=sleeping,grassPatchCells=simulation.state.grassPatches?.Count??0,time=simulation.state.time,frame=Time.frameCount,population=simulation.state.creatures.Count,
                births=simulation.state.births,deaths=simulation.state.deaths,paused=paused,protectedWorld=saveProtected,focused=Application.isFocused,terrainTiles=terrainStream.LoadedCount,energyError=simulation.EnergyError(),
                guiRepaints=guiRepaintCount,lastGuiRepaintFrame=lastGuiRepaintFrame,operatingActivityActive=OperatingActivityActive,format=simulation.state.version,requestedRate=simulationSpeed,actualRate=actualSimulationRate,maxFrameMs=performance.maxFrameMs,maxUpdateMs=performance.maxUpdateMs,maxStreamingMs=performance.maxStreamingMs,maxSnapshotMs=performance.maxSnapshotMs,timingFrames=performance.frames,framesOver100Ms=performance.over100ms,saving=SavePending,
                selected=selectedId,following=follow,physicsBodies=population?population.GetComponentsInChildren<Rigidbody>().Length:0,
                allocatedBytes=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()};
            Directory.CreateDirectory(Path.GetDirectoryName(SavePath));File.WriteAllText(Path.ChangeExtension(SavePath,"status.json"),JsonUtility.ToJson(s));
        }
        void OnApplicationQuit() { if(ready&&!saveProtected&&(!previewMode||sandboxMode)) {
            try{FinishPendingStep();if(saveTask!=null)saveTask.GetAwaiter().GetResult();WorldSave.Write(CaptureWorld(),SavePath);if(WorldSession.IsFork(sessionRoot,SavePath))WorldSession.Select(sessionRoot,SavePath);WriteTelemetry();}
            catch(Exception error){Debug.LogError("退出保存失败："+error.Message);}
        } }
        void OnApplicationFocus(bool focused) { Application.targetFrameRate=focused?60:20; }
        void OnDestroy() { operatingActivity?.Dispose();Physics.simulationMode=previousPhysicsMode;terrainStream?.Dispose();CloseBodyPreview();if(populationChart)Destroy(populationChart);if(mapTexture)Destroy(mapTexture);if(heart)Destroy(heart);if(normalButton)Destroy(normalButton);if(hoverButton)Destroy(hoverButton);if(blobMesh) Destroy(blobMesh);if(sphereMesh)Destroy(sphereMesh); }
        void Styles()
        {
            if(title!=null && title.fontSize==28 && title.font==font)return;
            label=new GUIStyle(GUI.skin.label){font=font,fontSize=16,wordWrap=true};label.normal.textColor=new Color(.84f,.9f,.9f);
            title=new GUIStyle(label){fontSize=28};title.normal.textColor=Color.white;
            muted=new GUIStyle(label){fontSize=14};muted.normal.textColor=new Color(.52f,.66f,.69f);
            accent=new GUIStyle(label){fontSize=17};accent.normal.textColor=new Color(.43f,.92f,.73f);
            small=new GUIStyle(label){fontSize=15};floating=new GUIStyle(label){fontSize=18,alignment=TextAnchor.MiddleCenter};floating.normal.textColor=new Color(1,.75f,.83f);
            button=new GUIStyle(GUI.skin.button){font=font,fontSize=16,fixedHeight=32};
            button.normal.textColor=Color.white;button.hover.textColor=new Color(.43f,.92f,.73f);
            normalButton=Rounded(new Color(.07f,.14f,.16f));hoverButton=Rounded(new Color(.10f,.24f,.22f));
            button.normal.background=normalButton;button.hover.background=hoverButton;button.active.background=hoverButton;
            button.border=new RectOffset(7,7,7,7);
            input=new GUIStyle(GUI.skin.textField){font=font,fontSize=17,padding=new RectOffset(8,8,4,4)};input.normal.background=normalButton;input.normal.textColor=Color.white;
        }
        Texture2D Rounded(Color color)
        {
            var texture=new Texture2D(32,32,TextureFormat.RGBA32,false);
            for(int y=0;y<32;y++)for(int x=0;x<32;x++)
            {float dx=Mathf.Max(7-x,x-24),dy=Mathf.Max(7-y,y-24);bool outside=dx>0 && dy>0 && dx*dx+dy*dy>49;texture.SetPixel(x,y,outside?Color.clear:color);}
            texture.Apply();return texture;
        }
        void Text(float x,ref float y,float width,string text,GUIStyle style,float height=26)
        { GUI.Label(new Rect(x,y,width,height),text,style);y+=height; }
        bool Button(float x,ref float y,float width,string text)
        { bool clicked=GUI.Button(new Rect(x,y,width,32),text,button);y+=38;return clicked; }
        void Panel(Rect rect,Color color)
        {
            GUI.color=color;GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=Color.white;
        }
        void Row(string name,string value)
        {
            GUILayout.BeginHorizontal();GUILayout.Label(name,muted,GUILayout.Width(100));GUILayout.Label(value,label);GUILayout.EndHorizontal();
        }
        void DrawMainGui()
        {
            if(!ready)return;Styles();GUI.contentColor=Color.white;
            float scale=UiScale(Screen.width,Screen.height);
            if(scale<.05f)return;GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            float width=Screen.width/scale,height=Screen.height/scale;
            float left=width*ViewLeft,rightX=width*ViewRight,right=width-rightX;
            DrawDashboard(scale,width,height,left,rightX);
            var c=simulation.Find(selectedId);
            GUILayout.BeginArea(new Rect(rightX+24,22,right-48,height-44));
            if(showEcologyReport||c==null&&simulation.state.creatures.Count==0&&EvolutionEvidence.Find(simulation.state,selectedId)==null){DrawEcologyReport();GUILayout.EndArea();return;}
            if(c==null)
            {
                GUILayout.Label("个体观察",title);GUILayout.Space(24);
                if(EvolutionEvidence.Find(simulation.state,selectedId)!=null){GUILayout.Label($"生命档案 #{selectedId}",accent);DrawLineage(selectedId);GUILayout.EndArea();return;}
                var death=simulation.state.recentDeaths?.Find(d=>d.id==selectedId);
                if(death!=null){GUILayout.Label($"#{death.id} · {death.cause}",accent);Row("谱系 / 寿命",$"{death.generation} 层 / {death.age:F0} 秒");Row("留下后代",death.children.ToString());Row("累计活动",$"{death.distance:F1} m");Row("最后行为",death.lastAction??"未知");}
                GUILayout.Label("点击岛上的生物，查看实时属性和可折叠的遗传变量。",label);
                GUILayout.EndArea();return;
            }
            GUILayout.Label($"生命档案  #{c.id}",title);
            GUILayout.Label(c.motion+"  /  "+c.action,accent);GUILayout.Space(12);
            InspectorTabs();
            if(inspectorTab==2){DrawLineage(c.id);GUILayout.EndArea();return;}
            if(inspectorTab==3){DrawBehavior(c);GUILayout.EndArea();return;}
            DrawVitalMeter("能量储备",c.energy,Simulation.CapacityForGenome(c.genome),new Color(.36f,.82f,.64f));
            DrawVitalMeter("身体健康",c.health,Simulation.MaxHealth(c),new Color(.45f,.69f,.94f));
            GUILayout.Space(10);
            GUILayout.Label(ObservationReadout.Reason(simulation,c),small);
            GUILayout.Space(8);
            GUILayout.Label(ObservationReadout.Mobility(c),muted);
            GUILayout.Label(IncomeText(c),small);
            GUILayout.Label(BalanceText(c),accent);
            GUILayout.Space(12);
            if(inspectorTab==0){DrawCreatureOverview(c);GUILayout.EndArea();return;}
            propertyScroll=GUILayout.BeginScrollView(propertyScroll);
            GUILayout.Label("实时属性",accent);
            Row("亲缘",c.mother==0?"初始个体":$"#{c.mother} × #{c.father}");
            Row("谱系 / 年龄",$"{c.generation} 层  /  {c.age:F1} 秒");
            Row("发育阶段",c.matureGenome==null||c.growthScale>=.999f?"成体":$"幼体 · 成体尺度的 {c.growthScale:P0}");
            Row("进食方式",c.feeding);
            Row("胃内食物",$"{Simulation.GutStock(c):F3} / {Simulation.GutCapacity(c):F3}");Row("消化吸收",$"{c.absorbingRate:F4} 能量/s");
            Row("气候 / 生长",$"{SeasonalClimate.Name(simulation.state)} · 植被 {SeasonalClimate.GrowthFactor(simulation.state,Mathf.Max(0,VegetationField.Index(c.position))):P0}");
            Row("个体记忆",$"食物 {ExperienceMemory.Count(c,ExperienceKind.Food)} · 危险 {ExperienceMemory.Count(c,ExperienceKind.Danger)} · 受阻 {ExperienceMemory.Count(c,ExperienceKind.FailedRoute)} / 共 {ExperienceMemory.Capacity} 条");
            if(c.navigation!=null)Row("地形路线",c.navigation.Description+ $" · 剩余 {c.navigation.Remaining(c.position):F1} m");
            Row("行走经验",c.learnedGroundCost>0?$"{c.learnedGroundSpeed:F3} m/s · {c.learnedGroundCost:F3} 能量/m":"正在积累实际移动样本");
            if(c.learnedAirCost>0)Row("飞行经验",$"{c.learnedAirSpeed:F3} m/s · {c.learnedAirCost:F3} 能量/m");
            Row("出生变化",c.inheritedChange??"历史个体");
            if(c.mother>0&&c.parentMeanSize>0){var genes=Simulation.InheritedGenome(c);Row("与双亲均值比",$"体型 {genes.size/c.parentMeanSize-1:+0%;-0%;0%} · 足 {genes.LimbCount-c.parentMeanLegs:+0.#;-0.#;0} · 翼 {genes.WingCount-c.parentMeanWings:+0.#;-0.#;0}");}
            if(GUILayout.Button((expandMemories?"▼":"▶")+" 经历记录",button))expandMemories=!expandMemories;
            if(expandMemories)for(int i=0;i<c.memoryCount;i++){var m=c.memories[i];if(m.expiresAt<=c.age)continue;string type=m.kind==ExperienceKind.Food?Simulation.FoodName(m.food)+(m.stock<.00001f?" · 已吃空":" · 曾有食物"):m.kind==ExperienceKind.Danger?"危险":"路线受阻";
                GUILayout.Label($"{type} · ({m.point.x:F0}, {m.point.y:F0}) · {c.age-m.observedAt:F0} 秒前 · 可信 {m.Confidence(c.age):P0}",small);}

            Row("草 / 叶收益",$"{c.grassEaten:F2} / {c.leafEaten:F2}");Row("果 / 籽收益",$"{c.fruitEaten:F2} / {c.seedEaten:F2}");Row("原料 / 消化损失",$"{c.rawConsumed:F2} / {c.digestionLost:F2}");
            Row("草食 / 肉食",$"{c.plantEaten:F2} / {c.meatEaten:F2}");
            Row("草吸收上限",$"{Simulation.PlantIntakeLimit(c):F4} /s");
            Row("单靠草判断",simulation.PlantDietInsufficient(c)?"草摄入上限低于代谢":"充足草可覆盖基础代谢");
            int cell=VegetationField.Index(c.position);
            if(cell>=0){var patch=ResourcePatch.At(cell,simulation.state);Row("所在环境",patch.biome);var mouth=simulation.Mouth(c);var mp=new Vector2(mouth.x,mouth.z);int mc=VegetationField.Index(mp);if(mc>=0)Row("嘴边草斑",$"{LocalGrass.Stock(simulation.state,mc,LocalGrass.Slot(mc,mp)):F3} / {ResourcePatch.At(mc,simulation.state).grass/LocalGrass.Count:F3}");Row("草 / 叶 / 果 / 籽",$"{simulation.state.grass[cell]:F1} / {simulation.state.leaves[cell]:F1} / {simulation.state.fruits[cell]:F1} / {simulation.state.seeds[cell]:F1}");
                Row("恢复至90%",$"草 {patch.grassTime:F0}s · 叶 {patch.leafTime:F0}s");Row("果 / 籽恢复",$"{patch.fruitTime:F0}s / {patch.seedTime:F0}s");
                for(int food=0;food<4;food++){var q=simulation.QuoteFood(c,cell,(FoodKind)food,true);Row(Simulation.FoodName((FoodKind)food),$"吸收 {q.efficiency:P0} · "+(q.accessible?$"净 {q.netRate:F3}/s":q.reason));}}
            GUILayout.Label("食物选择 · "+c.foodReason,small);Row("预计收入 / 路费",$"{c.expectedFoodRate:F3}/s / {c.foodTravelCost:F2}");Row("预期净收益率",$"{c.foodScore:F4}/s");
            Row("健康 / 捕获",$"{c.health:F1} / {c.kills}");
            Row("捕食 / 威胁",$"{TargetLabel(c.preyTarget)} / {TargetLabel(c.threatTarget)}");
            Row("追捕时长",$"{c.huntTime:F1} 秒");
            Row("繁殖条件",simulation.ReproductionBlocker(c)??(c.mateTarget>0?$"已配对 #{c.mateTarget}":c.action=="寻找同伴"?"条件满足 · 正在寻找同伴":"条件满足 · 暂未配对"));
            Row("繁殖进度",c.breedingPartner==0?"未繁殖":$"与 #{c.breedingPartner} · {c.breedingProgress:F1}/{Simulation.BreedingSeconds:F0} 秒");
            if(c.genome.WingCount>0){
                Row("飞行状态",c.flightState);Row("离地 / 目标高度",$"{c.bodyHeight-simulation.GroundHeight(c.position):F2} / {c.goalHeight-simulation.GroundHeight(c.position):F2} m");
                Row("向上气动力 / 重力",$"{c.aeroUpForce:F2} / {c.totalMass*Physics.gravity.magnitude:F2} N");Row("平滑承重比",c.liftRatio.ToString("F2"));
                Row("升力 / 阻力",$"{c.aeroLift:F2} / {c.aeroDrag:F2} N");Row("扑翼功率",$"{c.flightPower:F2} W");Row("翼面损伤",$"{c.wingDamage:P0}");
            }
            Row("身体轮廓",BodyPlan.Expressed(c.genome)?$"{c.genome.sections.Count} 个连续截面":"原始单体轮廓");
            Row("体积 / 强度",$"{BodyPlan.Measure(c.genome).volume:F2} / {BodyPlan.Measure(c.genome).strength:F2}");
            Row("颜色",$"H {c.genome.hue:F2} / S {c.genome.saturation:F2} / V {c.genome.brightness:F2}");
            Rect swatch=GUILayoutUtility.GetRect(10,20);GUI.color=Color.HSVToRGB(c.genome.hue,c.genome.saturation,c.genome.brightness);GUI.DrawTexture(swatch,Texture2D.whiteTexture);GUI.color=Color.white;
            Row("能量",$"{c.energy:F2} / {Simulation.CapacityForGenome(c.genome):F2}");
            Row("总质量",$"{c.totalMass:F3} kg（含足与翼）");
            Row("实际速度",$"{c.actualSpeed:F3} m/s");
            Row("有效运动",$"{c.mobilityAverage:F3} m/s");
            Row("累计路程",$"{c.distance:F2} m");
            Row("附肢 / 接地",$"{c.genome.LimbCount} / {c.groundedFeet}");
            Row("承载比 / 残差",$"{c.supportRatio:F2} / {c.contactResidual:F3}");
            Row("感知半径",$"{simulation.DetectionRange(c):F1} m（受地形遮挡）");
            Row("发声 / 听见",$"{c.callsEmitted} / {c.callsHeard}");
            Row("信号能耗",c.signalEnergySpent.ToString("F3"));
            Row("方位记忆",c.heardCallUntil>simulation.state.time?$"剩余 {c.heardCallUntil-simulation.state.time:F0} 秒":"暂无");
            Row("转向效率",$"{c.turnEfficiency:F3}");
            Row("总能耗",$"{c.energySpent:F3}");
            Row("肌肉能耗",$"{c.work:F3}");
            Row("基础能耗",$"{simulation.MaintenancePerSecond(c):F4} /s");
            Row("摄食 / 后代",$"{c.meals} / {c.children}");
            Row("繁殖投入",c.reproductiveInvestment.ToString("F3"));
            Row("恢复需摄食",$"{simulation.RecoveryFoodRemaining(c):F2} 能量");
            Row("植物净结余",c.plantBudgetKnown?$"{c.plantBudgetScore:+0.0000;-0.0000;0.0000} /s":"尚未评估");
            Row("本轮活动距离",$"{c.distance-c.birthDistance:F2} m");
            Row("繁殖冷却",$"{Mathf.Max(0,c.cooldown):F1} 秒");
            Row("世界坐标",$"{c.position.x:F2}, {c.bodyHeight:F2}, {c.position.y:F2}");
            Row("线速度",c.velocity.ToString("F2"));
            Row("角速度",c.angularVelocity.ToString("F2"));
            Row("朝向",c.rotation.eulerAngles.ToString("F1"));
            Row("目标位置",c.goal.ToString("F2"));
            Row("目标",$"肉块 {TargetLabel(c.foodTarget)} / 配偶 {TargetLabel(c.mateTarget)}");
            Row("决策间隔",$"{Mathf.Max(0,c.decisionTimer):F2} 秒");
            GUILayout.Space(18);
            if(GUILayout.Button((expandGenes?"▼":"▶")+" 基础遗传变量",button))expandGenes=!expandGenes;
            if(expandGenes)
            {
                if(BodyPlan.Expressed(c.genome))for(int i=0;i<c.genome.sections.Count;i++){
                    var section=c.genome.sections[i];Row($"截面 {i+1}",$"轴 {section.position:F2} · 宽 {section.radiusX:F2} · 高 {section.radiusY:F2} · 偏移 {section.offsetY:F2}");
                }
                Row("体型",c.genome.size.ToString("F3"));Row("宽度比例",c.genome.width.ToString("F3"));
                Row("体高比例",c.genome.bodyDepth.ToString("F3"));Row("前后收束",c.genome.taper.ToString("F3"));
                Row("长度比例",c.genome.length.ToString("F3"));Row("组织密度",c.genome.density.ToString("F3"));
                Row("肌肉预算",c.genome.muscle.ToString("F3"));Row("柔韧性",c.genome.flexibility.ToString("F3"));
                Row("运动节律",c.genome.speed.ToString("F3"));Row("感知范围",c.genome.sense.ToString("F2")+" m");
                Row("植食倾向",c.genome.trophicBias.ToString("F3"));Row("纤维消化",c.genome.fiberDigest.ToString("F3"));Row("胃容量 / 消化",$"{c.genome.gutSize:F3} / {c.genome.digestionRate:F3}");Row("发育速率",c.genome.growthRate.ToString("F3"));Row("代谢",c.genome.metabolism.ToString("F3"));Row("植物消化",c.genome.plantEfficiency.ToString("F3"));Row("咬合力量",c.genome.bite.ToString("F3"));Row("警惕性",c.genome.caution.ToString("F3"));Row("色相",c.genome.hue.ToString("F3"));Row("饱和度",c.genome.saturation.ToString("F3"));Row("明度",c.genome.brightness.ToString("F3"));
            }
            GUILayout.Space(8);
            if(GUILayout.Button((expandOrgans?"▼":"▶")+$" 附肢变量 · {c.genome.appendages.Count} 组",button))expandOrgans=!expandOrgans;
            if(expandOrgans)
            {
                if(c.genome.appendages.Count==0)GUILayout.Label("未表达 · 无附肢",muted);
                foreach(var a in c.genome.appendages)
                {
                    bool open=expandedOrgans.Contains(a.innovation);
                    if(GUILayout.Button((open?"▼":"▶")+$" 来源 {a.innovation} · "+(a.paired?"成对":"单条"),button))
                    {if(open)expandedOrgans.Remove(a.innovation);else expandedOrgans.Add(a.innovation);}
                    if(!open)continue;
                    Row("上下节比例",a.upperFraction.ToString("F3"));Row("根部过渡",a.rootFlare.ToString("F3"));Row("末端收束",a.tipRatio.ToString("F3"));
                    Row("中段丰度",a.bulge.ToString("F3"));Row("截面扁平",a.aspect.ToString("F3"));Row("截面轮廓",a.sectionPower.ToString("F3"));
                    Row("弯曲",a.curvature.ToString("F3"));Row("足宽 / 足长",$"{a.footWidth:F3} / {a.footLength:F3}");Row("组织体积因子",AppendageShape.VolumeFactor(a).ToString("F3"));
                    Row("来源标识",a.innovation.ToString());Row("成对表达",a.paired?"是":"否");
                    Row("连接位置",$"轴向 {a.along:F3} / 高度 {a.height:F3}");
                    Row("长度",a.length.ToString("F3")+" m");Row("粗度",a.thickness.ToString("F3")+" m");
                    Row("动作相位",a.phase.ToString("F3")+" rad");
                }
            }
            GUILayout.Space(8);
            if(GUILayout.Button((expandWings?"▼":"▶")+$" 翼面变量 · {c.genome.WingCount} 片",button))expandWings=!expandWings;
            if(expandWings){if(c.genome.WingCount==0)GUILayout.Label("翼面未表达",muted);foreach(var w in c.genome.wings){
                Row("翼面来源",$"{w.innovation} · "+(w.paired?"成对":"单侧"));Row("安装位置",$"轴 {w.along:F2} / 高 {w.height:F2}");
                Row("展长 / 根弦",$"{w.span:F3} / {w.rootChord:F3} m");Row("翼尖 / 后掠",$"{w.tipRatio:F2} / {w.sweep:F1}°");
                Row("面积 / 展弦比",$"{w.Shape.Area:F3} m² / {w.Shape.AspectRatio:F2}");Row("弯度 / 厚度",$"{w.camber:F3} / {w.membrane:F3} m");Row("刚度 / 单翼质量",$"{w.stiffness:F2} / {w.Mass:F3} kg");
                Row("扑幅 / 频率",$"{w.amplitude:F1}° / {w.frequency:F2} Hz");Row("安装角 / 上反角",$"{w.incidence:F1}° / {w.dihedral:F1}°");Row("扑动平面",w.strokePlane.ToString("F1")+"°");Row("相位",w.phase.ToString("F3"));
            }}
            GUILayout.EndScrollView();GUILayout.EndArea();
        }
    }
}
