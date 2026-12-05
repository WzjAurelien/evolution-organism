using System;
using System.IO;
using System.Reflection;
using UnityEngine;
namespace Ecology.Editor
{
    public static class DietChecks
    {
        public static void Batch()
        {
            Directory.CreateDirectory("Validation");
            Rules();RevisionChecks.Models();DemoTools.Validate();
            File.WriteAllText("Validation/diet-v5-batch.txt","Rules, breeding, camera, contact forces, aerodynamics, genetics and pure-model save-resume passed.\n");
        }
        static void Check(bool valid,string message){if(!valid)throw new Exception(message);}
        static Genome Gene(float size)=>new Genome{size=size,speed=1,sense=12,metabolism=1,hue=.2f,width=1,length=1,density=1,muscle=1};
        static int Cell(bool grass,bool leaves=false)
        {
            for(int i=0;i<VegetationField.Count;i++){
                var p=VegetationField.Center(i);
                if(Simulation.Height(p)<.4f||Simulation.Slope(p)>.5f)continue;
                if((VegetationField.GrassCapacity(i,20261013)>0)==grass && (!leaves||VegetationField.LeafCapacity(i,20261013)>0))return i;
            }throw new Exception("No fixture cell");
        }
        static Simulation Fixture(params Creature[] creatures)
        {
            var state=new WorldState{seed=20261013,rng=123,nextId=creatures.Length+1};
            foreach(var c in creatures){state.creatures.Add(c);state.injectedEnergy+=c.energy;c.bodyHeight=Simulation.Height(c.position)+c.genome.size;}
            return new Simulation(state){externalMotion=true,lineOfSight=(a,b)=>true};
        }
        static Creature Individual(int id,float size,Vector2 position,float energy)=>new Creature{id=id,genome=Gene(size),position=position,goal=position+Vector2.right*8,energy=energy,age=100,cooldown=50,generation=1};
        static void EmptyGrass(Simulation sim,int cell){sim.state.spentEnergy+=sim.state.grass[cell];sim.state.grass[cell]=0;}
        public static object Rules()
        {
            int green=Cell(true),bare=Cell(false),tree=Cell(true,true);Vector2 at=VegetationField.Center(green);
            var eater=Individual(1,.42f,at,5);var grazer=Fixture(eater);double stock=grazer.state.grass[green];float before=eater.energy;
            grazer.Step();Check(eater.energy>before && eater.plantEaten>0 && grazer.state.grass[green]<stock,"Walking grazing failed");grazer.AssertInvariants();
            var empty=Fixture(Individual(1,.42f,VegetationField.Center(bare),5));empty.Step();Check(empty.state.creatures[0].plantEaten==0&&empty.state.grass[bare]==0,"Bare terrain created food");
            var depleted=Fixture(Individual(1,.42f,at,5));EmptyGrass(depleted,green);depleted.Step();Check(depleted.state.creatures[0].plantEaten==0,"Invisible immature grass was eaten");
            for(int i=0;i<100;i++)depleted.Step();Check(depleted.state.creatures[0].plantEaten>0,"Grass never recovered");depleted.AssertInvariants();
            var a=Individual(1,.42f,at,5);var b=Individual(2,.42f,at,5);var fair=Fixture(a,b);EmptyGrass(fair,green);for(int i=0;i<260;i++)fair.Step();Check(a.plantEaten>0&&b.plantEaten>0&&Math.Abs(a.plantEaten-b.plantEaten)<.004,"Fixed ID order monopolized regrowth");fair.AssertInvariants();
            var browser=Individual(1,.9f,VegetationField.TreePoint(tree,20261013),10);var leaves=Fixture(browser);EmptyGrass(leaves,tree);
            double leafBefore=leaves.state.leaves[tree];leaves.Graze(browser,1);Check(browser.plantEaten>0&&leaves.state.leaves[tree]<leafBefore,"Reachable leaves not consumed");
            browser.bodyHeight=Simulation.Height(browser.position)+5;double eaten=browser.plantEaten;leaves.Graze(browser,1);Check(browser.plantEaten==eaten,"Ate unreachable high leaves");leaves.AssertInvariants();
            browser.bodyHeight=Simulation.Height(browser.position)+1.8f;double beforeTall=browser.plantEaten;leaves.Graze(browser,1);Check(browser.plantEaten>beforeTall,"Raised body could not browse canopy leaves");leaves.AssertInvariants();
            var large=Individual(2,.9f,at+Vector2.right*8,30);var small=Individual(1,.42f,at,5);small.genome.sense=3;
            var hunt=Fixture(small,large);Check(hunt.PlantDietInsufficient(large)&&!hunt.PlantDietInsufficient(small),"Intake/metabolism allometry failed");
            hunt.Step();Check(large.preyTarget==small.id&&small.threatTarget==0,"Hunter/prey detection ranges ignored");
            large.position=small.position+Vector2.right*2;small.decisionTimer=large.decisionTimer=0;hunt.Step();Check(small.threatTarget==large.id&&Vector2.Dot(small.goal-small.position,small.position-large.position)>0,"Prey did not flee");
            large.position=small.position+Vector2.right*8;small.decisionTimer=large.decisionTimer=0;
            for(int i=0;i<110;i++)hunt.Step();Check(large.preyTarget==0&&large.huntCooldown>0,"Unreachable pursuit did not time out");hunt.AssertInvariants();
            var blind=Individual(2,.9f,at+Vector2.right*5,30);blind.genome.sense=2;var wary=Individual(1,.42f,at,5);
            var senses=Fixture(wary,blind);senses.Step();Check(blind.preyTarget==0&&wary.threatTarget==blind.id,"Small hunter perception did not prevent acquisition");
            small=Individual(1,.42f,at,5);large=Individual(2,.9f,at+Vector2.right*.7f,30);var combat=Fixture(small,large);
            for(int i=0;i<30;i++)combat.Step();Check(combat.state.predationDeaths==1&&large.kills==1&&large.meatEaten>0,"Contact capture/meat transfer failed");combat.AssertInvariants();
            var restored=new Simulation(JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(combat.state))){externalMotion=true,lineOfSight=(a,b)=>true};
            for(int i=0;i<100;i++){combat.Step();restored.Step();}
            if(JsonUtility.ToJson(combat.state)!=JsonUtility.ToJson(restored.state)){
                string diagnostics=Path.GetTempPath();
                File.WriteAllText(Path.Combine(diagnostics,"ecology-rule-original.json"),JsonUtility.ToJson(combat.state));
                File.WriteAllText(Path.Combine(diagnostics,"ecology-rule-restored.json"),JsonUtility.ToJson(restored.state));
            }
            Check(combat.state.rng==restored.state.rng && combat.state.births==restored.state.births && combat.state.deaths==restored.state.deaths && Math.Abs(combat.state.plantConsumed-restored.state.plantConsumed)<.001 && Math.Abs(combat.state.meatConsumed-restored.state.meatConsumed)<.001 && Math.Abs(combat.state.creatures[0].energy-restored.state.creatures[0].energy)<.001,"Plant/health/pursuit save-resume mismatch");combat.AssertInvariants();
            double stockDifference=0;for(int i=0;i<VegetationField.Count;i++)stockDifference=Math.Max(stockDifference,Math.Max(Math.Abs(combat.state.grass[i]-restored.state.grass[i]),Math.Abs(combat.state.leaves[i]-restored.state.leaves[i])));
            Check(stockDifference<1e-9,"Saved plant inventory changed materially");
            var r=new RuleReport{passed=true,smallPlantRate=Simulation.PlantIntakeLimit(small),smallMetabolism=combat.MaintenancePerSecond(small),largePlantRate=Simulation.PlantIntakeLimit(large),largeMetabolism=combat.MaintenancePerSecond(large),captures=combat.state.predationDeaths,meatConsumed=combat.state.meatConsumed,energyError=combat.EnergyError(),saveStockDifference=stockDifference};
            File.WriteAllText("Validation/diet-v5-rules.json",JsonUtility.ToJson(r,true));return r;
        }
        [Serializable] class RuleReport{public bool passed;public float smallPlantRate,smallMetabolism,largePlantRate,largeMetabolism;public int captures;public double meatConsumed,energyError,saveStockDifference;}
        [Serializable] class ChaseReport{public int captures,alive;public float hunterDistance,preyDistance,minimumDistance;public double energyError,meat;}
        public static object PhysicalChase()
        {
            var d=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();if(d==null)throw new Exception("Enter Play first");d.paused=true;
            int cell=-1;for(int i=0;i<VegetationField.Count;i++)if(VegetationField.GrassCapacity(i,20261013)>0&&Simulation.Height(VegetationField.Center(i))>1&&Simulation.Slope(VegetationField.Center(i))<.02f){cell=i;break;}
            Check(cell>=0,"No flat physical fixture");Vector2 at=VegetationField.Center(cell);
            var prey=Individual(1,.28f,at,2);prey.genome.speed=.45f;prey.genome.sense=3;
            var hunter=Individual(2,.45f,at+Vector2.right*1.6f,10);hunter.genome.speed=1.5f;hunter.genome.width=.9f;hunter.genome.muscle=1.8f;
            hunter.genome.appendages.Add(new Appendage{innovation=1,paired=true,along=-.65f,height=-.4f,length=.45f,thickness=.045f,phase=0});
            hunter.genome.appendages.Add(new Appendage{innovation=2,paired=true,along=.65f,height=-.4f,length=.45f,thickness=.045f,phase=Mathf.PI});
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            typeof(EcologyDemo).GetMethod("ClearViews",flags).Invoke(d,null);d.simulation=Fixture(prey,hunter);
            var sight=typeof(EcologyDemo).GetMethod("PhysicsSight",flags);d.simulation.lineOfSight=(a,b)=>(bool)sight.Invoke(d,new object[]{a,b});
            typeof(EcologyDemo).GetMethod("RefreshViews",flags).Invoke(d,null);var advance=typeof(EcologyDemo).GetMethod("Advance",flags);float minimum=100;
            for(int i=0;i<600;i++){advance.Invoke(d,null);if(d.simulation.Find(prey.id)!=null)minimum=Mathf.Min(minimum,(prey.position-hunter.position).magnitude);}
            d.simulation.AssertInvariants();var r=new ChaseReport{captures=d.simulation.state.predationDeaths,alive=d.simulation.state.creatures.Count,hunterDistance=hunter.distance,preyDistance=prey.distance,minimumDistance=minimum,energyError=d.simulation.EnergyError(),meat=d.simulation.state.meatConsumed};
            File.WriteAllText("Validation/diet-v5-physical-chase.json",JsonUtility.ToJson(r,true));
            Check(r.captures==1&&r.meat>0&&r.hunterDistance>.05f&&r.preyDistance>.01f,"Real physics chase/capture failed");return r;
        }
        [Serializable] class EcologyReport{public double time,energyError,plants,meat;public int births,deaths,alive,generation,captures,mutations;}
        public static object Ecology(int steps=24000)
        {
            var d=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();if(d==null)throw new Exception("Enter Play first");
            d.paused=true;d.ResetWorld();var advance=typeof(EcologyDemo).GetMethod("Advance",BindingFlags.Instance|BindingFlags.NonPublic);
            for(int i=0;i<steps;i++){advance.Invoke(d,null);if(i%1000==0)d.simulation.AssertInvariants();}
            d.simulation.AssertInvariants();var s=d.simulation.state;
            var r=new EcologyReport{time=s.time,energyError=d.simulation.EnergyError(),plants=s.plantConsumed,meat=s.meatConsumed,births=s.births,deaths=s.deaths,alive=s.creatures.Count,generation=s.highestGeneration,captures=s.predationDeaths,mutations=s.structuralMutations};
            File.WriteAllText("Validation/diet-v5-physical.json",JsonUtility.ToJson(r,true));return r;
        }
    }
}
