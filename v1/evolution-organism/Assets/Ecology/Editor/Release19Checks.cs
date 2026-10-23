using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
namespace Ecology.Editor
{
    public static class Release19Checks
    {
        static void Check(bool value,string message){if(!value)throw new Exception(message);}
        static object Call(Simulation sim,string name,params object[] args)=>typeof(Simulation).GetMethod(name,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(sim,args);
        static Creature Animal()=>new Creature{genome=new Genome{size=.3f,muscle=1,metabolism=.8f,speed=1,sense=5,caution=1},energy=4,position=new Vector2(-6,0),goal=new Vector2(6,0),travelMemory=new TraversalMemory()};
        public static float Barrier(Vector2 p)=>Mathf.Abs(p.x)<2&&Mathf.Abs(p.y)<12?-.5f:2;
        public static void WalkFixture(Creature c,GroundNavigator nav)
        {
            c.travelMemory.Observe(c,nav,true);
            foreach(var end in new[]{new Vector2(-6,-16),new Vector2(6,-16),new Vector2(6,0)}){
                Vector2 start=c.position;int ticks=Mathf.CeilToInt((end-start).magnitude);
                for(int i=1;i<=ticks;i++){var p=Vector2.Lerp(start,end,i/(float)ticks);c.distance+=(p-c.position).magnitude;c.position=p;c.age+=2.1f;c.travelMemory.Observe(c,nav,true);}
            }
        }
        static void Plan(GroundNavigator nav,Creature c)
        {
            var list=new List<Creature>{c};for(int i=0;i<100;i++){
                nav.Update(list);Check(nav.lastStepExpansions<=GroundNavigator.NodeBudgetPerStep&&nav.lastTravelVisits<=TraversalMemory.Capacity,"Shared navigation budget exceeded");
                if(c.navigation.status!=RouteStatus.Waiting&&c.navigation.status!=RouteStatus.Planning)break;
            }
        }
        public static object Rules()
        {
            Directory.CreateDirectory("Validation/development-v19");var c=Animal();bool guarded=false;float farthestQuery=0;
            float Height(Vector2 p){if(guarded){float d=(p-c.position).magnitude;farthestQuery=Mathf.Max(farthestQuery,d);Check(d<=5.6f,"Remembered routing reads terrain beyond local perception");}return Barrier(p);}
            var nav=new GroundNavigator(Height);WalkFixture(c,nav);Check(c.travelMemory.LinkCount>10,"Traversed detour did not form a graph");
            c.position=new Vector2(-6,0);c.travelMemory.last=-1;guarded=true;Plan(nav,c);
            Check(c.navigation.status==RouteStatus.Following&&c.navigation.usingMemory&&c.navigation.points[0].y<-.1f,"Long detour fails to start by moving away from the destination");
            float remembered= c.navigation.rememberedLength;int hops=c.navigation.rememberedHops;var list=new List<Creature>{c};int steps=0;
            while((c.goal-c.position).magnitude>.15f&&steps++<1000){
                nav.Update(list);var target=Simulation.SteeringTarget(c);var next=Vector2.MoveTowards(c.position,target,.2f);
                Check(Barrier(next)>.25f,"Remembered path enters water");c.distance+=(next-c.position).magnitude;c.position=next;c.age+=.5f;
            }
            Check((c.goal-c.position).magnitude<.15f,"Repeated local planning cannot finish the remembered multi-horizon journey");
            var memory=c.travelMemory;memory.Validate();var copied=memory.Copy();var n=copied.nodes[0];n.point+=Vector2.one;copied.nodes[0]=n;Check(copied.nodes[0].point!=memory.nodes[0].point,"Snapshots share travel landmarks");
            memory.Block(0,1,c.bodyRevision);Check(memory.Blocked(0,1,c.bodyRevision)&&!memory.Blocked(0,1,c.bodyRevision+1),"Old body restrictions never expire on growth");
            var cap=Animal();var flat=new GroundNavigator(_=>2);cap.position=Vector2.zero;cap.travelMemory.Observe(cap,flat,true);
            for(int i=1;i<=200;i++){cap.position=Vector2.right*i*2;cap.distance=i*2;cap.age+=3;cap.travelMemory.Observe(cap,flat,true);cap.travelMemory.Validate();}
            Check(cap.travelMemory.nodes.Count==TraversalMemory.Capacity,"Personal route memory is unbounded");
            var flying=Animal();flying.travelMemory.Observe(flying,flat,true);flying.travelMemory.Observe(flying,flat,false);flying.position+=Vector2.right*2;flying.distance+=2;flying.age+=3;flying.travelMemory.Observe(flying,flat,true);Check(flying.travelMemory.LinkCount==0,"Flight writes a ground shortcut");
            var teleported=Animal();teleported.travelMemory.Observe(teleported,flat,true);teleported.position+=Vector2.right*3;teleported.age+=3;teleported.travelMemory.Observe(teleported,flat,true);Check(teleported.travelMemory.LinkCount==0,"Untraversed displacement creates experience");
            var sim=new Simulation(20261021,TerrainGeometry.CurrentVersion);var a=sim.state.creatures[0];a.travelMemory=cap.travelMemory.Copy();
            var resumed=new Simulation(WorldSave.Decode(WorldSave.Encode(sim.state.Snapshot())));Check(resumed.state.creatures[0].travelMemory.nodes.Count==64&&resumed.state.creatures[0].travelMemory.LinkCount==a.travelMemory.LinkCount,"Save loses high-bit graph links");
            var child=(Creature)Call(sim,"NewCreature",a.genome.Copy(),a.position,1f,a.id,sim.state.creatures[1].id,2);Check(child.travelMemory==null&&child.memoryCount==0,"Offspring inherits parental learned paths");
            int cell=VegetationField.Index(a.position);var quote=sim.QuoteFood(a,cell,FoodKind.Grass);Check(quote.accessible,"Food plan fixture has no grass");quote=sim.ScoreFood(a,quote);Check(quote.accessible,"Food plan fixture cannot pay for grass");Call(sim,"KeepFoodPlan",a,quote);
            int slot=a.foodPlanSlot;var planned=sim.PlannedFood(a);Check(planned.accessible&&planned.grassSlot==slot,"Plan changes its selected grass patch");
            for(int i=0;i<10;i++)sim.PlannedFood(a);Check(a.foodPlanSlot==slot,"Repeated evaluation retargets grazing");
            var patch=LocalGrass.Get(sim.state,cell);double removed=patch.stock[slot];patch.stock[slot]=0;sim.state.grass[cell]-=removed;sim.state.spentEnergy+=removed;
            Check(!sim.PlannedFood(a).accessible,"Consumed grass patch remains an active destination");
            var invalid=a.Snapshot();invalid.foodPlanPoint.x=float.NaN;bool rejected=false;try{Simulation.ValidateFoodPlan(invalid);}catch(ArgumentException){rejected=true;}Check(rejected,"Nonfinite saved food destination is accepted");
            // Remembered food remains stale until seen again, including when remote stock changes.
            var remote=sim.state.creatures[1];int remoteCell=VegetationField.Index(remote.position);var food=sim.QuoteFood(remote,remoteCell,FoodKind.Grass);ExperienceMemory.Food(remote,food);Call(sim,"KeepFoodPlan",remote,food);remote.position+=Vector2.right*30;sim.state.injectedEnergy+=100-remote.energy;remote.energy=100;
            var old=sim.PlannedFood(remote);var rp=LocalGrass.Get(sim.state,remoteCell);double raw=rp.stock[food.grassSlot];rp.stock[food.grassSlot]=0;sim.state.grass[remoteCell]-=raw;sim.state.spentEnergy+=raw;var after=sim.PlannedFood(remote);Check(old.accessible==after.accessible&&old.stock==after.stock,"Plan reads live remote food outside perception");sim.AssertInvariants();
            var failureWorld=new Simulation(20261021,TerrainGeometry.CurrentVersion);var stuck=failureWorld.state.creatures[0];var origin=stuck.position;stuck.age=100;stuck.goal=origin+Vector2.right*20;stuck.travelGoal=origin+Vector2.right*2;stuck.travelOrigin=origin;stuck.travelCheckAt=99;
            stuck.travelMemory=new TraversalMemory{nextObservationAt=200,last=0,nodes=new List<TravelLandmark>{new TravelLandmark{point=origin,links=2},new TravelLandmark{point=stuck.travelGoal,links=1}}};
            stuck.navigation=new GroundRoute{goal=stuck.goal,revision=stuck.bodyRevision,status=RouteStatus.Following,count=1,usingMemory=true,memoryFrom=0,memoryTo=1};stuck.navigation.points[0]=stuck.travelGoal;Vector2 localFailure=stuck.travelGoal,remoteGoal=stuck.goal;
            Call(failureWorld,"MonitorTravel",stuck);Check(stuck.travelMemory.Blocked(0,1,stuck.bodyRevision)&&ExperienceMemory.RouteBlocked(stuck,localFailure)&&!ExperienceMemory.RouteBlocked(stuck,remoteGoal),"One stuck local leg incorrectly condemns a remote destination");
            long allocated=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<1000;i++)cap.travelMemory.Familiarity(Vector2.one,cap.age);allocated=GC.GetAllocatedBytesForCurrentThread()-allocated;Check(allocated==0,"Exploration memory queries allocate");
            var report=new{passed=true,multiHorizonDetour=true,rememberedLength=remembered,rememberedHops=hops,journeySteps=steps,farthestTerrainQuery=farthestQuery,noRemoteTerrainKnowledge=true,groundTravelOnly=true,noInheritedExperience=true,capacity=TraversalMemory.Capacity,saveRoundtrip=true,exactGrassSlot=true,emptyPatchInvalidatesPlan=true,noRemoteFoodRefresh=true,localFailureDoesNotInvalidateRemoteGoal=true,invalidFoodPlanRejected=true,hotFamiliarityBytes=allocated};
            File.WriteAllText("Validation/development-v19/rules.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
        }
        public static object Regression(){Rules();Release18Checks.Regression();File.WriteAllText("Validation/development-v19/regression.json","{\"passed\":true,\"includesV18AndV17\":true}");return new{passed=true};}
        public static void BuildValidated(){Regression();DemoTools.Build();}
        public static string ScheduleValidation(bool build=false)
        {
            File.WriteAllText("Validation/development-v19/validation-job.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{running=true,buildRequested=build}));
            EditorApplication.delayCall+=()=>{
                try{Regression();if(build)DemoTools.Build();File.WriteAllText("Validation/development-v19/validation-job.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{passed=true,built=build}));}
                catch(Exception e){File.WriteAllText("Validation/development-v19/validation-job.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{passed=false,error=e.ToString()}));Debug.LogException(e);}
            };return "Scheduled on editor main thread";
        }
    }
}
