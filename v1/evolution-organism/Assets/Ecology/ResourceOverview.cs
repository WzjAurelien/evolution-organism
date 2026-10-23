using System;
namespace Ecology
{
    public static class ResourceOverview
    {
        // Project the same lazy recovery to 'now' without growing, spending or sensing food in the simulation.
        public static void Grass(WorldState state,float[] target)
        {
            if(target.Length!=VegetationField.Count)throw new ArgumentException("Wrong resource map size");
            for(int cell=0;cell<target.Length;cell++){
                var patch=ResourcePatch.At(cell,state);double exposure=SeasonalClimate.Exposure(state,cell,state.vegetationTime[cell],state.time),stock=state.grass[cell];
                target[cell]=(float)(stock>=patch.grass?stock:patch.grass-(patch.grass-stock)*Math.Exp(-Math.Log(10)*exposure/patch.grassTime));
            }
            if(state.grassPatches==null)return;
            foreach(var local in state.grassPatches){
                var patch=ResourcePatch.At(local.cell,state);double exposure=SeasonalClimate.Exposure(state,local.cell,state.vegetationTime[local.cell],state.time),factor=Math.Exp(-Math.Log(10)*exposure/patch.grassTime),cap=patch.grass/(double)LocalGrass.Count,sum=0;
                foreach(double stock in local.stock)sum+=stock>=cap?stock:cap-(cap-stock)*factor;target[local.cell]=(float)sum;
            }
        }
    }
}
