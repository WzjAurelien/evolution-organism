using System;
using System.Collections.Generic;
using UnityEngine;
namespace Ecology
{
    // The complete low-resolution surface is visual only. Every live body keeps detailed collision terrain.
    public sealed class TerrainStream : IDisposable
    {
        public const int TileSize=32;
        public readonly Dictionary<Vector2Int,GameObject> tiles=new Dictionary<Vector2Int,GameObject>();
        readonly Transform root;readonly Material[] materials;
        readonly Action<Vector2Int,Transform> decorate;
        readonly HashSet<Vector2Int> wanted=new HashSet<Vector2Int>(),bodyWanted=new HashSet<Vector2Int>(),queued=new HashSet<Vector2Int>();
        readonly Queue<Vector2Int> pending=new Queue<Vector2Int>(),decorations=new Queue<Vector2Int>();
        readonly List<Palette> active=new List<Palette>();
        readonly List<int>[] coarseTriangles={new List<int>(),new List<int>(),new List<int>()};
        Mesh coarseMesh;Vector3[] coarsePositions;bool coarseDirty;float coarseTimer;int presentationCursor;
        readonly List<Vector2Int> remove=new List<Vector2Int>();
        readonly GameObject overview;
        sealed class Palette {public Mesh mesh;public Vector3[] positions;public Color[] original,current;public VegetationTileView vegetation;public bool decorated;}
        readonly Dictionary<Vector2Int,Palette> palettes=new Dictionary<Vector2Int,Palette>();
        float[] capacities;int paletteSeed,paletteVersion,paletteResources;
        TerrainGeometry geometry;int boundResources=-1;
        readonly HashSet<Vector2Int> centerTiles=new HashSet<Vector2Int>(),previousCenters=new HashSet<Vector2Int>();
        Vector2Int lastCamera;bool lastCameraDetail,planned;
        public int planningPasses,planningSkips;
        void Bind(WorldState world)
        {
            var next=TerrainGeometry.For(world);if(geometry!=null&&geometry.seed==next.seed&&geometry.version==next.version&&boundResources==world.resourceRevision)return;
            foreach(var obj in tiles.Values){obj.GetComponent<MeshCollider>().enabled=false;UnityEngine.Object.Destroy(obj.GetComponent<MeshFilter>().sharedMesh);UnityEngine.Object.Destroy(obj);}
            tiles.Clear();palettes.Clear();active.Clear();wanted.Clear();bodyWanted.Clear();queued.Clear();pending.Clear();decorations.Clear();remove.Clear();
            if(coarseMesh)UnityEngine.Object.Destroy(coarseMesh);coarseMesh=null;coarsePositions=null;capacities=null;geometry=next;boundResources=world.resourceRevision;planned=false;coarseDirty=true;
        }

        public int LoadedCount=>tiles.Count;
        public TerrainStream(Transform parent,Material[] mats,Action<Vector2Int,Transform> decoration)
        {
            root=parent;materials=mats;decorate=decoration;overview=new GameObject("Coarse world / visuals only");overview.transform.SetParent(root);
            overview.AddComponent<MeshFilter>();overview.AddComponent<MeshRenderer>().sharedMaterials=materials;
        }
        void Need(HashSet<Vector2Int> destination,Vector2 center,int radius)
        {
            var tile=new Vector2Int(Mathf.FloorToInt(center.x/TileSize),Mathf.FloorToInt(center.y/TileSize));
            for(int x=-radius;x<=radius;x++)for(int z=-radius;z<=radius;z++){
                var p=tile+new Vector2Int(x,z);if(p.x>=-16 && p.x<16 && p.y>=-16 && p.y<16)destination.Add(p);
            }
        }
        Mesh Surface(Vector2 origin,int n,float step,bool coarse)
        {
            var colors=new Color[n*n];var normals=new Vector3[n*n];var vs=new Vector3[n*n];var tris=new[]{new List<int>(),new List<int>(),new List<int>()};
            for(int z=0;z<n;z++)for(int x=0;x<n;x++){
                var p=origin+new Vector2(x*step,z*step);float h=geometry.Height(p),noise=Mathf.PerlinNoise(p.x*.065f+7,p.y*.065f+3);
                vs[z*n+x]=new Vector3(p.x,h,p.y);
                Vector3 normal=new Vector3(geometry.Height(p-Vector2.right)-geometry.Height(p+Vector2.right),2,geometry.Height(p-Vector2.up)-geometry.Height(p+Vector2.up)).normalized;
                normals[z*n+x]=normal;
                Color meadow=Color.Lerp(new Color(.24f,.38f,.20f),new Color(.43f,.52f,.27f),noise);
                Color stone=Color.Lerp(new Color(.38f,.42f,.40f),new Color(.62f,.61f,.51f),noise);
                Color land=Color.Lerp(meadow,stone,Mathf.Max(Mathf.InverseLerp(7,15,h),Mathf.InverseLerp(.93f,.6f,normal.y)));
                colors[z*n+x]=Color.Lerp(new Color(.66f,.62f,.42f),land,Mathf.InverseLerp(.3f,1.5f,h)).linear;
            }
            for(int z=0;z<n-1;z++)for(int x=0;x<n-1;x++){
                var center=origin+new Vector2((x+.5f)*step,(z+.5f)*step);
                if(coarse && tiles.ContainsKey(new Vector2Int(Mathf.FloorToInt(center.x/TileSize),Mathf.FloorToInt(center.y/TileSize))))continue;
                int a=z*n+x,b=a+1,c=a+n,d=c+1;float h=(vs[a].y+vs[b].y+vs[c].y+vs[d].y)/4;
                var t=tris[h<.8f?1:h>8?2:0];t.Add(a);t.Add(c);t.Add(b);t.Add(b);t.Add(c);t.Add(d);
            }
            var m=new Mesh{name=coarse?"World overview":"Detailed terrain tile",vertices=vs,colors=colors,normals=normals,subMeshCount=3};
            for(int i=0;i<3;i++)m.SetTriangles(tris[i],i);m.RecalculateBounds();return m;
        }
        void CreateTile(Vector2Int key)
        {
            var obj=new GameObject($"Terrain [{key.x},{key.y}]");obj.transform.SetParent(root);
            var mesh=Surface(new Vector2(key.x*TileSize,key.y*TileSize),17,2,false);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;obj.AddComponent<MeshRenderer>().sharedMaterials=materials;obj.AddComponent<MeshCollider>().sharedMesh=mesh;
            tiles.Add(key,obj);var palette=new Palette{mesh=mesh,positions=mesh.vertices,original=mesh.colors,current=new Color[mesh.vertexCount]};
            palettes[key]=palette;active.Add(palette);decorations.Enqueue(key);coarseDirty=true;
        }
        public void Update(WorldState world,Vector3 focus,float zoom)
        {
            Bind(world);centerTiles.Clear();foreach(var c in world.creatures)centerTiles.Add(new Vector2Int(Mathf.FloorToInt(c.position.x/TileSize),Mathf.FloorToInt(c.position.y/TileSize)));
            var camera=new Vector2Int(Mathf.FloorToInt(focus.x/TileSize),Mathf.FloorToInt(focus.z/TileSize));bool detail=zoom<90;
            if(planned&&lastCameraDetail==detail&&(!detail||lastCamera==camera)&&previousCenters.SetEquals(centerTiles)){planningSkips++;return;}
            planningPasses++;planned=true;lastCamera=camera;lastCameraDetail=detail;previousCenters.Clear();previousCenters.UnionWith(centerTiles);
            bodyWanted.Clear();foreach(var key in centerTiles)Need(bodyWanted,new Vector2(key.x*TileSize,key.y*TileSize),1);
            wanted.Clear();wanted.UnionWith(bodyWanted);if(zoom<90)Need(wanted,new Vector2(focus.x,focus.z),2);
            // Collision terrain around live bodies is always ready before the next physics step.
            // Camera-only terrain and decoration are spread across later render frames.
            foreach(var key in bodyWanted)if(!tiles.ContainsKey(key))CreateTile(key);
            foreach(var key in wanted)if(!tiles.ContainsKey(key)&&queued.Add(key))pending.Enqueue(key);
            remove.Clear();foreach(var pair in tiles)if(!wanted.Contains(pair.Key))remove.Add(pair.Key);
            if(!coarseMesh){coarseMesh=Surface(new Vector2(-512,-512),129,8,true);coarsePositions=coarseMesh.vertices;overview.GetComponent<MeshFilter>().sharedMesh=coarseMesh;coarseDirty=false;}
        }
        void RebuildCoarseIndices()
        {
            foreach(var list in coarseTriangles)list.Clear();
            for(int z=0;z<128;z++)for(int x=0;x<128;x++){
                if(tiles.ContainsKey(new Vector2Int(x/4-16,z/4-16)))continue;
                int a=z*129+x,b=a+1,c=a+129,d=c+1;float h=(coarsePositions[a].y+coarsePositions[b].y+coarsePositions[c].y+coarsePositions[d].y)/4;
                var t=coarseTriangles[h<.8f?1:h>8?2:0];t.Add(a);t.Add(c);t.Add(b);t.Add(b);t.Add(c);t.Add(d);
            }
            for(int i=0;i<3;i++)coarseMesh.SetTriangles(coarseTriangles[i],i,false);coarseDirty=false;
        }
        public void Pump(WorldState world)
        {
            double started=Time.realtimeSinceStartupAsDouble;
            for(int skipped=0;skipped<8&&pending.Count>0;skipped++){
                var key=pending.Dequeue();queued.Remove(key);if(!wanted.Contains(key)||tiles.ContainsKey(key))continue;CreateTile(key);break;
            }
            if(Time.realtimeSinceStartupAsDouble-started<.003)for(int skipped=0;skipped<8&&decorations.Count>0;skipped++){
                var key=decorations.Dequeue();if(!tiles.TryGetValue(key,out var tile)||palettes[key].decorated)continue;
                palettes[key].decorated=true;decorate?.Invoke(key,tile.transform);palettes[key].vegetation=tile.GetComponent<VegetationTileView>();break;
            }
            // Retire at most two stale tiles in a frame; Destroy also releases their foliage meshes.
            for(int i=0;i<2&&remove.Count>0;i++){
                int last=remove.Count-1;var key=remove[last];remove.RemoveAt(last);if(wanted.Contains(key)||!tiles.TryGetValue(key,out var tile))continue;
                tile.GetComponent<MeshCollider>().enabled=false;UnityEngine.Object.Destroy(tile.GetComponent<MeshFilter>().sharedMesh);UnityEngine.Object.Destroy(tile);
                active.Remove(palettes[key]);palettes.Remove(key);tiles.Remove(key);coarseDirty=true;
            }
            PrepareCapacities(world);
            for(int i=0;i<2&&active.Count>0;i++){
                presentationCursor%=active.Count;var tile=active[presentationCursor++];PresentPalette(world,tile);tile.vegetation?.Present(world);
            }
            if(coarseDirty&&Time.realtimeSinceStartup>=coarseTimer){RebuildCoarseIndices();coarseTimer=Time.realtimeSinceStartup+.2f;}
        }
        float Cover(WorldState world,int x,int z)
        {
            x=Mathf.Clamp(x,0,127);z=Mathf.Clamp(z,0,127);int index=z*128+x;
            return capacities[index]>.001f?Mathf.Clamp01((float)world.grass[index]/capacities[index]):0;
        }
        void PrepareCapacities(WorldState world)
        {
            if(capacities!=null&&paletteSeed==world.seed&&paletteVersion==world.terrainVersion&&paletteResources==world.resourceRevision)return;paletteSeed=world.seed;paletteVersion=world.terrainVersion;paletteResources=world.resourceRevision;capacities=new float[VegetationField.Count];
            for(int i=0;i<capacities.Length;i++)capacities[i]=ResourcePatch.At(i,world).grass;
        }
        void PresentPalette(WorldState world,Palette tile)
        {
            Color bare=new Color(.38f,.33f,.24f).linear;
            for(int i=0;i<tile.positions.Length;i++){
                var point=tile.positions[i];float x=(point.x+512)/8-.5f,z=(point.z+512)/8-.5f;int ix=Mathf.FloorToInt(x),iz=Mathf.FloorToInt(z);
                float cover=Mathf.Lerp(Mathf.Lerp(Cover(world,ix,iz),Cover(world,ix+1,iz),x-ix),Mathf.Lerp(Cover(world,ix,iz+1),Cover(world,ix+1,iz+1),x-ix),z-iz);
                float meadow=Mathf.InverseLerp(.4f,1.5f,point.y)*(1-Mathf.InverseLerp(7,13,point.y));
                tile.current[i]=Color.Lerp(tile.original[i],Color.Lerp(bare,tile.original[i],Mathf.Sqrt(cover)),meadow*.85f);
            }
            tile.mesh.colors=tile.current;
        }
        public void PresentResources(WorldState world){PrepareCapacities(world);foreach(var tile in active)PresentPalette(world,tile);}
        public void Dispose(){foreach(var obj in tiles.Values)if(obj)UnityEngine.Object.Destroy(obj.GetComponent<MeshFilter>().sharedMesh);if(overview)UnityEngine.Object.Destroy(overview.GetComponent<MeshFilter>().sharedMesh);}
    }
}
