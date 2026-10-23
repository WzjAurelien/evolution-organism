using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using UnityEngine;
namespace Ecology.Editor
{
    public static class RealismChecks
    {
        static void Check(bool yes,string reason){if(!yes)throw new Exception(reason);}
        static object Call(Simulation s,string method,params object[] args)=>typeof(Simulation).GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(s,args);
        // Paid-birth checks need a locally walkable nursery, not the old 27% shoreline slope.
        static int Meadow(){int i=0;while(i<VegetationField.Count&&(ResourcePatch.At(i,20261013).grass<8||ResourcePatch.At(i,20261013).leaves>0||ResourcePatch.At(i,20261013).slope>.08))i++;return i;}
        static Creature Animal(Simulation s,int cell)
        {
            var g=new Genome{size=.42f,metabolism=1,muscle=1,speed=1,sense=3,plantEfficiency=1,trophicBias=1,fiberDigest=.8f};var p=VegetationField.Center(cell);
            var c=new Creature{id=s.state.nextId++,genome=g,position=p,goal=p,age=120,energy=8,health=5,actualSpeed=.3f,bodyHeight=Simulation.Height(p)+BodyPlan.BellyDepth(g)};
            c.tissueEnergy=Simulation.TissueForGenome(g);s.state.creatures.Add(c);s.state.injectedEnergy+=c.energy+c.tissueEnergy;return c;
        }
        public static object Rules()
        {
            int cell=Meadow();var sim=FlightExamples.World();var c=Animal(sim,cell);
            var q=new FoodQuote{cell=cell,grassSlot=0,kind=FoodKind.Grass,point=c.position+Vector2.right*8,stock=10,height=.18f,rawRate=.1f,efficiency=.8f,accessible=true,confidence=1};
            ExperienceMemory.Food(c,q);var memory=c.memories[0];c.age+=20;sim.state.grass[cell]=0;
            var recalled=ExperienceMemory.Recall(c,memory);Check(recalled.stock==10&&recalled.confidence<1,"Old memory reads hidden live stocks or never decays");
            var best=(FoodQuote)Call(sim,"BestPlant",c);Check(best.remembered&&best.accessible,"Animal cannot revisit a known food source outside current senses");
            double beforeGut=Simulation.GutStock(c);sim.Graze(c,1);Check(Simulation.GutStock(c)==beforeGut,"Remembered food creates remote intake");
            var origin=c.position;c.position=q.point;Call(sim,"RefreshKnownFood",c);Check(c.memories[0].stock==0,"Revisited empty food site stays falsely remembered as full");c.position=origin;ExperienceMemory.Food(c,q);
            ExperienceMemory.FailedRoute(c,q.point);Check(!sim.ScoreFood(c,recalled).accessible,"Failed route is immediately retried");
            c.age+=ExperienceMemory.RouteLifetime+1;ExperienceMemory.Prune(c);Check(!ExperienceMemory.RouteBlocked(c,q.point),"Route failure never expires");
            ExperienceMemory.Danger(c,c.position+Vector2.right,999);Call(sim,"DecideDiet",c);Check(c.action=="远离记忆中的危险"&&c.goal.x<c.position.x,"Lost threat memory does not influence retreat");
            c.age+=ExperienceMemory.DangerLifetime+1;ExperienceMemory.Prune(c);Check(ExperienceMemory.Count(c,ExperienceKind.Danger)==0,"Danger never expires");
            for(int i=0;i<100;i++)ExperienceMemory.Danger(c,c.position+Vector2.one*i,i);
            Check(c.memoryCount==16&&c.memories.Length==16,"Experience grows without bound");
            var snap=c.Snapshot();snap.memories[0].stock=123;Check(c.memories[0].stock!=123,"Snapshot shares live memory");
            var saved=JsonUtility.FromJson<Creature>(JsonUtility.ToJson(c));Check(saved.memoryCount==c.memoryCount&&saved.memories[15].subject==c.memories[15].subject,"Save loses memories");
            // Only real contact puts food in the stomach. Absorption happens later.
            c.memoryCount=0;sim.state.grass[cell]=10;sim.state.injectedEnergy+=10;LocalGrass.ResetCell(sim.state,cell);float energy=c.energy;sim.Graze(c,1);
            Check(c.energy==energy&&Simulation.GutStock(c)>0&&c.plantEaten==0,"Food skips the stomach and instantly refuels");
            double gutBefore=Simulation.GutStock(c);sim.Digest(c,1);Check(c.energy>energy&&Simulation.GutStock(c)<gutBefore&&c.plantEaten>0,"Digestion fails to release stored food energy");sim.AssertInvariants();
            var copy=sim.state.Snapshot();copy.creatures[0].gutRaw[0]=123;Check(c.gutRaw[0]!=123,"Snapshot shares stomach storage");
            var restored=new Simulation(JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(sim.state)));sim.Digest(c,1);restored.Digest(restored.state.creatures[0],1);
            Check(Math.Abs(c.energy-restored.state.creatures[0].energy)<1e-6&&Math.Abs(sim.EnergyError())<.00001,"Save changes digestion or breaks conservation");
            var juvenile=Animal(sim,cell);juvenile.matureGenome=juvenile.genome.Copy();juvenile.genome=Simulation.DevelopedGenome(juvenile.matureGenome,Simulation.NewbornScale);juvenile.growthScale=Simulation.NewbornScale;
            sim.state.injectedEnergy+=Simulation.TissueForGenome(juvenile.genome)-juvenile.tissueEnergy;juvenile.tissueEnergy=Simulation.TissueForGenome(juvenile.genome);juvenile.energy=1;sim.state.injectedEnergy-=7;
            Call(sim,"AdvanceGrowth",juvenile);Check(juvenile.growthScale==Simulation.NewbornScale,"Hungry juvenile grows for free");
            juvenile.age+=11;sim.state.injectedEnergy+=5-juvenile.energy;juvenile.energy=5;double tissue=juvenile.tissueEnergy;float e=juvenile.energy;Call(sim,"AdvanceGrowth",juvenile);
            Check(juvenile.growthScale>Simulation.NewbornScale&&juvenile.tissueEnergy>tissue&&juvenile.energy<e&&juvenile.bodyRevision>0,"Fed growth does not change body and charge energy");
            Check(juvenile.matureGenome.size==.42f&&juvenile.genome.size<.42f&&juvenile.memoryCount==0,"Growth overwrites inherited blueprint or copies parental experience");sim.AssertInvariants();
            var narrow=new Genome{size=.42f};narrow.wings.Add(new WingGene{span=.04f,rootChord=.025f,membrane=.00003f});var newborn=Simulation.DevelopedGenome(narrow,Simulation.NewbornScale);WingGene.Validate(newborn.wings[0],Simulation.NewbornScale);
            var family=FlightExamples.World();var parent=Animal(family,cell);var other=Animal(family,cell);ExperienceMemory.Danger(parent,parent.position,20);ExperienceMemory.Food(other,q);parent.energy=other.energy=12;family.state.injectedEnergy+=8;
            Call(family,"TryBirth",parent,other);Check(family.state.creatures.Count==3&&family.state.creatures[2].memoryCount==0&&family.state.creatures[2].matureGenome!=null,"Offspring inherits parental memories or lacks adult blueprint");family.AssertInvariants();
            var climate=FlightExamples.World().state;climate.seasonalClimate=true;double whole=SeasonalClimate.Exposure(climate,cell,0,1800),parts=SeasonalClimate.Exposure(climate,cell,0,700)+SeasonalClimate.Exposure(climate,cell,700,1800);
            Check(Math.Abs(whole-parts)<1e-8,"Seasonal growth depends on observation frequency");climate.time=0;float wet=SeasonalClimate.GrowthFactor(climate,cell);climate.time=2400;float dry=SeasonalClimate.GrowthFactor(climate,cell);Check(wet>dry&&dry>0,"Seasons have no resource effect or stop all regrowth");
            climate.climateEpoch=1000;Check(Math.Abs(SeasonalClimate.Exposure(climate,cell,900,1000)-100)<1e-8,"Migration retroactively changes earlier climate");
            for(int i=0;i<100;i++){ExperienceMemory.Risk(c,c.position);ExperienceMemory.Recall(c,memory);}var watch=Stopwatch.StartNew();long allocation=GC.GetAllocatedBytesForCurrentThread();float sum=0;
            for(int i=0;i<100000;i++){sum+=ExperienceMemory.Risk(saved,c.position);sum+=ExperienceMemory.Recall(saved,memory).confidence;}long allocated=GC.GetAllocatedBytesForCurrentThread()-allocation;watch.Stop();Check(allocated==0,"Memory lookup allocates on hot path");
            var report=new{passed=true,capacity=16,recordBytes=System.Runtime.InteropServices.Marshal.SizeOf<Experience>(),lookupIterations=100000,lookupMs=watch.Elapsed.TotalMilliseconds,lookupAllocatedBytes=allocated,staleFoodCannotBeEaten=true,emptySiteReconfirmed=true,decay=true,routeRetryDelay=true,threatRecall=true,saveResume=true,stomachBeforeEnergy=true,paidPhysicalGrowth=true,newbornWingBoundary=true,noInheritedExperience=true,seasonPartitionInvariant=true,wetGrowth=wet,dryGrowth=dry,energyError=sim.EnergyError()};
            File.WriteAllText("Validation/realism-rules.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
        }
        public static void Run(){try{Rules();}catch(Exception e){File.WriteAllText("Validation/realism-rules-error.txt",e.ToString());throw;}}
    }
}
