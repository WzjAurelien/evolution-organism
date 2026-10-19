using System;
using UnityEngine;
namespace Ecology
{
    public partial class Simulation
    {
        public static double GutStock(Creature c){double n=0;if(c.gutRaw!=null)foreach(double v in c.gutRaw)n+=v;return n;}
        public static float GutCapacity(Creature c)=>CapacityForGenome(c.genome)*.22f*c.genome.gutSize;
        public static float DigestionThroughput(Creature c)=>.10f*Mathf.Pow(c.genome.size/.42f,2.1f)*c.genome.digestionRate*c.genome.gutSize;
        public static float DigestiveEffort(Genome g,FoodKind kind)=>kind==FoodKind.Grass||kind==FoodKind.Leaves?1.8f-.8f*g.fiberDigest:kind==FoodKind.Seeds?1.3f:.65f;
        public static float SustainableIntake(Creature c,FoodKind kind,float rawRate)=>Mathf.Min(rawRate,DigestionThroughput(c)/DigestiveEffort(c.genome,kind));
        public static double GutPotential(Creature c){double n=0;if(c.gutUsable!=null)foreach(double v in c.gutUsable)n+=v;return n;}
        public static double IntakeRoom(Creature c)=>Math.Max(0,Math.Min(GutCapacity(c)-GutStock(c),(CapacityForGenome(c.genome)-c.energy-GutPotential(c))/.2));
        static void EnsureGut(Creature c){if(c.gutRaw==null)c.gutRaw=new double[5];if(c.gutUsable==null)c.gutUsable=new double[5];}
        double Swallow(Creature c,FoodKind kind,ref double stock,double quota,float efficiency,float handling)
        {
            double raw=Math.Min(stock,Math.Min(Math.Max(0,quota),Math.Min(IntakeRoom(c),Math.Max(0,Capacity(c)-c.energy-GutPotential(c))/Math.Max(.05,efficiency))));
            if(raw<=0)return 0;EnsureGut(c);stock-=raw;c.gutRaw[(int)kind]+=raw;c.gutUsable[(int)kind]+=raw*efficiency;c.rawConsumed+=raw;Charge(c,(float)(raw*handling));
            c.feeding="吃"+FoodName(kind);return raw*efficiency;
        }
        public void Digest(Creature c,float dt)
        {
            c.absorbingRate=0;double total=GutStock(c);if(total<=1e-12||dt<=0)return;
            double budget=DigestionThroughput(c)*dt,remaining=Math.Max(0,Capacity(c)-c.energy);
            for(int k=0;k<5;k++){
                double raw=c.gutRaw[k];if(raw<=0)continue;
                // Fibrous tissue takes longer; specialization reduces, but never removes, the delay.
                double effort=DigestiveEffort(c.genome,(FoodKind)k);
                double processed=Math.Min(raw,budget*raw/total/effort),fraction=processed/raw,potential=c.gutUsable[k]*fraction;
                // Do not destroy edible reserves merely because the energy store is full.
                if(potential>remaining&&potential>0){fraction*=remaining/potential;processed=raw*fraction;potential=remaining;}
                double gained=Credit(c,potential,potential);if(potential>0&&gained<potential){fraction*=gained/potential;processed=raw*fraction;}
                c.gutRaw[k]=Math.Max(0,raw-processed);c.gutUsable[k]=Math.Max(0,c.gutUsable[k]-gained);remaining=Math.Max(0,remaining-gained);
                double waste=Math.Max(0,processed-gained);state.spentEnergy+=waste;c.digestionLost+=waste;c.absorbingRate+=(float)(gained/dt);
                if(k==4){c.meatEaten+=gained;state.meatConsumed+=gained;}
                else{c.plantEaten+=gained;state.plantConsumed+=gained;if(k==0)c.grassEaten+=gained;else if(k==1)c.leafEaten+=gained;else if(k==2)c.fruitEaten+=gained;else c.seedEaten+=gained;}
            }
        }
        static void ValidateGut(Creature c)
        {
            if((c.gutRaw==null)!=(c.gutUsable==null))throw new Exception("Incomplete gut state");
            if(c.gutRaw==null)return;if(c.gutRaw.Length!=5||c.gutUsable.Length!=5)throw new Exception("Invalid gut storage");
            for(int k=0;k<5;k++)if(!double.IsFinite(c.gutRaw[k])||!double.IsFinite(c.gutUsable[k])||c.gutRaw[k]<0||c.gutUsable[k]<0||c.gutUsable[k]>c.gutRaw[k]+1e-9)throw new Exception("Invalid digestive energy ledger");
        }
    }
}
