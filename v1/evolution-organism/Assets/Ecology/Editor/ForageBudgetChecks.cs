using System;
using System.IO;
using System.Reflection;
using UnityEngine;
namespace Ecology.Editor
{
    public static class ForageBudgetChecks
    {
        static void Check(bool ok,string text){if(!ok)throw new Exception(text);}
        static object Call(Simulation s,string name,params object[] args)=>typeof(Simulation).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(s,args);
        // Controlled 2m flat-patch budget. Speeds/work rates come from travel-physics.json.
        static double Margin(Simulation s,Creature c,double capacity,float speed,float cost)
        {
            double stock=capacity/16,half=stock*.12,eff=Simulation.Assimilation(c.genome,FoodKind.Grass,.75f),raw=Simulation.RawIntake(c,FoodKind.Grass),maintenance=s.MaintenancePerSecond(c);
            double stop=Math.Min(stock,half*(maintenance*1.2)/(raw*eff-maintenance*1.2));
            double eaten=stock-stop,seconds=(eaten+half*Math.Log(stock/Math.Max(1e-9,stop)))/raw;
            return eaten*eff-maintenance*(1+.5/12)*(2/speed+seconds)-2*cost;
        }
        static double ContactCapture()
        {
            var s=FlightExamples.World();s.lineOfSight=(a,b)=>true;var p=new Vector2(-100,120);
            var prey=new Creature{id=1,generation=1,age=120,genome=new Genome{size=.3f,sense=8,speed=1,muscle=.6f,metabolism=.7f},position=p};
            var hunter=new Creature{id=2,generation=1,age=120,genome=new Genome{size=.9f,sense=12,speed=1,muscle=2,metabolism=1.5f,density=1.2f},position=p+Vector2.right*.7f};
            foreach(var c in new[]{prey,hunter}){c.goal=c.position;c.energy=Simulation.CapacityForGenome(c.genome)*.6f;c.health=Simulation.MaxHealth(c);c.tissueEnergy=Simulation.TissueForGenome(c.genome);c.bodyHeight=s.GroundHeight(c.position)+BodyPlan.BellyDepth(c.genome);s.state.injectedEnergy+=c.energy+c.tissueEnergy;s.state.creatures.Add(c);}s.state.nextId=3;
            // Held in contact: this checks acquisition/attack/digestion, not locomotion.
            for(int i=0;i<40;i++)s.Step();s.AssertInvariants();
            Check(s.state.predationDeaths==1&&hunter.kills==1&&hunter.meatEaten>0,"Cost-aware diet breaks actual contact capture or meat digestion");return hunter.meatEaten;
        }
        public static object Rules()
        {
            var modern=new Simulation(20261013,2);var legacy=new Simulation(20261013,2,true,false);int meadow=-1,changed=0;
            for(int i=0;i<VegetationField.Count;i++){
                var a=ResourcePatch.At(i,modern.state);var b=ResourcePatch.At(i,legacy.state);
                if(a.biome=="草甸"&&b.grass>0){Check(a.grass>b.grass,"New meadow budget is unchanged");changed++;meadow=i;}
                else Check(a.grass==b.grass,"Calibration alters non-meadow habitat");
                Check(a.leaves==b.leaves&&a.fruit==b.fruit&&a.seeds==b.seeds&&a.grassTime==b.grassTime,"Calibration changes unrelated food or recovery timing");
            }
            Check(changed>0&&meadow>=0,"Meadow fixture absent");float oldCapacity=ResourcePatch.At(meadow,legacy.state).grass;
            legacy.state.spentEnergy+=legacy.state.grass[meadow];legacy.state.grass[meadow]=0;legacy.state.time=600;legacy.state.seasonalClimate=false;
            var restored=new Simulation(JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(legacy.state)));VegetationField.Regrow(restored.state,meadow);
            Check(restored.state.resourceRevision==0&&Math.Abs(restored.state.grass[meadow]-.9*oldCapacity)<1e-6,"Old save silently adopts new resource capacity");restored.AssertInvariants();
            var small=new Creature{genome=new Genome{size=.3f,speed=1,sense=8,muscle=.625f,metabolism=.75f},age=120};
            var large=new Creature{genome=new Genome{size=.42f,speed=1,sense=6,muscle=.7f,metabolism=.7f},age=120};
            foreach(float along in new[]{-.65f,.65f})large.genome.appendages.Add(new Appendage{paired=true,along=along,height=-.4f,length=.26f,thickness=.045f});
            double oldMargin=Margin(modern,small,8.5,.03164642f,.03025508f),newMargin=Margin(modern,small,17,.03164642f,.03025508f),largeMargin=Margin(modern,large,17,.06080546f,.14437732f);
            Check(oldMargin<0&&newMargin>0&&largeMargin<0,"Food calibration erases body tradeoffs or fails the small-animal budget");
            var c=modern.state.creatures[0];modern.Charge(c,c.energy-Simulation.CapacityForGenome(c.genome)*.6f);
            Call(modern,"RecordPlantBudget",c,new FoodQuote{accessible=true,score=-.01f});Check((bool)Call(modern,"WantsMeat",c),"Observed plant net deficit does not affect meat interest");
            Call(modern,"RecordPlantBudget",c,new FoodQuote{accessible=true,score=.01f});Check(!(bool)Call(modern,"WantsMeat",c),"Profitable plants still force a healthy small herbivore to hunt");
            Call(modern,"RecordPlantBudget",c,new FoodQuote{accessible=true,score=-.01f});Check(modern.KnownPlantDeficit(c),"Deficit fixture is not active");
            c.age+=6;Check(!modern.KnownPlantDeficit(c),"Stale plant budget remains authoritative forever");
            Call(modern,"RecordPlantBudget",c,new FoodQuote{accessible=true,score=.01f});c.preyTarget=999;c.huntTime=10;Call(modern,"DecideDiet",c);
            Check(c.preyTarget==0&&c.huntTime==0&&c.huntCooldown>=5,"Animal keeps hunting after profitable plant intake is available");modern.AssertInvariants();
            double meat=ContactCapture();
            var report=new{passed=true,resourceRevision=1,onlyMeadowChanged=true,oldSaveCapacityPinned=true,oldSmallMargin=oldMargin,newSmallMargin=newMargin,largeFourFootMargin=largeMargin,netPlantDeficitTriggersMeat=true,staleAssessmentExpires=true,huntStopsWhenUnnecessary=true,contactCaptureMeatAbsorbed=meat,energyError=modern.EnergyError()};
            File.WriteAllText("Validation/forage-budget-rules.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
        }
    }
}
