using System.Collections.Generic;
using UnityEngine;
namespace Ecology
{
    // Reduced-order articulated wings. Air loads are external; motors cannot apply an air thruster.
    public sealed class FlightRig
    {
        sealed class Wing {public WingGene gene;public WingJointState joint;public int side;public Vector3 socket;public float inertia,trim,motorWeight,amplitudeScale;public Transform view;public Mesh mesh;public WingPolar polar;public Vector3 axis,controlArm,pressureCenter;public Quaternion dihedral;public float pitchInertia,strength;public readonly Vector3[] strips=new Vector3[4];public readonly float[] fractions=new float[4];}
        public float attitudeGain=64,rateGain=8;
        public System.Func<Vector2,float> GroundHeight=Simulation.Height;
        Vector3 filteredUp=Vector3.up,filteredOmega,trimIntegral;float heightIntegral;
        float controlXX,controlZZ,controlXZ;
        readonly Rigidbody body;readonly float capacity,muscleAreaBase;readonly List<Wing> wings=new List<Wing>();
        public const float EnergyPerJoule=.004f; // includes 25% motor efficiency, in the demo's energy units
        public FlightRig(Rigidbody root,Creature c,Material material,MaterialPropertyBlock color)
        {
            body=root;filteredUp=root.rotation*Vector3.up;filteredOmega=root.angularVelocity;heightIntegral=c.flightHeightIntegral;trimIntegral=c.flightTrimIntegral;capacity=Simulation.CapacityForGenome(c.genome);muscleAreaBase=c.genome.muscle*c.genome.metabolism*c.genome.width*c.genome.density*BodyPlan.Measure(c.genome).strength*Mathf.Pow(c.genome.size/.42f,2);float mass=body.mass;Vector3 center=body.centerOfMass*mass,inertia=body.inertiaTensor;
            foreach(var gene in c.genome.wings)for(int k=0;k<(gene.paired?2:1);k++){
                int side=gene.paired?(k==0?-1:1):gene.side;var socket=gene.Socket(c.genome);socket.x*=side;
                var state=c.wingJoints.Find(x=>x.innovation==gene.innovation&&x.side==side);
                if(state==null){state=new WingJointState{innovation=gene.innovation,side=side,stroke=0,pitch=gene.incidence*Mathf.Deg2Rad,phase=gene.phase};c.wingJoints.Add(state);}
                var wing=new Wing{gene=gene,joint=state,trim=state.trim,side=side,socket=socket,inertia=Mathf.Max(.00003f,gene.Mass*gene.span*gene.span/3)};
                wing.polar=WingAerodynamics.Prepare(gene.Shape);wing.axis=new Vector3(0,Mathf.Sin(gene.strokePlane*Mathf.Deg2Rad),Mathf.Cos(gene.strokePlane*Mathf.Deg2Rad));wing.dihedral=Quaternion.AngleAxis(side*gene.dihedral,Vector3.forward);
                wing.pitchInertia=Mathf.Max(.00001f,gene.Mass*gene.rootChord*gene.rootChord/12);wing.strength=150*gene.stiffness*gene.rootChord*gene.rootChord*Mathf.Pow(gene.membrane/.00008f,.4f);
                for(int element=0;element<4;element++){float t=(element+.5f)/4,chord=Mathf.Lerp(gene.rootChord,gene.rootChord*gene.tipRatio,t),r=t*gene.span;wing.strips[element]=new Vector3(side*r,0,-r*Mathf.Tan(gene.sweep*Mathf.Deg2Rad)-chord*.25f+gene.rootChord*.25f);wing.fractions[element]=(gene.span*.25f*chord)/wing.polar.shape.Area;}
                var go=new GameObject("Wing "+gene.innovation+" / "+side);go.layer=9;go.transform.SetParent(root.transform,false);go.transform.localPosition=socket;
                wing.mesh=WingSurface.Build(gene,side);wing.mesh.UploadMeshData(true);wing.view=go.transform;go.AddComponent<MeshFilter>().sharedMesh=wing.mesh;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.SetPropertyBlock(color);
                Vector3 local=socket+new Vector3(side*gene.Shape.PressureCenter.x,0,gene.Shape.PressureCenter.z+gene.rootChord*.25f);mass+=gene.Mass;center+=local*gene.Mass;
                inertia+=gene.Mass*new Vector3(local.y*local.y+local.z*local.z,local.x*local.x+local.z*local.z+gene.span*gene.span/12,local.x*local.x+local.y*local.y+gene.span*gene.span/12);wings.Add(wing);
            }
            body.mass=mass;body.centerOfMass=center/mass;body.inertiaTensor=inertia;
            foreach(var w in wings){var g=w.gene;w.pressureCenter=new Vector3(w.side*g.Shape.PressureCenter.x,0,g.Shape.PressureCenter.z+g.rootChord*.25f);w.controlArm=w.socket+w.pressureCenter-body.centerOfMass;controlXX+=w.controlArm.z*w.controlArm.z;controlZZ+=w.controlArm.x*w.controlArm.x;controlXZ-=w.controlArm.x*w.controlArm.z;}
            Present();
        }
        static Vector3 Axis(Wing w)=>w.axis;
        static Quaternion Stroke(Wing w,float angle)=>Quaternion.AngleAxis(w.side*angle*Mathf.Rad2Deg,Axis(w))*w.dihedral;
        static Quaternion Pose(Wing w)=>Stroke(w,w.joint.stroke)*Quaternion.AngleAxis(w.joint.pitch*Mathf.Rad2Deg,Vector3.right);
        public void Present(){foreach(var w in wings)w.view.localRotation=Pose(w);}
        public void Dispose(){foreach(var w in wings){if(Application.isPlaying)Object.Destroy(w.mesh);else Object.DestroyImmediate(w.mesh);}}
        public bool Hit(Ray ray,ref float nearest){bool hit=false;foreach(var w in wings)if(w.view.GetComponent<Renderer>().bounds.IntersectRay(ray,out float d)&&d<nearest){nearest=d;hit=true;}return hit;}
        static float LimitPower(float torque,float averageWithoutMotor,float inertia,float dt,float power)
        {
            float omega=Mathf.Abs(averageWithoutMotor),limit=inertia/dt*(Mathf.Sqrt(omega*omega+2*Mathf.Max(0,power)*dt/inertia)-omega);
            return Mathf.Clamp(torque,-limit,limit);
        }
        bool PassiveGround(Creature c,float dt)
        {
            var velocity=body.linearVelocity;var omega=body.angularVelocity;float area=0,reach=0;
            foreach(var w in wings){area+=w.polar.shape.Area;reach=Mathf.Max(reach,w.gene.span);if(Mathf.Abs(w.joint.strokeSpeed)*w.gene.span>.1f||Mathf.Abs(w.joint.pitchSpeed)*w.gene.rootChord>.1f)return false;}
            float flowBound=velocity.magnitude+omega.magnitude*(reach+c.genome.size*2)+.2f;
            // At rest on the ground use a passive resultant, only when even the
            // conservative air-load bound is below 1% of weight. Powered/airborne wings retain the full model.
            if(area*1.225f*flowBound*flowBound>body.mass*Physics.gravity.magnitude*.01f)return false;
            float up=0,lift=0,drag=0,damage=0;var rotation=body.rotation;var center=body.worldCenterOfMass;
            foreach(var w in wings){
                var g=w.gene;var joint=w.joint;float damping=.8f,factor=Mathf.Exp(-damping*dt),old=joint.strokeSpeed,oldPitch=joint.pitchSpeed;
                joint.strokeSpeed*=factor;joint.pitchSpeed*=factor;joint.stroke=Mathf.Clamp(joint.stroke+(old-joint.strokeSpeed)/damping,-80*Mathf.Deg2Rad,80*Mathf.Deg2Rad);joint.pitch+=(oldPitch-joint.pitchSpeed)/damping;joint.airTorque=0;
                joint.phase=Mathf.Repeat(joint.phase+2*Mathf.PI*g.frequency*dt,Mathf.PI*2);
                var axis=rotation*Axis(w)*w.side;float pitchI=w.pitchInertia;
                body.AddTorque(-axis*(w.inertia*(joint.strokeSpeed-old)/dt)-(rotation*Stroke(w,joint.stroke)*Vector3.right)*(pitchI*(joint.pitchSpeed-oldPitch)/dt));
                var orientation=rotation*Pose(w);var hinge=body.transform.TransformPoint(w.socket);var shape=w.polar.shape;
                var local=shape.PressureCenter;local.x*=w.side;local.z+=g.rootChord*.25f;var point=hinge+orientation*local;
                if(point.y<Mathf.Max(0,GroundHeight(new Vector2(point.x,point.z)))+.015f)continue;
                var relative=body.GetPointVelocity(point);var load=WingAerodynamics.EvaluatePrepared(w.polar,relative,Vector3.zero,orientation,point,center);
                var tensor=body.inertiaTensor;float minInertia=Mathf.Max(.000001f,Mathf.Min(tensor.x,Mathf.Min(tensor.y,tensor.z)));
                float effectiveMass=1/(wings.Count*(1/body.mass+(point-center).sqrMagnitude/minInertia));
                var force=WingAerodynamics.StableForce(load.force*(1-joint.damage),relative,orientation*Vector3.right,effectiveMass,dt);
                body.AddForceAtPosition(force,point);up+=force.y;lift+=load.lift;drag+=load.drag;damage=Mathf.Max(damage,joint.damage);
            }
            float frontal=Mathf.PI*c.genome.size*c.genome.size*c.genome.width*c.genome.bodyDepth;body.AddForce(-velocity*velocity.magnitude*(.5f*1.225f*.45f*frontal));
            c.flightEffort=c.flightAllocation=c.flightPower=0;c.aeroUpForce=up;c.aeroLift=lift;c.aeroDrag=drag;c.wingDamage=damage;
            c.liftRatio=Mathf.Lerp(c.liftRatio,up/Mathf.Max(.001f,body.mass*Physics.gravity.magnitude),Mathf.Min(1,dt*4));c.flightState="地面翼面收息";
            body.linearDamping=1.2f;body.angularDamping=2;body.maxAngularVelocity=12;return true;
        }
        public void Drive(Creature c,Simulation sim,float dt,bool onGround)
        {
            if(wings.Count==0)return;
            if(onGround&&!c.flightRequested&&PassiveGround(c,dt))return;
            var rotation=body.rotation;var position=body.position;var center=body.worldCenterOfMass;var tensor=body.inertiaTensor;var principal=rotation*body.inertiaTensorRotation;
            float clearance=position.y-GroundHeight(c.position)-BodyPlan.BellyDepth(c.genome);
            float energy=Mathf.Clamp01(c.energy/Mathf.Max(.05f,capacity*.2f)),muscle=muscleAreaBase*energy;
            bool wants=c.flightRequested&&c.breedingPartner==0&&c.energy>.05f;
            float error=c.goalHeight-position.y;
            if(wants)heightIntegral=Mathf.Clamp(heightIntegral+error*dt*.12f,-.2f,.5f);else heightIntegral=0;
            float effort=wants?Mathf.Clamp01(.55f+error*.4f+heightIntegral-body.linearVelocity.y*.3f):0;
            if(!onGround&&!wants&&clearance>.3f)effort=Mathf.Clamp01(.5f+(-.5f-body.linearVelocity.y)*.35f)*energy; // controlled descent, still paid
            c.flightEffort=effort;c.flightAllocation=effort*(c.genome.LimbCount==0?.9f:.75f);
            float torqueTotal=7*muscle*c.flightAllocation,powerTotal=45*muscle*c.flightAllocation;
            // Energy already paid by the same animal bounds this entire physics substep.
            powerTotal=Mathf.Min(powerTotal,Mathf.Max(0,c.energy/Mathf.Max(.000001f,dt*EnergyPerJoule)-.025f*torqueTotal));
            Vector3 velocity=body.linearVelocity;float speed=velocity.magnitude;
            body.linearDamping=onGround?1.2f:0;body.angularDamping=onGround?2:.025f;body.maxAngularVelocity=12;
            float frontal=Mathf.PI*c.genome.size*c.genome.size*c.genome.width*c.genome.bodyDepth;
            body.AddForce(-velocity*speed*(.5f*1.225f*.45f*frontal));
            Vector3 omega=body.angularVelocity;
            // Distribute a bounded attitude request through real wing pressure-centre arms.
            // No controller torque is applied to the body: only aerodynamic forces and motor reactions act.
            float filter=1-Mathf.Exp(-dt/ .2f);filteredUp=Vector3.Lerp(filteredUp,rotation*Vector3.up,filter).normalized;filteredOmega=Vector3.Lerp(filteredOmega,omega,filter);
            Vector3 destination=new Vector3(c.goal.x-position.x,0,c.goal.y-position.z);
            Vector3 horizontal=Vector3.ProjectOnPlane(Vector3.ClampMagnitude(destination*.8f,.8f*c.genome.speed)-velocity,Vector3.up);
            Vector3 targetUp=(Vector3.up+Vector3.ClampMagnitude(horizontal*.2f,.2f)).normalized;
            Vector3 acceleration=Vector3.Cross(filteredUp,targetUp)*attitudeGain-filteredOmega*rateGain;
            if(!onGround&&Vector3.Dot(filteredUp,Vector3.up)>.5f)trimIntegral=Vector3.ClampMagnitude(trimIntegral+Vector3.Cross(filteredUp,targetUp)*dt*4,10);else trimIntegral*=Mathf.Exp(-dt*2);acceleration+=trimIntegral;c.flightTrimIntegral=trimIntegral;c.flightHeightIntegral=heightIntegral;
            Vector3 principalAcceleration=Quaternion.Inverse(principal)*acceleration;
            Vector3 requestedMoment=Quaternion.Inverse(rotation)*(principal*Vector3.Scale(tensor,principalAcceleration));
            controlXX=controlZZ=controlXZ=0;
            foreach(var wing in wings){wing.controlArm=wing.socket+Pose(wing)*wing.pressureCenter-body.centerOfMass;var r=wing.controlArm;controlXX+=r.z*r.z;controlZZ+=r.x*r.x;controlXZ-=r.x*r.z;}
            float regularizer=.00001f*Mathf.Max(.001f,controlXX+controlZZ),xx=controlXX+regularizer,zz=controlZZ+regularizer,xz=controlXZ;
            float determinant=xx*zz-xz*xz,tx=0,tz=0;
            if(determinant>1e-12f){tx=(requestedMoment.x*zz-requestedMoment.z*xz)/determinant;tz=(requestedMoment.z*xx-requestedMoment.x*xz)/determinant;}
            float motorWeightSum=0;
            foreach(var wing in wings){
                var arm=wing.controlArm;float bias=(-arm.z*tx+arm.x*tz)/Mathf.Max(.01f,body.mass*Physics.gravity.magnitude/wings.Count);
                wing.trim=Mathf.Lerp(wing.trim,Mathf.Clamp(bias,-.85f,1.5f),1-Mathf.Exp(-dt/.1f));wing.joint.trim=wing.trim;
                float loading=Mathf.Clamp(1+wing.trim,.15f,2.5f);wing.motorWeight=Mathf.Pow(loading,1.5f);wing.amplitudeScale=Mathf.Sqrt(loading);motorWeightSum+=wing.motorWeight;
            }
            float up=0,lift=0,drag=0,power=0,maxAngle=0,damage=0;
            foreach(var w in wings){
                var g=w.gene;var joint=w.joint;float share=w.motorWeight/motorWeightSum,torqueShare=torqueTotal*share,powerShare=powerTotal*share;
                joint.phase=Mathf.Repeat(joint.phase+2*Mathf.PI*g.frequency*dt,2*Mathf.PI);
                float balance=w.amplitudeScale;
                float target=g.amplitude*effort*balance*Mathf.Sin(joint.phase)*Mathf.Deg2Rad;
                float frequency=2*Mathf.PI*g.frequency,amplitude=g.amplitude*Mathf.Deg2Rad*effort*balance;
                float targetSpeed=amplitude*frequency*Mathf.Cos(joint.phase),targetAcceleration=-amplitude*frequency*frequency*Mathf.Sin(joint.phase);
                float motor=Mathf.Clamp(w.inertia*(targetAcceleration+(target-joint.stroke)*250+(targetSpeed-joint.strokeSpeed)*16),-torqueShare*.8f,torqueShare*.8f);
                motor=Mathf.Clamp(motor,-powerShare*.8f/Mathf.Max(.5f,Mathf.Abs(joint.strokeSpeed)),powerShare*.8f/Mathf.Max(.5f,Mathf.Abs(joint.strokeSpeed)));
                Quaternion stroke=Stroke(w,joint.stroke);
                Vector3 axis=rotation*Axis(w)*w.side,hinge=(position+rotation*w.socket);
                float predictedAcceleration=Mathf.Clamp((motor+joint.airTorque-joint.strokeSpeed*w.inertia*.8f)/w.inertia,-350,350),anticipation=.045f;
                float predictedSpeed=Mathf.Clamp(joint.strokeSpeed+predictedAcceleration*anticipation,-20,20);
                Quaternion predictedStroke=Stroke(w,joint.stroke+joint.strokeSpeed*anticipation+.5f*predictedAcceleration*anticipation*anticipation);
                Vector3 sample=predictedStroke*new Vector3(w.side*g.span*.65f,0,0);
                Vector3 flow=Quaternion.Inverse(rotation*predictedStroke)*((velocity+Vector3.Cross(omega,hinge+rotation*sample-center))+Vector3.Cross(axis*predictedSpeed,rotation*sample));
                float alpha=Mathf.Atan2(-flow.y,flow.z)*Mathf.Rad2Deg;
                // Stay on the positive lift-slope branch. Increasing incidence beyond stall can reverse control authority.
                float maxAttack=Mathf.Clamp(w.polar.shape.stallDegrees-1,2,24);
                float baseAttack=Mathf.Clamp(9.5f+g.incidence*.1f,2,maxAttack*.85f);
                float attack=Mathf.Clamp(baseAttack,maxAttack*.1f,maxAttack);
                float returnLoad=Mathf.InverseLerp(30,70,g.strokePlane);
                float zeroLift=-2*g.camber*Mathf.Rad2Deg;
                float desiredAlpha=WingAerodynamics.FlappingIncidence(w.polar,attack,flow.z<0,returnLoad);
                if(g.strokePlane<40&&joint.strokeSpeed>=0)desiredAlpha=zeroLift;
                float feather=flow.sqrMagnitude<.01f?g.incidence:alpha-desiredAlpha;
                float pitchError=Mathf.DeltaAngle(joint.pitch*Mathf.Rad2Deg*2,feather*2)*.5f*Mathf.Deg2Rad;
                float pitchI=w.pitchInertia,pitchTorque=Mathf.Clamp(pitchError*pitchI*1600-joint.pitchSpeed*pitchI*50,-torqueShare*.2f,torqueShare*.2f);
                pitchTorque=LimitPower(pitchTorque,joint.pitchSpeed,pitchI,dt,powerShare*.2f);
                float oldPitchSpeed=joint.pitchSpeed;
                Quaternion orientation=rotation*Pose(w);float aeroTorque=0,aeroPitchTorque=0;Vector3 pitchAxis=rotation*stroke*Vector3.right;
                for(int element=0;element<4;element++){
                    Vector3 offset=orientation*w.strips[element],point=hinge+offset;
                    // Air cannot support a membrane buried in terrain or water.
                    if(point.y<Mathf.Max(0,GroundHeight(new Vector2(point.x,point.z)))+.015f)continue;
                    Vector3 relative=(velocity+Vector3.Cross(omega,point-center))+Vector3.Cross(axis*joint.strokeSpeed,offset)+Vector3.Cross(rotation*stroke*Vector3.right*joint.pitchSpeed,offset);
                    var load=WingAerodynamics.EvaluatePrepared(w.polar,Vector3.ClampMagnitude(relative,99),Vector3.zero,orientation,point,center);
                    float fraction=w.fractions[element],integrity=1-joint.damage;
                    Vector3 raw=load.force*(fraction*integrity),lever=point-center;
                    Vector3 directionForce=raw.sqrMagnitude>.000001f?raw.normalized:Vector3.up;
                    Vector3 torqueArm=Vector3.Cross(lever,directionForce),jointArm=Vector3.Cross(offset,directionForce);
                    Vector3 principalTorque=Quaternion.Inverse(principal)*torqueArm;
                    float angularInverse=principalTorque.x*principalTorque.x/tensor.x+principalTorque.y*principalTorque.y/tensor.y+principalTorque.z*principalTorque.z/tensor.z;
                    float flapArm=Vector3.Dot(jointArm,axis),featherArm=Vector3.Dot(jointArm,pitchAxis);
                    float effectiveMass=1/Mathf.Max(.000001f,wings.Count/body.mass+4*flapArm*flapArm/w.inertia+4*featherArm*featherArm/pitchI+wings.Count*angularInverse);
                    Vector3 force=WingAerodynamics.StableForce(raw,relative,orientation*Vector3.right,effectiveMass,dt);body.AddForceAtPosition(force,point);aeroTorque+=Vector3.Dot(Vector3.Cross(offset,force),axis);aeroPitchTorque+=Vector3.Dot(Vector3.Cross(offset,force),pitchAxis);
                    up+=force.y;Vector3 v=Vector3.ProjectOnPlane(relative,orientation*Vector3.right).normalized;lift+=Mathf.Abs(Vector3.Dot(force,Vector3.Cross(v,orientation*Vector3.right)));drag+=Mathf.Max(0,-Vector3.Dot(force,v));maxAngle=Mathf.Max(maxAngle,Mathf.Abs(Mathf.DeltaAngle(0,load.angle*Mathf.Rad2Deg)));
                }
                pitchTorque=LimitPower(pitchTorque,oldPitchSpeed+.5f*dt*aeroPitchTorque/pitchI,pitchI,dt,powerShare*.2f);
                joint.pitchSpeed=Mathf.Clamp(oldPitchSpeed+(pitchTorque+aeroPitchTorque)/pitchI*dt,-12,12);joint.pitch=Mathf.DeltaAngle(0,(joint.pitch+joint.pitchSpeed*dt)*Mathf.Rad2Deg)*Mathf.Deg2Rad;
                body.AddTorque(-pitchAxis*(pitchI*(joint.pitchSpeed-oldPitchSpeed)/dt));
                joint.airTorque=aeroTorque;float old=joint.strokeSpeed;motor=LimitPower(motor,old+.5f*dt*(aeroTorque-old*w.inertia*.8f)/w.inertia,w.inertia,dt,powerShare*.8f);joint.strokeSpeed=Mathf.Clamp(joint.strokeSpeed+(motor+aeroTorque-joint.strokeSpeed*w.inertia*.8f)/w.inertia*dt,-20,20);
                float next=joint.stroke+joint.strokeSpeed*dt,limit=80*Mathf.Deg2Rad;
                // Limit shoulder travel, dissipating rather than reflecting joint kinetic energy.
                if(Mathf.Abs(next)>limit){next=Mathf.Clamp(next,-limit,limit);joint.strokeSpeed=0;}
                Vector3 tip=hinge+rotation*Stroke(w,next)*new Vector3(w.side*g.span,0,0);
                if(joint.strokeSpeed<0&&tip.y<Mathf.Max(0,GroundHeight(new Vector2(tip.x,tip.z)))+.025f){next=joint.stroke;joint.strokeSpeed=0;}
                joint.stroke=next;body.AddTorque(-axis*(w.inertia*(joint.strokeSpeed-old)/dt));
                float strength=w.strength;
                joint.damage=Mathf.Clamp01(joint.damage+dt*Mathf.Max(0,Mathf.Abs(aeroTorque)/strength-1)*.025f);damage=Mathf.Max(damage,joint.damage);
                power+=Mathf.Abs(motor*(old+joint.strokeSpeed)*.5f)+Mathf.Abs(pitchTorque*(oldPitchSpeed+joint.pitchSpeed)*.5f);
            }
            // Static muscle effort is paid too; no negative work credit or free energy on the upstroke.
            float cost=(power+.025f*torqueTotal)*dt*EnergyPerJoule;c.work+=cost;sim.Charge(c,cost);
            c.aeroUpForce=up;c.aeroLift=lift;c.aeroDrag=drag;c.flightPower=power;c.wingDamage=damage;c.maxWingAngle=maxAngle;
            c.liftRatio=Mathf.Lerp(c.liftRatio,up/Mathf.Max(.001f,body.mass*Physics.gravity.magnitude),Mathf.Min(1,dt*4));
            c.flightState=onGround?(effort>.05f?(c.liftRatio<.9f?"尝试离地 · 承重不足":"尝试离地 / 配平"):"翼面收息"):damage>.7f?"翼面受损 · 下落":effort>.05f?(body.linearVelocity.y>-.3f?"扑翼飞行":"扑翼下降"):"被动滑翔 / 下落";
        }
    }
}
