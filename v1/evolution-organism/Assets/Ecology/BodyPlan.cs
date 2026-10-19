using System;
using System.Collections.Generic;
using UnityEngine;
namespace Ecology
{
    // An inherited axial profile. Sections describe tissue, never named head/torso prefabs.
    public static class BodyPlan
    {
        public sealed class Measurement {public float volume=1,strength=1;public Bounds bounds;public Vector3 center;}
        public static bool Expressed(Genome g)=>g.sections!=null&&g.sections.Count>=3;
        public static float Flatten(float y)=>y<-.45f?-.45f+(y+.45f)*.32f:y;
        public static void Neutral(Genome g)
        {
            g.sections=new List<BodySection>();
            foreach(float z in new[]{-1f,-.65f,0,.65f,1}){
                float radius=Mathf.Sqrt(Mathf.Max(0,1-z*z));g.sections.Add(new BodySection{position=z,radiusX=radius,radiusY=radius});
            }
            Invalidate(g);
        }
        public static void Invalidate(Genome g){g.bodyKey=0;g.bodyMeasurement=null;g.developedPositions=null;}
        static void Develop(Genome g)
        {
            if(!Expressed(g))return;int key=Key(g);if(g.developedPositions!=null&&g.developmentKey==key)return;
            int n=g.sections.Count;var gaps=new float[n-1];float sum=0;
            float radialScale=Mathf.Sqrt(g.width*1.15f*g.bodyDepth)/Mathf.Max(.1f,g.length);
            for(int i=0;i<n-1;i++){
                var a=g.sections[i];var b=g.sections[i+1];float ra=Mathf.Sqrt(a.radiusX*a.radiusY),rb=Mathf.Sqrt(b.radiusX*b.radiusY);
                gaps[i]=Mathf.Max(b.position-a.position,.35f*(ra+rb)*radialScale);sum+=gaps[i];
            }
            // Bounded developmental span; no preselected organ type or limb count.
            float budget=Mathf.Min(1,8/Mathf.Max(.01f,sum)),center=(g.sections[0].position+g.sections[n-1].position)*.5f;
            g.developedPositions=new float[n];g.developedPositions[0]=center-sum*budget*.5f;
            for(int i=1;i<n;i++)g.developedPositions[i]=g.developedPositions[i-1]+gaps[i-1]*budget;
            g.developmentKey=key;
        }
        public static Vector3 Section(Genome g,float z)
        {
            if(!Expressed(g)){float r=Mathf.Sqrt(Mathf.Max(0,1-z*z));float taper=(1+g.taper*z)/Mathf.Sqrt(1+g.taper*g.taper/3);return new Vector3(r*taper,r*taper,0);}
            Develop(g);var sections=g.sections;var positions=g.developedPositions;int i=0;while(i<sections.Count-2&&z>positions[i+1])i++;
            var a=sections[i];var b=sections[i+1];float t=Mathf.Clamp01((z-positions[i])/Mathf.Max(.01f,positions[i+1]-positions[i]));
            // Interpolate section area. Nonzero end slopes in squared radius give
            // rounded caps instead of needle tips; interior joins remain smooth.
            float smooth=t*t*(3-2*t),blend=smooth;
            if(a.radiusX==0&&a.radiusY==0)blend=2*t-t*t;
            else if(b.radiusX==0&&b.radiusY==0)blend=t*t;
            float normalZ=(z-(positions[0]+positions[positions.Length-1])*.5f)/Mathf.Max(.1f,(positions[positions.Length-1]-positions[0])*.5f);float axialTaper=Mathf.Max(.2f,(1+g.taper*normalZ)/Mathf.Sqrt(1+g.taper*g.taper/3));
            return new Vector3(Mathf.Sqrt(Mathf.Max(0,Mathf.Lerp(a.radiusX*a.radiusX,b.radiusX*b.radiusX,blend)))*axialTaper,Mathf.Sqrt(Mathf.Max(0,Mathf.Lerp(a.radiusY*a.radiusY,b.radiusY*b.radiusY,blend)))*axialTaper,Mathf.Lerp(a.offsetY,b.offsetY,smooth));
        }
        public static float Min(Genome g){if(!Expressed(g))return -1;Develop(g);return g.developedPositions[0];}
        public static float Max(Genome g){if(!Expressed(g))return 1;Develop(g);return g.developedPositions[g.developedPositions.Length-1];}
        static int Key(Genome g)
        {
            unchecked{int key=g.size.GetHashCode()*31+g.width.GetHashCode();key=key*31+g.bodyDepth.GetHashCode();key=key*31+g.length.GetHashCode();key=key*31+g.taper.GetHashCode();
                if(g.sections!=null)foreach(var s in g.sections){key=key*31+s.position.GetHashCode();key=key*31+s.radiusX.GetHashCode();key=key*31+s.radiusY.GetHashCode();key=key*31+s.offsetY.GetHashCode();}return key;}
        }
        public static Measurement Measure(Genome g)
        {
            int key=Key(g);if(g.bodyMeasurement!=null&&key==g.bodyKey)return g.bodyMeasurement;
            var result=new Measurement();Vector3 scale=Scale(g);
            if(!Expressed(g))result.bounds=new Bounds(Vector3.zero,new Vector3(g.size*g.width*1.6f,g.size*g.bodyDepth*1.5f,g.size*g.length*1.6f));
            else{
                float sum=0,y=0,z=0,min=Min(g),max=Max(g),dz=(max-min)/64,weak=2;
                Vector3 lo=new Vector3(float.PositiveInfinity,float.PositiveInfinity,min*scale.z),hi=new Vector3(float.NegativeInfinity,float.NegativeInfinity,max*scale.z);
                for(int i=0;i<64;i++){
                    float at=min+(i+.5f)*dz;var s=Section(g,at);float area=s.x*s.y*dz;sum+=area;y+=area*s.z;z+=area*at;
                    lo.x=Mathf.Min(lo.x,-s.x*scale.x);hi.x=Mathf.Max(hi.x,s.x*scale.x);lo.y=Mathf.Min(lo.y,(s.z-.66f*s.y)*scale.y);hi.y=Mathf.Max(hi.y,(s.z+s.y)*scale.y);
                    if(i>10&&i<53)weak=Mathf.Min(weak,s.x*s.y);
                }
                result.volume=Mathf.Max(.12f,sum/(4f/3));result.center=new Vector3(0,y/Mathf.Max(.001f,sum)*scale.y,z/Mathf.Max(.001f,sum)*scale.z);
                result.strength=Mathf.Clamp(weak/.65f,.2f,1.25f);result.bounds.SetMinMax(lo,hi);
            }
            g.bodyKey=key;g.bodyMeasurement=result;return result;
        }
        public static Vector3 Scale(Genome g)=>new Vector3(g.size*g.width,g.size*1.15f*g.bodyDepth,g.size*g.length);
        public static float BellyDepth(Genome g)=>Expressed(g)?-Measure(g).bounds.min.y:g.size*.75f*g.bodyDepth;
        public static void Validate(Genome g)
        {
            if(!Expressed(g))return;
            if(g.sections.Count>12)throw new Exception("Body section budget exceeded");
            float previous=-3;for(int i=0;i<g.sections.Count;i++){
                var s=g.sections[i];if(!float.IsFinite(s.position)||!float.IsFinite(s.radiusX)||!float.IsFinite(s.radiusY)||!float.IsFinite(s.offsetY)||s.position<=previous||s.radiusX<0||s.radiusY<0||s.radiusX>1.85f||s.radiusY>1.85f||Mathf.Abs(s.offsetY)>.5f)throw new Exception("Invalid axial profile");previous=s.position;
            }
        }
        public static Vector3 Normal(Genome g,Vector3 point)
        {
            var scale=Scale(g);var p=new Vector3(point.x/scale.x,point.y/scale.y,point.z/scale.z);var s=Section(g,p.z);
            float ry=Mathf.Max(.04f,s.y),rx=Mathf.Max(.04f,s.x),yy=(p.y-s.z)/ry,dy=1;
            if(yy<-.45f){yy=-.45f+(yy+.45f)/.32f;dy=1/.32f;}
            float Field(float z){var at=Section(g,z);float y=(p.y-at.z)/Mathf.Max(.04f,at.y);if(y<-.45f)y=-.45f+(y+.45f)/.32f;return p.x*p.x/Mathf.Max(.0016f,at.x*at.x)+y*y;}
            return new Vector3(p.x/(rx*rx*scale.x),yy*dy/(ry*scale.y),(Field(p.z+.005f)-Field(p.z-.005f))/(.02f*scale.z)).normalized;
        }
        public static Mesh Surface(Genome g)
        {
            const int rings=65,sides=32;var vertices=new Vector3[rings*(sides+1)];var uv=new Vector2[vertices.Length];var triangles=new List<int>();
            for(int r=0;r<rings;r++){
                float t=r/(float)(rings-1),z=Mathf.Lerp(Min(g),Max(g),t);var section=Section(g,z);
                for(int j=0;j<=sides;j++){
                    float a=j*Mathf.PI*2/sides;int index=r*(sides+1)+j;
                    vertices[index]=new Vector3(Mathf.Cos(a)*section.x,section.z+Flatten(Mathf.Sin(a))*section.y,z);uv[index]=new Vector2(j/(float)sides,t);
                    if(r==rings-1||j==sides)continue;int next=index+sides+1;triangles.Add(index);triangles.Add(index+1);triangles.Add(next);triangles.Add(index+1);triangles.Add(next+1);triangles.Add(next);
                }
            }
            var mesh=new Mesh{name="Inherited axial surface",vertices=vertices,uv=uv};mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();
            var normals=mesh.normals;for(int j=0;j<=sides;j++){normals[j]=Vector3.back;normals[(rings-1)*(sides+1)+j]=Vector3.forward;}for(int r=0;r<rings;r++){int first=r*(sides+1),last=first+sides;Vector3 n=(normals[first]+normals[last]).normalized;normals[first]=normals[last]=n;}mesh.normals=normals;mesh.RecalculateBounds();return mesh;
        }
    }
}
