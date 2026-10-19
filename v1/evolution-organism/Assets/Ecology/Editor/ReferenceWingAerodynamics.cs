using System;
using UnityEngine;
namespace Ecology
{
    public static class ReferenceWingAerodynamics
    {
        static bool Finite(float x)=>!float.IsNaN(x) && !float.IsInfinity(x);
        static bool Finite(Vector3 v)=>Finite(v.x) && Finite(v.y) && Finite(v.z);
        // Generic quasi-steady polar, NOT CFD or an experimentally validated animal-wing polar.
        public static AeroLoad Evaluate(WingShape shape,Vector3 surfaceVelocity,Vector3 wind,Quaternion orientation,Vector3 pressurePoint,Vector3 center,float density=1.225f)
        {
            if(!Finite(shape.span) || !Finite(shape.rootChord) || !Finite(shape.tipChord) || !Finite(shape.sweepDegrees) || !Finite(shape.camber) || !Finite(shape.efficiency) || !Finite(shape.stallDegrees) || !Finite(density) || !Finite(surfaceVelocity) || !Finite(wind) || !Finite(pressurePoint) || !Finite(center) || shape.span<=0 || shape.rootChord<=0 || shape.tipChord<0 || density<0)throw new ArgumentException("Invalid wing geometry/density");
            float norm=orientation.x*orientation.x+orientation.y*orientation.y+orientation.z*orientation.z+orientation.w*orientation.w;
            if(!Finite(norm) || norm<.0001f)throw new ArgumentException("Invalid wing orientation");orientation=Quaternion.Normalize(orientation);
            Vector3 span=orientation*Vector3.right,relative=surfaceVelocity-wind;
            if(relative.magnitude>100)throw new ArgumentOutOfRangeException("Velocity exceeds the low-speed wing model");
            Vector3 flow=Vector3.ProjectOnPlane(relative,span);float speed=flow.magnitude;if(speed<.00001f)return default;
            Vector3 local=Quaternion.Inverse(orientation)*flow;
            float alpha=Mathf.Atan2(-local.y,local.z),alphaZero=-2*Mathf.Clamp(shape.camber,-.15f,.15f);
            float sweep=Mathf.Clamp(Mathf.Abs(shape.sweepDegrees),0,75)*Mathf.Deg2Rad;
            float ar=shape.AspectRatio,e=Mathf.Clamp(shape.efficiency,.3f,1),stall=Mathf.Clamp(shape.stallDegrees,8,25)*Mathf.Deg2Rad;
            float effective=Mathf.DeltaAngle(0,(alpha-alphaZero)*Mathf.Rad2Deg)*Mathf.Deg2Rad;
            if(Mathf.Abs(effective)>Mathf.PI*.5f)effective-=Mathf.Sign(effective)*Mathf.PI; // membrane reverse stroke
            float linearSlope=2*Mathf.PI*ar/(ar+2)*Mathf.Cos(sweep);
            float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(stall,stall+20*Mathf.Deg2Rad,Mathf.Abs(effective)));
            float cl=Mathf.Lerp(linearSlope*Mathf.Clamp(effective,-stall,stall),Mathf.Sin(2*effective),blend);
            float cd=.025f+.2f*shape.camber*shape.camber+cl*cl/(Mathf.PI*Mathf.Max(.05f,ar)*e)+blend*1.4f*Mathf.Sin(effective)*Mathf.Sin(effective);
            float q=.5f*density*speed*speed,area=shape.Area;
            Vector3 liftDirection=Vector3.Cross(flow.normalized,span).normalized;
            Vector3 force=liftDirection*(q*area*cl)-flow.normalized*(q*area*cd);
            return new AeroLoad{force=force,moment=Vector3.Cross(pressurePoint-center,force),lift=q*area*cl,drag=q*area*cd,angle=alpha,cl=cl,cd=cd};
        }
        // Implicit midpoint update of a local lift/drag velocity. Unlike explicit lift impulses,
        // this cannot create kinetic energy from a passive surface at a finite time step.
        public static Vector3 StableForce(Vector3 force,Vector3 relative,Vector3 span,float effectiveMass,float dt)
        {
            Vector3 flow=Vector3.ProjectOnPlane(relative,span);float speed=flow.magnitude;if(speed<.00001f)return Vector3.zero;
            float mass=Mathf.Max(.000001f,effectiveMass),drag=Mathf.Max(0,-Vector3.Dot(force,flow/speed)),lift=Vector3.Dot(force,Vector3.Cross(flow/speed,span));
            float a=drag/speed*dt/(2*mass),b=lift/speed*dt/(2*mass),den=(1+a)*(1+a)+b*b;
            return mass/dt*(flow*((1-a*a-b*b)/den-1)+Vector3.Cross(flow,span)*(2*b/den));
        }
        public static AeroLoad Apply(Rigidbody body,WingShape shape,Quaternion orientation,Vector3 pressurePoint,Vector3 wind,Vector3 flapPointVelocity,float density=1.225f)
        {
            var load=Evaluate(shape,body.GetPointVelocity(pressurePoint)+flapPointVelocity,wind,orientation,pressurePoint,body.worldCenterOfMass,density);
            body.AddForceAtPosition(load.force,pressurePoint);return load;
        }
    }
}
