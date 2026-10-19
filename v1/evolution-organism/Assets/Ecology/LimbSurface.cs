using UnityEngine;
namespace Ecology
{
    // One deforming sleeve from an embedded socket, across the knee, into a shaped sole.
    // Reuses buffers; no per-frame mesh/GameObject allocation or per-segment sphere joins.
    public sealed class LimbSurface
    {
        const int Rings=25,Sides=12;
        public readonly Mesh mesh;
        public readonly Transform transform;
        public readonly Renderer renderer;
        readonly Appendage gene;readonly Genome genome;readonly int side;
        readonly Vector3[] vertices=new Vector3[Rings*(Sides+1)],normals=new Vector3[Rings*(Sides+1)];
        readonly Vector2[] uv=new Vector2[Rings*(Sides+1)];
        readonly Vector2[] sections=new Vector2[Sides+1];
        public LimbSurface(Transform parent,Appendage shape,Genome body,int side,Material material,MaterialPropertyBlock color)
        {
            gene=shape;genome=body;this.side=side;
            var go=new GameObject("Continuous inherited limb / "+shape.innovation+" / "+side);go.layer=9;go.transform.SetParent(parent,false);transform=go.transform;
            mesh=new Mesh{name="Genetic swept surface"};mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;var draw=go.AddComponent<MeshRenderer>();draw.sharedMaterial=material;draw.SetPropertyBlock(color);renderer=draw;
            var triangles=new int[(Rings-1)*Sides*6];int index=0;
            for(int r=0;r<Rings;r++)for(int s=0;s<=Sides;s++){
                uv[r*(Sides+1)+s]=new Vector2(s/(float)Sides,r/(float)(Rings-1));
                if(r==Rings-1||s==Sides)continue;int a=r*(Sides+1)+s,b=a+Sides+1;
                triangles[index++]=a;triangles[index++]=a+1;triangles[index++]=b;triangles[index++]=a+1;triangles[index++]=b+1;triangles[index++]=b;
            }
            for(int i=0;i<=Sides;i++)sections[i]=AppendageShape.Section(i*Mathf.PI*2/Sides,gene.sectionPower);
            mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=triangles;
        }
        static Vector3 Hermite(Vector3 a,Vector3 b,Vector3 da,Vector3 db,float t)
        {float t2=t*t,t3=t2*t;return (2*t3-3*t2+1)*a+(t3-2*t2+t)*da+(-2*t3+3*t2)*b+(t3-t2)*db;}
        Vector3 Curve(float t,Vector3 root,Vector3 hip,Vector3 knee,Vector3 ankle,Vector3 toe,Vector3 outward)
        {
            Vector3 p;
            if(t<.12f){float u=t/.12f;p=Hermite(root,hip,(hip-root)*1.1f,(knee-root)*.25f,u);}
            else if(t<.52f){float u=(t-.12f)/.4f;p=Hermite(hip,knee,(knee-root)*.65f,(ankle-hip)*.45f,u);}
            else if(t<.86f){float u=(t-.52f)/.34f;p=Hermite(knee,ankle,(ankle-hip)*.45f,(toe-knee)*.45f,u);}
            else{float u=(t-.86f)/.14f;p=Hermite(ankle,toe,(toe-knee)*.35f,(toe-ankle)*.6f,u);}
            return p+outward*(Mathf.Sin(t*Mathf.PI)*gene.curvature*gene.length*.3f);
        }
        public void Update(Vector3 hipWorld,Vector3 kneeWorld,Vector3 ankleWorld,Vector3 groundNormal)
        {
            var parent=transform.parent;Vector3 hip=parent.InverseTransformPoint(hipWorld),knee=parent.InverseTransformPoint(kneeWorld),ankle=parent.InverseTransformPoint(ankleWorld);
            Vector3 invBody=new Vector3(1/Mathf.Pow(genome.size*genome.width,2),1/Mathf.Pow(genome.size*genome.bodyDepth*1.15f,2),1/Mathf.Pow(genome.size*genome.length,2));
            Vector3 normal=parent.InverseTransformDirection(groundNormal).normalized;
            Vector3 outward=Vector3.right*side;
            // Socket starts beneath the body's ellipsoid surface; flared rings disappear inside the torso.
            Vector3 root=hip-outward*gene.thickness*1.8f;
            Vector3 forward=Vector3.ProjectOnPlane(Vector3.forward,normal).normalized;
            Vector3 toe=ankle+forward*gene.length*.32f*gene.footLength-normal*gene.thickness*.6f;
            for(int r=0;r<Rings;r++){
                float t=r/(float)(Rings-1);Vector3 center=Curve(t,root,hip,knee,ankle,toe,outward);
                Vector3 tangent=(Curve(Mathf.Min(1,t+.005f),root,hip,knee,ankle,toe,outward)-Curve(Mathf.Max(0,t-.005f),root,hip,knee,ankle,toe,outward)).normalized;
                Vector3 x=Vector3.ProjectOnPlane(Vector3.right,tangent).normalized;if(x.sqrMagnitude<.1f)x=Vector3.ProjectOnPlane(Vector3.forward,tangent).normalized;
                Vector3 y=Vector3.Cross(tangent,x).normalized;
                float radius=gene.thickness*AppendageShape.Profile(gene,Mathf.Min(1,t/.86f));
                float foot=Mathf.SmoothStep(0,1,(t-.80f)/.13f),end=Mathf.Clamp01((1-t)/.05f);
                float rx=Mathf.Lerp(radius*Mathf.Sqrt(gene.aspect),gene.thickness*1.6f*gene.footWidth,foot)*end;
                float ry=Mathf.Lerp(radius/Mathf.Sqrt(gene.aspect),gene.thickness*.72f,foot)*end;
                for(int s=0;s<=Sides;s++){
                    int i=r*(Sides+1)+s;var q=sections[s];vertices[i]=center+x*(q.x*rx)+y*(q.y*ry);
                }
            }
            for(int r=0;r<Rings;r++)for(int s=0;s<=Sides;s++){
                int i=r*(Sides+1)+s;
                Vector3 du=vertices[r*(Sides+1)+(s+1)%Sides]-vertices[r*(Sides+1)+(s+Sides-1)%Sides];
                Vector3 dv=vertices[Mathf.Min(Rings-1,r+1)*(Sides+1)+s]-vertices[Mathf.Max(0,r-1)*(Sides+1)+s];
                Vector3 n=Vector3.Cross(du,dv).normalized;
                if(r==Rings-1)n=(toe-ankle).normalized;
                float t=r/(float)(Rings-1);normals[i]=t>=.24f?n:Vector3.Lerp(BodyPlan.Expressed(genome)?BodyPlan.Normal(genome,vertices[i]):Vector3.Scale(vertices[i],invBody).normalized,n,Mathf.SmoothStep(0,1,t/.24f)).normalized;
            }
            mesh.vertices=vertices;mesh.normals=normals;mesh.RecalculateBounds();
        }
        public void Dispose(){if(mesh){if(Application.isPlaying)Object.Destroy(mesh);else Object.DestroyImmediate(mesh);}}
    }
}
