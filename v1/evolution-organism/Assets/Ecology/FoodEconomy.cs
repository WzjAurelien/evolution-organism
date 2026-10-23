using System;
using System.Collections.Generic;
using UnityEngine;
namespace Ecology
{
    public struct FoodQuote
    {
        public FoodKind kind;public int cell,grassSlot;public Vector2 point;public float height,rawRate,efficiency,handling,netRate,confidence,travelSeconds,travelCost,score;public double stock;public bool accessible,remembered;
        string reasonText;public float availableJaw,requiredJaw;
        public string reason {get=>reasonText=="咬力不足"?$"咬力不足 {availableJaw:F2}/{requiredJaw:F2}":reasonText;set=>reasonText=value;}
    }
    public partial class Simulation
    {
        public static string FoodName(FoodKind k)=>k==FoodKind.Grass?"草":k==FoodKind.Leaves?"树叶":k==FoodKind.Fruit?"果实":k==FoodKind.Seeds?"硬种子":"肉";
        public static float Assimilation(Genome g,FoodKind k,float fiber=.8f)
        {
            float t=g.trophicBias,u=g.fiberDigest;
            return k==FoodKind.Grass?.18f+.72f*t*(1-.6f*fiber*(1-u)):k==FoodKind.Leaves?.12f+.78f*t*(1-.9f*(1-u)):k==FoodKind.Fruit?.72f+.15f*(1-Mathf.Abs(2*t-1)):k==FoodKind.Seeds?.25f+.65f*t*(.65f+.35f*u):.2f+.75f*(1-t);
        }
        public static float RawIntake(Creature c,FoodKind k)
        {
            if(k==FoodKind.Meat)return .35f*Mathf.Pow(c.genome.size/.42f,2);
            float baseRate=k==FoodKind.Fruit?.10f:k==FoodKind.Seeds?.11f:.065f;
            return baseRate*Mathf.Pow(c.genome.size/.42f,2.1f)*Mathf.Sqrt(c.genome.width)*c.genome.plantEfficiency*c.genome.gutSize;
        }
        public static float JawForce(Genome g)=>g.bite*g.muscle*g.width*g.density*Mathf.Pow(g.size/.42f,2);
        public static Vector3 MouthOffset(Genome g)
        {
            var local=new Vector3(0,-g.size*.1f*g.bodyDepth,g.size*g.length);
            if(BodyPlan.Expressed(g)){local.z=BodyPlan.Max(g)*BodyPlan.Scale(g).z;local.y=g.sections[g.sections.Count-1].offsetY*BodyPlan.Scale(g).y;}
            return local;
        }
        public Vector3 Mouth(Creature c)
        {
            float y=externalMotion?c.bodyHeight:GroundHeight(c.position)+BodyPlan.BellyDepth(c.genome);
            return new Vector3(c.position.x,y,c.position.y)+c.rotation*MouthOffset(c.genome);
        }
        static Vector2 GroundTarget(int cell,Vector2 from)
        {
            Vector2 center=VegetationField.Center(cell);return new Vector2(Mathf.Clamp(from.x,center.x-3.5f,center.x+3.5f),Mathf.Clamp(from.y,center.y-3.5f,center.y+3.5f));
        }
        public static float StandingReach(Genome g)
        {
            float height=BodyPlan.BellyDepth(g);if(SupportingLegs(g)>=4)foreach(var a in g.appendages)height=Mathf.Max(height,a.length*.83f-BodyMorphology.Socket(g,a,1).y);
            return height-g.size*.1f*g.bodyDepth;
        }
        public static float WingPotential(Genome g)
        {
            // A planning upper bound, never a physical force or a flight permission.
            float lift=0,inertial=0;foreach(var w in g.wings){float n=w.paired?2:1,omega=w.frequency*2*Mathf.PI,amplitude=w.amplitude*Mathf.Deg2Rad;
                float speed=w.span*.65f*omega*amplitude;lift+=n*.5f*1.225f*w.Shape.Area*speed*speed*.8f*.35f;inertial+=n*w.Mass*w.span*w.span/3*omega*omega*amplitude;}
            float torque=7*g.muscle*g.metabolism*g.width*g.density*BodyPlan.Measure(g).strength*Mathf.Pow(g.size/.42f,2),mass=MassScale(g);
            foreach(var a in g.appendages)mass+=AppendageShape.Mass(a)*(a.paired?2:1);foreach(var w in g.wings)mass+=w.Mass*(w.paired?2:1);
            return lift*Mathf.Pow(Mathf.Min(1,torque/Mathf.Max(.001f,inertial)),2)/Mathf.Max(.001f,mass*Physics.gravity.magnitude);
        }
        public FoodQuote QuoteFood(Creature c,int cell,FoodKind kind,bool contact=false,float wingPotential=-1,float standingReach=-1,float maintenance=-1,int grassSlot=-1)
        {
            var q=new FoodQuote{kind=kind,cell=cell,reason="没有资源"};if(cell<0||cell>=VegetationField.Count||kind==FoodKind.Meat)return q;
            VegetationField.Regrow(state,cell);var patch=ResourcePatch.At(cell,state);q.stock=VegetationField.Stock(state,kind)[cell];q.efficiency=Assimilation(c.genome,kind,patch.fiber);
            q.point=kind==FoodKind.Leaves||kind==FoodKind.Fruit?VegetationField.TreePoint(cell,state.seed):kind==FoodKind.Seeds?VegetationField.Center(cell):GroundTarget(cell,c.position);
            q.height=kind==FoodKind.Leaves?VegetationField.LeafHeight(cell,state):kind==FoodKind.Fruit?VegetationField.FruitHeight(cell,state):.18f;
            Vector3 mouth=kind==FoodKind.Grass||contact?Mouth(c):default;
            if(kind==FoodKind.Grass)q.grassSlot=LocalGrass.Slot(cell,new Vector2(mouth.x,mouth.z));
            if(q.stock<(kind==FoodKind.Fruit?.05:.005)){q.reason=q.stock>0?"尚未成熟":"没有资源";return q;}
            q.point=kind==FoodKind.Leaves||kind==FoodKind.Fruit?VegetationField.TreePoint(cell,state.seed):kind==FoodKind.Seeds?VegetationField.Center(cell):GroundTarget(cell,c.position);
            if(kind==FoodKind.Grass){
                var from=new Vector2(mouth.x,mouth.z);
                q.grassSlot=contact?LocalGrass.Slot(cell,from):grassSlot>=0&&grassSlot<LocalGrass.Count?grassSlot:LocalGrass.Choose(state,cell,from,(maintenance>=0?maintenance:Maintenance(c))/Mathf.Max(.05f,q.efficiency),RawIntake(c,kind));
                q.stock=LocalGrass.Stock(state,cell,q.grassSlot);
                q.point=LocalGrass.Center(cell,q.grassSlot);
                // Keep a grazer still only while its mouth is over an adequate patch.
                if(VegetationField.Index(from)==cell&&LocalGrass.Slot(cell,from)==q.grassSlot)q.point=c.position;
                if(q.stock<LocalGrass.MinStock){q.reason="局部草斑已吃空";return q;}
            }
            float ground=GroundHeight(q.point);q.height=kind==FoodKind.Leaves?VegetationField.LeafHeight(cell,state):kind==FoodKind.Fruit?VegetationField.FruitHeight(cell,state):.18f;
            q.efficiency=Assimilation(c.genome,kind,patch.fiber);q.rawRate=RawIntake(c,kind)*(float)(q.stock/(q.stock+Math.Max(kind==FoodKind.Grass?.005:.05,patch.Capacity(kind)*.12/(kind==FoodKind.Grass?LocalGrass.Count:1))));q.handling=kind==FoodKind.Seeds?.008f*patch.hardness:kind==FoodKind.Leaves?.0015f:0;
            if(kind==FoodKind.Seeds){float jaw=JawForce(c.genome);if(jaw<patch.hardness){q.reason="咬力不足";q.availableJaw=jaw;q.requiredJaw=patch.hardness;q.rawRate=0;return q;}q.rawRate/=1+patch.hardness*.4f;}
            if(contact){
                Vector2 flat=new Vector2(mouth.x,mouth.z);bool hit;
                if(kind==FoodKind.Grass)hit=VegetationField.Index(flat)==cell&&LocalGrass.Slot(cell,flat)==q.grassSlot&&ground>.3f&&mouth.y-GroundHeight(flat)>=-.1f&&mouth.y-GroundHeight(flat)<=.45f;
                else if(kind==FoodKind.Seeds)hit=(flat-q.point).sqrMagnitude<1.2f*1.2f&&Mathf.Abs(mouth.y-ground-.15f)<.5f;
                else{float radius=kind==FoodKind.Fruit?.4f:Mathf.Pow(Mathf.Clamp01((float)(q.stock/Math.Max(.01,patch.leaves))),1f/3);hit=(flat-q.point).sqrMagnitude<Mathf.Pow(radius+c.genome.size*.25f,2)&&Mathf.Abs(mouth.y-ground-q.height-(kind==FoodKind.Leaves?.5f:0))<(kind==FoodKind.Leaves?.65f:.4f);}
                if(!hit){q.reason="嘴部未接触";return q;}q.confidence=1;
            }else{
                q.confidence=1;
                if(kind==FoodKind.Leaves||kind==FoodKind.Fruit){float reach=standingReach>=0?standingReach:StandingReach(c.genome);if(q.height>reach+.45f){
                    if(wingPotential<0)wingPotential=WingPotential(c.genome);
                    if(c.maxFlightHeight+.4f>=q.height)q.confidence=.9f;
                    else if(wingPotential>=.7f)q.confidence=Mathf.Lerp(.2f,.75f,Mathf.InverseLerp(.7f,2,wingPotential));
                    else{q.reason="高度不可达";return q;}
                }}
                if(patch.slope>1.1f&&c.maxFlightHeight<1&&wingPotential<.7f){q.reason="地形不可达";return q;}
            }
            q.accessible=true;q.reason="可获取";q.netRate=SustainableIntake(c,kind,q.rawRate)*(q.efficiency-q.handling);return q;
        }
        double EatRaw(Creature c,FoodKind kind,ref double stock,double quota,float efficiency,float handling)
        {
            return Swallow(c,kind,ref stock,quota,efficiency,handling);
        }
        double EatPlant(Creature c,FoodQuote q,double quota)
        {
            var stocks=VegetationField.Stock(state,q.kind);
            if(q.kind==FoodKind.Grass){LocalGrass.Get(state,q.cell);quota=Math.Min(quota,LocalGrass.Stock(state,q.cell,q.grassSlot));}
            double before=stocks[q.cell],gain=EatRaw(c,q.kind,ref stocks[q.cell],quota,q.efficiency,q.handling);
            if(q.kind==FoodKind.Grass)LocalGrass.Consume(state,q.cell,q.grassSlot,before-stocks[q.cell]);
            q.stock=q.kind==FoodKind.Grass?LocalGrass.Stock(state,q.cell,q.grassSlot):stocks[q.cell];
            if(q.stock<.00001||c.age>=c.nextFoodMemoryAt){ObservePlant(c,q);c.nextFoodMemoryAt=c.age+2;}
            return gain;
        }
        static int PoolKey(FoodQuote q)=>q.cell*(LocalGrass.Count+4)+(q.kind==FoodKind.Grass?4+q.grassSlot:(int)q.kind);
        struct FoodPool{public double stock,demand;}
        readonly Dictionary<int,FoodPool> foodPools=new Dictionary<int,FoodPool>();
        readonly FoodQuote[] foodChoices=new FoodQuote[PopulationBudget];readonly float[] foodTime=new float[PopulationBudget];readonly int[] triedFoods=new int[PopulationBudget];
        FoodQuote BestContact(Creature c,int tried)
        {
            var mouth=Mouth(c);int a=VegetationField.Index(new Vector2(mouth.x,mouth.z)),b=VegetationField.Index(c.position);FoodQuote best=default;
            for(int k=0;k<4;k++){if((tried&(1<<k))!=0)continue;for(int j=0;j<(a==b?1:2);j++){int cell=j==0?a:b;var q=QuoteFood(c,cell,(FoodKind)k,true);if(q.accessible&&q.netRate>best.netRate)best=q;}}
            return best;
        }
        void GrazeAll(float dt)
        {
            int n=state.creatures.Count;for(int i=0;i<n;i++){foodTime[i]=dt;triedFoods[i]=0;}
            for(int pass=0;pass<4;pass++){
                foodPools.Clear();for(int i=0;i<n;i++){
                    var c=state.creatures[i];var q=BestContact(c,triedFoods[i]);foodChoices[i]=q;if(!q.accessible||foodTime[i]<=0)continue;triedFoods[i]|=1<<(int)q.kind;
                    int key=PoolKey(q);if(!foodPools.TryGetValue(key,out var pool)){pool=new FoodPool{stock=q.stock};foodPools[key]=pool;}
                    pool.demand+=Math.Min(q.rawRate*foodTime[i],Math.Min(IntakeRoom(c),Math.Max(0,Capacity(c)-c.energy-GutPotential(c))/q.efficiency));
                    foodPools[key]=pool;
                }
                for(int i=0;i<n;i++){
                    var c=state.creatures[i];var q=foodChoices[i];if(!q.accessible||foodTime[i]<=0)continue;var pool=foodPools[PoolKey(q)];double quota=Math.Min(q.rawRate*foodTime[i],Math.Min(IntakeRoom(c),Math.Max(0,Capacity(c)-c.energy-GutPotential(c))/q.efficiency))*Math.Min(1,pool.stock/Math.Max(.000000001,pool.demand));
                    double gain=EatPlant(c,q,quota);foodTime[i]-=(float)(gain/q.efficiency/Math.Max(.000001f,q.rawRate));
                }
            }
        }
        public void Graze(Creature c,float dt)
        {
            int tried=0;for(int p=0;p<4&&dt>0;p++){var q=BestContact(c,tried);if(!q.accessible)break;tried|=1<<(int)q.kind;double gain=EatPlant(c,q,q.rawRate*dt);dt-=(float)(gain/q.efficiency/Math.Max(.000001f,q.rawRate));}
        }

        public FoodQuote ScoreFood(Creature c,FoodQuote q,float wingPotential=-1,float standingReach=-1,float maintenance=-1,float groundGrade=-1)
        {
            if(!q.accessible){q.score=float.NegativeInfinity;return q;}
            if(c.navigation!=null&&c.age<c.navigation.deferredUntil&&(q.point-c.navigation.deferredGoal).sqrMagnitude<.04f){q.accessible=false;q.reason="路线规划暂缓，先探索其他目标";q.score=float.NegativeInfinity;return q;}
            q.netRate=SustainableIntake(c,q.kind,q.rawRate)*(q.efficiency-q.handling);
            float distance=(q.point-c.position).magnitude,slope=ResourcePatch.At(q.cell,state).slope;maintenance=maintenance>=0?maintenance:Maintenance(c);
            float ascent=0,previous=ResourcePatch.At(Mathf.Clamp(VegetationField.Index(c.position),0,VegetationField.Count-1),state).groundHeight,maxSlope=slope;bool water=false;
            for(int step=1;step<=3;step++){Vector2 sample=Vector2.Lerp(c.position,q.point,step/3f);int sampleCell=Mathf.Clamp(VegetationField.Index(sample),0,VegetationField.Count-1);var route=ResourcePatch.At(sampleCell,state);float h=route.groundHeight;ascent+=Mathf.Max(0,h-previous);previous=h;maxSlope=Mathf.Max(maxSlope,route.slope);water|=h<.25f;}
            float reach=standingReach>=0?standingReach:StandingReach(c.genome);bool airTrip=q.height>reach+.45f;
            var navigation=c.navigation;bool known=navigation!=null&&navigation.Matches(c)&&(navigation.goal-q.point).sqrMagnitude<.04f;
            if(!airTrip&&known&&navigation.status==RouteStatus.Unreachable){q.accessible=false;q.reason="已验证地形不可达";q.score=float.NegativeInfinity;return q;}
            // A blocked straight line is not an unreachable destination. Only the selected goal runs A*.
            // Until it is explored, price the uncertainty and possible detour rather than assuming flight.
            bool detour=!airTrip&&(water||maxSlope>(groundGrade>=0?groundGrade:GroundMobility.For(c).grade));
            float observedSpeed=airTrip?c.learnedAirSpeed:c.learnedGroundSpeed;
            bool currentlyAir=c.genome.WingCount>0&&c.bodyHeight-GroundHeight(c.position)-BodyPlan.BellyDepth(c.genome)>.3f;
            float speed=Mathf.Max(.005f,observedSpeed>.003f?observedSpeed:currentlyAir==airTrip&&c.actualSpeed>.003f?c.actualSpeed:.025f*c.genome.speed);
            float routeLength=!airTrip&&known&&navigation.status==RouteStatus.Following?navigation.Remaining(c.position)+(navigation.complete?0:(navigation.goal-navigation.points[navigation.count-1]).magnitude):distance*(1+Mathf.Min(maxSlope,1)*.8f+(detour?.5f:0)),knownCost=airTrip?c.learnedAirCost:c.learnedGroundCost;
            if(!airTrip&&known&&navigation.status==RouteStatus.Following)ascent=navigation.ascent;
            q.travelSeconds=routeLength/speed;int rivals=q.remembered?0:q.kind==FoodKind.Grass?Mathf.Max(0,GrazersAtPatch(q.cell,q.grassSlot)-(OccupiesPatch(c,q.cell,q.grassSlot)?1:0)):Mathf.Max(0,GrazersAt(q.cell)-(VegetationField.Index(c.position)==q.cell?1:0));float visitSeconds=Mathf.Clamp(90+q.travelSeconds,90,600);double raw=Math.Min(q.stock/(1+rivals*.65),q.rawRate*visitSeconds);
            float eating=(float)raw/Mathf.Max(.000001f,SustainableIntake(c,q.kind,q.rawRate)),travelWork=.002f*MassScale(c.genome)+speed*.025f;
            float hover=0,verticalSeconds=0;if(q.height>reach+.45f){hover=.004f*15*c.genome.muscle*c.genome.width*c.genome.density*Mathf.Pow(c.genome.size/.42f,2);verticalSeconds=Mathf.Max(0,q.height-reach)/.2f;q.travelSeconds+=verticalSeconds;}
            float movementCost=knownCost>0?knownCost*routeLength+hover*verticalSeconds:(travelWork+hover)*q.travelSeconds;
            q.travelCost=q.travelSeconds*maintenance+movementCost+.025f*MassScale(c.genome)*Physics.gravity.magnitude*ascent;float failure=(1-q.confidence)*Capacity(c)*.08f;
            q.score=((float)raw*q.efficiency*q.confidence-(float)raw*q.handling-q.travelCost-(maintenance+hover)*eating-failure)/Mathf.Max(1,q.travelSeconds+eating);
            q.score-=ExperienceMemory.Risk(c,q.point)*maintenance*4;
            if(ExperienceMemory.RouteBlocked(c,q.point)){q.accessible=false;q.reason="近期路线受阻";q.score=float.NegativeInfinity;}
            if(q.travelCost>c.energy*.85f){q.accessible=false;q.reason="储能不足以赶路";q.score=float.NegativeInfinity;}return q;
        }
        FoodQuote BestPlant(Creature c)
        {
            RefreshKnownFood(c);
            int current=VegetationField.Index(c.position);if(current<0)return new FoodQuote{score=float.NegativeInfinity};
            FoodQuote best=new FoodQuote{score=float.NegativeInfinity};float wing=WingPotential(c.genome),range=DetectionRange(c),reach=StandingReach(c.genome),maintenance=Maintenance(c);float grade=GroundMobility.For(c).grade;int r=Mathf.CeilToInt(range/8);
            for(int z=-r;z<=r;z++)for(int x=-r;x<=r;x++){
                int cx=current%VegetationField.Side+x,cz=current/VegetationField.Side+z;if(cx<0||cz<0||cx>=VegetationField.Side||cz>=VegetationField.Side)continue;int cell=cz*VegetationField.Side+cx;
                if((GroundTarget(cell,c.position)-c.position).sqrMagnitude>range*range)continue;
                for(int k=0;k<4;k++){
                    var kind=(FoodKind)k;var point=k==1||k==2?VegetationField.TreePoint(cell,state.seed):GroundTarget(cell,c.position);
                    float height=k==1?VegetationField.LeafHeight(cell,state):k==2?VegetationField.FruitHeight(cell,state):0;
                    if(!CanSenseFood(c,point,height))continue;
                    var observed=QuoteFood(c,cell,kind,false,wing,reach,maintenance);
                    if(!CanSenseFood(c,observed.point,observed.height))continue;
                    ObservePlant(c,observed);var q=ScoreFood(c,observed,wing,reach,maintenance,grade);if(q.score>best.score)best=q;
                }
            }
            for(int i=0;i<c.memoryCount;i++){
                var m=c.memories[i];if(m.kind!=ExperienceKind.Food||m.expiresAt<=c.age||CanSenseFood(c,m.point,m.height))continue;
                var q=ExperienceMemory.Recall(c,m);if(!q.accessible)continue;q=ScoreFood(c,q,wing,reach,maintenance,grade);if(q.score>best.score)best=q;
            }
            return best;
        }
        FoodQuote MeatQuote(Creature c,Vector2 point,double stock,float confidence=1,float height=0)
        {
            int cell=VegetationField.Index(point);if(cell<0)return new FoodQuote{score=float.NegativeInfinity};
            return ScoreFood(c,new FoodQuote{kind=FoodKind.Meat,cell=cell,point=point,height=height,stock=stock,efficiency=Assimilation(c.genome,FoodKind.Meat),rawRate=RawIntake(c,FoodKind.Meat),netRate=RawIntake(c,FoodKind.Meat)*Assimilation(c.genome,FoodKind.Meat),confidence=confidence,accessible=true});
        }
        void ChoosePlant(Creature c)
        {
            var current=PlannedFood(c);
            if(current.accessible&&c.age<c.foodReviewAt){RecordPlantBudget(c,current);ApplyPlant(c,current);return;}
            var best=BestPlant(c);c.foodReviewAt=c.age+3;
            // A small fluctuating advantage does not justify discarding a viable journey.
            // Threats and mating are still evaluated before this method, every decision.
            if(current.accessible&&current.score>=0&&best.accessible&&best.score-current.score<Mathf.Max(Maintenance(c)*.1f,Mathf.Abs(current.score)*.12f))best=current;
            RecordPlantBudget(c,best);ApplyPlant(c,best);
        }
        void RecordPlantBudget(Creature c,FoodQuote q)
        {c.plantBudgetKnown=true;c.plantBudgetAt=c.age;c.plantBudgetScore=q.accessible&&float.IsFinite(q.score)?q.score:-Maintenance(c);}
        public bool KnownPlantDeficit(Creature c)=>c.plantBudgetKnown&&c.age-c.plantBudgetAt>=0&&c.age-c.plantBudgetAt<=5&&c.plantBudgetScore<-Maintenance(c)*.05f;
        void ApplyPlant(Creature c,FoodQuote best)
        {
            int current=VegetationField.Index(c.position);
            if(best.accessible){c.plantTarget=best.cell;c.plantKind=(int)best.kind;c.leafGoal=best.kind==FoodKind.Leaves||best.kind==FoodKind.Fruit;c.goal=best.point;c.action=(best.remembered?"回访":"寻找")+FoodName(best.kind);c.expectedFoodRate=best.netRate;c.foodTravelCost=best.travelCost;c.foodScore=best.score;c.foodReason=best.remembered?"依据旧记忆回访，储量尚待确认":best.score>0?"预期净收益为正":"预期收益不足，选择当前损失较小的食物";
                KeepFoodPlan(c,best);
                if(best.cell==current&&best.kind==FoodKind.Grass){c.action=LocomotionIntent.Moving(c)?"迁往新草斑":"草地生活";if(c.action=="草地生活")Separate(c);}
            }else{c.foodPlanUntil=0;c.foodPlanCell=-1;c.foodReason="视野内没有可达且付得起路费的食物";c.expectedFoodRate=0;c.foodScore=0;if((c.goal-c.position).sqrMagnitude<1||ExperienceMemory.RouteBlocked(c,c.goal)||c.navigation!=null&&(c.navigation.status==RouteStatus.Unreachable||c.navigation.status==RouteStatus.SearchLimit))c.goal=ExploreRemembered(c);c.action="探索资源";}
        }
    }
}
