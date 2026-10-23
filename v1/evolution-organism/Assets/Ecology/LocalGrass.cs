using System;
using System.Collections.Generic;
using UnityEngine;
namespace Ecology
{
    [Serializable] public sealed class GrassPatchState
    {
        public int cell;public double[] stock;
        public GrassPatchState Copy()=>new GrassPatchState{cell=cell,stock=(double[])stock.Clone()};
    }
    // Sixteen grazing patches share the existing coarse-cell energy ledger.
    // Only visited cells are expanded. Creating patches redistributes existing food; it creates none.
    public static class LocalGrass
    {
        public const int Side=4,Count=16;public const float Size=VegetationField.CellSize/Side;public const double MinStock=.00001;
        static GrassPatchState Find(WorldState s,int cell)
        {
            if(s.grassPatchIndex==null){s.grassPatchIndex=new GrassPatchState[VegetationField.Count];if(s.grassPatches!=null)foreach(var p in s.grassPatches)s.grassPatchIndex[p.cell]=p;}
            return s.grassPatchIndex[cell];
        }
        public static GrassPatchState Peek(WorldState s,int cell)=>Find(s,cell);
        public static GrassPatchState Get(WorldState s,int cell)
        {
            var patch=Find(s,cell);if(patch!=null)return patch;
            patch=new GrassPatchState{cell=cell,stock=new double[Count]};for(int i=0;i<Count;i++)patch.stock[i]=s.grass[cell]/Count;
            if(s.grassPatches==null)s.grassPatches=new List<GrassPatchState>();s.grassPatches.Add(patch);s.grassPatchIndex[cell]=patch;return patch;
        }
        public static int Slot(int cell,Vector2 point)
        {
            var corner=VegetationField.Center(cell)-Vector2.one*4;
            return Mathf.Clamp(Mathf.FloorToInt((point.y-corner.y)/Size),0,Side-1)*Side+Mathf.Clamp(Mathf.FloorToInt((point.x-corner.x)/Size),0,Side-1);
        }
        public static Vector2 Center(int cell,int slot)=>VegetationField.Center(cell)-Vector2.one*4+new Vector2(slot%Side+.5f,slot/Side+.5f)*Size;
        public static double Stock(WorldState s,int cell,int slot){var p=Find(s,cell);return p==null?s.grass[cell]/Count:p.stock[slot];}
        public static void Deposit(WorldState s,int cell,int slot,double amount){var p=Get(s,cell);p.stock[slot]+=amount;s.grass[cell]+=amount;}
        public static void ResetCell(WorldState s,int cell){var p=Find(s,cell);if(p!=null)for(int i=0;i<Count;i++)p.stock[i]=s.grass[cell]/Count;}
        public static void Consume(WorldState s,int cell,int slot,double amount){var p=Get(s,cell);p.stock[slot]=Math.Max(0,p.stock[slot]-amount);}
        public static void Regrow(WorldState s,int cell,double dt,float cap,float t90)
        {
            var p=Find(s,cell);if(p==null)return;double factor=Math.Exp(-Math.Log(10)*dt/t90),limit=(double)cap/Count;
            for(int i=0;i<Count;i++)if(p.stock[i]<limit)p.stock[i]=limit-(limit-p.stock[i])*factor;
            // Overflow in legacy saves remains available and is never silently removed.
            double sum=0;foreach(double x in p.stock)sum+=x;
            s.grass[cell]=sum;
        }
        public static int Choose(WorldState s,int cell,Vector2 from,float rawNeeded,float rawIntake)
        {
            int nearest=-1,fallback=-1;float distance=float.MaxValue,fallbackDistance=float.MaxValue;double half=ResourcePatch.At(cell,s).grass/Count*.12;
            for(int i=0;i<Count;i++){
                double stock=Stock(s,cell,i);if(stock<MinStock)continue;float d=(Center(cell,i)-from).sqrMagnitude;
                if(d<fallbackDistance){fallbackDistance=d;fallback=i;}
                double rate=rawIntake*stock/(stock+Math.Max(.005,half));
                if(rate>=rawNeeded*1.2f&&d<distance){distance=d;nearest=i;}
            }
            return nearest>=0?nearest:fallback>=0?fallback:Slot(cell,from);
        }
        public static void Validate(WorldState s)
        {
            if(s.grassPatches==null)return;var seen=new HashSet<int>();
            foreach(var p in s.grassPatches){
                if(p.cell<0||p.cell>=VegetationField.Count||!seen.Add(p.cell)||p.stock==null||p.stock.Length!=Count)throw new Exception("Invalid local grass patches");
                double sum=0;foreach(double x in p.stock){if(!double.IsFinite(x)||x<0)throw new Exception("Invalid local grass stock");sum+=x;}
                if(Math.Abs(sum-s.grass[p.cell])>1e-6)throw new Exception("Local grass ledger mismatch");
            }
        }
    }
}
