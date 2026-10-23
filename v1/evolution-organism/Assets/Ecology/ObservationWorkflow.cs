using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Ecology
{
    public static class WorldSession
    {
        const string RecentKey="ecology.recentPrivateWorld.v18";
        static bool InsideApplicationData(string path)=>Path.GetFullPath(path).StartsWith(Path.GetFullPath(Application.persistentDataPath)+Path.DirectorySeparatorChar,StringComparison.Ordinal);
        public static string Recent()
        {
            string path=PlayerPrefs.GetString(RecentKey,"");if(string.IsNullOrEmpty(path))return null;
            try{return InsideApplicationData(path)&&WorldSave.Exists(path)?path:null;}catch(Exception){return null;}
        }
        public static void RememberInteractive(string root)
        {
            if(root!=null&&InsideApplicationData(root)&&PlayerPrefs.GetString(RecentKey,"")!=root){PlayerPrefs.SetString(RecentKey,root);PlayerPrefs.Save();}
        }
        public static bool IsFork(string root,string selected)=>root!=null&&Path.GetDirectoryName(Path.GetFullPath(root))==Path.GetDirectoryName(Path.GetFullPath(selected))&&Path.GetFileName(selected).StartsWith(Path.GetFileNameWithoutExtension(root)+"-new-",StringComparison.Ordinal);
        public static string FreshPath(string path)=>Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)),Path.GetFileNameWithoutExtension(path)+"-new-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".json");
        public static string Resolve(string root)
        {
            try{
                string marker=root+".session",name=File.ReadAllText(marker).Trim();
                if(name!=Path.GetFileName(name)||!name.StartsWith(Path.GetFileNameWithoutExtension(root)+"-new-",StringComparison.Ordinal)||!name.EndsWith(".json",StringComparison.Ordinal))return root;
                string path=Path.Combine(Path.GetDirectoryName(root),name);return WorldSave.Exists(path)?path:root;
            }catch(Exception){return root;}
        }
        public static void Select(string root,string selected)
        {
            if(string.Equals(root,selected,StringComparison.Ordinal))return;
            if(Path.GetDirectoryName(Path.GetFullPath(root))!=Path.GetDirectoryName(Path.GetFullPath(selected)))throw new InvalidDataException("会话存档必须位于同一目录");
            string temp=root+".session.tmp";File.WriteAllText(temp,Path.GetFileName(selected));
            if(File.Exists(root+".session"))File.Replace(temp,root+".session",null);else File.Move(temp,root+".session");
        }
    }
    [Serializable] public sealed class ObservationBookmark
    {
        public Vector3 focus;public float yaw,pitch,zoom;public int selected,tab;public bool following;
        public ObservationBookmark Copy()=>(ObservationBookmark)MemberwiseClone();
        public bool Valid=>float.IsFinite(focus.x)&&float.IsFinite(focus.y)&&float.IsFinite(focus.z)&&float.IsFinite(yaw)&&float.IsFinite(pitch)&&float.IsFinite(zoom)&&zoom>=.8f&&zoom<=1000&&pitch>=8&&pitch<=88;
    }
    public partial class EcologyDemo
    {
        int inspectorTab;bool helpOpen,searchHasFocus,clearSearchFocus;string sessionRoot;
        static readonly string[] InspectorTabNames={"概览","属性","谱系","行为"};
        Vector2 lineageScroll;
        public static float UiScale(int width,int height)=>Mathf.Max(.05f,Mathf.Min(width/1600f,height/1000f));
        public static bool InWorldViewport(Vector2 pixel,int width,int height,bool modal)
        {
            float scale=UiScale(width,height);
            return !modal&&pixel.x>width*ViewLeft&&pixel.x<width*ViewRight&&pixel.y>55*scale&&pixel.y<height-64*scale;
        }
        bool ObserverInputAllowed(Vector2 pixel)=>InWorldViewport(pixel,Screen.width,Screen.height,bodyPreviewOpen||helpOpen||confirmReset||saveProtected);
        int saveShortcutFrame=-1;
        void SaveFromShortcut()
        {
            if(saveShortcutFrame==Time.frameCount)return;
            saveShortcutFrame=Time.frameCount;Save();
        }
        void HandleWindowShortcut()
        {
            var e=Event.current;
            // Native macOS key events can carry modifier flags without separate
            // modifier key transitions in InputSystem (including accessibility input).
            if(e.type!=EventType.KeyDown||e.keyCode!=KeyCode.S||!(e.command||e.control))return;
            if(!searchHasFocus&&!bodyPreviewOpen&&!helpOpen&&!confirmReset&&!saveProtected)SaveFromShortcut();
            e.Use();
        }
        void HandleObserverKeys()
        {
            var keys=Keyboard.current;if(keys==null)return;
            if(keys.escapeKey.wasPressedThisFrame){
                clearSearchFocus=true;searchHasFocus=false;
                if(bodyPreviewOpen)CloseBodyPreview();else if(helpOpen)helpOpen=false;else if(confirmReset)confirmReset=false;else if(follow)ReleaseFollow();return;
            }
            if(searchHasFocus||bodyPreviewOpen||helpOpen||confirmReset||saveProtected)return;
            if(keys.spaceKey.wasPressedThisFrame)paused=!paused;
            if(keys.fKey.wasPressedThisFrame)FrameSelection();
            if(keys.mKey.wasPressedThisFrame)WorldOverview();
            if(keys.hKey.wasPressedThisFrame)helpOpen=true;
            bool modifier=keys.leftCtrlKey.isPressed||keys.rightCtrlKey.isPressed||keys[Key.LeftMeta].isPressed||keys[Key.RightMeta].isPressed;
            if(modifier&&keys.sKey.wasPressedThisFrame)SaveFromShortcut();
            Vector2 movement=new Vector2((keys.dKey.isPressed||keys.rightArrowKey.isPressed?1:0)-(keys.aKey.isPressed||keys.leftArrowKey.isPressed?1:0),(keys.wKey.isPressed||keys.upArrowKey.isPressed?1:0)-(keys.sKey.isPressed||keys.downArrowKey.isPressed?1:0));
            if(movement.sqrMagnitude>0&&!modifier){if(follow)ReleaseFollow();observer.Translate(movement,Time.unscaledDeltaTime);}
        }
        public void FrameSelection()
        {
            var c=simulation.Find(selectedId);if(c==null)return;
            SearchAndLock(selectedId.ToString());float extent=BodyPlan.Measure(c.genome).bounds.size.magnitude;
            foreach(var a in c.genome.appendages)extent=Mathf.Max(extent,a.length*2+c.genome.size*c.genome.width*2);
            foreach(var w in c.genome.wings)extent=Mathf.Max(extent,w.span*2+c.genome.size*c.genome.width*2);
            zoom=Mathf.Clamp(extent*1.4f,1.3f,15);observer.zoom=zoom;observer.pitch=32;observer.yaw=Mathf.Repeat(145-c.rotation.eulerAngles.y,360);
        }
        WorldState CaptureWorld()
        {
            var snapshot=simulation.state.Snapshot();snapshot.observation=new ObservationBookmark{focus=observer.focus,yaw=observer.yaw,pitch=observer.pitch,zoom=zoom,selected=selectedId,following=follow,tab=inspectorTab};return snapshot;
        }
        void RestoreObservation(ObservationBookmark saved)
        {
            if(saved==null||!saved.Valid){if(selectedId>0)SearchAndLock(selectedId.ToString());return;}
            observer.focus=saved.focus;observer.focus.x=Mathf.Clamp(observer.focus.x,-512,512);observer.focus.z=Mathf.Clamp(observer.focus.z,-512,512);cameraFocus=observer.focus;
            observer.yaw=Mathf.Repeat(saved.yaw,360);observer.pitch=saved.pitch;zoom=observer.zoom=saved.zoom;
            if(simulation.Find(saved.selected)!=null||EvolutionEvidence.Find(simulation.state,saved.selected)!=null)selectedId=saved.selected;
            observer.following=follow=saved.following&&simulation.Find(selectedId)!=null;inspectorTab=Mathf.Clamp(saved.tab,0,3);
        }
        void InspectorTabs()
        {
            GUILayout.BeginHorizontal();
            for(int i=0;i<InspectorTabNames.Length;i++)if(GUILayout.Button((inspectorTab==i?"● ":"")+InspectorTabNames[i],button)){inspectorTab=i;propertyScroll=Vector2.zero;}
            GUILayout.EndHorizontal();GUILayout.Space(10);
        }
        void DrawCreatureOverview(Creature c)
        {
            propertyScroll=GUILayout.BeginScrollView(propertyScroll);
            GUILayout.Label("身体与生存",accent);
            Row("年龄 / 寿命",$"{c.age:F0} / {c.lifespan:F0} 秒");Row("发育",c.matureGenome==null||c.growthScale>=.999f?"成体":$"幼体 · {c.growthScale:P0}");
            Row("足 / 翼 / 接地",$"{c.genome.LimbCount} / {c.genome.WingCount} / {c.groundedFeet}");
            Row("实际速度",$"{c.actualSpeed:F3} m/s");Row("质量 / 累计路程",$"{c.totalMass:F3} kg / {c.distance:F1} m");
            Row("基础代谢",$"{simulation.MaintenancePerSecond(c):F4} /s");Row("胃 / 吸收",$"{Simulation.GutStock(c):F2} / {c.absorbingRate:F4} 每秒");
            if(c.navigation!=null)Row("路线",c.navigation.Description);
            if(c.genome.WingCount>0){Row("飞行",c.flightState);Row("承重比 / 功率",$"{c.liftRatio:F2} / {c.flightPower:F2} W");}
            GUILayout.Space(12);GUILayout.Label("食物与繁殖",accent);Row("正在进食",c.feeding);Row("食物计划",string.IsNullOrEmpty(c.foodReason)?"正在观察":c.foodReason);
            Row("繁殖条件",simulation.ReproductionBlocker(c)??"具备条件 · 仍需找到同伴");Row("冷却",$"{Mathf.Max(0,c.cooldown):F0} 秒");Row("后代",c.children.ToString());
            GUILayout.Space(12);GUILayout.Label("出生时的变化",accent);GUILayout.Label(c.inheritedChange??"历史个体",small);
            var record=EvolutionEvidence.Find(simulation.state,c.id);if(record!=null){Row("后代成熟 / 繁殖",$"{record.matureChildren} / {record.breedingChildren}");GUILayout.Label("这里记录实际生命结果，不给腿多、翅膀多的个体额外适应度奖励。",muted);}
            GUILayout.Space(10);if(GUILayout.Button("靠近观察身体 · F",button))FrameSelection();if(GUILayout.Button("展开全部属性与遗传变量",button))inspectorTab=1;
            GUILayout.EndScrollView();
        }
        void SelectRelative(int id)
        {
            if(id<=0)return;SearchAndLock(id.ToString());inspectorTab=2;
        }
        void DrawLineage(int id)
        {
            lineageScroll=GUILayout.BeginScrollView(lineageScroll);var s=simulation.state;var r=EvolutionEvidence.Find(s,id);
            if(r==null){GUILayout.Label("该编号不在当前保留的生命档案中。",muted);GUILayout.EndScrollView();return;}
            var live=simulation.Find(id);
            GUILayout.Label(r.Alive?"仍在世界中生活":"生命已结束",accent);
            Row("谱系层数",r.generation.ToString());Row("出生时间",ClockTime(r.bornAt));Row("记录方式",r.imported?"导入后观察 · 早期事件未知":r.mother==0?"初始个体 · 从世界创建开始":"从出生连续观察");
            Row("成熟",r.adultReached?(r.adultAt>=0?ClockTime(r.adultAt):"加载时已是成体"):"尚未观察到成熟");
            Row("首次繁殖",r.firstBirthAt>=0?ClockTime(r.firstBirthAt):r.children>0?"加载前已有后代":"尚未留下后代");
            if(!r.Alive){Row("死亡时间",ClockTime(r.deathAt));Row("死因",r.cause);}
            Row("年龄 / 活动",$"{(live?.age??r.lastAge):F0} 秒 / {(live?.distance??r.distance):F1} m");
            Row("成年基因足 / 翼",$"{r.limbs} / {r.wings}");Row("全部后代",(live?.children??r.children).ToString());
            Row("观察到后代成熟",r.matureChildren.ToString());Row("后代再次繁殖",r.breedingChildren.ToString());
            GUILayout.Space(12);GUILayout.Label("双亲",accent);
            if(r.mother==0)GUILayout.Label("创始个体",muted);
            else{if(GUILayout.Button("母系 #"+r.mother+RelativeState(r.mother),button))SelectRelative(r.mother);if(GUILayout.Button("父系 #"+r.father+RelativeState(r.father),button))SelectRelative(r.father);}
            GUILayout.Space(12);GUILayout.Label("已保留的子代档案",accent);int children=0;
            foreach(var child in s.lifeRecords)if(child.mother==id||child.father==id){children++;if(GUILayout.Button($"#{child.id} · 第{child.generation}层"+RelativeState(child.id),button))SelectRelative(child.id);}
            if(children==0)GUILayout.Label(r.children==0?"尚无子代":"子代档案已超出保留范围",muted);
            GUILayout.Space(10);GUILayout.Label($"最多保留 {EvolutionEvidence.Capacity} 份档案；旧档案会淘汰，已观察到的成熟/繁殖计数继续保留。",muted);
            GUILayout.EndScrollView();
        }
        string RelativeState(int id){var r=EvolutionEvidence.Find(simulation.state,id);return simulation.Find(id)!=null?" · 存活":r!=null?" · 已死亡":" · 历史未保留";}
        void DrawWorkflowModal()
        {
            if(!helpOpen&&!confirmReset&&!saveProtected)return;
            float scale=UiScale(Screen.width,Screen.height),width=Screen.width/scale,height=Screen.height/scale;
            Panel(new Rect(0,0,width,height),new Color(0,0,0,.72f));var rect=new Rect((width-650)/2,(height-490)/2,650,490);
            Panel(rect,Ink);GUILayout.BeginArea(new Rect(rect.x+32,rect.y+28,rect.width-64,rect.height-56));
            GUILayout.Label(saveProtected?"存档保护":confirmReset?"创建独立新世界":"观察这个世界",title);GUILayout.Space(18);
            if(saveProtected){GUILayout.Label("主存档和备份都未通过校验。当前仅展示一个暂停的临时世界，不会自动保存到原位置。",label);GUILayout.Space(12);GUILayout.Label(recoveryMessage??"",muted);GUILayout.FlexibleSpace();if(GUILayout.Button("再次尝试读取",button))Load();if(GUILayout.Button("保留原文件，创建独立新世界",button)){ResetWorld();Save();}}
            else if(confirmReset){GUILayout.Label("当前世界的文件会保留。新世界使用独立文件，下一次启动会继续新世界。",label);GUILayout.Space(18);GUILayout.Label("创始个体：32只无附肢 slime\n随机种子："+seed+"\n地形：河谷、湖盆、山脊与海岸\n初始计算容量：128只",small);GUILayout.FlexibleSpace();if(GUILayout.Button("创建并保存新世界",button)){confirmReset=false;ResetWorld();Save();}if(GUILayout.Button("取消 · Esc",button))confirmReset=false;}
            else{GUILayout.Label("观察觅食、生存与双亲繁殖；新的身体不会保证成功，只有支付得起代价的个体才可能留下后代。",label);GUILayout.Space(16);GUILayout.Label("中键拖动：平移镜头   右键拖动：自由环绕\n滚轮：缩放   WASD / 方向键：移动镜头\nF：近距离跟随   M：全景   空格：暂停\nEsc：关闭面板或解除跟随   ⌘S / Ctrl+S：保存",small);GUILayout.Space(14);GUILayout.Label("全部属性可查看实时数值与折叠基因；谱系显示后代是否成熟、是否再次繁殖。生态报告区分遗传变化和实际生存结果。",muted);GUILayout.FlexibleSpace();if(GUILayout.Button("开始观察",button))helpOpen=false;}
            GUILayout.EndArea();
        }
    }
}
