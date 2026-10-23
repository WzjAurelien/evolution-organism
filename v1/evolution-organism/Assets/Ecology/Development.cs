using System;
using UnityEngine;
namespace Ecology
{
    public partial class Simulation
    {
        public const float NewbornScale=.82f;
        public static Genome DevelopedGenome(Genome blueprint,float scale)
        {
            var g=blueprint.Copy();g.size*=scale;
            foreach(var a in g.appendages){a.length*=scale;a.thickness*=scale;a.shapeKey=0;a.shapeVolume=0;}
            foreach(var w in g.wings){w.span*=scale;w.rootChord*=scale;w.membrane*=scale;}
            BodyPlan.Invalidate(g);return g;
        }
        public static Genome InheritedGenome(Creature c)=>c.matureGenome==null||GenomeValidation.EmptyBlueprint(c.matureGenome)?c.genome:c.matureGenome;
        void AdvanceGrowth(Creature c)
        {
            if(c.matureGenome==null||c.growthScale>=1||c.age<c.nextGrowthAt)return;
            c.nextGrowthAt=c.age+10;
            if(c.breedingPartner!=0||c.flightRequested)return;
            float available=c.energy-Capacity(c)*.35f;if(available<=0)return;
            float scale=Mathf.Min(1,c.growthScale+.02f*c.matureGenome.growthRate);
            var developed=DevelopedGenome(c.matureGenome,scale);double nextTissue=TissueForGenome(developed),delta=Math.Max(0,nextTissue-c.tissueEnergy);
            if(delta*1.2>available){
                float low=c.growthScale,high=scale;
                for(int i=0;i<12;i++){float mid=(low+high)*.5f;var candidate=DevelopedGenome(c.matureGenome,mid);if(Math.Max(0,TissueForGenome(candidate)-c.tissueEnergy)*1.2<=available)low=mid;else high=mid;}
                scale=low;if(scale-c.growthScale<.0005f)return;
                developed=DevelopedGenome(c.matureGenome,scale);nextTissue=TissueForGenome(developed);delta=Math.Max(0,nextTissue-c.tissueEnergy);
            }
            float cost=(float)(delta*1.2);
            float before=c.energy,previousHealth=MaxHealth(c),oldBelly=BodyPlan.BellyDepth(c.genome);c.energy-=cost;
            state.spentEnergy+=(double)before-c.energy-delta;c.tissueEnergy+=delta;c.genome=developed;c.growthScale=scale;c.bodyRevision++;presentationRevision++;
            c.health=Mathf.Min(MaxHealth(c),c.health+MaxHealth(c)-previousHealth);
            // The larger belly must not be born intersecting the terrain.
            c.bodyHeight+=Mathf.Max(0,BodyPlan.BellyDepth(developed)-oldBelly);
            c.nextFoodMemoryAt=0;c.foodPlanUntil=0;
            if(c.growthScale>=.999f)EvolutionEvidence.Mature(state,c);
        }
    }
    public static class SeasonalClimate
    {
        public const double Period=4800;
        static double Amplitude(int cell,WorldState world)=>ResourcePatch.At(cell,world).biome=="干草地"?.32:.2;
        public static double Exposure(WorldState s,int cell,double from,double to)
        {
            if(!s.seasonalClimate)return Math.Max(0,to-from);
            double historical=Math.Max(0,Math.Min(to,s.climateEpoch)-from),start=Math.Max(from,s.climateEpoch);
            if(to<=start)return historical;
            double w=2*Math.PI/Period,a=Amplitude(cell,s);
            return historical+Math.Max(0,to-start+a/w*(Math.Sin(w*(to-s.climateEpoch))-Math.Sin(w*(start-s.climateEpoch))));
        }
        public static float GrowthFactor(WorldState s,int cell)=>(float)(1+(s.seasonalClimate?Amplitude(cell,s)*Math.Cos((s.time-s.climateEpoch)*2*Math.PI/Period):0));
        public static string Name(WorldState s)
        {if(!s.seasonalClimate)return "恒定气候";double p=((s.time-s.climateEpoch)/Period%1+1)%1;return p<.125||p>=.875?"湿润期":p<.375?"转干期":p<.625?"干燥期":"回湿期";}
    }
}
