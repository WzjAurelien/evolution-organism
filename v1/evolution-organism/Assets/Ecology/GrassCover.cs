using System;
using UnityEngine;
namespace Ecology
{
    public static class GrassAppearance
    {
        // The same lazy recovery as the food model, projected without adding energy.
        public static double Recovery(WorldState world,int cell,float t90)=>Math.Exp(-Math.Log(10)*SeasonalClimate.Exposure(world,cell,world.vegetationTime[cell],world.time)/t90);
        public static float Fraction(double stock,double capacity,double recovery)
        {
            if(capacity<=.000001)return 0;
            return Mathf.Clamp01((float)(stock>=capacity?stock/capacity:1-(1-stock/capacity)*recovery));
        }
        public static float Shoot(float fraction,int cell,int slot,int blade)
        {
            float threshold=Mathf.Repeat(Mathf.Sin(cell*17.17f+slot*7.13f+blade*41.7f)*43758.5453f,1)*.62f;
            return fraction*Mathf.SmoothStep(0,1,Mathf.Clamp01((fraction-threshold)/.2f));
        }
    }
    // One R8 map for the entire world: each texel is one real 2m grass patch.
    // It is rendering state only, shared by the terrain's three material instances.
    public sealed class GrassCover:IDisposable
    {
        public const int Side=VegetationField.Side*LocalGrass.Side;
        public readonly Texture2D texture;
        readonly byte[] pixels=new byte[Side*Side],coarse=new byte[VegetationField.Count];
        readonly bool[] uniform=new bool[VegetationField.Count];
        WorldState bound;int seed,terrain,revision;float nextRefresh;
        public int uploads;public bool LastChanged {get;private set;}
        public GrassCover()
        {
            texture=new Texture2D(Side,Side,TextureFormat.R8,false,true){name="Actual local grass cover / 2m",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            Array.Fill(pixels,(byte)255);texture.LoadRawTextureData(pixels);texture.Apply(false,false);
        }
        public static int Pixel(int cell,int slot)=>((cell/VegetationField.Side)*LocalGrass.Side+slot/LocalGrass.Side)*Side+(cell%VegetationField.Side)*LocalGrass.Side+slot%LocalGrass.Side;
        public byte At(int cell,int slot)=>pixels[Pixel(cell,slot)];
        public void Refresh(WorldState world,bool force=false)
        {
            if(world.grass==null||world.grass.Length!=VegetationField.Count){LastChanged=false;return;}
            bool reset=!ReferenceEquals(world,bound)||seed!=world.seed||terrain!=world.terrainVersion||revision!=world.resourceRevision;
            if(!force&&!reset&&Time.unscaledTime<nextRefresh)return;nextRefresh=Time.unscaledTime+.15f;
            LastChanged=false;
            for(int cell=0;cell<VegetationField.Count;cell++){
                var patch=ResourcePatch.At(cell,world);var local=LocalGrass.Peek(world,cell);
                double cap=patch.grass/(double)LocalGrass.Count;
                if(local==null){
                    float fraction=world.grass[cell]>=patch.grass?(patch.grass>0?1:0):GrassAppearance.Fraction(world.grass[cell],patch.grass,GrassAppearance.Recovery(world,cell,patch.grassTime));
                    byte value=(byte)Mathf.RoundToInt(fraction*255);if(!reset&&uniform[cell]&&value==coarse[cell])continue;coarse[cell]=value;uniform[cell]=true;
                    for(int slot=0;slot<LocalGrass.Count;slot++){int at=Pixel(cell,slot);if(pixels[at]!=value){pixels[at]=value;LastChanged=true;}}
                }else{
                    double factor=GrassAppearance.Recovery(world,cell,patch.grassTime);
                    for(int slot=0;slot<LocalGrass.Count;slot++){byte value=(byte)Mathf.RoundToInt(GrassAppearance.Fraction(local.stock[slot],cap,factor)*255);int at=Pixel(cell,slot);if(pixels[at]!=value){pixels[at]=value;LastChanged=true;}}
                    // A later world reload without expanded patches must repaint this cell.
                    uniform[cell]=false;
                }
            }
            bound=world;seed=world.seed;terrain=world.terrainVersion;revision=world.resourceRevision;
            if(LastChanged){texture.LoadRawTextureData(pixels);texture.Apply(false,false);uploads++;}
        }
        public void Dispose(){if(texture){if(Application.isPlaying)UnityEngine.Object.Destroy(texture);else UnityEngine.Object.DestroyImmediate(texture);}}
    }
}
