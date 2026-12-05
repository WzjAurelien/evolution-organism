using System;
using System.IO;
using System.Reflection;
using UnityEngine;
namespace Ecology.Editor
{
    public static class ResourceChecks
    {
        static void Check(bool value,string message){if(!value)throw new Exception(message);}
        static Simulation Empty()=>FlightExamples.World();
        static int Meadow(int seed){for(int i=0;i<VegetationField.Count;i++){var p=ResourcePatch.At(i,seed);if(p.grass>6&&p.leaves==0&&p.seeds==0&&p.slope<.2f)return i;}throw new Exception("No meadow fixture");}
        static void Set(Simulation s,int cell,FoodKind k,double value){var a=VegetationField.Stock(s.state,k);s.state.injectedEnergy+=value-a[cell];a[cell]=value;if(k==FoodKind.Grass)LocalGrass.ResetCell(s.state,cell);}
        static Creature Animal(Simulation s,int cell,float bias,float gut)
        {
            var p=VegetationField.Center(cell);var g=new Genome{size=.42f,width=1,length=1,bodyDepth=1,density=1,muscle=1,speed=1,metabolism=1,sense=12,trophicBias=bias,fiberDigest=gut};
            var c=new Creature{id=s.state.nextId++,generation=1,genome=g,position=p,bodyHeight=Simulation.Height(p)+BodyPlan.BellyDepth(g),energy=3,health=5,age=120,cooldown=0};c.tissueEnergy=Simulation.TissueForGenome(g);s.state.injectedEnergy+=c.energy+c.tissueEnergy;s.state.creatures.Add(c);return c;
        }
        [Serializable] public class Trial{public string resource;public float bias,gut,energy,deathTime,cost;public double raw,absorbed,waste,error;public bool survived,canBreed;}
        static Trial Ration(FoodKind kind,float bias,float gut)
        {
            var s=Empty();int cell=Meadow(s.state.seed);var c=Animal(s,cell,bias,gut);var eat=typeof(Simulation).GetMethod("EatCarcass",BindingFlags.Instance|BindingFlags.NonPublic);var result=new Trial{resource=Simulation.FoodName(kind),bias=bias,gut=gut,deathTime=600};
            for(int step=0;step<6000;step++){
                s.state.time+=.1;c.age+=.1f;s.state.vegetationTime[cell]=s.state.time;
                if(kind==FoodKind.Grass){LocalGrass.Deposit(s.state,cell,LocalGrass.Slot(cell,c.position),.004);s.state.injectedEnergy+=.004;s.Graze(c,.1f);}
                else{
                    Food corpse;if(s.state.foods.Count==0){corpse=new Food{id=s.state.nextFoodId++,position=c.position,energy=0};s.state.foods.Add(corpse);}else corpse=s.state.foods[0];
                    corpse.energy+=.004;s.state.injectedEnergy+=.004;c.foodTarget=corpse.id;eat.Invoke(s,new object[]{c,.1f});
                }
                s.Digest(c,.1f);s.Charge(c,s.MaintenancePerSecond(c)*.1f);if(c.energy<=.001f){result.deathTime=step*.1f;break;}
            }
            s.AssertInvariants();result.energy=c.energy;result.raw=c.rawConsumed;result.absorbed=c.plantEaten+c.meatEaten;result.waste=c.digestionLost;result.cost=c.energySpent;result.survived=c.energy>.001f;result.canBreed=s.ReproductionBlocker(c)==null;result.error=s.EnergyError();return result;
        }
        public static void Batch(){Rules();Direction();PlanningAndSave();EvolutionChecks.Rules();Debug.Log("RESOURCE_V10_REGRESSION_PASSED");}
        public static object Direction()
        {
            var hg=Ration(FoodKind.Grass,.95f,.95f);var cg=Ration(FoodKind.Grass,.05f,.1f);var hm=Ration(FoodKind.Meat,.95f,.95f);var cm=Ration(FoodKind.Meat,.05f,.1f);
            var report=new {grassHerb=hg,grassCarn=cg,meatHerb=hm,meatCarn=cm};File.WriteAllText("Validation/resource-diet-selection.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));
            Check(hg.survived&&cm.survived&&!cg.survived&&!hm.survived,"Resource type does not reverse survival advantage");Check(hg.canBreed&&cm.canBreed,"Adapted survivors cannot afford reproduction");return report;
        }
        public static object PlanningAndSave()
        {
            var s=Empty();int cell=Meadow(s.state.seed);var c=Animal(s,cell,.8f,.8f);c.actualSpeed=.04f;
            Set(s,cell,FoodKind.Grass,5);var near=s.ScoreFood(c,s.QuoteFood(c,cell,FoodKind.Grass));
            var far=near;far.point=c.position+Vector2.right*40;far=s.ScoreFood(c,far);
            Check(near.accessible&&near.score>far.score,"Travel cost does not affect food ranking");
            int tree=0;while(ResourcePatch.At(tree,s.state.seed).leafHeight<2||ResourcePatch.At(tree,s.state.seed).fruit==0)tree++;
            Set(s,tree,FoodKind.Fruit,3);var high=s.QuoteFood(c,tree,FoodKind.Fruit);Check(!high.accessible&&high.reason.Contains("高度"),"Limbless slime plans unreachable fruit");
            c.genome.wings.Add(new WingGene{paired=true,span=.05f,rootChord=.025f,frequency=2,amplitude=20});
            Check(!s.QuoteFood(c,tree,FoodKind.Fruit).accessible,"Tiny wing is treated as flight permission");
            c.leafGoal=true;c.plantTarget=tree;c.plantKind=(int)FoodKind.Fruit;
            typeof(Simulation).GetMethod("UpdateFlightGoal",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(s,new object[]{c});
            Check(!c.flightRequested,"Impossible tiny wings trigger powered flight for a ground target");c.leafGoal=false;c.plantTarget=-1;
            Set(s,cell,FoodKind.Seeds,2);Set(s,cell,FoodKind.Fruit,1);var snap=s.state.Snapshot();double savedGrass=snap.grass[cell];s.state.grass[cell]=0;
            Check(snap.grass[cell]==savedGrass&&snap.seeds[cell]==2&&snap.fruits[cell]==1,"Background snapshot shares food buffers");s.state.grass[cell]=savedGrass;
            var restored=new Simulation(JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(s.state)));restored.AssertInvariants();
            Check(restored.state.fruits[cell]==1&&restored.state.seeds[cell]==2&&restored.state.creatures[0].genome.trophicBias==c.genome.trophicBias,"Resource or diet state missing from save");
            var a=Animal(s,cell,.1f,.2f);var b=Animal(s,cell,.9f,.8f);var cross=typeof(Simulation).GetMethod("Cross",BindingFlags.Instance|BindingFlags.NonPublic);int changed=0;
            for(int i=0;i<400;i++){object[] args={a,b,null};var g=(Genome)cross.Invoke(s,args);Check(g.trophicBias>=0&&g.trophicBias<=1&&g.fiberDigest>=0&&g.fiberDigest<=1,"Invalid inherited diet");if(g.trophicBias!=a.genome.trophicBias&&g.trophicBias!=b.genome.trophicBias)changed++;}
            Check(changed>0,"Diet has no random heritable variation");
            var report=new {passed=true,nearScore=near.score,farScore=float.IsFinite(far.score)?far.score:-999,unreachableFruitRejected=true,tinyWingsRejected=true,snapshotIsolated=true,roundTripFood=true,dietMutations=changed};
            File.WriteAllText("Validation/resource-planning-save.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
        }
        public static object Rules()
        {
            var s=Empty();int meadow=Meadow(s.state.seed);var p=ResourcePatch.At(meadow,s.state.seed);s.state.time=p.grassTime;VegetationField.Regrow(s.state,meadow);Check(Math.Abs(s.state.grass[meadow]/p.grass-.9)<.00001,"Grass T90 calibration wrong");s.AssertInvariants();
            var abundant=Empty();int tree=0;while(ResourcePatch.At(tree,abundant.state.seed).leaves<=0)tree++;var forest=ResourcePatch.At(tree,abundant.state.seed);
            Set(abundant,tree,FoodKind.Leaves,forest.leaves);abundant.state.time=forest.fruitTime;VegetationField.Regrow(abundant.state,tree);double full=abundant.state.fruits[tree];
            var stripped=Empty();stripped.state.time=forest.fruitTime;VegetationField.Regrow(stripped.state,tree);Check(stripped.state.fruits[tree]<full,"Leaf removal has no fruit recovery cost");
            var split=Empty();split.state.time=forest.fruitTime*.5;VegetationField.Regrow(split.state,tree);split.state.time=forest.fruitTime;VegetationField.Regrow(split.state,tree);Check(Math.Abs(split.state.fruits[tree]-stripped.state.fruits[tree])<1e-8,"Recovery depends on observation frequency");
            var over=Empty();Set(over,meadow,FoodKind.Grass,p.grass+10);over.state.time=100;VegetationField.Regrow(over.state,meadow);Check(Math.Abs(over.state.grass[meadow]-p.grass-10)<1e-8,"Migration overflow stock silently deleted");over.AssertInvariants();
            var hard=Empty();int seeds=0;while(ResourcePatch.At(seeds,hard.state.seed).seeds<=0)seeds++;var weak=Animal(hard,seeds,.7f,.65f);Set(hard,seeds,FoodKind.Seeds,5);weak.genome.bite=.5f;var no=hard.QuoteFood(weak,seeds,FoodKind.Seeds,true);Check(!no.accessible&&no.reason.Contains("咬力"),"Weak jaw opens hard seeds");weak.genome.bite=1.5f;weak.genome.muscle=1.8f;weak.genome.density=1.5f;var yes=hard.QuoteFood(weak,seeds,FoodKind.Seeds,true);Check(yes.accessible,"Strong jaw cannot process seeds");
            var fair=Empty();var a=Animal(fair,meadow,.7f,.65f);var b=Animal(fair,meadow,.7f,.65f);Set(fair,meadow,FoodKind.Grass,.006);typeof(Simulation).GetMethod("GrazeAll",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(fair,new object[]{1f});Check(a.rawConsumed>0&&Math.Abs(a.rawConsumed-b.rawConsumed)<1e-5,"Resource allocation follows creature ID");fair.AssertInvariants();
            var air=Empty();var flyer=Animal(air,meadow,.7f,.65f);Set(air,meadow,FoodKind.Grass,5);flyer.bodyHeight+=4;air.Graze(flyer,1);Check(flyer.plantEaten==0,"Airborne animal eats ground remotely");
            string original = Path.Combine(Application.persistentDataPath, "ecology-demo-v8.json");
            if (!File.Exists(original))
                original = "Validation/history/pre-flight-v7-world.json";
            var old=JsonUtility.FromJson<WorldState>(File.ReadAllText(original));int count=old.creatures.Count;double stock=0;foreach(double x in old.grass)stock+=x;var migrated=new Simulation(old);double after=0;foreach(double x in old.grass)after+=x;Check(migrated.state.version==9&&count==old.creatures.Count&&Math.Abs(stock-after)<1e-8&&old.legacyTrees,"Migration rewrites ecology");foreach(var c in old.creatures)Check(c.lifespan==3600,"Migration shortens existing adults' lives");migrated.AssertInvariants();
            var contact=Empty();contact.externalMotion=true;var eater=Animal(contact,tree,.8f,.8f);Vector2 tp=VegetationField.TreePoint(tree,contact.state.seed);
            eater.position=tp-Vector2.up*eater.genome.size;eater.bodyHeight=Simulation.Height(tp)+VegetationField.LeafHeight(tree,contact.state)+.5f+eater.genome.size*.1f;
            Set(contact,tree,FoodKind.Leaves,5);contact.Graze(eater,1);Check(eater.gutRaw!=null&&eater.gutRaw[1]>0,"Leaf contact does not feed");
            Set(contact,tree,FoodKind.Leaves,0);Set(contact,tree,FoodKind.Fruit,3);eater.bodyHeight=Simulation.Height(tp)+VegetationField.FruitHeight(tree,contact.state)+eater.genome.size*.1f;
            contact.Graze(eater,1);Check(eater.gutRaw!=null&&eater.gutRaw[2]>0,"Fruit contact does not feed");contact.AssertInvariants();
            hard.externalMotion=true;weak.position=VegetationField.Center(seeds)-Vector2.up*weak.genome.size;weak.bodyHeight=Simulation.Height(VegetationField.Center(seeds))+.15f+weak.genome.size*.1f;
            hard.Graze(weak,1);Check(weak.gutRaw!=null&&weak.gutRaw[3]>0,"Opened seed does not feed");hard.AssertInvariants();
            var report=new {passed=true,grassT90=p.grassTime,grassCapacity=p.grass,fruitWithLeaves=full,fruitWithoutLeaves=stripped.state.fruits[tree],recoveryPartitionInvariant=true,hardSeedsNeedJaw=true,noRemoteFood=true,allocationFair=true,leafFruitSeedContacts=true,migratedPopulation=count};File.WriteAllText("Validation/resource-economy-rules.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
        }
    }
}
