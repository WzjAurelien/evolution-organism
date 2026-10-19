using System;
using UnityEngine;
namespace Ecology
{
    public enum ExperienceKind { Food, Danger, FailedRoute }
    [Serializable] public struct Experience
    {
        public ExperienceKind kind; public FoodKind food;
        public int cell,slot,subject;
        public Vector2 point;
        public float observedAt,expiresAt,stock,height,rawRate,efficiency,handling;
        public float Confidence(float age)=>Mathf.Clamp01((expiresAt-age)/Mathf.Max(.01f,expiresAt-observedAt));
    }
    // Individual experience, never a gene. Fixed capacity and allocation-free lookup.
    public static class ExperienceMemory
    {
        public const int Capacity=16,FoodCapacity=12;
        public const float FoodLifetime=300,DangerLifetime=40,RouteLifetime=90;
        public static void Normalize(Creature c)
        {
            if(c.memories==null||c.memories.Length==0){c.memories=null;c.memoryCount=0;return;}
            if(c.memories.Length!=Capacity)Array.Resize(ref c.memories,Capacity);
            c.memoryCount=Mathf.Clamp(c.memoryCount,0,Capacity);
            int foods=0;for(int i=c.memoryCount-1;i>=0;i--)if(c.memories[i].kind==ExperienceKind.Food&&++foods>FoodCapacity){c.memories[i]=c.memories[--c.memoryCount];c.memories[c.memoryCount]=default;}
        }
        public static void Prune(Creature c)
        {
            for(int i=c.memoryCount-1;i>=0;i--)if(c.memories[i].expiresAt<=c.age){c.memories[i]=c.memories[--c.memoryCount];c.memories[c.memoryCount]=default;}
        }
        public static int Count(Creature c,ExperienceKind kind)
        {int n=0;for(int i=0;i<c.memoryCount;i++)if(c.memories[i].kind==kind&&c.memories[i].expiresAt>c.age)n++;return n;}
        static int Match(Creature c,Experience e)
        {
            for(int i=0;i<c.memoryCount;i++){var m=c.memories[i];if(m.kind!=e.kind)continue;
                if(e.kind==ExperienceKind.Food?m.cell==e.cell&&m.food==e.food&&(e.food!=FoodKind.Grass||m.slot==e.slot):e.kind==ExperienceKind.Danger?m.subject==e.subject:(m.point-e.point).sqrMagnitude<4)return i;}
            return -1;
        }
        static void Store(Creature c,Experience e)
        {
            if(c.memories==null)c.memories=new Experience[Capacity];int i=Match(c,e);
            if(i<0){
                int foods=0;for(int j=0;j<c.memoryCount;j++)if(c.memories[j].kind==ExperienceKind.Food)foods++;
                if(c.memoryCount<Capacity&&(e.kind!=ExperienceKind.Food||foods<FoodCapacity))i=c.memoryCount++;
                else{
                    float least=float.MaxValue;i=-1;
                    for(int j=0;j<c.memoryCount;j++){
                        var m=c.memories[j];
                        // New food observations cannot erase a live warning or route failure.
                        if(e.kind==ExperienceKind.Food&&m.kind!=ExperienceKind.Food&&m.expiresAt>c.age)continue;
                        float utility=m.Confidence(c.age)*(m.kind==ExperienceKind.Danger?3:m.kind==ExperienceKind.FailedRoute?2:m.stock<.00001f?.15f:1);
                        if(utility<least){least=utility;i=j;}
                    }
                    if(i<0)return;
                }
            }
            c.memories[i]=e;
        }
        public static void Food(Creature c,FoodQuote q)
        {
            if(q.cell<0||q.kind==FoodKind.Meat)return;
            var entry=new Experience{kind=ExperienceKind.Food,food=q.kind,cell=q.cell,slot=q.grassSlot,point=q.point,stock=(float)q.stock,height=q.height,rawRate=q.rawRate,efficiency=q.efficiency,handling=q.handling,observedAt=c.age,expiresAt=c.age+(q.stock<.00001?30:FoodLifetime)};
            // Empty terrain that was never a food source must not evict useful experience.
            if(q.stock<.00001&&Match(c,entry)<0)return;
            Store(c,entry);
        }
        public static void Danger(Creature c,Vector2 point,int subject)
        {Store(c,new Experience{kind=ExperienceKind.Danger,point=point,subject=subject,observedAt=c.age,expiresAt=c.age+DangerLifetime});}
        public static void FailedRoute(Creature c,Vector2 point)
        {Store(c,new Experience{kind=ExperienceKind.FailedRoute,point=point,observedAt=c.age,expiresAt=c.age+RouteLifetime});}
        public static float Risk(Creature c,Vector2 point)
        {
            float risk=0;for(int i=0;i<c.memoryCount;i++){var m=c.memories[i];if(m.kind==ExperienceKind.Food)continue;
                float radius=m.kind==ExperienceKind.Danger?6:3;float d=(point-m.point).magnitude;if(d<radius)risk+=m.Confidence(c.age)*(1-d/radius);}
            return risk;
        }
        public static bool RouteBlocked(Creature c,Vector2 point)
        {for(int i=0;i<c.memoryCount;i++){var m=c.memories[i];if(m.kind==ExperienceKind.FailedRoute&&m.expiresAt>c.age&&(m.point-point).sqrMagnitude<9)return true;}return false;}
        public static FoodQuote Recall(Creature c,Experience m)
        {
            float confidence=m.Confidence(c.age);
            return new FoodQuote{kind=m.food,cell=m.cell,grassSlot=m.slot,point=m.point,stock=m.stock,height=m.height,rawRate=m.rawRate,efficiency=m.efficiency,handling=m.handling,netRate=m.rawRate*(m.efficiency-m.handling),confidence=confidence,accessible=m.stock>.00001f&&confidence>.1f,remembered=true};
        }
        public static void Validate(Creature c)
        {
            if(c.memoryCount<0||c.memoryCount>Capacity||c.memoryCount>0&&(c.memories==null||c.memories.Length!=Capacity))throw new Exception("Invalid experience memory capacity");
            for(int i=0;i<c.memoryCount;i++){var m=c.memories[i];if(!float.IsFinite(m.point.x)||!float.IsFinite(m.point.y)||!float.IsFinite(m.observedAt)||!float.IsFinite(m.expiresAt)||m.expiresAt<m.observedAt||m.kind<ExperienceKind.Food||m.kind>ExperienceKind.FailedRoute||!float.IsFinite(m.stock)||m.stock<0)throw new Exception("Invalid experience memory entry");}
        }
    }
    public partial class Simulation
    {
        bool CanSenseFood(Creature c,Vector2 point,float height=0)
        {
            float range=DetectionRange(c),horizontal=(point-c.position).sqrMagnitude;
            float start=Mathf.Max(c.bodyHeight,GroundHeight(c.position)+c.genome.size),end=GroundHeight(point)+Mathf.Max(.15f,height);
            if(horizontal+(end-start)*(end-start)>range*range)return false;
            if(horizontal<4)return true;
            for(int i=1;i<4;i++){float t=i/4f;if(GroundHeight(Vector2.Lerp(c.position,point,t))>Mathf.Lerp(start,end,t)+.15f)return false;}
            return true;
        }
        void RefreshKnownFood(Creature c)
        {
            for(int i=0;i<c.memoryCount;i++){
                var m=c.memories[i];if(m.kind!=ExperienceKind.Food||m.expiresAt<=c.age||!CanSenseFood(c,m.point,m.height))continue;
                VegetationField.Regrow(state,m.cell);var patch=ResourcePatch.At(m.cell,state);
                double stock=m.food==FoodKind.Grass?LocalGrass.Stock(state,m.cell,m.slot):VegetationField.Stock(state,m.food)[m.cell];
                m.stock=(float)stock;m.efficiency=Assimilation(c.genome,m.food,patch.fiber);
                m.rawRate=RawIntake(c,m.food)*(float)(stock/(stock+Math.Max(m.food==FoodKind.Grass?.005:.05,patch.Capacity(m.food)*.12/(m.food==FoodKind.Grass?LocalGrass.Count:1))));
                m.observedAt=c.age;m.expiresAt=c.age+(stock<.00001?30:ExperienceMemory.FoodLifetime);c.memories[i]=m;
            }
        }
        void ObservePlant(Creature c,FoodQuote q)
        {if(q.accessible||q.stock<.00001)ExperienceMemory.Food(c,q);}
        void MonitorTravel(Creature c)
        {
            ObserveMovement(c);var steering=SteeringTarget(c);
            if(LocomotionIntent.Moving(c)){
                var direction=(steering-c.position).normalized;float progress=Vector2.Dot(new Vector2(c.velocity.x,c.velocity.z),direction);
                if(progress>.003f)c.learnedTravelSpeed=c.learnedTravelSpeed>0?Mathf.Lerp(c.learnedTravelSpeed,progress,.02f):progress;
            }
            float tolerance=Mathf.Max(.15f,LocomotionIntent.ArrivalRadius(c.genome)*1.5f);
            if((steering-c.travelGoal).sqrMagnitude>tolerance*tolerance){
                c.travelCheckAt=c.age+20;c.travelGoal=steering;c.travelOrigin=c.position;return;
            }
            if(c.age<c.travelCheckAt)return;
            float current=(c.travelGoal-c.position).magnitude;
            if(c.travelCheckAt>0&&current>LocomotionIntent.ArrivalRadius(c.genome)*2&&LocomotionIntent.Moving(c)&&c.breedingPartner==0&&c.preyTarget==0&&c.threatTarget==0){
                float previous=(c.travelGoal-c.travelOrigin).magnitude;
                if(previous-current<.08f){
                    ExperienceMemory.FailedRoute(c,c.goal);c.foodPlanUntil=0;c.plantTarget=-1;c.foodTarget=0;ReleaseMate(c);c.mateSearchUntil=0;
                    c.goal=ExploreRemembered(c);c.action="尝试绕行";c.decisionTimer=1.5f;
                }
            }
            c.travelCheckAt=c.age+20;c.travelGoal=steering;c.travelOrigin=c.position;
        }
        Vector2 ExploreRemembered(Creature c)
        {
            Vector2 best=c.position;float bestRisk=float.MaxValue;
            for(int i=0;i<6;i++){var point=ExploreNear(c.position);float risk=ExperienceMemory.Risk(c,point);if(risk<bestRisk){best=point;bestRisk=risk;if(risk<=0)break;}}return best;
        }
    }
}
