using UnityEngine;
namespace Ecology
{
    public partial class EcologyDemo
    {
        bool bodyPreviewOpen;
        GameObject bodyPreviewRoot;
        Camera bodyPreviewCamera;
        RenderTexture bodyPreviewTexture;
        Material bodyPreviewFloor;
        Genome[] bodyPreviewGenes;
        string previewParents;
        public void OpenBodyPreview()
        {
            FinishPendingStep();CloseBodyPreview();var first=simulation.Find(selectedId);if(first==null)return;
            Creature second=null;float distance=float.MaxValue;foreach(var candidate in simulation.state.creatures)if(candidate!=first){float d=(candidate.position-first.position).sqrMagnitude;if(d<distance){distance=d;second=candidate;}}
            if(second==null)second=first;
            bodyPreviewGenes=simulation.PreviewDescendants(first.genome,second.genome);previewParents=$"#{first.id} × #{second.id}";
            bodyPreviewRoot=new GameObject("Heredity preview / isolated from ecology");
            var origin=new Vector3(2000,1000,2000);float span=0;
            foreach(var gene in bodyPreviewGenes)span=Mathf.Max(span,BodyPlan.Measure(gene).bounds.size.magnitude);
            float spacing=Mathf.Max(1.5f,span*1.35f);
            for(int i=0;i<bodyPreviewGenes.Length;i++){
                var g=bodyPreviewGenes[i];Vector3 at=origin+new Vector3(i%3*spacing,0,i/3*spacing*1.25f);
                var c=new Creature{id=i+1,genome=g,position=new Vector2(at.x,at.z),bodyHeight=at.y+BodyPlan.BellyDepth(g),energy=12,rotation=Quaternion.Euler(0,110,0)};
                var view=PhysicsCreature.Create(c,bodyPreviewRoot.transform,blobMesh,sphereMesh,slime,dark,light,true);view.body.isKinematic=true;
                foreach(var collider in view.GetComponentsInChildren<Collider>())collider.enabled=false;
                foreach(var child in view.GetComponentsInChildren<Transform>())child.gameObject.layer=30;
            }
            var platform=GameObject.CreatePrimitive(PrimitiveType.Cube);platform.name="Preview display surface";platform.layer=30;platform.transform.SetParent(bodyPreviewRoot.transform);
            platform.transform.position=origin+new Vector3(spacing,-.04f,spacing*.625f);platform.transform.localScale=new Vector3(spacing*3.4f,.08f,spacing*3.1f);platform.GetComponent<Collider>().enabled=false;Destroy(platform.GetComponent<Collider>());
            bodyPreviewFloor=new Material(dark);bodyPreviewFloor.SetColor("_BaseColor",new Color(.12f,.19f,.18f));bodyPreviewFloor.SetFloat("_Smoothness",.12f);platform.GetComponent<Renderer>().sharedMaterial=bodyPreviewFloor;
            var cameraObject=new GameObject("Heredity preview camera");cameraObject.transform.SetParent(bodyPreviewRoot.transform);
            bodyPreviewCamera=cameraObject.AddComponent<Camera>();bodyPreviewCamera.cullingMask=1<<30;bodyPreviewCamera.clearFlags=CameraClearFlags.SolidColor;bodyPreviewCamera.backgroundColor=new Color(.09f,.15f,.16f);
            bodyPreviewCamera.orthographic=true;bodyPreviewCamera.orthographicSize=Mathf.Max(1.7f,spacing*1.1f);bodyPreviewCamera.farClipPlane=50;
            bodyPreviewCamera.transform.position=origin+new Vector3(spacing*2.5f,spacing*2.3f,spacing*4f);bodyPreviewCamera.transform.LookAt(origin+new Vector3(spacing,.2f,spacing*.625f));
            bodyPreviewTexture=new RenderTexture(1400,820,24){name="Live heredity preview"};bodyPreviewTexture.Create();bodyPreviewCamera.targetTexture=bodyPreviewTexture;
            cameraView.cullingMask&=~(1<<30);bodyPreviewOpen=true;
        }
        void CloseBodyPreview()
        {
            bodyPreviewOpen=false;DisposeFlightLab();if(bodyPreviewCamera)bodyPreviewCamera.targetTexture=null;
            if(bodyPreviewRoot){foreach(var view in bodyPreviewRoot.GetComponentsInChildren<PhysicsCreature>())view.Retire();Destroy(bodyPreviewRoot);}
            if(bodyPreviewTexture){bodyPreviewTexture.Release();Destroy(bodyPreviewTexture);}if(bodyPreviewFloor)Destroy(bodyPreviewFloor);bodyPreviewFloor=null;bodyPreviewRoot=null;bodyPreviewCamera=null;bodyPreviewTexture=null;
        }
        void DrawBodyPreview()
        {
            float scale=Mathf.Min(Screen.width/1600f,Screen.height/1000f),width=Screen.width/scale,height=Screen.height/scale;
            Panel(new Rect(0,0,width,height),new Color(0,0,0,.8f));float w=Mathf.Min(width-100,1280),h=Mathf.Min(height-100,860);var panel=new Rect((width-w)/2,(height-h)/2,w,h);
            Panel(panel,new Color(.025f,.045f,.055f));GUI.Label(new Rect(panel.x+24,panel.y+18,w-150,38),flightLabMode?"飞行试验场":"遗传轮廓预览",title);
            if(flightLabMode&&GUI.Button(new Rect(panel.xMax-192,panel.y+20,75,32),"重试",button)){OpenFlightLab();return;}
            if(GUI.Button(new Rect(panel.xMax-100,panel.y+20,75,32),"关闭",button)){CloseBodyPreview();return;}
            GUI.Label(new Rect(panel.x+24,panel.y+62,w-48,42),flightLabMode?$"独立物理世界 · {flightLabTime:F1} 秒 · 储能有限的人工对比个体，不加入自然种群":$"双亲 {previewParents} · 每组 8 代重组样本 · 没有生存筛选，不加入当前世界",muted);
            if(flightLabMode){DrawFlightPanels(new Rect(panel.x+20,panel.y+108,w-40,h-260));DrawFlightLabReadout(panel);return;}
            GUI.DrawTexture(new Rect(panel.x+20,panel.y+108,w-40,h-182),bodyPreviewTexture,ScaleMode.ScaleToFit,false);
            GUI.Label(new Rect(panel.x+24,panel.yMax-62,w-48,50),"轮廓由同一套遗传与变异代码生成。膨大增加组织成本，狭窄连接降低肌力；能否留下后代仍由真实生态决定。",small);
        }
        void OnGUI(){
            HandleWindowShortcut();
            if(Event.current.type==EventType.Repaint){guiRepaintCount++;lastGuiRepaintFrame=Time.frameCount;}
            if(clearSearchFocus){GUI.FocusControl(null);clearSearchFocus=false;}
            bool enabled=GUI.enabled;if(bodyPreviewOpen||helpOpen||confirmReset||saveProtected)GUI.enabled=false;
            DrawMainGui();GUI.enabled=enabled;if(bodyPreviewOpen)DrawBodyPreview();DrawWorkflowModal();
        }
    }
}
