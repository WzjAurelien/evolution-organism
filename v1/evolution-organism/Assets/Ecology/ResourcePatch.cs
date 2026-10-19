using UnityEngine;
namespace Ecology
{
    public enum FoodKind {Grass,Leaves,Fruit,Seeds,Meat}
    public sealed class ResourcePatch
    {
        public string biome;public float groundHeight,slope;public float grass,leaves,fruit,seeds,grassTime,leafTime,fruitTime,seedTime,leafHeight,hardness,fiber;public bool oldTree;
        public float Capacity(FoodKind kind)=>kind==FoodKind.Grass?grass:kind==FoodKind.Leaves?leaves:kind==FoodKind.Fruit?fruit:seeds;
        public float Recovery90(FoodKind kind)=>kind==FoodKind.Grass?grassTime:kind==FoodKind.Leaves?leafTime:kind==FoodKind.Fruit?fruitTime:seedTime;
        internal sealed class Cache
        {
            internal readonly int seed,version,resources;
            internal readonly ResourcePatch[] patches=new ResourcePatch[VegetationField.Count];
            internal Cache(int seed,int version,int resources){this.seed=seed;this.version=version;this.resources=resources;}
            internal bool Matches(int seed,int version,int resources)=>this.seed==seed&&this.version==version&&this.resources==resources;
        }
        [System.ThreadStatic] static Cache legacyCache;
        public static float Noise(int i,int seed,int salt){uint x=unchecked((uint)(i*73856093^seed^salt));x^=x>>16;x*=0x7feb352d;x^=x>>15;x*=0x846ca68b;x^=x>>16;return(x&0xffffff)/16777216f;}
        public static ResourcePatch At(int index,WorldState world)
        {
            var cache=world.resourceCache;
            if(cache==null||!cache.Matches(world.seed,world.terrainVersion,world.resourceRevision))world.resourceCache=cache=new Cache(world.seed,world.terrainVersion,world.resourceRevision);
            return At(index,cache,TerrainGeometry.For(world));
        }
        public static ResourcePatch At(int index,int seed)
        {
            if(legacyCache==null||legacyCache.seed!=seed)legacyCache=new Cache(seed,0,0);
            return At(index,legacyCache,null);
        }
        static ResourcePatch At(int index,Cache profile,TerrainGeometry terrain)
        {
            var cache=profile.patches;int seed=profile.seed,version=profile.version,resources=profile.resources;
            if(cache[index]!=null)return cache[index];
            var p=VegetationField.Center(index);float h=terrain!=null?terrain.Height(p):Simulation.Height(p),slope=terrain!=null?terrain.Slope(p):Simulation.Slope(p),n=Noise(index,seed,13),moisture=version>0?terrain.Moisture(p):Mathf.PerlinNoise(p.x/95+13.2f,p.y/95+61.8f);
            var r=new ResourcePatch{biome="水域 / 裸岩",groundHeight=h,slope=slope,grassTime=1200,leafTime=600,fruitTime=480,seedTime=1800,leafHeight=1.2f,hardness=1.4f,fiber=.8f};cache[index]=r;
            if(h<.3f||h>25||slope>1.7f)return r;
            bool oldGround=h<=16&&slope<=1.15f&&Noise(index,seed,91)>=.12f;
            r.oldTree=oldGround&&Noise(index,seed,57)<.12f&&(terrain!=null?terrain.Height(VegetationField.TreePoint(index,seed)):Simulation.Height(VegetationField.TreePoint(index,seed)))>.3f;
            if(h>12||slope>.65f){r.biome="高地 / 岩坡";r.grass=1+2*n;r.seeds=5+5*Noise(index,seed,29);r.grassTime=1800;r.seedTime=1500;r.hardness=1.4f+Noise(index,seed,83);r.fiber=.9f;}
            else if(h<1.1f){r.biome="海岸";r.grass=1+2*n;r.seeds=2+3*n;r.grassTime=1800;r.seedTime=1800;r.hardness=.9f+.6f*n;r.fiber=.65f;}
            else if(moisture>.57f){r.biome="林地";r.grass=2+3*n;r.grassTime=1200;r.fiber=.9f;}
            else if(moisture<.38f){r.biome="干草地";r.grass=4+3*n;r.seeds=2+3*n;r.grassTime=900;r.seedTime=1500;r.hardness=1.1f+.7f*n;r.fiber=.9f;}
            else{r.biome="草甸";r.grass=resources>0?12+10*n:6+5*n;r.grassTime=600;r.fiber=.75f;}
            if(Noise(index,seed,91)<.08f)r.grass=0;
            bool tree=r.oldTree||r.biome=="林地"&&Noise(index,seed,57)<.38f;
            if(tree){r.leaves=8+6*n;r.fruit=3+3*Noise(index,seed,73);r.leafHeight=.9f+3.3f*Noise(index,seed,112);r.leafTime=600;r.fruitTime=480+240*n;}
            return r;
        }
    }
}
