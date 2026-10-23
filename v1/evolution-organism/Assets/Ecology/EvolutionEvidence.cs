using System;
using System.Collections.Generic;
using UnityEngine;
namespace Ecology
{
    // Observations, never genes or an artificial fitness function. Bounded independently of world age.
    [Serializable] public sealed class LifeRecord
    {
        public int id,mother,father,generation,children,matureChildren,breedingChildren,limbs,wings;
        public double bornAt,observedSince,adultAt=-1,firstBirthAt=-1,deathAt=-1;
        public float adultSize,adultMass,lengthWidth,lastEnergy,lastAge,distance;
        public bool resourceRecorded;public double rawConsumed,assimilated;public float energySpent,movementWork,reproductiveInvestment;
        public bool imported,adultReached;public string change,cause;
        public Vector2 lastPosition;
        public bool Alive=>deathAt<0;
        public LifeRecord Copy()=>(LifeRecord)MemberwiseClone();
    }
    public sealed class TraitCohort
    {
        public string name;public int born,alive,adult,breeders,dead,offspringMature,offspringBreed;
        public int measured,completedMature,completedBreeders;public double rawFood,assimilated,energySpent,movementWork,measuredDistance,reproductiveInvestment;
        public float totalAge,totalDistance;
    }
    public static class EvolutionEvidence
    {
        public const int Capacity=512;
        public static LifeRecord Find(WorldState state,int id)
        {
            if(state.lifeIndex==null){state.lifeIndex=new Dictionary<int,LifeRecord>();if(state.lifeRecords!=null)foreach(var r in state.lifeRecords)if(r!=null)state.lifeIndex[r.id]=r;}
            return state.lifeIndex.TryGetValue(id,out var record)?record:null;
        }
        static LifeRecord Add(WorldState s,Creature c,bool imported)
        {
            var prior=Find(s,c.id);if(prior!=null)return prior;
            var g=Simulation.InheritedGenome(c);
            var r=new LifeRecord{id=c.id,mother=c.mother,father=c.father,generation=c.generation,bornAt=Math.Max(0,s.time-c.age),observedSince=s.time,imported=imported,
                adultSize=g.size,adultMass=Simulation.MassScale(g),lengthWidth=g.length/Mathf.Max(.01f,g.width),limbs=g.LimbCount,wings=g.WingCount,change=c.inheritedChange,
                children=c.children,adultReached=c.matureGenome==null||c.growthScale>=.999f,lastPosition=c.position,lastAge=c.age,lastEnergy=c.energy,distance=c.distance};
            foreach(var a in g.appendages)r.adultMass+=AppendageShape.Mass(a)*(a.paired?2:1);foreach(var w in g.wings)r.adultMass+=w.Mass*(w.paired?2:1);
            if(!imported&&r.adultReached)r.adultAt=s.time;
            Update(r,c);s.lifeRecords.Add(r);s.lifeIndex[c.id]=r;
            while(s.lifeRecords.Count>Capacity){
                int remove=s.lifeRecords.FindIndex(x=>!x.Alive);
                // PopulationBudget is smaller than Capacity, so normal worlds always have a retired record.
                if(remove<0)remove=0;var old=s.lifeRecords[remove];s.lifeIndex.Remove(old.id);s.lifeRecords.RemoveAt(remove);s.retiredLifeRecords++;
            }
            return r;
        }
        public static void Initialize(WorldState s,bool imported)
        {
            if(s.lifeRecords==null)s.lifeRecords=new List<LifeRecord>();
            foreach(var c in s.creatures)Add(s,c,imported);
            if(s.evidenceRevision==0){s.evidenceRevision=1;s.evidenceEpoch=s.time;}
        }
        public static void Birth(WorldState s,Creature child,Creature a,Creature b)
        {
            Add(s,child,false);s.selectionAudit?.Birth(child,a,b);
            foreach(var parent in new[]{a,b}){
                var r=Find(s,parent.id)??Add(s,parent,true);bool first=r.children==0;
                r.children=parent.children;
                if(first){r.firstBirthAt=s.time;ChildMilestone(s,r,true);}
            }
        }
        static void ChildMilestone(WorldState s,LifeRecord child,bool breeding)
        {
            var mother=Find(s,child.mother);var father=Find(s,child.father);
            if(mother!=null){if(breeding)mother.breedingChildren++;else mother.matureChildren++;}
            if(father!=null&&father!=mother){if(breeding)father.breedingChildren++;else father.matureChildren++;}
        }
        public static void Mature(WorldState s,Creature c)
        {
            var r=Find(s,c.id);if(r==null)r=Add(s,c,true);
            if(r.adultReached)return;r.adultReached=true;r.adultAt=s.time;s.selectionAudit?.Mature(c);ChildMilestone(s,r,false);
        }
        public static void Death(WorldState s,Creature c,string cause)
        {
            var r=Find(s,c.id)??Add(s,c,true);r.deathAt=s.time;r.cause=cause;Update(r,c);s.selectionAudit?.Death(c);
        }
        static void Update(LifeRecord r,Creature c){r.lastAge=c.age;r.lastPosition=c.position;r.lastEnergy=c.energy;r.distance=c.distance;r.children=c.children;r.resourceRecorded=true;r.rawConsumed=c.rawConsumed;r.assimilated=c.plantEaten+c.meatEaten;r.energySpent=c.energySpent;r.movementWork=c.work;r.reproductiveInvestment=c.reproductiveInvestment;}
        public static void Observe(WorldState s)
        {
            foreach(var c in s.creatures){var r=Find(s,c.id);if(r==null)r=Add(s,c,true);Update(r,c);}
        }
        public static TraitCohort[] Cohorts(WorldState s)
        {
            var groups=new[]{new TraitCohort{name="无附肢"},new TraitCohort{name="有足无翼"},new TraitCohort{name="有翼"}};
            if(s.lifeRecords==null)return groups;
            foreach(var r in s.lifeRecords){
                if(r.imported||r.mother<=0)continue;var p=groups[r.wings>0?2:r.limbs>0?1:0];p.born++;if(r.Alive)p.alive++;else p.dead++;
                if(r.adultReached)p.adult++;if(r.children>0)p.breeders++;p.offspringMature+=r.matureChildren;p.offspringBreed+=r.breedingChildren;p.totalAge+=r.lastAge;p.totalDistance+=r.distance;
                if(!r.Alive){if(r.adultReached)p.completedMature++;if(r.children>0)p.completedBreeders++;}
                if(r.resourceRecorded){p.measured++;p.rawFood+=r.rawConsumed;p.assimilated+=r.assimilated;p.energySpent+=r.energySpent;p.movementWork+=r.movementWork;p.reproductiveInvestment+=r.reproductiveInvestment;p.measuredDistance+=r.distance;}
            }
            return groups;
        }
    }
}
