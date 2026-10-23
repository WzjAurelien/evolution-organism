using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ecology
{
    [Serializable] public class Appendage
    {
        public int innovation;
        public bool paired;
        public float along, height, length, thickness, phase;
        public float upperFraction=.5f, rootFlare=1.3f, tipRatio=.55f, bulge=1;
        public float aspect=1, sectionPower=2, curvature, footWidth=1, footLength=1;
        [NonSerialized] public int shapeKey;
        [NonSerialized] public float shapeVolume, shapeArea, shapeWeak, shapeCenter, shapeVariance;
        public Appendage Copy() => (Appendage)MemberwiseClone();
    }
    [Serializable] public class BodySection
    {
        public float position,radiusX,radiusY,offsetY;
        public BodySection Copy()=>(BodySection)MemberwiseClone();
    }
    [Serializable] public class Genome
    {
        public float size, speed, sense, metabolism, hue;
        public float width=1, length=1, density=1, muscle=1, flexibility=1;
        public float bodyDepth=1, taper;
        public List<BodySection> sections=new List<BodySection>();
        [NonSerialized] public int bodyKey;
        [NonSerialized] public BodyPlan.Measurement bodyMeasurement;
        [NonSerialized] public int developmentKey;
        [NonSerialized] public float[] developedPositions;
        public float saturation=.65f, brightness=.85f;
        public float plantEfficiency=1, bite=1, caution=1;
        public float trophicBias=.7f,fiberDigest=.65f;
        public float gutSize=1,digestionRate=1,growthRate=1;
        public List<Appendage> appendages = new List<Appendage>();
        public List<WingGene> wings=new List<WingGene>();
        public int WingCount {get{int n=0;foreach(var w in wings)n+=w.paired?2:1;return n;}}
        public int OrganCount=>LimbCount+WingCount;
        public int LimbCount { get { int n=0; foreach(var a in appendages) n+=a.paired?2:1; return n; } }
        public Genome Copy()
        {
            var g=(Genome)MemberwiseClone();g.sections=new List<BodySection>();if(sections!=null)foreach(var section in sections)g.sections.Add(section.Copy());g.bodyKey=0;g.bodyMeasurement=null;g.developedPositions=null;g.developmentKey=0; g.appendages=new List<Appendage>();
            foreach(var a in appendages) g.appendages.Add(a.Copy());g.wings=new List<WingGene>();if(wings!=null)foreach(var w in wings)g.wings.Add(w.Copy());return g;
        }
    }
    [Serializable] public class Creature
    {
        public int id, mother, father, generation;
        [NonSerialized] public TerrainGeometry terrain;
        [NonSerialized] public GroundRoute navigation;
        public float GroundHeight(Vector2 p)=>terrain!=null?terrain.Height(p):Simulation.Height(p);
        public Genome genome,matureGenome;
        public float growthScale=1,nextGrowthAt;public int bodyRevision;
        public string inheritedChange="初始个体";public float parentMeanSize,parentMeanLegs,parentMeanWings;
        public Vector2 position, heading, goal;
        public float age, energy, cooldown, decisionTimer, distance;
        public float lifespan=3600,maxFlightHeight,foodPlanUntil;public int foodPlanCell=-1;
        public int plantKind;
        public Experience[] memories; public int memoryCount;
        public TraversalMemory travelMemory;
        public int foodPlanSlot=-1,foodPlanKind;public Vector2 foodPlanPoint;public float foodReviewAt,foodPlanHeight;
        public float learnedTravelSpeed,nextFoodMemoryAt,travelCheckAt;public Vector2 travelOrigin,travelGoal;
        public float learnedGroundCost,learnedAirCost,learnedGroundSpeed,learnedAirSpeed;
        public bool movementObservationReady;public int movementRevision,movementMode;
        public float movementWorkAt,movementDistanceAt,movementAgeAt,movementSampleWork,movementSampleDistance,movementSampleProgress,movementSampleTime;
        public Vector2 movementPositionAt;
        public double[] gutRaw,gutUsable;public float absorbingRate;
        public double grassEaten,leafEaten,fruitEaten,seedEaten,rawConsumed,digestionLost;
        public string foodReason="";public float expectedFoodRate,foodTravelCost,foodScore;
        public bool plantBudgetKnown;public float plantBudgetAt,plantBudgetScore;
        public float actualSpeed, bodyHeight, energySpent, work, totalMass, turnEfficiency;
        public float mobilityAverage, supportRatio, contactResidual, reproductiveInvestment;
        public int breedingPartner;
        public float breedingProgress, recoveryFood, birthDistance, disperseUntil;
        public int lastMate;
        public float mateSearchUntil,nextMateSearchAt;public Vector2 mateSearchGoal;
        public float nextCallAt,callRange,callHeight,signalEnergySpent;public double callAt,callUntil,heardCallAt,heardCallUntil;
        public int callsEmitted,callsHeard,heardCallSource;public Vector2 callPoint,heardCallPoint;
        public Quaternion rotation=Quaternion.identity;
        public Vector3 velocity, angularVelocity;
        public int groundedFeet;
        public string motion="蠕动";
        public bool flightRequested, leafGoal;
        public float goalHeight, flightEffort, flightAllocation, aeroUpForce, aeroLift, aeroDrag, liftRatio, flightPower, wingDamage, maxWingAngle;
        public string flightState="无翼";
        public float flightHeightIntegral;public Vector3 flightTrimIntegral;
        public List<WingJointState> wingJoints=new List<WingJointState>();
        public int meals, children;
        public int foodTarget, mateTarget, preyTarget, threatTarget, kills;
        public int plantTarget=-1;
        public float health, huntTime, noProgressTime, bestPreyDistance, lostPreyTime, huntCooldown, attackCooldown;
        public Vector2 lastSeenPrey;
        public double tissueEnergy, plantEaten, meatEaten;
        public string feeding="未进食";
        public bool ateLastStep;
        public string action;
        public Creature Snapshot(){var c=(Creature)MemberwiseClone();c.navigation=null;c.genome=genome.Copy();if(matureGenome!=null)c.matureGenome=matureGenome.Copy();if(gutRaw!=null)c.gutRaw=(double[])gutRaw.Clone();if(gutUsable!=null)c.gutUsable=(double[])gutUsable.Clone();if(memories!=null)c.memories=(Experience[])memories.Clone();c.travelMemory=travelMemory?.Copy();c.wingJoints=new List<WingJointState>();if(wingJoints!=null)foreach(var w in wingJoints)c.wingJoints.Add(w.Copy());return c;}
    }
    [Serializable] public class Food
    {
        public int id;
        public Vector2 position;
        public double energy, created;
        public int kind=1; // 1 = carcass
        public Food Snapshot()=>(Food)MemberwiseClone();
    }
    [Serializable] public class BirthRecord
    {
        public int id, mother, father, generation, limbs;
        public double time;
        public string change;
        public BirthRecord Snapshot()=>(BirthRecord)MemberwiseClone();
    }
    [Serializable] public class WorldState
    {
        public int populationCapacity;
        public int terrainVersion;[NonSerialized] public TerrainGeometry terrain;
        public int resourceRevision;
        public Vector2[] founderHabitats;
        public int version=9, seed, nextId=1, nextFoodId=1, nextInnovation=1;
        public uint rng;
        public double time;
        public float foodTimer;
        public int births, deaths, eaten, structuralMutations, highestGeneration=1;
        public int budgetDeferrals;
        public double injectedEnergy, spentEnergy, deathEnergy, plantConsumed, meatConsumed;
        public int predationDeaths, starvationDeaths, ageDeaths, vegetationCursor, feedingCursor;
        public double[] grass, leaves, fruits, seeds, vegetationTime;
        public bool legacyTrees;
        public int realismRevision;public bool seasonalClimate;public double climateEpoch;
        public List<GrassPatchState> grassPatches=new List<GrassPatchState>();
        [NonSerialized] public GrassPatchState[] grassPatchIndex;
        [NonSerialized] internal ResourcePatch.Cache resourceCache;
        public List<Creature> creatures=new List<Creature>();
        public List<Food> foods=new List<Food>();
        public List<BirthRecord> recentBirths=new List<BirthRecord>();
        public List<DeathRecord> recentDeaths=new List<DeathRecord>();
        public List<PopulationSample> populationHistory=new List<PopulationSample>();
        public int evidenceRevision,retiredLifeRecords;public double evidenceEpoch;
        public List<LifeRecord> lifeRecords=new List<LifeRecord>();
        public ObservationBookmark observation;
        [NonSerialized] public Dictionary<int,LifeRecord> lifeIndex;
        [NonSerialized] public SelectionAudit selectionAudit;
        public WorldState Snapshot()
        {
            var copy=(WorldState)MemberwiseClone();
            if(founderHabitats!=null)copy.founderHabitats=(Vector2[])founderHabitats.Clone();
            copy.selectionAudit=null;copy.terrain=terrain;copy.resourceCache=null;copy.grassPatchIndex=null;copy.grassPatches=new List<GrassPatchState>();if(grassPatches!=null)foreach(var p in grassPatches)copy.grassPatches.Add(p.Copy());
            copy.fruits=(double[])fruits.Clone();copy.seeds=(double[])seeds.Clone();copy.grass=(double[])grass.Clone();copy.leaves=(double[])leaves.Clone();copy.vegetationTime=(double[])vegetationTime.Clone();
            copy.creatures=new List<Creature>(creatures.Count);foreach(var c in creatures)copy.creatures.Add(c.Snapshot());
            copy.foods=new List<Food>(foods.Count);foreach(var f in foods)copy.foods.Add(f.Snapshot());
            copy.recentBirths=new List<BirthRecord>(recentBirths.Count);foreach(var b in recentBirths)copy.recentBirths.Add(b.Snapshot());
            copy.recentDeaths=new List<DeathRecord>();if(recentDeaths!=null)foreach(var d in recentDeaths)copy.recentDeaths.Add(d.Copy());
            copy.populationHistory=new List<PopulationSample>();if(populationHistory!=null)foreach(var sample in populationHistory)copy.populationHistory.Add(sample.Copy());
            copy.lifeIndex=null;copy.lifeRecords=new List<LifeRecord>();if(lifeRecords!=null)foreach(var record in lifeRecords)copy.lifeRecords.Add(record.Copy());
            copy.observation=observation?.Copy();
            return copy;
        }
    }

    // Deliberately bounded demo rules, separate from Unity rendering and frame rate.
    public partial class Simulation
    {
        public const int PopulationBudget=256,DefaultPopulationCapacity=128;
        public int PopulationLimit=>state.populationCapacity<=0?72:Mathf.Clamp(state.populationCapacity,32,PopulationBudget);
        public void SetPopulationLimit(int value){state.populationCapacity=Mathf.Clamp(value,32,PopulationBudget);}
        public const int OrganBudget=24;
        public const int FoodBudget=1400;
        public const float WorldExtent=512, BreedingSeconds=4, RecoverySeconds=105, LifetimeSeconds=3600;
        public static readonly Vector2[] Colonies={new Vector2(-110,-95),new Vector2(115,-90),new Vector2(-100,120),new Vector2(125,125)};
        public const float StepSeconds=.1f;
        public WorldState state;
        public bool externalMotion;public int presentationRevision;
        public Simulation(int seed,int terrainVersion=0,bool cohesiveFounders=true,bool calibratedMeadow=true)
        {
            state=new WorldState { seed=seed,populationCapacity=DefaultPopulationCapacity,terrainVersion=terrainVersion,resourceRevision=terrainVersion>0&&calibratedMeadow?1:0,rng=(uint)Math.Max(1,seed),realismRevision=1,seasonalClimate=true };
            VegetationField.Initialize(state);
            if(terrainVersion>0&&cohesiveFounders)InitializeHabitats();
            for(int group=0;group<Colonies.Length;group++)for(int i=0;i<8;i++)
            {
                var g=new Genome {size=Range(.28f,.32f),speed=Range(.75f,1.08f),sense=Range(6,10),metabolism=Range(.65f,.85f),
                    hue=Unit(),saturation=Range(.4f,.8f),brightness=Range(.65f,.95f),width=Range(.78f,1.16f),length=Range(.85f,1.25f),bodyDepth=Range(.8f,1.15f),taper=Range(-.2f,.2f),density=Range(.8f,1.1f),muscle=Range(.5f,.75f),trophicBias=Range(.6f,.8f),fiberDigest=Range(.5f,.8f)};
                Vector2 point=Colonies[group];
                if(state.founderHabitats!=null)point=FounderPoint(group,i);
                else for(int attempt=0;attempt<(terrainVersion>0?1200:200);attempt++){
                    float radius=terrainVersion==0||attempt<200?18:attempt<600?60:180;point=SafePoint(radius,Colonies[group]);int cell=VegetationField.Index(point);bool clear=cell>=0&&state.grass[cell]>(terrainVersion>0?4:.1)&&GroundSlope(point)<.15f;
                    foreach(var other in state.creatures)if((other.position-point).sqrMagnitude<36){clear=false;break;}
                    if(clear)break;
                }
                var c=NewCreature(g,point,CapacityForGenome(g)*.5f,0,0,1);
                state.creatures.Add(c);state.injectedEnergy+=c.energy+c.tissueEnergy;
            }
            EvolutionEvidence.Initialize(state,false);
        }
        public Simulation(WorldState saved)
        {
            if(saved==null || (saved.version!=2 && saved.version!=3 && saved.version!=4 && saved.version!=5 && saved.version!=6 && saved.version!=7 && saved.version!=8 && saved.version!=9) || saved.creatures==null || saved.foods==null || saved.recentBirths==null || saved.rng==0)
                throw new ArgumentException("Unsupported or incomplete save.");
            if(saved.version==2)foreach(var c in saved.creatures){c.genome.saturation=.65f;c.genome.brightness=.85f;}
            state=saved;if(state.populationHistory==null)state.populationHistory=new List<PopulationSample>();
            if(state.version<4){foreach(var food in state.foods)state.spentEnergy+=food.energy;state.foods.Clear();}
            if(state.grass==null||state.grass.Length!=VegetationField.Count)VegetationField.Initialize(state);
            VegetationField.EnsureNewStocks(state);if(state.version<9)state.legacyTrees=true;
            if(state.version<6)foreach(var c in state.creatures)foreach(var organ in c.genome.appendages){
                organ.upperFraction=.5f;organ.rootFlare=1.3f;organ.tipRatio=.55f;organ.bulge=organ.aspect=organ.footWidth=organ.footLength=1;organ.sectionPower=2;organ.curvature=0;
            }
            foreach(var c in state.creatures){
                // Historical Unity JSON materializes a null blueprint as an empty Genome.
                // Repair only that exact adult sentinel; genuine malformed blueprints still fail validation.
                if(GenomeValidation.EmptyBlueprint(c.matureGenome)&&c.growthScale>=.999f)c.matureGenome=null;
                if(state.version<9){c.genome.trophicBias=.7f;c.genome.fiberDigest=.65f;c.lifespan=3600;}
                if(c.gutRaw!=null&&c.gutRaw.Length==0)c.gutRaw=null;if(c.gutUsable!=null&&c.gutUsable.Length==0)c.gutUsable=null;
                c.terrain=Terrain;ExperienceMemory.Normalize(c);if(c.matureGenome==null)c.growthScale=1;
                if(c.mother>0&&(string.IsNullOrEmpty(c.inheritedChange)||c.inheritedChange=="初始个体"))c.inheritedChange="历史个体 · 未记录出生变化";
                if(c.genome.gutSize<=0)c.genome.gutSize=1;if(c.genome.digestionRate<=0)c.genome.digestionRate=1;if(c.genome.growthRate<=0)c.genome.growthRate=1;
                if(state.realismRevision<1){c.genome.gutSize=c.genome.digestionRate=c.genome.growthRate=1;}
                if(c.genome.wings==null)c.genome.wings=new List<WingGene>();if(c.wingJoints==null)c.wingJoints=new List<WingJointState>();
                if(state.version<4){c.genome.plantEfficiency=c.genome.bite=c.genome.caution=1;c.foodTarget=0;c.plantTarget=-1;}
                if(c.tissueEnergy<=0){c.tissueEnergy=TissueForGenome(c.genome);state.injectedEnergy+=c.tissueEnergy;c.health=MaxHealth(c);}
                if(state.version<7){
                    float formerMass=Mathf.Pow(c.genome.size/.42f,3)*c.genome.width*c.genome.length*c.genome.bodyDepth*c.genome.density;
                    float fraction=Mathf.Clamp01(c.health/Mathf.Max(.0001f,5*Mathf.Pow(formerMass,.75f)));c.health=MaxHealth(c)*fraction;
                }
            }
            if(state.version<5)foreach(var c in state.creatures){c.genome.bodyDepth=1;c.genome.taper=0;c.cooldown=Mathf.Max(c.cooldown,60);c.recoveryFood=(float)(c.plantEaten+c.meatEaten);c.birthDistance=c.distance;}
            if(state.realismRevision<1){state.realismRevision=1;state.seasonalClimate=state.time>0;state.climateEpoch=state.time;}
            state.version=9;
            AssertInvariants();
            EvolutionEvidence.Initialize(state,true);
        }
        uint Next()
        {
            uint x=state.rng; x^=x<<13; x^=x>>17; x^=x<<5; state.rng=x; return x;
        }
        float Unit() => (Next() & 0xffffff)/16777216f;
        float Range(float a,float b) => a+(b-a)*Unit();
        int Index(int n) => (int)(Next()%(uint)n);

        struct HeightEntry {public Vector2 point;public float value;public bool valid;}
        [ThreadStatic] static HeightEntry[] heightCache;
        public static float Height(Vector2 p)
        {
            if(heightCache==null)heightCache=new HeightEntry[4096];
            uint h=unchecked((uint)BitConverter.SingleToInt32Bits(p.x)*73856093u^(uint)BitConverter.SingleToInt32Bits(p.y)*19349663u);h^=h>>16;int index=(int)(h&4095);
            ref var entry=ref heightCache[index];if(entry.valid&&entry.point.x==p.x&&entry.point.y==p.y)return entry.value;
            float value=LegacyHeight(p);entry=new HeightEntry{point=p,value=value,valid=true};return value;
        }
        public static float LegacyHeight(Vector2 p)
        {
            float low=Mathf.PerlinNoise(p.x/115+31.7f,p.y/115+73.2f);
            float ridges=Mathf.PerlinNoise(p.x/58+83.3f,p.y/58+12.4f);
            float mountains=Mathf.Pow(Mathf.Clamp01((low-.47f)*2.7f),2)*24;
            float baseHeight=1.4f+Mathf.Sin(p.x*.019f)*Mathf.Cos(p.y*.017f)*.8f;
            float coast=Mathf.Max(0,p.magnitude-430)*.14f+Mathf.Max(0,Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.y))-470)*.8f;
            return baseHeight+mountains+Mathf.Max(0,ridges-.55f)*9-coast;
        }
        public static float Slope(Vector2 p)
        {
            const float h=.18f;
            return new Vector2((Height(p+Vector2.right*h)-Height(p-Vector2.right*h))/(h*2),
                (Height(p+Vector2.up*h)-Height(p-Vector2.up*h))/(h*2)).magnitude;
        }
        Vector2 SafePoint(float radius=450,Vector2 center=default)
        {
            for(int i=0;i<100;i++)
            {
                var p=center+new Vector2(Range(-radius,radius),Range(-radius,radius));
                if((p-center).magnitude<radius && p.magnitude<470 && GroundHeight(p)>.22f && GroundSlope(p)<1.1f) return p;
            }
            return center;
        }
        Creature NewCreature(Genome g,Vector2 p,float energy,int mother,int father,int generation)
        {
            var adult=mother>0?g.Copy():null;float scale=mother>0?NewbornScale:1;if(adult!=null)g=DevelopedGenome(adult,scale);
            var c=new Creature { id=state.nextId++,terrain=Terrain, genome=g,matureGenome=adult,growthScale=scale,nextGrowthAt=10, position=p, energy=energy, mother=mother, father=father,
                generation=generation, heading=Vector2.up, action="觅食", cooldown=75,lifespan=LifetimeSeconds,disperseUntil=generation>1?45:0 };
            c.tissueEnergy=TissueForGenome(g);c.health=MaxHealth(c);
            c.goal=ExploreNear(p); c.decisionTimer=Range(0,.8f); return c;
        }
        Vector2 ExploreNear(Vector2 p)
        {
            for(int i=0;i<20;i++)
            { var q=p+new Vector2(Range(-8,8),Range(-8,8));if(GroundHeight(q)>.22f)return q; }
            return p;
        }
        public static float CapacityForGenome(Genome g)=>15f*Mathf.Pow(g.size/.42f,3)*g.width*g.length*g.bodyDepth*BodyPlan.Measure(g).volume;
        float Capacity(Creature c) => CapacityForGenome(c.genome);
        float Maintenance(Creature c)
        {
            float tissue=0;
            foreach(var a in c.genome.appendages) tissue+=a.length*a.thickness*a.thickness*AppendageShape.VolumeFactor(a)*(a.paired?2:1);
            float wingMass=0;foreach(var w in c.genome.wings)wingMass+=w.Mass*(w.paired?2:1);
            float mass=MassScale(c.genome);
            return mass*(.0018f*c.genome.fiberDigest*c.genome.fiberDigest+.001f*Mathf.Pow(c.genome.trophicBias-.5f,2))+wingMass*.012f+.012f*mass*c.genome.metabolism*(.45f+.55f*c.genome.muscle*c.genome.muscle)+tissue*2.5f+.000008f*c.genome.sense*c.genome.sense*c.genome.caution*c.genome.caution+.0008f*(c.genome.bite-1)*(c.genome.bite-1)+.0015f*mass*c.genome.plantEfficiency*c.genome.plantEfficiency+.001f*mass*(c.genome.gutSize*c.genome.gutSize+c.genome.digestionRate*c.genome.digestionRate);
        }
        public float MaintenancePerSecond(Creature c)=>Maintenance(c);
        float ContactAbility(Creature c)
        {
            float result=0;
            foreach(var a in c.genome.appendages)
            {
                float reach=Mathf.Max(0,a.length-c.genome.size*(.8f+a.height));
                result+=reach*a.thickness*(a.paired?2:1);
            }
            return Mathf.Min(.8f,result*4);
        }
        public static int SupportingLegs(Genome g){int n=0;foreach(var a in g.appendages)if(a.length>BodyPlan.BellyDepth(g)+BodyMorphology.Socket(g,a,1).y+.015f)n+=a.paired?2:1;return n;}
        bool CanMate(Creature c) => ReproductionState(c)==ReproductionStatus.Ready;
        public ReproductionStatus ReproductionState(Creature c,bool ignoreBudget=false)
        {
            if(!ignoreBudget&&state.creatures.Count>=PopulationLimit)return ReproductionStatus.Budget;
            if(c.breedingPartner!=0)return ReproductionStatus.Breeding;
            if(externalMotion&&c.genome.WingCount>0&&c.groundedFeet==0&&c.bodyHeight-GroundHeight(c.position)-BodyPlan.BellyDepth(c.genome)>.2f)return ReproductionStatus.Airborne;
            if(c.age<=75||c.matureGenome!=null&&c.growthScale<.999f)return ReproductionStatus.Young;
            if(c.age>=c.lifespan-30)return ReproductionStatus.Old;
            if(c.cooldown>0)return ReproductionStatus.Recovery;
            if(c.health<MaxHealth(c)*.6f)return ReproductionStatus.Injured;
            if(c.energy<=Capacity(c)*.72f)return ReproductionStatus.Energy;
            if(RecoveryFoodRemaining(c)>0)return ReproductionStatus.Food;
            return ReproductionStatus.Ready;
        }
        public string ReproductionBlocker(Creature c)
        {
            switch(ReproductionState(c)){
                case ReproductionStatus.Budget:return "计算容量已满，等待空位";
                case ReproductionStatus.Breeding:return "正在繁殖";
                case ReproductionStatus.Airborne:return "需要先着陆";
                case ReproductionStatus.Young:return "尚未成熟 · 生长需要食物";
                case ReproductionStatus.Old:return "已过繁殖年龄";
                case ReproductionStatus.Recovery:return $"恢复中 · 还需 {c.cooldown:F0} 秒";
                case ReproductionStatus.Injured:return "健康不足，需要恢复";
                case ReproductionStatus.Energy:return "能量不足以承担繁殖";
                case ReproductionStatus.Food:return "尚未获得足够的新食物";
                default:return null;
            }
        }
        public float RecoveryFoodRemaining(Creature c)=>(float)Math.Max(0,Capacity(c)*.18f-(c.plantEaten+c.meatEaten-c.recoveryFood));
        public Creature Find(int id){if(id<=0)return null;for(int i=0;i<state.creatures.Count;i++){var c=state.creatures[i];if(c.id==id)return c;}return null;}
        void Decide(Creature c)=>DecideDiet(c);
        void BeginBreeding(Creature a,Creature b)
        {
            if(a==b || !CanMate(a) || !CanMate(b))return;
            a.breedingPartner=b.id;b.breedingPartner=a.id;a.breedingProgress=b.breedingProgress=0;
            a.flightRequested=b.flightRequested=false;
            a.action=b.action="繁殖中";a.mateTarget=b.id;b.mateTarget=a.id;
        }
        void CancelBreeding(Creature a,Creature b)
        {
            a.breedingPartner=0;a.breedingProgress=0;a.decisionTimer=0;a.mateTarget=0;a.cooldown=Mathf.Max(a.cooldown,30);
            if(b!=null && b.breedingPartner==a.id){b.breedingPartner=0;b.breedingProgress=0;b.decisionTimer=0;b.mateTarget=0;b.cooldown=Mathf.Max(b.cooldown,30);}
        }
        void AdvanceBreeding(float dt)
        {
            // Birth only appends. Visit exactly the original adults without copying the list each tick.
            int originalCount=state.creatures.Count;
            for(int i=0;i<originalCount;i++){
                var a=state.creatures[i];
                if(a.breedingPartner==0)continue;var b=Find(a.breedingPartner);
                if(b==null || b.breedingPartner!=a.id || a.energy<Capacity(a)*.5f || b.energy<Capacity(b)*.5f || (a.position-b.position).sqrMagnitude>4||externalMotion&&Mathf.Abs(a.bodyHeight-b.bodyHeight)>.6f){CancelBreeding(a,b);continue;}
                if(a.id>b.id)continue;
                a.breedingProgress+=dt;b.breedingProgress=a.breedingProgress;
                a.goal=a.position;b.goal=b.position;a.action=b.action="繁殖中";
                if(a.breedingProgress+.0001f>=BreedingSeconds){CancelBreeding(a,b);TryBirth(a,b);}
            }
        }
        void TryBirth(Creature a,Creature b)
        {
            a.cooldown=b.cooldown=60;
            // Admission was checked at BeginBreeding. Standing still and paying upkeep must not revoke it.
            if(a==b || a.energy<Capacity(a)*.5f || b.energy<Capacity(b)*.5f || a.age>=a.lifespan || b.age>=b.lifespan) return;
            if(state.creatures.Count>=PopulationLimit) { state.budgetDeferrals++; return; }
            string change; var genome=Cross(a,b,out change);
            if(genome.OrganCount>OrganBudget) { state.budgetDeferrals++; return; }
            // Transfer parental energy; birth does not inject free food or energy.
            float fromA=Mathf.Min(a.energy*.4f,Capacity(a)*.25f),fromB=Mathf.Min(b.energy*.4f,Capacity(b)*.25f);
            var neonatal=DevelopedGenome(genome,NewbornScale);double tissue=TissueForGenome(neonatal);
            if(fromA+fromB<tissue+.2)return;
            // Resolve a nearby non-overlapping land site before deducting the parents' investment.
            if(!BirthSite.TryFind(this,neonatal,a,b,out var birthPoint)){a.cooldown=b.cooldown=15;return;}
            float birthCost=Mathf.Min(.4f,(fromA+fromB)*.2f);
            float childEnergy=Mathf.Min(CapacityForGenome(neonatal)*.6f,(float)(fromA+fromB-birthCost-tissue));
            float beforeA=a.energy,beforeB=b.energy;a.energy-=fromA;b.energy-=fromB;
            double paidA=(double)beforeA-a.energy,paidB=(double)beforeB-b.energy;
            a.reproductiveInvestment+=(float)paidA;b.reproductiveInvestment+=(float)paidB;
            state.spentEnergy+=paidA+paidB-childEnergy-tissue;
            var child=NewCreature(genome,birthPoint,childEnergy,a.id,b.id,Math.Max(a.generation,b.generation)+1);
            child.inheritedChange=change;child.parentMeanSize=(InheritedGenome(a).size+InheritedGenome(b).size)*.5f;child.parentMeanLegs=(a.genome.LimbCount+b.genome.LimbCount)*.5f;child.parentMeanWings=(a.genome.WingCount+b.genome.WingCount)*.5f;
            Vector2 outward=(birthPoint-(a.position+b.position)*.5f).normalized;
            child.goal=child.position+outward*7;
            a.children++;b.children++;a.cooldown=b.cooldown=RecoverySeconds;
            a.lastMate=b.id;b.lastMate=a.id;
            a.recoveryFood=(float)(a.plantEaten+a.meatEaten);b.recoveryFood=(float)(b.plantEaten+b.meatEaten);
            a.birthDistance=a.distance;b.birthDistance=b.distance;
            a.disperseUntil=a.age+50;b.disperseUntil=b.age+50;
            a.goal=a.position+outward*6;b.goal=b.position-outward*6;
            state.creatures.Add(child);presentationRevision++; state.births++;if(change!="双亲重组")state.structuralMutations++; state.highestGeneration=Math.Max(state.highestGeneration,child.generation);
            EvolutionEvidence.Birth(state,child,a,b);
            state.recentBirths.Add(new BirthRecord { id=child.id,mother=a.id,father=b.id,generation=child.generation,
                limbs=genome.LimbCount,time=state.time,change=change });
            if(state.recentBirths.Count>40) state.recentBirths.RemoveAt(0);
        }
        public void Step()
        {
            grazingPatchCounts.Clear();grazingCreaturePatches.Clear();Array.Clear(grazerCounts,0,grazerCounts.Length);foreach(var animal in state.creatures){int cell=VegetationField.Index(animal.position);if(cell>=0)grazerCounts[cell]++;var mouth=Mouth(animal);var p=new Vector2(mouth.x,mouth.z);cell=VegetationField.Index(p);if(cell>=0){int key=cell*LocalGrass.Count+LocalGrass.Slot(cell,p);grazingPatchCounts.TryGetValue(key,out int patchCount);grazingPatchCounts[key]=patchCount+1;grazingCreaturePatches[animal.id]=key;}}grazerCountsReady=true;
            float dt=StepSeconds; state.time+=dt; state.foodTimer+=dt;
            VegetationField.Advance(state);DecayCarcasses(dt);
            int count=state.creatures.Count;
            for(int i=0;i<count;i++)
            {
                var c=state.creatures[(i+state.feedingCursor)%count]; c.age+=dt; c.cooldown-=dt; c.decisionTimer-=dt;c.huntCooldown-=dt;c.attackCooldown-=dt;c.feeding="未进食";Digest(c,dt);AdvanceGrowth(c);RecoverInjury(c,dt);
                MonitorTravel(c);
                if(c.decisionTimer<=0) { ExperienceMemory.Prune(c);Decide(c); c.decisionTimer=.7f; }
                if(c.breedingPartner!=0){c.flightRequested=false;Charge(c,Maintenance(c)*dt);continue;}
                TrackPrey(c,dt);UpdateFlightGoal(c);
                if(c.mateTarget!=0)
                {
                    var mate=Find(c.mateTarget);
                    if(mate!=null && mate.mateTarget==c.id && ValidMate(c,mate))
                    { c.goal=mate.position; if((mate.position-c.position).sqrMagnitude<1.3f&&(!externalMotion||Mathf.Abs(c.bodyHeight-mate.bodyHeight)<.6f)) BeginBreeding(c,mate); }
                    else { ReleaseMate(c); c.decisionTimer=0; }
                }
                Vector3 intent=LocomotionIntent.Direction(c,new Vector3(c.position.x,0,c.position.y));Vector2 dir=new Vector2(intent.x,intent.z);
                float support=ContactAbility(c), slope=GroundSlope(c.position);
                float energyFactor=Mathf.Clamp01(c.energy/3);
                float speed=.1f*c.genome.speed*Mathf.Max(.2f,1-slope/(1.2f+support))*Mathf.Max(.25f,energyFactor);
                speed/=1+c.genome.LimbCount*.07f;if(dir.sqrMagnitude<.1f)speed=0;
                var next=c.position+dir*speed*dt;
                if(!externalMotion && GroundHeight(next)>.2f && slope<1.1f+support)
                { c.distance+=(next-c.position).magnitude; c.position=next; if(dir.sqrMagnitude>.1f) c.heading=Vector2.Lerp(c.heading,dir,.18f).normalized; }
                else if(!externalMotion) { c.goal=ExploreNear(c.position); c.foodTarget=0; c.mateTarget=0; c.action="绕行"; }
                float expense=(Maintenance(c)+(externalMotion?c.actualSpeed:speed)*.025f*(c.preyTarget!=0?1.3f:1))*dt;
                Charge(c,expense);
            }
            if(externalMotion)Navigation.Update(state.creatures);
            GrazeAll(dt);
            for(int i=0;i<count;i++){var c=state.creatures[(i+state.feedingCursor)%count];EatCarcass(c,dt);RecordFeeding(c);}
            state.feedingCursor=(state.feedingCursor+1)%Math.Max(1,count);
            ResolvePredation(dt);
            AdvanceBreeding(dt);
            for(int i=state.creatures.Count-1;i>=0;i--)
            {
                var c=state.creatures[i];
                if(c.energy<=.001f || c.health<=0 || c.age>c.lifespan)RemoveCreature(c,false);
            }
            RecordPopulation();
            if((int)(state.time/5)!=(int)((state.time-dt)/5))EvolutionEvidence.Observe(state);
        }
        public void Charge(Creature c,float energy)
        {
            energy=Mathf.Min(Mathf.Max(0,energy),Mathf.Max(0,c.energy));
            float before=c.energy;c.energy-=energy;double actual=(double)before-c.energy;c.energySpent+=(float)actual;state.spentEnergy+=actual;
        }
        public double EnergyError()
        {
            double remaining=0; foreach(var c in state.creatures) remaining+=c.energy+c.tissueEnergy+GutStock(c);
            foreach(var f in state.foods) remaining+=f.energy;
            for(int i=0;i<VegetationField.Count;i++)remaining+=state.grass[i]+state.leaves[i]+state.fruits[i]+state.seeds[i];
            return state.injectedEnergy-state.spentEnergy-state.deathEnergy-remaining;
        }
        public void AssertInvariants()
        {
            if(!double.IsFinite(state.time)||state.time<0||!double.IsFinite(state.injectedEnergy)||!double.IsFinite(state.spentEnergy)||!double.IsFinite(state.deathEnergy))throw new Exception("Invalid world clock or energy ledger.");
            if(state.lifeRecords!=null&&state.lifeRecords.Count>EvolutionEvidence.Capacity)throw new Exception("Life record budget exceeded.");
            LocalGrass.Validate(state);
            if(state.creatures.Count>PopulationBudget || state.foods.Count>FoodBudget) throw new Exception("World budget exceeded.");
            if(state.grass==null || state.leaves==null || state.fruits==null || state.seeds==null || state.vegetationTime==null || state.grass.Length!=VegetationField.Count || state.leaves.Length!=VegetationField.Count || state.fruits.Length!=VegetationField.Count || state.seeds.Length!=VegetationField.Count || state.vegetationTime.Length!=VegetationField.Count)throw new Exception("Invalid vegetation state.");
            for(int i=0;i<VegetationField.Count;i++)if(!double.IsFinite(state.grass[i])||!double.IsFinite(state.leaves[i])||!double.IsFinite(state.vegetationTime[i])||state.grass[i]<0 || state.leaves[i]<0 || !double.IsFinite(state.fruits[i]) || !double.IsFinite(state.seeds[i]) || state.fruits[i]<0 || state.seeds[i]<0)throw new Exception("Invalid vegetation stock.");
            foreach(var food in state.foods)if(!double.IsFinite(food.energy)||food.energy<0)throw new Exception("Invalid carcass.");
            var ids=new HashSet<int>();
            foreach(var c in state.creatures)
            {
                GenomeValidation.Check(c.genome);if(c.matureGenome!=null)GenomeValidation.Check(c.matureGenome);
                ExperienceMemory.Validate(c);c.travelMemory?.Validate();ValidateFoodPlan(c);ValidateGut(c);
                if(!MovementEnergy.Valid(c)||!ValidSignal(c))throw new Exception("Invalid movement experience or signal state");
                if(c.genome.gutSize<=0||c.genome.digestionRate<=0||c.genome.growthRate<=0||!float.IsFinite(c.growthScale)||c.growthScale<=0||c.growthScale>1)throw new Exception("Invalid physiology or development");
                BodyPlan.Validate(c.genome);foreach(var w in c.genome.wings)WingGene.Validate(w,c.matureGenome!=null?c.growthScale:1);
                if(c.genome.trophicBias<0||c.genome.trophicBias>1||c.genome.fiberDigest<0||c.genome.fiberDigest>1)throw new Exception("Invalid digestive genome");
                if(c.id<=0||!ids.Add(c.id) || c.genome==null || !float.IsFinite(c.energy) || c.energy<-.001f || !float.IsFinite(c.health)||!float.IsFinite(c.age)||
                    !float.IsFinite(c.position.x) || !float.IsFinite(c.position.y)||!float.IsFinite(c.bodyHeight) || c.genome.OrganCount>OrganBudget)
                    throw new Exception("Invalid creature state.");
                if(!float.IsFinite(c.velocity.sqrMagnitude)||!float.IsFinite(c.angularVelocity.sqrMagnitude)||!float.IsFinite(c.rotation.x)||!float.IsFinite(c.rotation.y)||!float.IsFinite(c.rotation.z)||!float.IsFinite(c.rotation.w))throw new Exception("Invalid rigid body state.");
                if(c.generation>1 && (c.mother<=0 || c.father<=0 || c.mother==c.father)) throw new Exception("Missing two parents.");
            }
            double energyError=EnergyError();if(!double.IsFinite(energyError)||Math.Abs(energyError)>.1) throw new Exception("Energy accounting drift: "+energyError);
        }
    }
}
