using System;
using System.Collections.Generic;
using UnityEngine;
namespace Ecology
{
    // Explanations use the same live state as feeding, physics and reproduction.
    public static class ObservationReadout
    {
        public static string Reason(Simulation sim,Creature c)
        {
            if(c.threatTarget>0)return $"正在逃离 #{c.threatTarget}。能否脱险取决于真实速度、接地与地形。";
            if(c.breedingPartner>0)return $"与 #{c.breedingPartner} 繁殖中。幼体组织与初始能量由双亲支付。";
            if(c.mateTarget>0)return $"正在接近双方确认的配偶 #{c.mateTarget}。途中仍需维持储能与感知。";
            if(c.action=="寻找同伴")return "储能充足，正在进行有限的本地寻伴；不知道远处配偶位置。";
            if(c.action=="循声寻伴"||c.action=="循声探查")return "追寻局部声音留下的大致方位；线索会过期，仍需实际看见才能配对或追捕。";
            if(c.preyTarget>0)return $"追捕 #{c.preyTarget} · 已追踪 {c.huntTime:F1} 秒。追捕持续消耗能量。";
            if(c.matureGenome!=null&&c.growthScale<.999f)return c.energy<=Simulation.CapacityForGenome(c.genome)*.35f?"幼体暂缓生长，先维持生存；需要更多可吸收的食物。":"幼体按可支付能量逐步生长，成熟后才可繁殖。";
            if(Simulation.GutStock(c)>Simulation.GutCapacity(c)*.8f&&c.absorbingRate<sim.MaintenancePerSecond(c))return "胃内食物充足，但消化吸收赶不上基础消耗。";
            if(c.energy<Simulation.CapacityForGenome(c.genome)*.25f)return "能量储备偏低。需要尽快获得食物，耗尽后会死亡。";
            if(sim.KnownPlantDeficit(c))return "已评估的植物净收益不足以支付赶路与生存消耗，需要寻找收益更好的食物。";
            if(sim.PlantDietInsufficient(c))return "草食摄入上限低于基础代谢。其他食物的收益取决于能否获取、处理和消化。";
            if(c.feeding!="未进食")return $"正在{c.feeding}。食物进入胃，随后逐步消化补充储能。";
            return "正在探索或寻找资源。行动、身体组织与感知都会消耗能量。";
        }
        public static string Mobility(Creature c)
        {
            bool moving=LocomotionIntent.Moving(c);
            if(c.genome.WingCount>0&&(c.flightRequested||c.flightAllocation>.05f))return $"{c.genome.WingCount} 片翼面 · {c.flightState} · 速度 {c.velocity.magnitude:F2} m/s";
            string ground;
            if(c.genome.LimbCount==0)ground="无附肢 · 腹部蠕动";
            else if(c.motion.Contains("腹部"))ground=$"{c.genome.LimbCount} 条短附肢 · 腹部支撑，尚未形成步行";
            else if(c.motion.Contains("受阻")||c.motion.Contains("不足"))ground="运动受阻 · 检查承载、接地与姿态";
            else ground=$"{c.genome.LimbCount} 条附肢 · {c.groundedFeet} 个接地点";
            return ground+(moving?$" · {c.actualSpeed:F3} m/s":c.feeding!="未进食"?" · 已到达，原地进食":" · 已到达，停留")+(c.genome.WingCount>0?$" · {c.genome.WingCount} 片翼面收息":"");
        }
    }
    public partial class EcologyDemo
    {
        const float ViewLeft=.18f,ViewRight=.76f;
        Texture2D mapTexture;int mapSeed,mapTerrainVersion=-1;
        [NonSerialized] Color[] mapTerrainColors,mapColors;
        [NonSerialized] float[] mapGrass;
        bool mapResources,mapResourceShown;float mapRefresh;Simulation mapWorld;
        class Income {public double time,food,cost;public float intake,expense;public bool measured;}
        readonly Dictionary<int,Income> income=new Dictionary<int,Income>();
        void ObserveIncome()
        {
            var state=simulation.state;
            foreach(var c in state.creatures){
                double food=c.plantEaten+c.meatEaten;
                if(!income.TryGetValue(c.id,out var sample)||state.time<sample.time||food<sample.food){income[c.id]=new Income{time=state.time,food=food,cost=c.energySpent};continue;}
                double dt=state.time-sample.time;if(dt<5)continue;
                sample.intake=(float)((food-sample.food)/dt);sample.expense=(float)((c.energySpent-sample.cost)/dt);sample.time=state.time;sample.food=food;sample.cost=c.energySpent;sample.measured=true;
            }
            incomeRetired.Clear();foreach(var id in income.Keys)if(simulation.Find(id)==null)incomeRetired.Add(id);foreach(var id in incomeRetired)income.Remove(id);
        }
        string IncomeText(Creature c)=>income.TryGetValue(c.id,out var sample)&&sample.measured?$"收入 {sample.intake:F3} / 支出 {sample.expense:F3} 每秒":"观察中 · 需要 5 秒样本";
        string BalanceText(Creature c)=>income.TryGetValue(c.id,out var sample)&&sample.measured?(sample.intake>=sample.expense?"近期食物覆盖了生存消耗":"近期收入不足，正在消耗储备"):"";

        int morphologyCursor;
        bool showDeaths;
        readonly List<int> incomeRetired=new List<int>();
        bool showSense,showIntent=true,confirmReset;
        static readonly Color Mint=new Color(.38f,.86f,.67f),Amber=new Color(1,.73f,.35f),Ink=new Color(.025f,.045f,.055f);
        static string TargetLabel(int id)=>id>0?"#"+id:"无";
        public static Vector2 MapPosition(Vector2 world,Rect rect)=>new Vector2(rect.x+(world.x+512)/1024*rect.width,rect.y+(512-world.y)/1024*rect.height);
        public static Vector2 MapWorld(Vector2 point,Rect rect)=>new Vector2((point.x-rect.x)/rect.width*1024-512,512-(point.y-rect.y)/rect.height*1024);
        void BuildObservationMap()
        {
            bool buffersValid=mapTerrainColors!=null&&mapTerrainColors.Length==VegetationField.Count&&mapColors!=null&&mapColors.Length==VegetationField.Count&&mapGrass!=null&&mapGrass.Length==VegetationField.Count;
            bool same=buffersValid&&mapTexture&&mapSeed==simulation.state.seed&&mapTerrainVersion==simulation.state.terrainVersion;
            if(same&&mapResourceShown==mapResources&&mapWorld==simulation&&(!mapResources||Time.unscaledTime<mapRefresh))return;
            if(!mapTexture)mapTexture=new Texture2D(128,128,TextureFormat.RGB24,false){name="Island observation map",filterMode=FilterMode.Bilinear};
            if(!buffersValid){mapTerrainColors=new Color[128*128];mapColors=new Color[128*128];mapGrass=new float[VegetationField.Count];}
            if(!same)for(int z=0;z<128;z++)for(int x=0;x<128;x++){
                float h=simulation.GroundHeight(new Vector2((x+.5f)*8-512,(z+.5f)*8-512));
                mapTerrainColors[z*128+x]=h<.3f?new Color(.10f,.26f,.32f):h<1?new Color(.57f,.55f,.36f):Color.Lerp(new Color(.23f,.40f,.29f),new Color(.66f,.68f,.58f),Mathf.InverseLerp(1,19,h));
            }
            if(mapResources){ResourceOverview.Grass(simulation.state,mapGrass);for(int i=0;i<mapColors.Length;i++)mapColors[i]=mapGrass[i]<=.001f?mapTerrainColors[i]*.45f:Color.Lerp(new Color(.25f,.13f,.09f),new Color(.56f,.83f,.24f),Mathf.Clamp01(Mathf.Log(1+mapGrass[i])/Mathf.Log(21)));}
            mapTexture.SetPixels(mapResources?mapColors:mapTerrainColors);mapTexture.Apply();mapSeed=simulation.state.seed;mapTerrainVersion=simulation.state.terrainVersion;mapResourceShown=mapResources;mapWorld=simulation;mapRefresh=Time.unscaledTime+2;
        }
        void DrawVitalMeter(string caption,float value,float maximum,Color color)
        {
            Rect rect=GUILayoutUtility.GetRect(10,42);
            GUI.Label(new Rect(rect.x,rect.y,rect.width,24),$"{caption}    {value:F1} / {maximum:F1}",small);
            Panel(new Rect(rect.x,rect.y+29,rect.width,6),new Color(.12f,.20f,.23f));
            Panel(new Rect(rect.x,rect.y+29,rect.width*Mathf.Clamp01(value/Mathf.Max(.001f,maximum)),6),value<maximum*.25f?Amber:color);
        }
        void Line(Vector2 from,Vector2 to,Color color,float thickness=1)
        {
            var matrix=GUI.matrix;GUIUtility.RotateAroundPivot(Mathf.Atan2(to.y-from.y,to.x-from.x)*Mathf.Rad2Deg,from);
            Panel(new Rect(from.x,from.y-thickness*.5f,(to-from).magnitude,thickness),color);GUI.matrix=matrix;
        }
        void DrawMinimap(Rect rect)
        {
            BuildObservationMap();GUI.DrawTexture(rect,mapTexture);var s=simulation.state;
            foreach(var c in s.creatures){var p=MapPosition(c.position,rect);Color color=c.id==selectedId?Amber:c.threatTarget>0?new Color(1,.4f,.36f):c.preyTarget>0?new Color(.9f,.52f,.3f):Mint;
                float size=c.id==selectedId?6:3;Panel(new Rect(p.x-size/2-1,p.y-size/2-1,size+2,size+2),Ink);Panel(new Rect(p.x-size/2,p.y-size/2,size,size),color);}
            Vector2 focus=MapPosition(new Vector2(observer.focus.x,observer.focus.z),rect);
            Line(focus-Vector2.right*6,focus+Vector2.right*6,Color.white);Line(focus-Vector2.up*6,focus+Vector2.up*6,Color.white);
            if(GUI.enabled&&Event.current.type==EventType.MouseDown&&Event.current.button==0&&rect.Contains(Event.current.mousePosition)){
                Vector2 point=MapWorld(Event.current.mousePosition,rect);follow=false;observer.following=false;observer.focus=new Vector3(point.x,0,point.y);zoom=Mathf.Clamp(zoom,12,60);observer.zoom=zoom;Event.current.Use();
            }
        }
        void DrawIntent(float scale)
        {
            var c=simulation.Find(selectedId);if(c==null)return;
            Vector3 center=new Vector3(c.position.x,Mathf.Max(simulation.GroundHeight(c.position),0)+.08f,c.position.y);
            if(showSense){Vector2 previous=default;bool valid=false;float radius=simulation.DetectionRange(c);
                for(int i=0;i<=80;i++){
                    float angle=i*Mathf.PI*2/80;var p=c.position+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
                    float height=c.genome.WingCount>0?c.bodyHeight:Mathf.Max(0,simulation.GroundHeight(p))+.1f;bool visible=Project(new Vector3(p.x,height,p.y),scale,out var screen);
                    if(visible&&valid)Line(previous,screen,new Color(.55f,.83f,.83f,.45f));previous=screen;valid=visible;
                }
            }
            if(showIntent){
                var route=c.navigation;bool routed=!c.flightRequested&&route!=null&&route.Matches(c)&&route.status==RouteStatus.Following;
                Vector2 start=c.position;int segments=routed?route.count-route.cursor:1;
                for(int segment=0;segment<segments;segment++){
                    Vector2 end=routed?route.points[route.cursor+segment]:c.goal;Vector2 previous=default;bool valid=false;
                    int samples=Mathf.Clamp(Mathf.CeilToInt((end-start).magnitude*2),2,48);
                    for(int i=0;i<=samples;i++){
                        var point=Vector2.Lerp(start,end,i/(float)samples);float height=c.flightRequested?Mathf.Lerp(c.bodyHeight,c.goalHeight,i/(float)samples):Mathf.Max(0,simulation.GroundHeight(point))+.15f;
                        bool visible=Project(new Vector3(point.x,height,point.y),scale,out var screen);if(visible&&valid&&i%2==0)Line(previous,screen,Amber,2);previous=screen;valid=visible;
                    }
                    start=end;
                }
            }
            if(Project(new Vector3(c.position.x,c.bodyHeight+c.genome.size+ .35f,c.position.y),scale,out var labelPoint)){
                Rect badge=new Rect(labelPoint.x-80,labelPoint.y-38,160,31);Panel(badge,new Color(.02f,.05f,.06f,.84f));
                GUI.Label(new Rect(badge.x+8,badge.y+3,145,25),$"#{c.id}  ·  {(c.feeding=="未进食"?c.action:c.feeding)}",small);
                float fraction=Mathf.Clamp01(c.energy/Simulation.CapacityForGenome(c.genome));Panel(new Rect(badge.x,badge.yMax,160*fraction,3),fraction<.25f?Amber:Mint);
            }
        }
        public void CompareMorphology()
        {
            var candidates=new List<Creature>(simulation.state.creatures);
            candidates.Sort((a,b)=>{
                int plan=BodyPlan.Expressed(b.genome).CompareTo(BodyPlan.Expressed(a.genome));if(plan!=0)return plan;
                int wing=b.genome.WingCount.CompareTo(a.genome.WingCount);if(wing!=0)return wing;
                int limbs=b.genome.LimbCount.CompareTo(a.genome.LimbCount);if(limbs!=0)return limbs;
                float reachA=0,reachB=0;foreach(var leg in a.genome.appendages)reachA=Mathf.Max(reachA,leg.length/a.genome.size);foreach(var leg in b.genome.appendages)reachB=Mathf.Max(reachB,leg.length/b.genome.size);
                int reach=reachB.CompareTo(reachA);return reach!=0?reach:a.id.CompareTo(b.id);
            });
            if(candidates.Count==0)return;
            var chosen=candidates[morphologyCursor++%candidates.Count];SearchAndLock(chosen.id.ToString());
            float span=chosen.genome.size*Mathf.Max(chosen.genome.width,chosen.genome.length);foreach(var leg in chosen.genome.appendages)span=Mathf.Max(span,chosen.genome.size*chosen.genome.width+leg.length);
            foreach(var wing in chosen.genome.wings)span=Mathf.Max(span,wing.span+chosen.genome.size*chosen.genome.width);zoom=Mathf.Max(1.3f,span*2.8f);observer.zoom=zoom;observer.yaw=chosen.rotation.eulerAngles.y+95;observer.pitch=28;status=$"形态比较 #{chosen.id} · {chosen.genome.LimbCount} 条足 / {chosen.genome.WingCount} 片翼（非适应度排名）";
        }
        static string ClockTime(double seconds){long total=(long)seconds;return $"{total/3600:00}:{total/60%60:00}:{total%60:00}";}
        void DrawDashboard(float scale,float width,float height,float left,float rightX)
        {
            Panel(new Rect(0,0,left,height),Ink);Panel(new Rect(rightX,0,width-rightX,height),Ink);
            Panel(new Rect(left,0,rightX-left,64),new Color(.025f,.045f,.055f,.91f));
            Panel(new Rect(left,0,1,height),new Color(.17f,.29f,.29f));Panel(new Rect(rightX,0,1,height),new Color(.17f,.29f,.29f));
            float x=20,y=22,w=left-40;var state=simulation.state;
            Text(x,ref y,w,"EVOLAB",title,40);Text(x,ref y,w,state.terrainVersion==0?"连续生态 · 经典地图":"连续生态 · 河谷地图",muted,32);
            Text(x,ref y,w,ClockTime(state.time)+(paused?" · 已暂停":""),accent,24);
            Text(x,ref y,w,(simulationSpeed>=32?"最快":"目标 "+simulationSpeed+"×")+" · 实际 "+(paused?"0.0":actualSimulationRate.ToString("F1"))+"×",accent,24);
            Text(x,ref y,w,$"{state.creatures.Count} 存活     {state.highestGeneration} 代",title,38);
            Text(x,ref y,w,$"出生 {state.births}   死亡 {state.deaths}   捕获 {state.predationDeaths}",muted,28);
            int limbed=0,shaped=0,winged=0;foreach(var animal in state.creatures){if(animal.genome.LimbCount>0)limbed++;if(animal.genome.WingCount>0)winged++;if(BodyPlan.Expressed(animal.genome))shaped++;}
            Text(x,ref y,w,$"肢 {limbed} · 轮廓 {shaped} · 翼 {winged}",accent,25);
            Text(x,ref y,w,state.creatures.Count>=simulation.PopulationLimit?"计算容量已满 · 新出生暂缓":"局部资源有限 · 个体持续竞争",muted,40);
            if(Button(x,ref y,w,paused?"继续演化":"暂停 · 观察"))paused=!paused;
            for(int i=0;i<4;i++){float speed=i==0?1:i==1?4:i==2?16:64;if(GUI.Button(new Rect(x+i*w/4,y,w/4-4,32),(simulationSpeed==speed?"● ":"")+(i==3?"最快":speed+"×"),button))simulationSpeed=speed;}y+=46;
            // Handle submission before TextField consumes Return as a text-edit event.
            if(GUI.enabled&&Event.current.type==EventType.KeyDown&&(Event.current.keyCode==KeyCode.Return||Event.current.keyCode==KeyCode.KeypadEnter)&&GUI.GetNameOfFocusedControl()=="id-search"){SearchAndLock(idQuery);Event.current.Use();}
            GUI.SetNextControlName("id-search");idQuery=GUI.TextField(new Rect(x,y,w*.62f,32),idQuery,12,input);searchHasFocus=GUI.GetNameOfFocusedControl()=="id-search";
            if(idQuery.Length==0)GUI.Label(new Rect(x+8,y+4,w*.6f,25),"输入编号",muted);
            if(GUI.Button(new Rect(x+w*.65f,y,w*.35f,32),"定位",button))SearchAndLock(idQuery);
            y+=40;
            if(Button(x,ref y,w,follow?"解除跟随 · 留在附近":"跟随选中生物")){if(follow)ReleaseFollow();else SearchAndLock(selectedId.ToString());}
            if(Button(x,ref y,w,"逐个比较形态"))CompareMorphology();
            if(Button(x,ref y,w,"世界全景"))WorldOverview();
            y+=8;if(GUI.Button(new Rect(x,y,w,28),mapResources?"草储量热图 · 切回地形":"岛屿地图 · 查看草储量",button))mapResources=!mapResources;y+=29;
            float mapSize=Mathf.Min(w,185);DrawMinimap(new Rect(x+(w-mapSize)/2,y,mapSize,mapSize));y+=mapSize+5;
            Text(x,ref y,w,"绿：生物   橙：选中   十字：镜头",muted,25);
            if(GUI.Button(new Rect(x,y,w*.48f,28),(showDeaths?"":"● ")+"最近出生",button))showDeaths=false;
            if(GUI.Button(new Rect(x+w*.52f,y,w*.48f,28),(showDeaths?"● ":"")+"近期死亡",button))showDeaths=true;y+=34;
            float historyHeight=Mathf.Max(50,height-y-166);
            int eventCount=showDeaths?state.recentDeaths?.Count??0:state.recentBirths.Count;
            agentScroll=GUI.BeginScrollView(new Rect(x,y,w,historyHeight),agentScroll,new Rect(0,0,w-20,Mathf.Max(historyHeight,eventCount*29)));
            for(int i=0;i<eventCount;i++){
                if(showDeaths){var d=state.recentDeaths[eventCount-1-i];if(GUI.Button(new Rect(0,i*29,w-24,28),$"#{d.id} · {d.cause}",small))SearchAndLock(d.id.ToString());}
                else{var b=state.recentBirths[eventCount-1-i];if(GUI.Button(new Rect(0,i*29,w-24,28),$"#{b.id} · {b.change}",small))SearchAndLock(b.id.ToString());}
            }GUI.EndScrollView();y+=historyHeight+10;
            if(GUI.Button(new Rect(x,y,w*.48f,32),"保存世界",button))Save();if(GUI.Button(new Rect(x+w*.52f,y,w*.48f,32),"读取存档",button))Load();y+=39;
            bool couldReset=GUI.enabled;GUI.enabled=couldReset&&!SavePending;if(Button(x,ref y,w,"创建独立新世界"))confirmReset=true;GUI.enabled=couldReset;
            Text(x,ref y,w,status,muted,48);
            GUI.Label(new Rect(left+20,19,rightX-left-395,28),"中键平移 / 右键环绕 / 滚轮缩放",muted);
            if(GUI.Button(new Rect(rightX-344,16,70,32),"帮助 H",button))helpOpen=true;
            GUI.Label(new Rect(rightX-263,19,110,25),$"平移 {observer.panSensitivity:F1}×",muted);
            float sensitivity=GUI.HorizontalSlider(new Rect(rightX-151,26,130,20),observer.panSensitivity,.15f,4);
            if(Mathf.Abs(sensitivity-observer.panSensitivity)>.005f){observer.panSensitivity=sensitivity;PlayerPrefs.SetFloat("ecology.panSensitivity.v2",sensitivity);}
            float bottom=height-43;
            Panel(new Rect(left,bottom-9,rightX-left,52),new Color(.025f,.045f,.055f,.86f));
            if(GUI.Button(new Rect(left+14,bottom,150,30),(showIntent?"● ":"○ ")+"行动目标",button))showIntent=!showIntent;
            if(GUI.Button(new Rect(left+174,bottom,150,30),(showSense?"● ":"○ ")+"感知半径",button))showSense=!showSense;
            if(GUI.Button(new Rect(left+334,bottom,150,30),"遗传轮廓预览",button))OpenBodyPreview();
            if(GUI.Button(new Rect(left+494,bottom,150,30),"飞行试验场",button))OpenFlightLab();
            if(GUI.Button(new Rect(left+654,bottom,125,30),showEcologyReport?"返回个体":"生态报告",button))showEcologyReport=!showEcologyReport;
            DrawIntent(scale);DrawLifeEvents(scale);
        }
    }
}
