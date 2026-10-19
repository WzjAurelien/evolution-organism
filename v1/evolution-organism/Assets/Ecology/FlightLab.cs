using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace Ecology
{
    // Explicit controlled examples, never inserted into the ecology or counted as natural evolution.
    public static class FlightExamples
    {
        public static string Name(int index)=>index==0?"轻体 · 四翼配平":index==1?"轻体 · 微小翼面":"重体 · 同样翼面";
        public static Genome Gene(int index)
        {
            var g=new Genome{size=.32f,width=.65f,length=1.4f,bodyDepth=.65f,density=.54f,muscle=1.8f,metabolism=1.3f,flexibility=1,speed=1,sense=12,plantEfficiency=1,bite=1,caution=1,hue=index==0?.4f:index==1?.11f:.58f,saturation=.5f,brightness=.83f};
            var w=new WingGene{innovation=1,span=.8f,rootChord=.32f,tipRatio=1,sweep=0,membrane=.00003f,stiffness=1.3f,amplitude=55,frequency=2.5f,dihedral=0,strokePlane=90,height=.3f,along=.8f,incidence=5};g.wings.Add(w);
            if(index==1){w.span=.15f;w.rootChord=.07f;}
            var hind=w.Copy();hind.innovation=2;hind.phase=Mathf.PI;hind.along=-.8f;g.wings.Add(hind);
            if(index==2){g.size=.65f;g.width=1.1f;g.bodyDepth=1;g.density=1.4f;}
            return g;
        }
        public static Simulation World()=>new Simulation(new WorldState{seed=20261013,rng=123,grass=new double[VegetationField.Count],leaves=new double[VegetationField.Count],vegetationTime=new double[VegetationField.Count]}){externalMotion=true};
        public static Creature Animal(Genome g,int id,Vector3 position,Simulation sim,float targetHeight,float distance=30,bool fueled=true)
        {
            var c=new Creature{id=id,generation=1,genome=g,position=new Vector2(position.x,position.z),bodyHeight=position.y,energy=fueled?Simulation.CapacityForGenome(g)*.95f:0,flightRequested=true,goalHeight=targetHeight,goal=new Vector2(position.x,position.z+distance),turnEfficiency=1};
            c.health=Simulation.MaxHealth(c);c.tissueEnergy=Simulation.TissueForGenome(g);sim.state.creatures.Add(c);sim.state.injectedEnergy+=c.energy+c.tissueEnergy;return c;
        }
        public static Creature Animal(int index,Vector3 position,Simulation sim)=>Animal(Gene(index),index+1,position,sim,position.y+3);
        // Shared by the numerical fixture and visible laboratory, including contact and state updates.
        public static void Drive(PhysicsCreature view,Creature c,Simulation sim,float dt,float floor,bool landForFuel=false)
        {
            var p=view.body.position;c.position=new Vector2(p.x,p.z);c.bodyHeight=p.y;c.velocity=view.body.linearVelocity;c.angularVelocity=view.body.angularVelocity;c.rotation=view.body.rotation;c.totalMass=view.body.mass;c.age+=dt;
            if(landForFuel&&c.energy<Simulation.CapacityForGenome(c.genome)*.25f){c.flightRequested=false;c.goal=c.position;c.goalHeight=floor+BodyPlan.BellyDepth(c.genome)+.05f;}
            view.DriveContactFixture(c,sim,dt,c.age,p.y-floor-BodyPlan.BellyDepth(c.genome)<.035f);
        }
    }
    public partial class EcologyDemo
    {
        bool flightLabMode,labPreviousPause;float flightLabTime,flightLabAccumulator;int labPreviousMask;
        Scene flightLabScene;PhysicsScene flightLabPhysics;Simulation flightLabSimulation;
        readonly List<PhysicsCreature> flightLabViews=new List<PhysicsCreature>();
        readonly List<Camera> flightLabCameras=new List<Camera>();readonly List<RenderTexture> flightLabTextures=new List<RenderTexture>();
        public void OpenFlightLab()
        {
            FinishPendingStep();CloseBodyPreview();labPreviousPause=paused;labPreviousMask=cameraView.cullingMask;paused=true;flightLabMode=true;flightLabTime=flightLabAccumulator=0;
            try{
            flightLabScene=SceneManager.CreateScene("Isolated flight comparison / "+System.Guid.NewGuid().ToString("N"),new CreateSceneParameters(LocalPhysicsMode.Physics3D));flightLabPhysics=flightLabScene.GetPhysicsScene();flightLabSimulation=FlightExamples.World();
            bodyPreviewRoot=new GameObject("Flight laboratory / independent physics");SceneManager.MoveGameObjectToScene(bodyPreviewRoot,flightLabScene);
            var origin=new Vector3(2000,1000,2000);const float floor=1000;
            var platform=GameObject.CreatePrimitive(PrimitiveType.Cube);platform.layer=27;platform.transform.SetParent(bodyPreviewRoot.transform,false);platform.transform.position=origin+new Vector3(40,-.1f,40);platform.transform.localScale=new Vector3(240,.2f,240);
            bodyPreviewFloor=new Material(dark);bodyPreviewFloor.SetColor("_BaseColor",new Color(.12f,.19f,.18f));bodyPreviewFloor.SetFloat("_Smoothness",.12f);platform.GetComponent<Renderer>().sharedMaterial=bodyPreviewFloor;
            for(int i=0;i<3;i++){
                var g=FlightExamples.Gene(i);Vector3 p=origin+new Vector3(i*8,BodyPlan.BellyDepth(g)+.04f,0);var c=FlightExamples.Animal(g,i+1,p,flightLabSimulation,floor+2);
                var v=PhysicsCreature.Create(c,bodyPreviewRoot.transform,blobMesh,sphereMesh,slime,dark,light,true);v.flightRig.GroundHeight=_=>floor;flightLabViews.Add(v);
                // Render isolation must not change the physics layers on the body/colliders.
                foreach(var renderer in v.GetComponentsInChildren<Renderer>(true))renderer.gameObject.layer=28+i;
                var cameraObject=new GameObject("Flight specimen camera "+i);cameraObject.transform.SetParent(bodyPreviewRoot.transform);var cam=cameraObject.AddComponent<Camera>();cam.cullingMask=(1<<27)|(1<<(28+i));cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.09f,.15f,.16f);cam.farClipPlane=100;cam.orthographic=true;
                var texture=new RenderTexture(512,768,24){name="Flight specimen "+i};texture.Create();cam.targetTexture=texture;flightLabCameras.Add(cam);flightLabTextures.Add(texture);
            }
            cameraView.cullingMask&=~((1<<27)|(7<<28));bodyPreviewOpen=true;UpdateFlightCameras();
            }catch(System.Exception error){CloseBodyPreview();status="飞行试验初始化失败："+error.Message;Debug.LogException(error);}
        }
        void UpdateFlightCameras()
        {
            for(int i=0;i<flightLabViews.Count;i++){
                var p=flightLabViews[i].body.position;float height=Mathf.Max(0,p.y-1000);var focus=new Vector3(p.x,1000+Mathf.Clamp(height*.5f,0,1.5f),p.z);var cam=flightLabCameras[i];
                cam.orthographicSize=Mathf.Max(2.2f,height*.5f+.8f);cam.transform.position=focus+new Vector3(2.8f,3,4.5f);cam.transform.LookAt(focus+Vector3.up*.35f);
            }
        }
        void TickFlightLab()
        {
            if(!flightLabMode)return;if(!flightLabPhysics.IsValid()||flightLabSimulation==null){CloseBodyPreview();return;}
            flightLabAccumulator+=Mathf.Min(Time.unscaledDeltaTime,.05f);
            while(flightLabAccumulator>=.01f){
                for(int i=0;i<flightLabViews.Count;i++)FlightExamples.Drive(flightLabViews[i],flightLabSimulation.state.creatures[i],flightLabSimulation,.01f,1000,true);
                flightLabPhysics.Simulate(.01f);flightLabSimulation.state.time+=.01f;flightLabAccumulator-=.01f;flightLabTime+=.01f;
            }
            foreach(var view in flightLabViews)view.flightRig.Present();UpdateFlightCameras();
        }
        void DisposeFlightLab()
        {
            if(!flightLabMode)return;flightLabMode=false;paused=labPreviousPause;if(cameraView)cameraView.cullingMask=labPreviousMask;
            foreach(var cam in flightLabCameras)if(cam)cam.targetTexture=null;foreach(var texture in flightLabTextures){texture.Release();Destroy(texture);}flightLabCameras.Clear();flightLabTextures.Clear();flightLabViews.Clear();flightLabSimulation=null;
            if(flightLabScene.IsValid()&&flightLabScene.isLoaded)SceneManager.UnloadSceneAsync(flightLabScene);flightLabScene=default;flightLabPhysics=default;
        }
        void DrawFlightPanels(Rect rect)
        {
            float width=(rect.width-16)/3;for(int i=0;i<flightLabTextures.Count;i++)GUI.DrawTexture(new Rect(rect.x+i*(width+8),rect.y,width,rect.height),flightLabTextures[i],ScaleMode.ScaleToFit,false);
        }
        void DrawFlightLabReadout(Rect panel)
        {
            float w=(panel.width-48)/3;for(int i=0;i<flightLabViews.Count;i++){
                var c=flightLabSimulation.state.creatures[i];var v=flightLabViews[i];float x=panel.x+24+w*i;float distance=(c.goal-new Vector2(v.body.position.x,v.body.position.z)).magnitude;
                GUI.Label(new Rect(x,panel.yMax-122,w-12,28),FlightExamples.Name(i),accent);
                GUI.Label(new Rect(x,panel.yMax-93,w-12,84),$"离地 {v.body.position.y-1000-BodyPlan.BellyDepth(c.genome):F2} m · 承重比 {c.liftRatio:F2}\n功率 {c.flightPower:F1} W · 剩余能量 {c.energy:F2}\n距目标 {distance:F1} m · {c.flightState}",small);
            }
        }
    }
}
