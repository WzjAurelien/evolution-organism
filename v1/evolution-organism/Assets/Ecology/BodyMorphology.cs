using UnityEngine;
namespace Ecology
{
    public static class BodyMorphology
    {
        public static Vector3 Socket(Genome g,Appendage a,int side)
        {
            if(BodyPlan.Expressed(g)){
                float z=Mathf.Lerp(BodyPlan.Min(g),BodyPlan.Max(g),(a.along+1)*.5f);var shape=BodyPlan.Section(g,z);var scale=BodyPlan.Scale(g);
                float yy=a.height/(1.15f*g.bodyDepth),xx=Mathf.Sqrt(Mathf.Max(.04f,1-yy*yy));
                return new Vector3(side*scale.x*shape.x*xx*.9f,scale.y*shape.z+g.size*a.height*shape.y,z*scale.z);
            }
            float section=(1+g.taper*a.along)/Mathf.Sqrt(1+g.taper*g.taper/3);
            float y=a.height/(1.15f*g.bodyDepth*section);
            float x=g.size*g.width*section*Mathf.Sqrt(Mathf.Max(.04f,1-a.along*a.along-y*y));
            return new Vector3(side*x*.9f,g.size*a.height,a.along*g.size*g.length);
        }
        // Continuous, bilateral surface. Taper redistributes volume instead of adding random lumps.
        public static Mesh MeshFor(Mesh template,Genome g)
        {
            if(BodyPlan.Expressed(g))return BodyPlan.Surface(g);
            var mesh=Object.Instantiate(template);mesh.name="Inherited body surface";
            var vertices=mesh.vertices;
            float volumeCorrection=Mathf.Sqrt(1+g.taper*g.taper/3);
            for(int i=0;i<vertices.Length;i++){
                var p=vertices[i];float crossSection=(1+g.taper*p.z)/volumeCorrection;
                p.x*=crossSection;p.y*=crossSection;vertices[i]=p;
            }
            mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
    }
}
