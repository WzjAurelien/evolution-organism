using System;
using System.Collections.Generic;
using UnityEngine;
namespace Ecology
{
    [Serializable] public class PopulationSample
    {
        public double time;public int alive,births,deaths,juveniles,ready,capacityLimited,paired,searching,signaling,investigating,energyLimited,recovering,limbed,winged;
        public float meanEnergy,meanSpeed;
        public bool phenotypeRecorded;public float meanSize,meanMass,meanLimbs;public int descendantAdults,descendantBreeders;
        public PopulationSample Copy()=>(PopulationSample)MemberwiseClone();
    }
    public partial class Simulation
    {
        public const int PopulationHistoryCapacity=128;
        public PopulationSample PopulationNow()
        {
            var p=new PopulationSample{time=state.time,alive=state.creatures.Count,births=state.births,deaths=state.deaths,phenotypeRecorded=true};
            foreach(var c in state.creatures){
                var status=ReproductionState(c,true);if(status==ReproductionStatus.Ready){p.ready++;if(state.creatures.Count>=PopulationLimit)p.capacityLimited++;}
                if(status==ReproductionStatus.Energy||status==ReproductionStatus.Food)p.energyLimited++;
                if(status==ReproductionStatus.Recovery)p.recovering++;
                if(c.matureGenome!=null&&c.growthScale<.999f)p.juveniles++;
                if(c.mateTarget>0||c.breedingPartner>0)p.paired++;
                if(c.action=="寻找同伴"||c.action=="循声寻伴")p.searching++;
                if(c.callUntil>state.time)p.signaling++;if(c.action=="循声探查")p.investigating++;
                if(c.genome.LimbCount>0)p.limbed++;if(c.genome.WingCount>0)p.winged++;
                p.meanEnergy+=c.energy/Mathf.Max(.001f,Capacity(c));p.meanSpeed+=c.actualSpeed;
                var genes=InheritedGenome(c);p.meanSize+=genes.size;p.meanMass+=c.totalMass;p.meanLimbs+=genes.LimbCount;
                if(c.mother>0){if(c.matureGenome==null||c.growthScale>=.999f)p.descendantAdults++;if(c.children>0)p.descendantBreeders++;}
            }
            if(p.alive>0){p.meanEnergy/=p.alive;p.meanSpeed/=p.alive;p.meanSize/=p.alive;p.meanMass/=p.alive;p.meanLimbs/=p.alive;}return p;
        }
        void RecordPopulation()
        {
            if(state.populationHistory==null)state.populationHistory=new List<PopulationSample>();
            var history=state.populationHistory;if(history.Count>0&&state.time-history[history.Count-1].time<30)return;
            history.Add(PopulationNow());if(history.Count>PopulationHistoryCapacity)history.RemoveAt(0);
        }
    }
    public partial class EcologyDemo
    {
        static readonly int[] PopulationCapacities={72,128,192,256};
        bool showEcologyReport;Vector2 ecologyReportScroll;Simulation reportWorld;PopulationSample reportNow;float reportRefresh;
        TraitCohort[] reportCohorts;
        Texture2D populationChart;Color32[] populationChartPixels;Simulation chartWorld;int chartSamples;double chartLastTime;
        void ReportRow(string name,string value)
        {GUILayout.BeginHorizontal();GUILayout.Label(name,muted,GUILayout.Width(160));GUILayout.Label(value,label);GUILayout.EndHorizontal();}
        void PopulationChart(List<PopulationSample> history,Rect rect)
        {
            // Rasterize in local coordinates. Rotating GUI.matrix within a clipped
            // scroll view corrupts the clipping of steep line segments on macOS.
            const int width=320,height=110;
            double newest=history[history.Count-1].time;
            if(!populationChart||chartWorld!=simulation||chartSamples!=history.Count||chartLastTime!=newest){
                if(!populationChart){populationChart=new Texture2D(width,height,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};populationChartPixels=new Color32[width*height];}
                Array.Clear(populationChartPixels,0,populationChartPixels.Length);
                int maximum=1;foreach(var sample in history)maximum=Mathf.Max(maximum,sample.alive);
                double from=history[0].time,span=Math.Max(1,newest-from);int priorX=0,priorY=0;Color32 color=Mint;
                for(int i=0;i<history.Count;i++){
                    int x=Mathf.Clamp(Mathf.RoundToInt((float)((history[i].time-from)/span)*(width-1)),0,width-1);
                    int y=Mathf.Clamp(Mathf.RoundToInt(history[i].alive/(float)maximum*(height-10))+5,0,height-1);
                    if(i>0){int dx=x-priorX,dy=y-priorY,steps=Math.Max(1,Math.Max(Math.Abs(dx),Math.Abs(dy)));
                        for(int step=0;step<=steps;step++){int px=priorX+Mathf.RoundToInt(dx*step/(float)steps),py=priorY+Mathf.RoundToInt(dy*step/(float)steps);populationChartPixels[py*width+px]=color;if(py+1<height)populationChartPixels[(py+1)*width+px]=color;}}
                    priorX=x;priorY=y;
                }
                populationChart.SetPixels32(populationChartPixels);populationChart.Apply(false);chartWorld=simulation;chartSamples=history.Count;chartLastTime=newest;
            }
            GUI.DrawTexture(rect,populationChart);
        }
        public void OpenEcologyReport(){showEcologyReport=true;}
        void DrawEcologyReport()
        {
            if(reportWorld!=simulation||reportNow==null||Time.unscaledTime>=reportRefresh){reportWorld=simulation;reportNow=simulation.PopulationNow();reportCohorts=EvolutionEvidence.Cohorts(simulation.state);reportRefresh=Time.unscaledTime+1;}
            var p=reportNow;var s=simulation.state;
            GUILayout.Label("生态报告",title);GUILayout.Label(p.alive==0?"种群已灭绝 · 记录保留":"生存、发育与繁殖",accent);GUILayout.Space(12);
            ecologyReportScroll=GUILayout.BeginScrollView(ecologyReportScroll);
            ReportRow("当前存活 / 幼体",$"{p.alive} / {p.juveniles}");ReportRow("具备繁殖条件",p.ready.ToString());
            ReportRow("活体计算上限",$"{p.alive} / {simulation.PopulationLimit}");ReportRow("容量拦截繁殖",p.capacityLimited.ToString());
            GUILayout.BeginHorizontal();foreach(int limit in PopulationCapacities)if(GUILayout.Button(limit.ToString()+(limit>128?" 试验":""),button))simulation.SetPopulationLimit(limit);GUILayout.EndHorizontal();
            GUILayout.Label("所有活体保留完整物理；容量越大，实际时间倍率可能越低。下调不删除已有生物。",muted);
            ReportRow("资源环境",s.resourceRevision>0?"新草甸":"历史资源");
            if(p.capacityLimited>0)GUILayout.Label("出生等待空位，时间仍会推进。",muted);
            ReportRow("配对中 / 寻伴",$"{p.paired} / {p.searching}");ReportRow("能量或新食物不足",p.energyLimited.ToString());ReportRow("繁殖恢复中",p.recovering.ToString());
            ReportRow("发声 / 循声探查",$"{p.signaling} / {p.investigating}");
            ReportRow("平均能量储备",p.meanEnergy.ToString("P0"));ReportRow("平均移动速度",$"{p.meanSpeed:F3} m/s");ReportRow("有肢 / 有翼个体",$"{p.limbed} / {p.winged}");
            ReportRow("成年基因平均体型",$"{p.meanSize:F3} m");ReportRow("平均足数 / 质量",$"{p.meanLimbs:F2} / {p.meanMass:F3} kg");ReportRow("存活子代已成熟",p.descendantAdults.ToString());ReportRow("存活子代已繁殖",p.descendantBreeders.ToString());
            DrawEvolutionCohorts();
            GUILayout.Space(12);GUILayout.Label("种群记录",accent);
            var history=s.populationHistory;
            Rect chart=GUILayoutUtility.GetRect(10,110);Panel(chart,new Color(.04f,.09f,.10f));
            if(history!=null&&history.Count>1){
                double from=history[0].time,to=history[history.Count-1].time;
                if(Event.current.type==EventType.Repaint)PopulationChart(history,chart);
                GUILayout.Label($"最近 {(to-from)/60:F0} 模拟分钟 · 每30秒采样",muted);
                var first=history[0]; // Counts cover the same interval as the chart.
                ReportRow("样本期新增 / 死亡",$"{s.births-first.births} / {s.deaths-first.deaths}");
            }else GUILayout.Label("样本积累中；历史世界此前未记录趋势。",muted);
            GUILayout.Space(10);GUILayout.Label("最近生命结果",accent);
            int old=0,hungry=0,childless=0,immature=0;var deaths=s.recentDeaths;
            if(deaths!=null)foreach(var d in deaths){if(d.cause=="寿命结束")old++;if(d.cause=="能量耗尽")hungry++;if(d.children==0)childless++;if(d.capacity>0&&!d.adultReached)immature++;}
            ReportRow("记录数量",(deaths?.Count??0).ToString());ReportRow("寿命结束 / 饥饿",$"{old} / {hungry}");ReportRow("未留下后代",childless.ToString());ReportRow("记录到未成熟死亡",immature.ToString());
            if(deaths!=null)for(int i=deaths.Count-1;i>=Mathf.Max(0,deaths.Count-8);i--){var d=deaths[i];GUILayout.Label($"#{d.id} · {d.cause} · 后代 {d.children}",small);if(d.capacity>0)GUILayout.Label($"{(d.adultReached?"成体":"幼体")} · 足 {d.limbs} / 翼 {d.wings} · 结束时储能 {d.energy/d.capacity:P0}",muted);}
            GUILayout.Space(10);GUILayout.Label("数量增长或器官变多，不等于适应性更好。观察后代能否长大并继续繁殖。",muted);
            GUILayout.EndScrollView();
        }
        void DrawEvolutionCohorts()
        {
            GUILayout.Space(16);GUILayout.Label("出生构型与生命结果",accent);
            GUILayout.Label("按成年基因构型分组，只统计开始记录后出生的个体。幼体按成年蓝图分组；成体结果来自实际发育，仍存活的幼体尚未得到最终结果。",muted);
            foreach(var cohort in reportCohorts){
                GUILayout.Space(6);GUILayout.Label(cohort.name+" · "+cohort.born+" 只出生",small);
                if(cohort.born==0){GUILayout.Label("尚无连续记录样本",muted);continue;}
                ReportRow("存活 / 已死亡",$"{cohort.alive} / {cohort.dead}");ReportRow("曾成熟 / 曾繁殖",$"{cohort.adult} / {cohort.breeders}");ReportRow("后代成熟 / 再繁殖",$"{cohort.offspringMature} / {cohort.offspringBreed}");
                if(cohort.dead>0)ReportRow("死亡者曾成熟 / 繁殖",$"{cohort.completedMature} / {cohort.completedBreeders}（共{cohort.dead}）");
                if(cohort.measured>0){ReportRow("吸收 / 活动消耗",$"{cohort.assimilated:F2} / {cohort.energySpent:F2}");ReportRow("繁殖能量投入",$"{cohort.reproductiveInvestment:F2}");ReportRow("每米运动能耗",cohort.measuredDistance>.01?$"{cohort.movementWork/cohort.measuredDistance:F3} 能量/m":"移动样本不足");GUILayout.Label($"能量记录 {cohort.measured}/{cohort.born} 份；活着的幼体和未繁殖个体尚无最终结果。",muted);}
            }
            GUILayout.Label($"档案 {simulation.state.lifeRecords.Count}/{EvolutionEvidence.Capacity} · 已淘汰 {simulation.state.retiredLifeRecords} 份。同一后代分别计入双亲；分组样本年龄、数量与环境不同，不能直接当成因果排名。",muted);
        }
    }
}
