using System;
using System.Collections.Generic;
using UnityEngine;
namespace Ecology
{
    public struct LegContact
    {
        public Vector3 point,normal,hip,knee;
        public float friction,maxNormal,maxHipTorque,maxKneeTorque;
    }
    public sealed class ContactSolution
    {
        public Vector3[] forces;public Vector3 force,moment;public float residual;
    }
    public sealed class ContactWorkspace
    {
        internal Vector3[] arms,normals,hips,knees;
        public readonly ContactSolution result=new ContactSolution();public int bufferGrowths;
        public ContactWorkspace(int capacity=24){Ensure(capacity);}
        internal void Ensure(int n){if(result.forces!=null&&result.forces.Length>=n)return;bufferGrowths++;result.forces=new Vector3[n];arms=new Vector3[n];normals=new Vector3[n];hips=new Vector3[n];knees=new Vector3[n];}
    }
    public static class ContactWrenchSolver
    {
        // Same projected iterations and arithmetic order, with caller-owned scratch storage.
        public static ContactSolution Solve(IReadOnlyList<LegContact> contacts,Vector3 center,Vector3 targetForce,Vector3 targetMoment,float momentScale,int iterations=100)
            =>SolveInto(new ContactWorkspace(contacts.Count),contacts,center,targetForce,targetMoment,momentScale,iterations);
        public static ContactSolution SolveInto(ContactWorkspace work,IReadOnlyList<LegContact> contacts,Vector3 center,Vector3 targetForce,Vector3 targetMoment,float momentScale,int iterations=100)
        {
            int n=contacts.Count;work.Ensure(n);var result=work.result;result.force=result.moment=Vector3.zero;result.residual=0;
            if(n==0){result.residual=targetForce.magnitude+targetMoment.magnitude;return result;}
            float scale2=Mathf.Max(.01f,momentScale*momentScale),bound=0;
            for(int i=0;i<n;i++){var c=contacts[i];work.arms[i]=c.point-center;work.normals[i]=c.normal.normalized;work.hips[i]=c.point-c.hip;work.knees[i]=c.point-c.knee;bound+=1+work.arms[i].sqrMagnitude/scale2;}
            float gain=.8f/Mathf.Max(1,bound);
            for(int i=0;i<n;i++)result.forces[i]=Prepared(contacts[i],targetForce/n,work.normals[i],work.hips[i],work.knees[i]);
            for(int it=0;it<iterations;it++){
                Vector3 force=Vector3.zero,moment=Vector3.zero;
                for(int i=0;i<n;i++){force+=result.forces[i];moment+=Vector3.Cross(work.arms[i],result.forces[i]);}
                Vector3 ef=targetForce-force,em=(targetMoment-moment)/scale2;
                for(int i=0;i<n;i++)result.forces[i]=Prepared(contacts[i],result.forces[i]+gain*(ef+Vector3.Cross(em,work.arms[i])),work.normals[i],work.hips[i],work.knees[i]);
            }
            for(int i=0;i<n;i++){result.force+=result.forces[i];result.moment+=Vector3.Cross(work.arms[i],result.forces[i]);}
            result.residual=(result.force-targetForce).magnitude+(result.moment-targetMoment).magnitude/Mathf.Sqrt(scale2);return result;
        }
        public static Vector3 Project(LegContact c,Vector3 force)=>Prepared(c,force,c.normal.normalized,c.point-c.hip,c.point-c.knee);
        static Vector3 Prepared(LegContact c,Vector3 force,Vector3 normal,Vector3 hipArm,Vector3 kneeArm)
        {
            float dot=Vector3.Dot(force,normal),fn=Mathf.Clamp(dot,0,Mathf.Max(0,c.maxNormal));
            Vector3 tangent=Vector3.ClampMagnitude(force-normal*dot,Mathf.Max(0,c.friction)*fn),f=normal*fn+tangent;
            float hip=Vector3.Cross(hipArm,f).magnitude,knee=Vector3.Cross(kneeArm,f).magnitude;
            float ratio=1;if(hip>c.maxHipTorque)ratio=Mathf.Min(ratio,c.maxHipTorque/Mathf.Max(.0001f,hip));if(knee>c.maxKneeTorque)ratio=Mathf.Min(ratio,c.maxKneeTorque/Mathf.Max(.0001f,knee));return f*Mathf.Clamp01(ratio);
        }
    }
    [Serializable] public struct WingShape
    {
        public float span,rootChord,tipChord,sweepDegrees,camber,efficiency,stallDegrees;
        public float Area=>span*(rootChord+tipChord)*.5f;
        public float AspectRatio=>span*span/Mathf.Max(.00001f,Area);
        public Vector3 PressureCenter{
            get {float sum=Mathf.Max(.00001f,rootChord+tipChord);float x=span*(rootChord+2*tipChord)/(3*sum);
                float chord=2*(rootChord*rootChord+rootChord*tipChord+tipChord*tipChord)/(3*sum);
                return new Vector3(x,0,-x*Mathf.Tan(Mathf.Clamp(sweepDegrees,-75,75)*Mathf.Deg2Rad)-chord*.25f);}
        }
    }
    public struct AeroLoad {public Vector3 force,moment;public float lift,drag,angle,cl,cd;}
    // Validated immutable geometry. Rebuild with the physical body whenever its genome develops.
    public readonly struct WingPolar
    {
        internal readonly bool valid;
        public readonly WingShape shape;
        internal WingPolar(WingShape s)
        {
            shape=s;valid=true;
        }
    }
    public static class WingAerodynamics
    {
        static bool Finite(float x)=>!float.IsNaN(x) && !float.IsInfinity(x);
        static bool Finite(Vector3 v)=>Finite(v.x) && Finite(v.y) && Finite(v.z);
        // Generic quasi-steady polar, NOT CFD or an experimentally validated animal-wing polar.
        public static AeroLoad Evaluate(WingShape shape,Vector3 surfaceVelocity,Vector3 wind,Quaternion orientation,Vector3 pressurePoint,Vector3 center,float density=1.225f)
        {
            return EvaluatePrepared(Prepare(shape),surfaceVelocity,wind,orientation,pressurePoint,center,density);
        }
        public static WingPolar Prepare(WingShape shape)
        {
            if(!Finite(shape.span)||!Finite(shape.rootChord)||!Finite(shape.tipChord)||!Finite(shape.sweepDegrees)||!Finite(shape.camber)||!Finite(shape.efficiency)||!Finite(shape.stallDegrees)||shape.span<=0||shape.rootChord<=0||shape.tipChord<0)throw new ArgumentException("Invalid wing geometry/density");
            return new WingPolar(shape);
        }
        public static AeroLoad EvaluatePrepared(WingPolar polar,Vector3 surfaceVelocity,Vector3 wind,Quaternion orientation,Vector3 pressurePoint,Vector3 center,float density=1.225f)
        {
            if(!polar.valid||!Finite(density)||!Finite(surfaceVelocity)||!Finite(wind)||!Finite(pressurePoint)||!Finite(center)||density<0)throw new ArgumentException("Invalid wing geometry/density");
            var shape=polar.shape;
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
        // Command the same effective angle on both flow directions, including the camber zero-lift offset.
        public static float FlappingIncidence(WingPolar polar,float effectiveDegrees,bool reverse,float reverseLoad=1)
            =>(reverse?180-effectiveDegrees*reverseLoad:effectiveDegrees)-2*polar.shape.camber*Mathf.Rad2Deg;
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
