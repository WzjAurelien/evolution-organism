using System;
using System.Collections.Generic;
namespace Ecology
{
    // Optional experiment observer. No scores feed back into genes, food or reproduction.
    // Dead participants are summarized immediately; only live entries are retained.
    public sealed class SelectionAudit
    {
        [Serializable] public sealed class Cohort
        {
            public string name;public bool presentAtStart;public int enrolled,born,mature,breeders,dead,completedMature,completedBreeders,matureOffspring,breedingOffspring,alive,pendingMaturity,pendingBreeding;
            public double lifeSeconds,rawFood,assimilated,energySpent,movementWork,distance,reproductiveInvestment;
            public Cohort Copy()=>(Cohort)MemberwiseClone();
        }
        [Serializable] public sealed class Report
        {
            public double from,to;public int liveEntries,maxLiveEntries;public bool observational=true,offspringCountsAreParentLinks=true;public Cohort[] cohorts;
        }
        sealed class Entry
        {
            public int group,motherGroup=-1,fatherGroup=-1;public bool adult,bred;
            public double age,raw,food,cost,work,distance,investment;
        }
        readonly Dictionary<int,Entry> live=new Dictionary<int,Entry>();readonly Cohort[] groups=new Cohort[6];readonly double from;int highWater;
        static int Shape(Creature c){var g=Simulation.InheritedGenome(c);return g.WingCount>0?2:g.LimbCount>0?1:0;}
        public SelectionAudit(WorldState state)
        {
            from=state.time;for(int i=0;i<groups.Length;i++)groups[i]=new Cohort{name=new[]{"无附肢","有足无翼","有翼"}[i%3],presentAtStart=i<3};
            foreach(var c in state.creatures){var e=Enroll(c,Shape(c));Baseline(e,c);e.adult=c.matureGenome==null||c.growthScale>=.999f;e.bred=c.children>0;}
        }
        Entry Enroll(Creature c,int group){var e=new Entry{group=group};live.Add(c.id,e);groups[group].enrolled++;highWater=Math.Max(highWater,live.Count);return e;}
        static void Baseline(Entry e,Creature c){e.age=c.age;e.raw=c.rawConsumed;e.food=c.plantEaten+c.meatEaten;e.cost=c.energySpent;e.work=c.work;e.distance=c.distance;e.investment=c.reproductiveInvestment;}
        void Observe(Entry e,Creature c)
        {
            var g=groups[e.group];g.lifeSeconds+=Math.Max(0,c.age-e.age);g.rawFood+=Math.Max(0,c.rawConsumed-e.raw);g.assimilated+=Math.Max(0,c.plantEaten+c.meatEaten-e.food);g.energySpent+=Math.Max(0,c.energySpent-e.cost);g.movementWork+=Math.Max(0,c.work-e.work);g.distance+=Math.Max(0,c.distance-e.distance);g.reproductiveInvestment+=Math.Max(0,c.reproductiveInvestment-e.investment);Baseline(e,c);
        }
        public void Birth(Creature child,Creature mother,Creature father)
        {
            var e=Enroll(child,3+Shape(child));groups[e.group].born++;e.adult=child.matureGenome==null||child.growthScale>=.999f;if(e.adult)groups[e.group].mature++;Baseline(e,child);
            e.motherGroup=Parent(mother);e.fatherGroup=Parent(father);
        }
        int Parent(Creature c)
        {
            if(!live.TryGetValue(c.id,out var e))return -1;Observe(e,c);
            if(!e.bred){e.bred=true;groups[e.group].breeders++;CreditParents(e,true);}return e.group;
        }
        void CreditParents(Entry e,bool breeding)
        {
            // Each parent contributes to its own cohort; two parents in one cohort count twice.
            foreach(int group in new[]{e.motherGroup,e.fatherGroup})if(group>=0){if(breeding)groups[group].breedingOffspring++;else groups[group].matureOffspring++;}
        }
        public void Mature(Creature c)
        {
            if(!live.TryGetValue(c.id,out var e)||e.adult)return;e.adult=true;groups[e.group].mature++;CreditParents(e,false);Observe(e,c);
        }
        public void Death(Creature c)
        {
            if(!live.TryGetValue(c.id,out var e))return;Observe(e,c);var g=groups[e.group];g.dead++;if(e.adult)g.completedMature++;if(e.bred)g.completedBreeders++;live.Remove(c.id);
        }
        public Report Snapshot(WorldState state)
        {
            var rows=new Cohort[groups.Length];
            foreach(var c in state.creatures)if(live.TryGetValue(c.id,out var e))Observe(e,c);
            for(int i=0;i<rows.Length;i++)rows[i]=groups[i].Copy();
            foreach(var e in live.Values){var g=rows[e.group];g.alive++;if(!e.adult)g.pendingMaturity++;if(!e.bred)g.pendingBreeding++;}
            return new Report{from=from,to=state.time,liveEntries=live.Count,maxLiveEntries=highWater,cohorts=rows};
        }
    }
}
