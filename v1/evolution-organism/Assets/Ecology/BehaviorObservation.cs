using UnityEngine;
namespace Ecology
{
    public partial class EcologyDemo
    {
        void DrawBehavior(Creature c)
        {
            propertyScroll=GUILayout.BeginScrollView(propertyScroll);
            GUILayout.Label("此刻的决定",accent);GUILayout.Label(ObservationReadout.Reason(simulation,c),small);
            Row("行动",c.action??"观察中");Row("实际运动",c.motion);Row("目标距离",$"{(c.goal-c.position).magnitude:F2} m");
            Row("地面路线",c.navigation?.Description??"尚未规划");
            if(c.navigation?.usingMemory==true)Row("记忆路线估计",$"{c.navigation.rememberedLength:F1} m / {c.navigation.rememberedHops} 段");
            GUILayout.Space(12);GUILayout.Label("觅食计划",accent);
            if(c.foodPlanCell>=0&&c.foodPlanUntil>c.age){
                Row("食物",Simulation.FoodName((FoodKind)c.foodPlanKind));
                Row("地块 / 草斑",c.foodPlanKind==0?$"{c.foodPlanCell} / {c.foodPlanSlot}":c.foodPlanCell.ToString());
                Row("预计旅途支出",$"{c.foodTravelCost:F3}");Row("净收益 / 秒",$"{c.foodScore:F4}");
                Row("计划剩余",$"{Mathf.Max(0,c.foodPlanUntil-c.age):F1} 秒");
                GUILayout.Label("约3秒重评食物收益；草斑吃空、路线失败或储能不足时提前放弃。危险与求偶继续优先处理。",muted);
            }else GUILayout.Label("当前没有有效植物计划。探索、追捕、分散或求偶可能占用行动。",muted);
            GUILayout.Space(12);GUILayout.Label("亲身走过的世界",accent);
            var memory=c.travelMemory;
            Row("地标 / 已走连线",$"{memory?.nodes.Count??0} / {memory?.LinkCount??0}");
            Row("食物 / 危险记忆",$"{ExperienceMemory.Count(c,ExperienceKind.Food)} / {ExperienceMemory.Count(c,ExperienceKind.Danger)}");
            Rect rect=GUILayoutUtility.GetRect(100,205,GUILayout.ExpandWidth(true));DrawPersonalMap(c,rect);
            GUILayout.Label("蓝线：亲身通过且复核的地面连接\n绿色：自己   橙色：当前目标\n空白区域尚未形成路线记忆。地标最多64个，幼体从空白经验开始。",muted);
            GUILayout.EndScrollView();
        }
        void DrawPersonalMap(Creature c,Rect rect)
        {
            Panel(rect,new Color(.055f,.11f,.13f));var atlas=c.travelMemory;
            Vector2 min=c.position,max=c.position;
            if(atlas!=null)foreach(var n in atlas.nodes){min=Vector2.Min(min,n.point);max=Vector2.Max(max,n.point);}
            min=Vector2.Min(min,c.goal);max=Vector2.Max(max,c.goal);
            var center=(min+max)*.5f;float extent=Mathf.Max(8,Mathf.Max(max.x-min.x,(max.y-min.y)*rect.width/rect.height))*1.2f;
            float factor=rect.width/extent;
            Vector2 At(Vector2 p)=>new Vector2(rect.width*.5f+(p.x-center.x)*factor,rect.height*.5f-(p.y-center.y)*factor);
            GUI.BeginGroup(rect);
            if(atlas!=null)for(int i=0;i<atlas.nodes.Count;i++){
                for(int j=i+1;j<atlas.nodes.Count;j++)if(atlas.Linked(i,j))PersonalMapLine(At(atlas.nodes[i].point),At(atlas.nodes[j].point),atlas.Blocked(i,j,c.bodyRevision)?new Color(.3f,.34f,.35f):new Color(.36f,.66f,.83f));
                var p=At(atlas.nodes[i].point);Panel(new Rect(p.x-2,p.y-2,4,4),new Color(.58f,.77f,.84f));
            }
            var self=At(c.position);Panel(new Rect(self.x-3,self.y-3,6,6),Mint);
            var goal=At(c.goal);PersonalMapLine(goal-Vector2.one*4,goal+Vector2.one*4,Amber);PersonalMapLine(goal+new Vector2(-4,4),goal+new Vector2(4,-4),Amber);
            GUI.Label(new Rect(8,rect.height-26,rect.width-16,25),$"视图宽度 {extent:F0} m · 非全知地图",small);GUI.EndGroup();
        }
        void PersonalMapLine(Vector2 from,Vector2 to,Color color)
        {
            // Axis-aligned stamps obey nested IMGUI group/scroll clipping.
            // Rotating GUI.matrix inside these groups rotates their clip space too.
            int steps=Mathf.Max(1,Mathf.CeilToInt((to-from).magnitude/1.5f));
            for(int i=0;i<=steps;i++){var p=Vector2.Lerp(from,to,i/(float)steps);Panel(new Rect(p.x-1,p.y-1,2,2),color);}
        }
    }
}
