using System;
using UnityEngine;
namespace Ecology
{
    public partial class Simulation
    {
        public static void ValidateFoodPlan(Creature c)
        {
            if(!float.IsFinite(c.foodPlanUntil)||!float.IsFinite(c.foodReviewAt)||!float.IsFinite(c.foodPlanHeight)||!float.IsFinite(c.foodPlanPoint.x)||!float.IsFinite(c.foodPlanPoint.y)||c.foodPlanCell< -1||c.foodPlanCell>=VegetationField.Count||c.foodPlanSlot< -1||c.foodPlanSlot>=LocalGrass.Count||c.foodPlanKind<0||c.foodPlanKind>3)throw new ArgumentException("Invalid food plan");
        }
        public FoodQuote PlannedFood(Creature c)
        {
            if(c.age>=c.foodPlanUntil||c.foodPlanCell<0||c.foodPlanCell>=VegetationField.Count||c.foodPlanKind<0||c.foodPlanKind>3||c.foodPlanKind==0&&c.foodPlanSlot<0)return default;
            var kind=(FoodKind)c.foodPlanKind;FoodQuote q=default;
            if(CanSenseFood(c,c.foodPlanPoint,c.foodPlanHeight)){
                q=QuoteFood(c,c.foodPlanCell,kind,grassSlot:c.foodPlanSlot);
                if(!CanSenseFood(c,q.point,q.height))return default;
                ObservePlant(c,q);
            }else{
                // A destination outside the senses is only its last observation,
                // never a fresh remote read of the resource stock.
                for(int i=0;i<c.memoryCount;i++){
                    var m=c.memories[i];
                    if(m.kind==ExperienceKind.Food&&m.cell==c.foodPlanCell&&m.food==kind&&(kind!=FoodKind.Grass||m.slot==c.foodPlanSlot)&&m.expiresAt>c.age){q=ExperienceMemory.Recall(c,m);break;}
                }
            }
            if(!q.accessible)return default;
            q=ScoreFood(c,q);return q.accessible?q:default;
        }
        void KeepFoodPlan(Creature c,FoodQuote q)
        {
            bool changed=c.foodPlanCell!=q.cell||c.foodPlanKind!=(int)q.kind||q.kind==FoodKind.Grass&&c.foodPlanSlot!=q.grassSlot;
            if(changed||c.foodPlanUntil<=c.age){c.foodPlanUntil=c.age+Mathf.Clamp(10+q.travelSeconds,10,60);c.foodReviewAt=c.age+3;}
            c.foodPlanCell=q.cell;c.foodPlanKind=(int)q.kind;c.foodPlanSlot=q.grassSlot;c.foodPlanPoint=q.point;c.foodPlanHeight=q.height;
        }
    }
}
