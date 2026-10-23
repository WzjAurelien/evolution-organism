using System.Collections.Generic;
using UnityEngine;
namespace Ecology
{
    public sealed class VegetationTileView:MonoBehaviour
    {
        class Cell {public int index,start,count,seedStart,seedCount,rootStart,seedRootStart;public float[] growth;public float capacity,fraction=-1;public float seedCapacity,seedFraction=-1;public Transform fruit,canopy;public Vector3 canopyScale;public Mesh crown;}
        readonly List<Cell> cells=new List<Cell>();
        Mesh grassMesh,fruitMesh;Vector3[] vertices,rest,roots;
        static float Noise(int index,int salt)=>Mathf.Repeat(Mathf.Sin(index*12.9898f+salt*78.233f)*43758.5453f,1);
        public void Build(Vector2Int tile,WorldState world,Material grass,Material bark,Material foliage)
        {
            var positions=new List<Vector3>();var basePoints=new List<Vector3>();var triangles=new List<int>();var shades=new List<Color>();
            for(int z=0;z<4;z++)for(int x=0;x<4;x++){
                Vector2 center=new Vector2(tile.x*32+x*8+4,tile.y*32+z*8+4);int index=VegetationField.Index(center);
                if(index<0)continue;var patch=ResourcePatch.At(index,world);if(patch.grass+patch.leaves+patch.seeds<=0)continue;
                var cell=new Cell{index=index,start=positions.Count,rootStart=basePoints.Count,capacity=patch.grass,seedCapacity=patch.seeds,growth=new float[LocalGrass.Count]};for(int j=0;j<cell.growth.Length;j++)cell.growth[j]=-1;
                for(int tuft=0;tuft<(patch.grass>0?LocalGrass.Count:0);tuft++){
                    for(int blade=0;blade<3;blade++){
                        float scatter=blade*Mathf.PI*2/3+Noise(index,tuft+17)*6.28f;
                        var p=LocalGrass.Center(index,tuft)+new Vector2(Mathf.Cos(scatter),Mathf.Sin(scatter))*(.4f+Noise(index,tuft*7+blade)*.28f);
                        var foot=new Vector3(p.x,TerrainGeometry.For(world).Height(p)+.025f,p.y);float height=.18f+Noise(index,tuft*3+blade+2)*.14f;
                        basePoints.Add(foot);
                        float angle=Noise(index,tuft+23)*6.28f+blade*2.1f;Vector3 side=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*.09f;
                        int n=positions.Count;positions.Add(foot-side);positions.Add(foot+side);positions.Add(foot+Vector3.up*height+side*.9f);
                        for(int i=0;i<3;i++)shades.Add((i==2?new Color(.55f,.64f,.28f):new Color(.22f,.39f,.16f)).linear);
                        triangles.Add(n);triangles.Add(n+1);triangles.Add(n+2);
                    }
                }
                cell.count=positions.Count-cell.start;cell.seedStart=positions.Count;cell.seedRootStart=basePoints.Count;
                if(patch.seeds>0)for(int pod=0;pod<5;pod++){
                    Vector2 at=center+new Vector2(Noise(index,pod+301)-.5f,Noise(index,pod+499)-.5f)*1.7f;Vector3 foot=new Vector3(at.x,TerrainGeometry.For(world).Height(at)+.03f,at.y);
                    basePoints.Add(foot);
                    for(int face=0;face<4;face++){float a=face*Mathf.PI*.5f,b=(face+1)*Mathf.PI*.5f;int n=positions.Count;positions.Add(foot+new Vector3(Mathf.Cos(a)*.13f,0,Mathf.Sin(a)*.13f));positions.Add(foot+new Vector3(Mathf.Cos(b)*.13f,0,Mathf.Sin(b)*.13f));positions.Add(foot+Vector3.up*.22f);for(int j=0;j<3;j++)shades.Add(new Color(.65f,.4f,.13f).linear);triangles.Add(n);triangles.Add(n+2);triangles.Add(n+1);}
                }cell.seedCount=positions.Count-cell.seedStart;
                if(patch.leaves>0){
                    var p=VegetationField.TreePoint(index,world.seed);float h=TerrainGeometry.For(world).Height(p),leafHeight=VegetationField.LeafHeight(index,world);
                    var tree=new GameObject("Edible tree / cell "+index).transform;tree.SetParent(transform);tree.position=new Vector3(p.x,h,p.y);
                    Primitive("Trunk",PrimitiveType.Cylinder,tree,new Vector3(0,(leafHeight+.3f)/2,0),new Vector3(.17f,(leafHeight+.3f)/2,.17f),bark);
                    var crown=new GameObject("Resource canopy");crown.transform.SetParent(tree,false);crown.transform.localPosition=new Vector3(0,leafHeight+.55f,0);
                    cell.crown=Crown(index);cell.crown.UploadMeshData(true);crown.AddComponent<MeshFilter>().sharedMesh=cell.crown;crown.AddComponent<MeshRenderer>().sharedMaterial=foliage;
                    cell.canopy=crown.transform;cell.canopyScale=Vector3.one;
                    if(patch.fruit>0){var fruit=new GameObject("Ripe fruit supply");fruit.transform.SetParent(tree,false);fruit.transform.localPosition=Vector3.up*VegetationField.FruitHeight(index,world);if(!fruitMesh){fruitMesh=FruitMesh();fruitMesh.UploadMeshData(true);}fruit.AddComponent<MeshFilter>().sharedMesh=fruitMesh;fruit.AddComponent<MeshRenderer>().sharedMaterial=foliage;cell.fruit=fruit.transform;}
                }
                cells.Add(cell);
            }
            rest=positions.ToArray();vertices=(Vector3[])rest.Clone();roots=basePoints.ToArray();
            grassMesh=new Mesh{name="Batched edible meadow"};grassMesh.vertices=vertices;grassMesh.SetColors(shades);grassMesh.SetTriangles(triangles,0);grassMesh.RecalculateNormals();
            var field=new GameObject("Resource grass");field.transform.SetParent(transform,false);field.AddComponent<MeshFilter>().sharedMesh=grassMesh;
            var renderer=field.AddComponent<MeshRenderer>();renderer.sharedMaterial=grass;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            Present(world);
        }
        static Mesh FruitMesh()
        {
            var v=new List<Vector3>();var t=new List<int>();var colors=new List<Color>();
            for(int i=0;i<3;i++){Vector3 center=new Vector3((i-1)*.2f,(i%2)*.1f,0);int first=v.Count;foreach(var p in new[]{Vector3.up,Vector3.right,Vector3.forward,Vector3.left,Vector3.back,Vector3.down}){v.Add(center+p*.14f);colors.Add(new Color(1,.43f,.08f).linear);}for(int j=0;j<4;j++){t.Add(first);t.Add(first+1+j);t.Add(first+1+(j+1)%4);t.Add(first+5);t.Add(first+1+(j+1)%4);t.Add(first+1+j);}}
            var m=new Mesh{name="Ripe fruit cluster",vertices=v.ToArray(),colors=colors.ToArray()};m.SetTriangles(t,0);m.RecalculateNormals();return m;
        }
        static Mesh Crown(int seed)
        {
            const int rings=12,slices=24;var vertices=new Vector3[(rings+1)*(slices+1)];var normals=new Vector3[vertices.Length];var colors=new Color[vertices.Length];var tris=new List<int>();
            for(int y=0;y<=rings;y++)for(int x=0;x<=slices;x++){
                float a=y*Mathf.PI/rings,b=x*Mathf.PI*2/slices,r=Mathf.Sin(a);float lobes=1+.12f*Mathf.Sin(b*3+seed)+.08f*Mathf.Cos(a*4);
                int i=y*(slices+1)+x;vertices[i]=new Vector3(Mathf.Cos(b)*r*lobes,Mathf.Cos(a)*.55f,Mathf.Sin(b)*r*lobes);
                colors[i]=Color.Lerp(new Color(.17f,.30f,.16f),new Color(.44f,.56f,.24f),(Mathf.Cos(a)+1)*.5f).linear;
                normals[i]=new Vector3(Mathf.Cos(b)*r,Mathf.Cos(a)/.55f,Mathf.Sin(b)*r).normalized;
                if(y<rings&&x<slices){int j=i+slices+1;tris.Add(i);tris.Add(i+1);tris.Add(j);tris.Add(i+1);tris.Add(j+1);tris.Add(j);}
            }
            var mesh=new Mesh{name="Lobed resource canopy",vertices=vertices,colors=colors,normals=normals};mesh.SetTriangles(tris,0);return mesh;
        }
        GameObject Primitive(string name,PrimitiveType shape,Transform parent,Vector3 position,Vector3 scale,Material material)
        {
            var obj=GameObject.CreatePrimitive(shape);obj.name=name;obj.transform.SetParent(parent,false);obj.transform.localPosition=position;obj.transform.localScale=scale;
            var collider=obj.GetComponent<Collider>();collider.enabled=false;if(Application.isPlaying)Destroy(collider);else DestroyImmediate(collider);obj.GetComponent<Renderer>().sharedMaterial=material;return obj;
        }
        public void Present(WorldState world)
        {
            bool changed=false;
            foreach(var cell in cells){
                double recovery=cell.capacity>0?GrassAppearance.Recovery(world,cell.index,ResourcePatch.At(cell.index,world).grassTime):1;
                if(cell.capacity>0)for(int tuft=0;tuft<LocalGrass.Count;tuft++){
                    float fraction=GrassAppearance.Fraction(LocalGrass.Stock(world,cell.index,tuft),cell.capacity/LocalGrass.Count,recovery);
                    if(Mathf.Abs(fraction-cell.growth[tuft])<.015f)continue;
                    cell.growth[tuft]=fraction;changed=true;
                    for(int blade=0;blade<3;blade++){
                        float growth=GrassAppearance.Shoot(fraction,cell.index,tuft,blade);var root=roots[cell.rootStart+tuft*3+blade];
                        for(int j=0;j<3;j++){int v=cell.start+tuft*9+blade*3+j;vertices[v]=root+(rest[v]-root)*growth;}
                    }
                }
                float seedFraction=cell.seedCapacity>0?Mathf.Clamp01((float)(world.seeds[cell.index]/cell.seedCapacity)):0;
                if(Mathf.Abs(seedFraction-cell.seedFraction)>.01f||seedFraction==0&&cell.seedFraction!=0){cell.seedFraction=seedFraction;changed=true;float growth=Mathf.Pow(seedFraction,1f/3);for(int j=0;j<cell.seedCount;j++){int v=cell.seedStart+j;var root=roots[cell.seedRootStart+j/12];vertices[v]=root+(rest[v]-root)*growth;}}
                if(cell.fruit){float cap=ResourcePatch.At(cell.index,world).fruit;float amount=(float)world.fruits[cell.index];cell.fruit.gameObject.SetActive(amount>=.05f);cell.fruit.localScale=Vector3.one*Mathf.Pow(Mathf.Clamp01(amount/Mathf.Max(.01f,cap)),1f/3);}
                if(cell.canopy){float amount=(float)world.leaves[cell.index];cell.canopy.gameObject.SetActive(amount>.01f);
                    float radius=Mathf.Pow(Mathf.Clamp01(amount/Mathf.Max(.01f,ResourcePatch.At(cell.index,world).leaves)),1f/3);cell.canopy.localScale=new Vector3(radius,1,radius);}
            }
            if(changed){grassMesh.vertices=vertices;grassMesh.RecalculateBounds();}
        }
        static void Release(Mesh mesh){if(!mesh)return;if(Application.isPlaying)Destroy(mesh);else DestroyImmediate(mesh);}
        void OnDestroy(){Release(grassMesh);Release(fruitMesh);foreach(var cell in cells)Release(cell.crown);}
    }
}
