using System;
using UnityEngine;
namespace Ecology
{
    // Persistent raw food energy; exact empty-to-90% exponential recovery.
    public static class VegetationField
    {
        public const int Side=128,Count=Side*Side;public const float CellSize=8;
        public static int Index(Vector2 p){int x=Mathf.FloorToInt((p.x+512)/8),z=Mathf.FloorToInt((p.y+512)/8);return x<0||z<0||x>=Side||z>=Side?-1:z*Side+x;}
        public static Vector2 Center(int i)=>new Vector2((i%Side+.5f)*8-512,(i/Side+.5f)*8-512);
        public static float GrassCapacity(int i,int seed)=>ResourcePatch.At(i,seed).grass;
        public static float LeafCapacity(int i,int seed)=>ResourcePatch.At(i,seed).leaves;
        public static float LeafHeight(int i,int seed)=>ResourcePatch.At(i,seed).leafHeight;
        public static float LeafHeight(int i,WorldState s)=>s.legacyTrees&&ResourcePatch.At(i,s).oldTree?.95f+ResourcePatch.Noise(i,s.seed,112)*.7f:ResourcePatch.At(i,s).leafHeight;
        public static float FruitHeight(int i,WorldState s)=>LeafHeight(i,s)+.7f;
        public static Vector2 TreePoint(int i,int seed)=>Center(i)+new Vector2(ResourcePatch.Noise(i,seed,318)-.5f,ResourcePatch.Noise(i,seed,992)-.5f)*4;
        public static double GrassRegrowth(int i,int seed)=>GrassCapacity(i,seed)*Math.Log(10)/ResourcePatch.At(i,seed).grassTime;
        public static double LeafRegrowth(int i,int seed)=>LeafCapacity(i,seed)*Math.Log(10)/ResourcePatch.At(i,seed).leafTime;
        public static double[] Stock(WorldState s,FoodKind k)=>k==FoodKind.Grass?s.grass:k==FoodKind.Leaves?s.leaves:k==FoodKind.Fruit?s.fruits:s.seeds;
        public static void EnsureNewStocks(WorldState s){if(s.fruits==null||s.fruits.Length!=Count)s.fruits=new double[Count];if(s.seeds==null||s.seeds.Length!=Count)s.seeds=new double[Count];}
        public static void Initialize(WorldState s)
        {
            s.grass=new double[Count];s.leaves=new double[Count];s.fruits=new double[Count];s.seeds=new double[Count];s.vegetationTime=new double[Count];
            for(int i=0;i<Count;i++){var r=ResourcePatch.At(i,s);s.grass[i]=r.grass;s.leaves[i]=r.leaves;s.fruits[i]=r.fruit;s.seeds[i]=r.seeds;s.vegetationTime[i]=s.time;s.injectedEnergy+=r.grass+r.leaves+r.fruit+r.seeds;}
        }
        static double Recover(double stock,float cap,double exposure,float t90)=>stock>=cap?stock:cap-(cap-stock)*Math.Exp(-Math.Log(10)*exposure/t90);
        public static void Regrow(WorldState s,int i)
        {
            if(i<0||i>=Count)return;double dt=SeasonalClimate.Exposure(s,i,s.vegetationTime[i],s.time);if(dt<=0)return;s.vegetationTime[i]=s.time;var r=ResourcePatch.At(i,s);
            double before=s.grass[i]+s.leaves[i]+s.fruits[i]+s.seeds[i],leafFraction=r.leaves>0?Math.Min(1,s.leaves[i]/r.leaves):0;
            double leafExposure=r.leaves>0?dt-(1-leafFraction)*(1-Math.Exp(-Math.Log(10)*dt/r.leafTime))/(Math.Log(10)/r.leafTime):0;
            s.grass[i]=Recover(s.grass[i],r.grass,dt,r.grassTime);LocalGrass.Regrow(s,i,dt,r.grass,r.grassTime);s.leaves[i]=Recover(s.leaves[i],r.leaves,dt,r.leafTime);
            s.fruits[i]=Recover(s.fruits[i],r.fruit,.2*dt+.8*leafExposure,r.fruitTime);s.seeds[i]=Recover(s.seeds[i],r.seeds,dt,r.seedTime);
            s.injectedEnergy+=s.grass[i]+s.leaves[i]+s.fruits[i]+s.seeds[i]-before;
        }
        public static void Advance(WorldState s){for(int n=0;n<128;n++){Regrow(s,s.vegetationCursor);s.vegetationCursor=(s.vegetationCursor+1)%Count;}}
    }
}
