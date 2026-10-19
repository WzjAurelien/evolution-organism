using System;
using System.IO;
using System.Reflection;
using UnityEngine;
namespace Ecology.Editor
{
    public static class LifecycleChecks
    {
        static void Check(bool yes,string message){if(!yes)throw new Exception(message);}
        static object Call(Simulation s,string method,params object[] args)=>typeof(Simulation).GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(s,args);
        static Vector2 Meadow(){for(int i=0;i<VegetationField.Count;i++){var p=ResourcePatch.At(i,20261013);if(p.grass>6&&p.slope<.03f)return VegetationField.Center(i);}throw new Exception("Meadow absent");}
        static Creature Add(Simulation s,Vector2 point)
        {
            var g=new Genome{size=.3f,speed=1,sense=6,muscle=.6f,metabolism=.7f};
            var c=new Creature{id=s.state.nextId++,generation=1,genome=g,terrain=s.Terrain,position=point,goal=point,age=120,energy=Simulation.CapacityForGenome(g)*.95f,plantEaten=10};
            c.health=Simulation.MaxHealth(c);c.tissueEnergy=Simulation.TissueForGenome(g);s.state.injectedEnergy+=c.energy+c.tissueEnergy;s.state.creatures.Add(c);return c;
        }
        public static object Rules()
        {
            var memory=new Creature{age=10};var blocked=new Vector2(7,3);ExperienceMemory.FailedRoute(memory,blocked);ExperienceMemory.Danger(memory,Vector2.one,999);
            for(int i=0;i<100;i++)ExperienceMemory.Food(memory,new FoodQuote{cell=i,kind=FoodKind.Grass,grassSlot=i%16,stock=1,point=Vector2.right*i,efficiency=.8f,rawRate=.1f});
            Check(ExperienceMemory.RouteBlocked(memory,blocked)&&ExperienceMemory.Count(memory,ExperienceKind.Danger)==1,"Food observations erase recent risk or failed-route memory");
            Check(memory.memoryCount<=16&&ExperienceMemory.Count(memory,ExperienceKind.Food)<=12,"Food exceeds bounded memory quota");memory.age+=91;ExperienceMemory.Prune(memory);Check(!ExperienceMemory.RouteBlocked(memory,blocked),"Protected route failures never expire");
            var s=FlightExamples.World();var c=Add(s,Meadow());var adult=c.genome.Copy();adult.size=.42f;c.matureGenome=adult;c.growthScale=.82f;c.genome=Simulation.DevelopedGenome(adult,.82f);s.state.injectedEnergy+=Simulation.TissueForGenome(c.genome)-c.tissueEnergy;c.tissueEnergy=Simulation.TissueForGenome(c.genome);
            double full=Simulation.TissueForGenome(Simulation.DevelopedGenome(adult,.84f))-c.tissueEnergy;float reserve=Simulation.CapacityForGenome(c.genome)*.35f,energy=reserve+(float)(full*1.2*.5);s.state.injectedEnergy+=energy-c.energy;c.energy=energy;double error=s.EnergyError();Call(s,"AdvanceGrowth",c);
            Check(c.growthScale>.82f&&c.growthScale<.84f&&c.energy>=reserve-.00001f,"Partially affordable growth still stalls or spends its survival reserve");Check(Math.Abs(s.EnergyError()-error)<.00001,"Partial development creates energy");s.AssertInvariants();
            var family=FlightExamples.World();var p=Meadow();var a=Add(family,p);var b=Add(family,p+Vector2.right*.5f);var third=Add(family,p+Vector2.up*.5f);family.lineOfSight=(x,y)=>true;
            Check((bool)Call(family,"TryMateBehavior",a)&&a.mateTarget==b.id&&b.mateTarget==a.id,"Mating does not reserve a reciprocal pair");Call(family,"TryMateBehavior",third);Check(a.mateTarget==b.id&&b.mateTarget==a.id&&third.mateTarget==0,"Third animal steals an accepted pair");
            a.energy=Simulation.CapacityForGenome(a.genome)*.2f;Call(family,"TryMateBehavior",a);Check(a.mateTarget==0&&b.mateTarget==0,"Unready partner leaves a stale reservation");
            var solo=FlightExamples.World();var lone=Add(solo,p);var hidden=Add(solo,p+Vector2.right*.5f);solo.lineOfSight=(x,y)=>false;
            Check((bool)Call(solo,"TryMateBehavior",lone)&&lone.mateTarget==0&&hidden.mateTarget==0&&lone.action=="寻找同伴","Unseen mate is tracked or well-fed adult never explores");
            var goal=lone.goal;lone.age+=.7f;Call(solo,"TryMateBehavior",lone);Check(lone.goal==goal,"Mate search replans every decision and cannot make progress");
            lone.age=lone.mateSearchUntil+1;lone.energy=Simulation.CapacityForGenome(lone.genome)*.75f;lone.nextMateSearchAt=0;Check(!(bool)Call(solo,"TryMateBehavior",lone),"Low reserves still trigger exploration");
            s.state.recentDeaths.Add(new DeathRecord{id=5,cause="fixture"});s.state.populationHistory.Add(s.PopulationNow());var snapshot=s.state.Snapshot();snapshot.recentDeaths[0].cause="changed";snapshot.populationHistory[0].alive=999;snapshot.recentDeaths.Clear();
            Check(s.state.recentDeaths.Count==1&&s.state.recentDeaths[0].cause=="fixture"&&s.state.populationHistory[0].alive==1,"Background snapshot shares death or population history");
            for(int i=0;i<200;i++){s.state.time+=30;Call(s,"RecordPopulation");}Check(s.state.populationHistory.Count==128,"Population trend grows without a bound");
            var saved=new Simulation(JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(s.state)));Check(saved.state.populationHistory.Count==128&&saved.state.recentDeaths[0].cause=="fixture","History lost on save resume");saved.AssertInvariants();
            var report=new{passed=true,foodCannotEraseWarnings=true,foodCapacity=12,partialGrowthScale=c.growthScale,survivalReserveProtected=true,reciprocalPair=true,noUnseenMateTracking=true,stableSearchGoal=true,lowReserveSearchDisabled=true,deathAndTrendSnapshotIsolated=true,historyCapacity=128,energyError=s.EnergyError()};
            File.WriteAllText("Validation/lifecycle-rules.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
        }
    }
}
