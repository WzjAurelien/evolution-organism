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
        sealed class Palette {public VegetationTileView vegetation;public bool decorated;}
        readonly Dictionary<Vector2Int,Palette> palettes=new Dictionary<Vector2Int,Palette>();
        readonly GrassCover grassCover;float nearVegetationAt;
        TerrainGeometry geometry;int boundResources=-1;
        readonly HashSet<Vector2Int> centerTiles=new HashSet<Vector2Int>(),previousCenters=new HashSet<Vector2Int>();
        Vector2Int lastCamera;bool lastCameraDetail,planned;
        public int planningPasses,planningSkips;
        void Bind(WorldState world)
        {
            var next=TerrainGeometry.For(world);if(geometry!=null&&geometry.seed==next.seed&&geometry.version==next.version&&boundResources==world.resourceRevision)return;
            foreach(var obj in tiles.Values){obj.GetComponent<MeshCollider>().enabled=false;Release(obj.GetComponent<MeshFilter>().sharedMesh);Release(obj);}
            tiles.Clear();palettes.Clear();active.Clear();wanted.Clear();bodyWanted.Clear();queued.Clear();pending.Clear();decorations.Clear();remove.Clear();
            if(coarseMesh)Release(coarseMesh);coarseMesh=null;coarsePositions=null;geometry=next;boundResources=world.resourceRevision;planned=false;coarseDirty=true;
        }

        public int LoadedCount=>tiles.Count;
        public TerrainStream(Transform parent,Material[] mats,Action<Vector2Int,Transform> decoration)
        {
            root=parent;grassCover=new GrassCover();materials=new Material[mats.Length];
            for(int i=0;i<mats.Length;i++)if(mats[i]){materials[i]=new Material(mats[i]){name=mats[i].name+" / local grass cover"};if(materials[i].HasProperty("_GrazingSurface")){materials[i].SetFloat("_GrazingSurface",1);materials[i].SetTexture("_EcologyGrassCoverage",grassCover.texture);}}
            decorate=decoration;overview=new GameObject("Coarse world / visuals only");overview.transform.SetParent(root);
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
            tiles.Add(key,obj);var palette=new Palette();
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
                tile.GetComponent<MeshCollider>().enabled=false;Release(tile.GetComponent<MeshFilter>().sharedMesh);Release(tile);
                active.Remove(palettes[key]);palettes.Remove(key);tiles.Remove(key);coarseDirty=true;
            }
            grassCover.Refresh(world);
            // Near-camera grass must react promptly even when many distant tiles are loaded.
            if(lastCameraDetail&&Time.unscaledTime>=nearVegetationAt){
                nearVegetationAt=Time.unscaledTime+.15f;
                for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)if(palettes.TryGetValue(lastCamera+new Vector2Int(x,z),out var near))near.vegetation?.Present(world);
            }
            for(int i=0;i<2&&active.Count>0;i++){
                presentationCursor%=active.Count;var tile=active[presentationCursor++];tile.vegetation?.Present(world);
            }
            if(coarseDirty&&Time.realtimeSinceStartup>=coarseTimer){RebuildCoarseIndices();coarseTimer=Time.realtimeSinceStartup+.2f;}
        }
        public void PresentResources(WorldState world)=>grassCover.Refresh(world,true);
        static void Release(UnityEngine.Object obj){if(!obj)return;if(Application.isPlaying)UnityEngine.Object.Destroy(obj);else UnityEngine.Object.DestroyImmediate(obj);}
        public void Dispose(){foreach(var obj in tiles.Values)if(obj)Release(obj.GetComponent<MeshFilter>().sharedMesh);if(overview)Release(overview.GetComponent<MeshFilter>().sharedMesh);grassCover.Dispose();foreach(var material in materials)if(material){if(Application.isPlaying)Release(material);else UnityEngine.Object.DestroyImmediate(material);}}
    }
}
