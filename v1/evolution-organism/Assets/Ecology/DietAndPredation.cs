using System;
using System.Collections.Generic;
using UnityEngine;
namespace Ecology
{
    public partial class Simulation
    {
        public Func<Creature,Creature,bool> lineOfSight;
        public static float MassScale(Genome g){float mass=Mathf.Pow(g.size/.42f,3)*g.width*g.length*g.bodyDepth*g.density*BodyPlan.Measure(g).volume*(.92f+.08f*g.gutSize);return Mathf.Max(.12f,mass);}
        public static double TissueForGenome(Genome g)
        {
            double mass=MassScale(g);foreach(var a in g.appendages)mass+=AppendageShape.Mass(a)*(a.paired?2:1);
            foreach(var w in g.wings)mass+=w.Mass*(w.paired?2:1);
            return mass*2*(.85+.15*g.plantEfficiency+.03*g.fiberDigest+.025*g.trophicBias*g.trophicBias);
        }
        public static float MaxHealth(Creature c)=>5*Mathf.Pow(MassScale(c.genome),.75f);
        public static float PlantIntakeLimit(Creature c)=>SustainableIntake(c,FoodKind.Grass,RawIntake(c,FoodKind.Grass))*Assimilation(c.genome,FoodKind.Grass,.8f);
        public bool PlantDietInsufficient(Creature c)=>PlantIntakeLimit(c)<Maintenance(c);
        public float DetectionRange(Creature c)=>c.genome.sense*c.genome.caution;
        bool CanSee(Creature observer,Creature target)
        {
            float vertical=externalMotion?target.bodyHeight-observer.bodyHeight:0;
            if((target.position-observer.position).sqrMagnitude+vertical*vertical>DetectionRange(observer)*DetectionRange(observer))return false;
            if(lineOfSight!=null)return lineOfSight(observer,target);
            float a=Mathf.Max(observer.bodyHeight,GroundHeight(observer.position)+observer.genome.size),b=Mathf.Max(target.bodyHeight,GroundHeight(target.position)+target.genome.size);
            for(int i=1;i<8;i++){float t=i/8f;if(GroundHeight(Vector2.Lerp(observer.position,target.position,t))>Mathf.Lerp(a,b,t)+.15f)return false;}
            return true;
        }
        bool CanHunt(Creature hunter,Creature prey)=>hunter!=prey && prey.health>0 && hunter.health>0 &&
            hunter.id!=prey.mother && hunter.id!=prey.father && prey.id!=hunter.mother && prey.id!=hunter.father &&
            HuntProspect(hunter,prey)>.15f;
        public static float HuntProspect(Creature hunter,Creature prey)
        {
            float attack=.8f*hunter.genome.muscle*hunter.genome.bite*hunter.genome.width*hunter.genome.density*Mathf.Pow(hunter.genome.size/.42f,2);
            float counter=.8f*prey.genome.muscle*prey.genome.bite*prey.genome.width*prey.genome.density*Mathf.Pow(prey.genome.size/.42f,2);
            float attackTime=Mathf.Max(.1f,prey.health)/Mathf.Max(.001f,attack),retaliationTime=Mathf.Max(.1f,hunter.health)/Mathf.Max(.001f,counter);
            float survival=Mathf.Clamp01(retaliationTime/Mathf.Max(1,attackTime)*.65f);
            float speed=Mathf.Max(.005f,hunter.actualSpeed),escape=Mathf.Max(.005f,prey.actualSpeed);
            return survival*(.3f+.7f*Mathf.Clamp01(speed/escape*.6f))*Mathf.Clamp01(hunter.energy/Mathf.Max(.01f,CapacityForGenome(hunter.genome)*.3f));
        }
        bool WantsMeat(Creature c)
        {
            int cell=VegetationField.Index(c.position);
            return c.energy+GutPotential(c)<Capacity(c)*.72f && (PlantDietInsufficient(c)||KnownPlantDeficit(c)||c.energy<Capacity(c)*.25f&&(cell<0||state.grass[cell]<.01));
        }
        double Credit(Creature c,double available,double limit)
        {
            double portion=Math.Min(Math.Max(0,available),Math.Max(0,limit));float before=c.energy;
            float after=(float)Math.Min(Capacity(c),(double)before+portion);
            if((double)after-before>portion)after=BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(after)-1);
            c.energy=Mathf.Max(before,after);return (double)c.energy-before;
        }
        void RecordFeeding(Creature c)
        {
            bool eating=c.feeding!="未进食";
            if(eating&&!c.ateLastStep){c.meals++;state.eaten++;}c.ateLastStep=eating;
        }
        void DecayCarcasses(float dt)
        {
            for(int i=state.foods.Count-1;i>=0;i--){var f=state.foods[i];double before=f.energy;f.energy*=Math.Exp(-dt/180.0);state.spentEnergy+=before-f.energy;
                if(f.energy<.01){state.spentEnergy+=f.energy;state.foods.RemoveAt(i);presentationRevision++;}}
        }
        void EatCarcass(Creature c,float dt)
        {
            if(c.foodTarget==0)return;var f=state.foods.Find(x=>x.id==c.foodTarget);
            if(f==null){c.foodTarget=0;c.decisionTimer=0;return;}
            if((f.position-c.position).sqrMagnitude>Mathf.Pow(c.genome.size+.5f,2) ||
                externalMotion&&Mathf.Abs(c.bodyHeight-GroundHeight(f.position))>c.genome.size*2+.4f)return;
            double stock=f.energy;double gain=EatRaw(c,FoodKind.Meat,ref stock,RawIntake(c,FoodKind.Meat)*dt,Assimilation(c.genome,FoodKind.Meat),0);f.energy=stock;
            if(gain>0)c.feeding="吃肉";
            if(f.energy<.01){state.spentEnergy+=f.energy;state.foods.Remove(f);presentationRevision++;c.foodTarget=0;c.decisionTimer=0;}
        }
        void GiveUp(Creature c)
        {if(c.preyTarget!=0)ExperienceMemory.FailedRoute(c,c.lastSeenPrey);c.preyTarget=0;c.huntTime=c.noProgressTime=c.lostPreyTime=0;c.huntCooldown=6;c.decisionTimer=0;c.action="放弃追捕";}
        void TrackPrey(Creature c,float dt)
        {
            if(c.preyTarget==0)return;var prey=Find(c.preyTarget);
            if(prey==null||!CanHunt(c,prey)||c.energy>Capacity(c)*.95f){GiveUp(c);return;}
            c.huntTime+=dt;
            if(CanSee(c,prey)){
                c.lostPreyTime=0;c.lastSeenPrey=prey.position;float d=(prey.position-c.position).magnitude;
                if(d<c.bestPreyDistance-.02f){c.bestPreyDistance=d;c.noProgressTime=0;}else c.noProgressTime+=dt;
            }else c.lostPreyTime+=dt;
            c.goal=c.lastSeenPrey;
            if(c.huntTime>=60||c.noProgressTime>=10||c.lostPreyTime>=2)GiveUp(c);
        }
        void DecideDiet(Creature c)
        {
            if(c.breedingPartner==0&&(!CanMate(c)||c.preyTarget!=0))ReleaseMate(c);
            // Hysteresis prevents a frightened animal oscillating at the detection boundary.
            var threat=Find(c.threatTarget);
            if(threat!=null&&CanHunt(threat,c)&&WantsMeat(threat)&&CanSee(c,threat)){Flee(c,threat);return;}
            c.threatTarget=0;
            float dangerDistance=float.MaxValue;
            foreach(var other in state.creatures)if(CanHunt(other,c)&&WantsMeat(other)&&CanSee(c,other)){
                float distance=(other.position-c.position).sqrMagnitude;if(distance<dangerDistance){threat=other;dangerDistance=distance;}}
            if(dangerDistance<float.MaxValue){Flee(c,threat);return;}
            if(c.breedingPartner!=0){c.action="繁殖中";return;}
            for(int i=0;i<c.memoryCount;i++){var m=c.memories[i];if(m.kind!=ExperienceKind.Danger||m.expiresAt<=c.age||c.age-m.observedAt>8)continue;
                if((c.position-m.point).sqrMagnitude<36){var away=(c.position-m.point).normalized;if(away.sqrMagnitude<.1f)away=Vector2.right;
                    ReleaseMate(c);c.mateSearchUntil=0;c.goal=c.position+away*6;c.foodTarget=c.preyTarget=0;c.action="远离记忆中的危险";return;}}

            if(c.preyTarget!=0){
                if(!c.plantBudgetKnown||c.age-c.plantBudgetAt>4)RecordPlantBudget(c,BestPlant(c));
                if(WantsMeat(c)){c.action="追捕";return;}
                // Becoming satiated or finding profitable plants is not a failed route.
                c.preyTarget=0;c.huntTime=c.noProgressTime=0;c.huntCooldown=Mathf.Max(c.huntCooldown,5);
            }
            c.foodTarget=0;c.plantTarget=-1;c.leafGoal=false;
            FoodQuote plantChoice=default;bool plantAssessed=false;
            if(WantsMeat(c)){
                plantChoice=BestPlant(c);RecordPlantBudget(c,plantChoice);plantAssessed=true;Food meat=null;FoodQuote bestMeat=new FoodQuote{score=plantChoice.score};float range=DetectionRange(c);
                foreach(var f in state.foods)if((f.position-c.position).sqrMagnitude<=range*range){var q=MeatQuote(c,f.position,f.energy);if(q.accessible&&q.score>bestMeat.score){bestMeat=q;meat=f;}}
                if(meat!=null){c.foodTarget=meat.id;c.goal=meat.position;c.action="寻找肉食";c.expectedFoodRate=bestMeat.netRate;c.foodScore=bestMeat.score;c.foodTravelCost=bestMeat.travelCost;c.foodReason="肉食预期收益高于可达植物";return;}
                if(c.huntCooldown<=0){Creature prey=null;FoodQuote hunt=new FoodQuote{score=plantChoice.score};
                    foreach(var other in state.creatures)if(CanHunt(c,other)&&CanSee(c,other)&&!ExperienceMemory.RouteBlocked(c,other.position)){
                        if(other.bodyHeight-GroundHeight(other.position)>StandingReach(c.genome)+.5f&&WingPotential(c.genome)<.7f)continue;
                        float success=HuntProspect(c,other);
                        var q=MeatQuote(c,other.position,(other.energy+other.tissueEnergy+GutStock(other))*.8,success,other.bodyHeight-GroundHeight(other.position));
                        if(q.accessible&&q.score>hunt.score){hunt=q;prey=other;}
                    }
                    if(prey!=null){c.preyTarget=prey.id;c.lastSeenPrey=prey.position;c.goal=prey.position;c.bestPreyDistance=(prey.position-c.position).magnitude;c.huntTime=c.noProgressTime=c.lostPreyTime=0;c.action="追捕";c.expectedFoodRate=hunt.netRate;c.foodScore=hunt.score;c.foodTravelCost=hunt.travelCost;c.foodReason="追捕折算失败风险后仍优于植物";return;}
                }
            }
            if(c.age<c.disperseUntil&&c.energy>Capacity(c)*.35f){c.action=c.generation>1&&c.age<70?"幼体离群":"繁殖后分散";Separate(c);return;}
            if(TryMateBehavior(c))return;
            if(WantsMeat(c)&&TrySignalInvestigation(c,true))return;
            if(plantAssessed)ApplyPlant(c,plantChoice);else ChoosePlant(c);

        }
        void UpdateFlightGoal(Creature c)
        {
            float ground=GroundHeight(c.position),belly=BodyPlan.BellyDepth(c.genome);c.goalHeight=GroundHeight(c.goal)+belly+.04f;c.flightRequested=false;
            if(c.genome.WingCount==0)return;
            if(c.energy<Capacity(c)*.25f){
                if(c.bodyHeight-ground-belly>.3f){c.goal=c.position;c.goalHeight=ground+belly+.05f;c.action="储能不足 · 降落";}
                return;
            }
            if(c.mateTarget!=0){var mate=Find(c.mateTarget);if(mate!=null)c.goalHeight=mate.bodyHeight;}
            else if(c.preyTarget!=0){var prey=Find(c.preyTarget);if(prey!=null)c.goalHeight=prey.bodyHeight;}
            else if(c.leafGoal&&c.plantTarget>=0)c.goalHeight=GroundHeight(c.goal)+(c.plantKind==(int)FoodKind.Fruit?VegetationField.FruitHeight(c.plantTarget,state):VegetationField.LeafHeight(c.plantTarget,state))+.35f;
            else if(c.threatTarget!=0)c.goalHeight=Mathf.Max(ground,GroundHeight(c.goal))+belly+2;
            // Ground grazing and mating do not force continuous expensive hovering.
            float potential=WingPotential(c.genome);
            bool canAttempt=potential>=.7f||c.maxFlightHeight>.3f||c.bodyHeight-ground-belly>.5f;
            c.flightRequested=canAttempt&&(c.threatTarget!=0||c.leafGoal||c.goalHeight>bodyLevel(c)+.7f||(c.goal-c.position).sqrMagnitude>36&&potential>=.7f&&c.action!="草地生活"&&c.energy>Capacity(c)*.35f);
            if(c.flightRequested&&!c.leafGoal&&c.mateTarget==0&&c.preyTarget==0)c.goalHeight=Mathf.Max(c.goalHeight,ground+belly+1.2f);
            c.goalHeight=Mathf.Min(c.goalHeight,Mathf.Max(ground,GroundHeight(c.goal))+12);
        }
        float bodyLevel(Creature c)=>c.bodyHeight>0?c.bodyHeight:GroundHeight(c.position)+c.genome.size;
        readonly Dictionary<int,int> grazingPatchCounts=new Dictionary<int,int>();
        readonly Dictionary<int,int> grazingCreaturePatches=new Dictionary<int,int>();
        int GrazersAtPatch(int cell,int slot){int key=cell*LocalGrass.Count+slot;if(grazerCountsReady)return grazingPatchCounts.TryGetValue(key,out int n)?n:0;int count=0;foreach(var other in state.creatures){var mouth=Mouth(other);var p=new Vector2(mouth.x,mouth.z);if(VegetationField.Index(p)==cell&&LocalGrass.Slot(cell,p)==slot)count++;}return count;}
        bool OccupiesPatch(Creature c,int cell,int slot){if(grazerCountsReady)return grazingCreaturePatches.TryGetValue(c.id,out int key)&&key==cell*LocalGrass.Count+slot;var mouth=Mouth(c);var p=new Vector2(mouth.x,mouth.z);return VegetationField.Index(p)==cell&&LocalGrass.Slot(cell,p)==slot;}
        readonly int[] grazerCounts=new int[VegetationField.Count];bool grazerCountsReady;
        int GrazersAt(int cell){if(grazerCountsReady)return grazerCounts[cell];int n=0;foreach(var other in state.creatures)if(VegetationField.Index(other.position)==cell)n++;return n;}
        void Separate(Creature c)
        {
            Vector2 away=Vector2.zero;
            foreach(var other in state.creatures){if(other==c)continue;Vector2 delta=c.position-other.position;float d=delta.magnitude;
                if(d<2.2f){if(d<.01f)delta=c.id<other.id?Vector2.right:Vector2.left;away+=delta.normalized*(2.2f-d);}}
            if(away.sqrMagnitude>.01f){Vector2 goal=c.position+away.normalized*4;if(GroundHeight(goal)>.3f&&GroundSlope(goal)<.6f)c.goal=goal;}
        }
        void Flee(Creature c,Creature threat)
        {
            ExperienceMemory.Danger(c,threat.position,threat.id);
            if(c.breedingPartner!=0)CancelBreeding(c,Find(c.breedingPartner));
            if(c.preyTarget!=0)GiveUp(c);
            ReleaseMate(c);c.mateSearchUntil=0;c.threatTarget=threat.id;c.foodTarget=0;
            Vector2 direction=(c.position-threat.position).normalized;if(direction.sqrMagnitude<.1f)direction=Vector2.right;
            c.goal=c.position+direction*DetectionRange(c)*1.3f;c.action="逃离威胁";
        }
        readonly Creature[] predationParticipants=new Creature[PopulationBudget];
        void ResolvePredation(float dt)
        {
            // Capture order because kills remove prey immediately. Reuse storage, then release dead references.
            int count=state.creatures.Count;state.creatures.CopyTo(predationParticipants);
            try{for(int i=0;i<count;i++){
                var hunter=predationParticipants[i];
                if(hunter.preyTarget==0||hunter.attackCooldown>0||hunter.health<=0||hunter.energy<=.001f)continue;var prey=Find(hunter.preyTarget);
                if(prey==null||!CanHunt(hunter,prey)||!CanSee(hunter,prey))continue;
                if((prey.position-hunter.position).sqrMagnitude>Mathf.Pow(prey.genome.size+hunter.genome.size+.12f,2))continue;
                if(externalMotion&&Mathf.Abs(prey.bodyHeight-hunter.bodyHeight)>prey.genome.size+hunter.genome.size+.4f)continue;
                hunter.attackCooldown=1;Charge(hunter,.008f*hunter.genome.muscle*Mathf.Pow(hunter.genome.size/.42f,2));
                prey.health-=.8f*hunter.genome.muscle*hunter.genome.bite*hunter.genome.width*hunter.genome.density*Mathf.Pow(hunter.genome.size/.42f,2);prey.decisionTimer=0;
                if(prey.health>0&&prey.energy>.001f){
                    float response=.3f*prey.genome.muscle*prey.genome.bite*prey.genome.width*prey.genome.density*Mathf.Pow(prey.genome.size/.42f,2);
                    Charge(prey,.004f*prey.genome.muscle);hunter.health-=response;ExperienceMemory.Danger(prey,hunter.position,hunter.id);
                }
                if(prey.health<=0){hunter.kills++;RemoveCreature(prey,true);hunter.preyTarget=0;hunter.decisionTimer=0;
                    if(state.foods.Count>0){var corpse=state.foods[state.foods.Count-1];hunter.foodTarget=corpse.id;hunter.goal=corpse.position;hunter.action="捕获 · 进食";}}
            }}finally{Array.Clear(predationParticipants,0,count);}
        }
        void RemoveCreature(Creature c,bool hunted)
        {
            if(c.breedingPartner!=0)CancelBreeding(c,Find(c.breedingPartner));
            RecordDeath(c,hunted);ReleaseMate(c);
            double available=Math.Max(0,c.energy)+c.tissueEnergy+GutStock(c);
            if(state.foods.Count<FoodBudget){double edible=available*.8;state.spentEnergy+=available-edible;
                state.foods.Add(new Food{id=state.nextFoodId++,position=c.position,energy=edible,created=state.time,kind=1});}
            else state.deathEnergy+=available;
            state.creatures.Remove(c);presentationRevision++;state.deaths++;if(hunted)state.predationDeaths++;else if(c.energy<=.001f)state.starvationDeaths++;else if(c.age>c.lifespan)state.ageDeaths++;
        }
    }
}
