using System;
using System.Collections.Generic;
using UnityEngine;
namespace Ecology.Editor {
    internal static class ReferenceWrenchSolver
    {
        // Projected least-squares wrench allocation. Approximate solver; residual is always reported.
        public static ContactSolution Solve(IReadOnlyList<LegContact> contacts,Vector3 center,Vector3 targetForce,Vector3 targetMoment,float momentScale,int iterations=100)
        {
            int n=contacts.Count;var result=new ContactSolution{forces=new Vector3[n]};if(n==0){result.residual=targetForce.magnitude+targetMoment.magnitude;return result;}
            float scale2=Mathf.Max(.01f,momentScale*momentScale),bound=0;
            for(int i=0;i<n;i++)bound+=1+(contacts[i].point-center).sqrMagnitude/scale2;
            float gain=.8f/Mathf.Max(1,bound);
            for(int i=0;i<n;i++)result.forces[i]=Project(contacts[i],targetForce/n);
            for(int it=0;it<iterations;it++){
                Vector3 force=Vector3.zero,moment=Vector3.zero;
                for(int i=0;i<n;i++){force+=result.forces[i];moment+=Vector3.Cross(contacts[i].point-center,result.forces[i]);}
                Vector3 ef=targetForce-force,em=(targetMoment-moment)/scale2;
                for(int i=0;i<n;i++)result.forces[i]=Project(contacts[i],result.forces[i]+gain*(ef+Vector3.Cross(em,contacts[i].point-center)));
            }
            for(int i=0;i<n;i++){result.force+=result.forces[i];result.moment+=Vector3.Cross(contacts[i].point-center,result.forces[i]);}
            result.residual=(result.force-targetForce).magnitude+(result.moment-targetMoment).magnitude/Mathf.Sqrt(scale2);return result;
        }
        public static Vector3 Project(LegContact c,Vector3 force)
        {
            Vector3 normal=c.normal.normalized;float fn=Mathf.Clamp(Vector3.Dot(force,normal),0,Mathf.Max(0,c.maxNormal));
            Vector3 tangent=Vector3.ClampMagnitude(force-normal*Vector3.Dot(force,normal),Mathf.Max(0,c.friction)*fn);
            Vector3 f=normal*fn+tangent;
            float hip=Vector3.Cross(c.point-c.hip,f).magnitude,knee=Vector3.Cross(c.point-c.knee,f).magnitude;
            float ratio=1;if(hip>c.maxHipTorque)ratio=Mathf.Min(ratio,c.maxHipTorque/Mathf.Max(.0001f,hip));if(knee>c.maxKneeTorque)ratio=Mathf.Min(ratio,c.maxKneeTorque/Mathf.Max(.0001f,knee));
            return f*Mathf.Clamp01(ratio);
        }
    }
}
