using System;
using UnityEngine;
namespace Ecology
{
    // Version zero remains the exact historical formula. New geometry is immutable per world.
    public sealed class TerrainGeometry
    {
        public const int CurrentVersion=2,Side=513;public const float Spacing=2;
        public readonly int seed,version;readonly float[] heights;readonly float phase,angle,coastPhase;
        public TerrainGeometry(int seed,int version)
        {
            if(version!=0&&version!=CurrentVersion)throw new ArgumentException("Unsupported terrain version");
            this.seed=seed;this.version=version;phase=Hash(seed,7)*6.283185f;angle=(Hash(seed,19)-.5f)*1.1f;coastPhase=Hash(seed,33)*6.283185f;
            if(version==0)return;heights=new float[Side*Side];
            for(int z=0;z<Side;z++)for(int x=0;x<Side;x++)heights[z*Side+x]=Generate(new Vector2(x*2-512,z*2-512));
        }
        static float Hash(int seed,int salt)=>ResourcePatch.Noise(salt,seed,731);
        Vector2 Rotate(Vector2 p){float c=Mathf.Cos(angle),s=Mathf.Sin(angle);return new Vector2(c*p.x-s*p.y,s*p.x+c*p.y);}
        float Channel(Vector2 p)=>p.x-(Mathf.Sin(p.y/95+phase)*32+Mathf.Sin(p.y/190+phase)*22);
        float Generate(Vector2 p)
        {
            var q=Rotate(p);float n=Mathf.PerlinNoise(p.x/150+phase+21,p.y/150+phase+51);
            float baseHeight=1.5f+n*2.6f+.35f*Mathf.Sin(q.y/95);
            float ridge=q.x-145-Mathf.Sin(q.y/150+phase)*38;
            float mountains=32*Mathf.Exp(-ridge*ridge/(2*48*48))*Mathf.Exp(-q.y*q.y/(2*260*260));
            float second=q.x+210+Mathf.Sin(q.y/115+phase)*26;
            mountains+=16*Mathf.Exp(-second*second/(2*42*42))*Mathf.Exp(-(q.y-100)*(q.y-100)/(2*190*190));
            float detail=(Mathf.PerlinNoise(p.x/35+phase+85,p.y/35+18)-.5f)*Mathf.Min(2,mountains*.1f+.12f);
            float h=baseHeight+mountains+detail;
            // A connected tidal lowland channel, with a broader riparian valley.
            float d=Mathf.Abs(Channel(p)),width=5+Mathf.InverseLerp(240,-400,p.y)*4;
            float valley=.9f+d*.055f;h=Mathf.Lerp(h,Mathf.Min(h,valley),Mathf.Exp(-d*d/(2*42*42)));
            if(d<width+7)h=Mathf.Min(h,Mathf.Lerp(-.75f,1.15f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(width*.35f,width+7,d))));
            // A separate below-water-table basin. Water remains at the current sea datum.
            Vector2 lakeCenter=new Vector2(-155+Mathf.Sin(phase)*24,230+Mathf.Cos(phase)*22);
            float lake=new Vector2((p.x-lakeCenter.x)/1.35f,p.y-lakeCenter.y).magnitude;
            if(lake<38)h=Mathf.Min(h,Mathf.Lerp(-1.2f,2.2f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(20,38,lake))));
            float theta=Mathf.Atan2(p.y,p.x),radius=430+Mathf.Sin(theta*3+coastPhase)*23+Mathf.Cos(theta*5+phase)*13;
            float shore=p.magnitude-radius;h-=Mathf.Max(0,shore)*.25f;
            return h;
        }
        public float Height(Vector2 p)
        {
            if(version==0)return Simulation.Height(p);
            float x=Mathf.Clamp((p.x+512)*.5f,0,512),z=Mathf.Clamp((p.y+512)*.5f,0,512);
            int ix=Mathf.Min(511,Mathf.FloorToInt(x)),iz=Mathf.Min(511,Mathf.FloorToInt(z));float u=x-ix,v=z-iz;
            int i=iz*Side+ix;float a=heights[i],b=heights[i+1],c=heights[i+Side],d=heights[i+Side+1];
            // Same a-c-b / b-c-d diagonal as the physical terrain mesh.
            return u+v<=1?a+(b-a)*u+(c-a)*v:d+(c-d)*(1-u)+(b-d)*(1-v);
        }
        public float Slope(Vector2 p)
        {const float e=.18f;return new Vector2((Height(p+Vector2.right*e)-Height(p-Vector2.right*e))/(2*e),(Height(p+Vector2.up*e)-Height(p-Vector2.up*e))/(2*e)).magnitude;}
        public float Moisture(Vector2 p)
        {
            float background=Mathf.PerlinNoise(p.x/95+13.2f+phase,p.y/95+61.8f+phase);
            float river=Mathf.Exp(-Mathf.Pow(Channel(p)/45,2));return Mathf.Clamp01(background*.72f+river*.32f-Height(p)*.003f);
        }
        public static TerrainGeometry For(WorldState world)
        {if(world.terrain==null||world.terrain.seed!=world.seed||world.terrain.version!=world.terrainVersion)world.terrain=new TerrainGeometry(world.seed,world.terrainVersion);return world.terrain;}
    }
    public partial class Simulation
    {
        public TerrainGeometry Terrain=>TerrainGeometry.For(state);
        public float GroundHeight(Vector2 p)=>Terrain.Height(p);
        public float GroundSlope(Vector2 p)=>Terrain.Slope(p);
    }
}
