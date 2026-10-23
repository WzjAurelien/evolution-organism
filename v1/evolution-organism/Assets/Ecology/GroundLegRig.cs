using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace Ecology
{
    // Reduced-order alternative: one massive body, planted ray contacts, constrained ground reactions, visual IK.
    public sealed class GroundLegRig
    {
        sealed class Leg
        {
            public Vector3 anchor,foot,start,end,knee,visualTarget,normal=Vector3.up;
            public float length,radius,phase,mass,footArea,bearing,weakAxis;public bool initialized,wasStance;public int side;
            public Appendage gene;public LimbSurface surface;
        }
        readonly Rigidbody body;readonly float energyCapacity,muscleAreaBase;Quaternion rotation;Vector3 position,center;readonly List<Leg> legs=new List<Leg>();
        readonly List<LegContact> contacts=new List<LegContact>(24),remainingContacts=new List<LegContact>(24);
        readonly List<Vector2> supportPoints=new List<Vector2>(24),hull=new List<Vector2>(48);
        readonly ContactWorkspace driveWorkspace=new ContactWorkspace(),holdWorkspace=new ContactWorkspace();
        static readonly IComparer<Vector2> comparePoints=Comparer<Vector2>.Create((a,b)=>a.x==b.x?a.y.CompareTo(b.y):a.x.CompareTo(b.x));
        int moving=-1,nextLeg;float swingTime,contactLoss;
        public bool assisting,walkingActive,foraging;public float footTravel,crawlAllocation;
        readonly PhysicsScene physicsScene;
        public int grounded;public float supportRatio,residual;public bool anatomicalSupport;
        public GroundLegRig(Rigidbody root,Creature c,Mesh mesh,Material material,MaterialPropertyBlock color)
        {
            body=root;physicsScene=root.gameObject.scene.GetPhysicsScene();energyCapacity=Simulation.CapacityForGenome(c.genome);muscleAreaBase=c.genome.muscle*c.genome.metabolism*BodyPlan.Measure(c.genome).strength*c.genome.width*c.genome.density*Mathf.Pow(c.genome.size/.42f,2);rotation=body.rotation;position=body.position;center=body.worldCenterOfMass;float bodyMass=body.mass;Vector3 weighted=body.centerOfMass*bodyMass,inertia=body.inertiaTensor;float total=bodyMass;
            foreach(var a in c.genome.appendages)for(int k=0;k<(a.paired?2:1);k++){
                var leg=new Leg{gene=a,anchor=BodyMorphology.Socket(c.genome,a,k==0?-1:1),
                    length=a.length,radius=a.thickness*1.35f,phase=a.phase+k*Mathf.PI,side=k==0?-1:1,mass=AppendageShape.Mass(a),footArea=AppendageShape.FootArea(a),bearing=AppendageShape.BearingFactor(a),weakAxis=AppendageShape.WeakAxis(a)};
                leg.surface=new LimbSurface(body.transform,a,c.genome,k==0?-1:1,material,color);
                Vector3 initialHip=(position+rotation*leg.anchor);Draw(leg,initialHip,initialHip+Vector3.down*a.length*.85f);
                leg.surface.Update(initialHip,leg.knee,leg.visualTarget,Vector3.up);
                total+=leg.mass;Vector3 midpoint=leg.anchor+Vector3.down*a.length*AppendageShape.CenterFraction(a);weighted+=midpoint*leg.mass;
                inertia+=leg.mass*new Vector3(midpoint.y*midpoint.y+midpoint.z*midpoint.z+a.length*a.length*AppendageShape.LongitudinalVariance(a),midpoint.x*midpoint.x+midpoint.z*midpoint.z,midpoint.x*midpoint.x+midpoint.y*midpoint.y+a.length*a.length*AppendageShape.LongitudinalVariance(a));
                legs.Add(leg);
            }
            body.mass=total;body.centerOfMass=weighted/total;body.inertiaTensor=inertia;
            int usable=0;foreach(var l in legs)if(l.length>BodyPlan.BellyDepth(c.genome)+l.anchor.y+.015f)usable++;
            anatomicalSupport=usable>=4;
            // Walk around the perimeter instead of jumping diagonally between support triangles.
            legs.Sort((a,b)=>a.side!=b.side?a.side.CompareTo(b.side):(a.side<0?a.anchor.z.CompareTo(b.anchor.z):b.anchor.z.CompareTo(a.anchor.z)));
        }
        bool Ground(Vector3 at,float length,out RaycastHit hit)
            =>physicsScene.Raycast(at+Vector3.up*length,Vector3.down,out hit,length*3,~(1<<9),QueryTriggerInteraction.Ignore);
        Vector3 Knee(Vector3 hip,Vector3 target,float length,float fraction,out Vector3 reachable)
        {
            Vector3 v=target-hip;float upper=length*fraction,lower=length-upper;float d=Mathf.Clamp(v.magnitude,Mathf.Abs(upper-lower)+.001f,length*.999f);Vector3 direction=v.sqrMagnitude>.000001f?v.normalized:Vector3.down;
            reachable=hip+direction*d;Vector3 bend=Vector3.ProjectOnPlane(rotation*Vector3.forward,direction).normalized;
            if(bend.sqrMagnitude<.1f)bend=Vector3.ProjectOnPlane(rotation*Vector3.right,direction).normalized;
            float along=(d*d+upper*upper-lower*lower)/(2*d);return hip+direction*along+bend*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
        }
        void Draw(Leg l,Vector3 hip,Vector3 foot)
        {
            l.visualTarget=foot;l.knee=Knee(hip,foot,l.length,l.gene.upperFraction,out var reachable);
        }
        public void Drive(Creature c,Simulation sim,float dt,float time)
        {
            rotation=body.rotation;position=body.position;center=body.worldCenterOfMass;
            contacts.Clear();grounded=0;walkingActive=foraging=false;crawlAllocation=0;float targetHeight=0,averageLength=0;Vector3 normal=Vector3.zero;
            Vector3 direction=LocomotionIntent.Direction(c,body.position);
            float energy=Mathf.Clamp01(c.energy/Mathf.Max(.05f,energyCapacity*.2f))*(1-c.flightAllocation),muscleArea=muscleAreaBase*energy;
            float forceBudget=18*muscleArea,torqueBudget=7*muscleArea;
            if(!anatomicalSupport){AssistCrawl(c,sim,dt,time,direction,forceBudget,torqueBudget);return;}
            foreach(var l in legs){
                Vector3 hip=(position+rotation*l.anchor);
                if(!l.initialized){
                    if(!Ground(hip,l.length,out var initial)){Draw(l,hip,hip+Vector3.down*l.length);continue;}
                    l.foot=initial.point+initial.normal*l.radius;l.normal=initial.normal;l.start=l.end=l.foot;l.initialized=true;
                }
                bool swinging=legs.IndexOf(l)==moving;
                if(swinging){float t=Mathf.Clamp01(swingTime);l.foot=Vector3.Lerp(l.start,l.end,Mathf.SmoothStep(0,1,t))+Vector3.up*Mathf.Sin(t*Mathf.PI)*l.length*.22f;}
                Draw(l,hip,l.foot);
                if(swinging || ((l.foot-hip).magnitude>l.length*.99f || (l.foot-hip).magnitude<l.length*Mathf.Abs(2*l.gene.upperFraction-1)+.001f) || !Ground(l.foot,l.radius+.03f,out var contact) || Mathf.Abs(l.foot.y-contact.point.y)>l.radius+.04f)continue;
                float tissue=1200*Mathf.PI*Mathf.Pow(l.radius/1.35f,2)*c.genome.muscle*l.bearing;
                contacts.Add(new LegContact{point=contact.point,normal=contact.normal,hip=hip,knee=l.knee,friction=.6f,maxNormal=Mathf.Min(1200*l.footArea,Mathf.Min(tissue,forceBudget/Mathf.Max(1,legs.Count))),maxHipTorque=torqueBudget*.55f*l.weakAxis/Mathf.Max(1,legs.Count),maxKneeTorque=torqueBudget*.45f*l.weakAxis/Mathf.Max(1,legs.Count)});
                targetHeight+=l.foot.y+l.length*.83f-(hip.y-body.position.y);averageLength+=l.length;normal+=contact.normal;
            }
            if(!anatomicalSupport){supportRatio=0;residual=0;return;}
            float capacity=0;foreach(var contact in contacts)capacity+=contact.maxNormal*Mathf.Max(0,contact.normal.y);
            supportRatio=capacity/Mathf.Max(.001f,body.mass*Physics.gravity.magnitude);
            contactLoss=contacts.Count>=3&&supportRatio>=1?0:contactLoss+dt;
            if(contactLoss>.5f){moving=-1;AssistCrawl(c,sim,dt,time,direction,forceBudget,torqueBudget);return;}
            if(moving<0&&direction.sqrMagnitude>.1f){
                float bestRemaining=0;foreach(var contact in contacts)bestRemaining=Mathf.Max(bestRemaining,capacity-contact.maxNormal*Mathf.Max(0,contact.normal.y));
                // Standing on all feet does not prove one can be lifted. Use belly-assisted
                // motion when unloading any foot would exceed the real support budget.
                if(contacts.Count<4||bestRemaining<body.mass*Physics.gravity.magnitude*1.05f){AssistCrawl(c,sim,dt,time,direction,forceBudget,torqueBudget);return;}
            }
            walkingActive=true;assisting=false;
            if(contacts.Count==0){residual=body.mass*Physics.gravity.magnitude;return;}
            targetHeight/=contacts.Count;averageLength/=contacts.Count;normal.Normalize();
            foraging=ForagingPosture.Target(c,sim,position,out float feedingHeight,rotation);if(foraging)targetHeight=Mathf.Min(targetHeight,feedingHeight);
            float frequency=c.genome.speed*4/(Mathf.PI*2);
            Vector3 centroid=Vector3.zero;foreach(var foot in contacts)centroid+=foot.point;centroid/=contacts.Count;
            Vector3 planarTarget=centroid;
            if(moving<0 && anatomicalSupport && supportRatio>1 && residual<Mathf.Max(.15f,body.mass*Physics.gravity.magnitude*.15f) && direction.sqrMagnitude>.1f && c.breedingPartner==0){
                int candidate=nextLeg%legs.Count;var otherPoints=supportPoints;otherPoints.Clear();Vector3 others=Vector3.zero;
                for(int i=0;i<legs.Count;i++)if(i!=candidate && legs[i].initialized && (legs[i].foot-(position+rotation*legs[i].anchor)).magnitude<legs[i].length*.99f){others+=legs[i].foot;otherPoints.Add(new Vector2(legs[i].foot.x,legs[i].foot.z));}
                if(otherPoints.Count>=3){
                    planarTarget=others/otherPoints.Count;
                    var remaining=remainingContacts;remaining.Clear();Vector3 candidateHip=(position+rotation*legs[candidate].anchor);
                    float remainingCapacity=0;foreach(var ct in contacts)if((ct.hip-candidateHip).sqrMagnitude>.000001f){remaining.Add(ct);remainingCapacity+=ct.maxNormal*Mathf.Max(0,ct.normal.y);}
                    var hold=ContactWrenchSolver.SolveInto(holdWorkspace,remaining,center,-Physics.gravity*body.mass,Vector3.zero,Mathf.Max(.3f,c.genome.size),60);
                    if(remainingCapacity>body.mass*Physics.gravity.magnitude*1.05f && hold.residual<body.mass*Physics.gravity.magnitude*.1f && Inside(otherPoints,new Vector2(center.x,center.z),.01f)){
                        var l=legs[candidate];Vector3 hip=(position+rotation*l.anchor);Vector3 probe=hip+direction*l.length*.36f;
                        if(Ground(probe,l.length,out var landing)){moving=candidate;swingTime=0;l.start=l.foot;l.end=landing.point+landing.normal*l.radius;l.normal=landing.normal;}
                    }
                }else nextLeg=(nextLeg+1)%legs.Count;
            }
            if(moving>=0){
                var swingLeg=legs[moving];float inertia=swingLeg.mass*swingLeg.length*swingLeg.length/12;
                float torque=Mathf.Max(.001f,torqueBudget*.45f/legs.Count);
                float duration=Mathf.Max(.15f/Mathf.Max(.01f,frequency),Mathf.Sqrt(4*inertia*1.2f/torque));
                swingTime+=dt/duration;
                if(swingTime>=1){footTravel+=(legs[moving].end-legs[moving].start).magnitude;legs[moving].foot=legs[moving].end;nextLeg=(moving+1)%legs.Count;moving=-1;}
            }
            Vector3 shift=planarTarget-center;shift.y=0;
            Vector3 desiredVelocity=Vector3.ClampMagnitude(shift*4,.3f*c.genome.speed);
            if(supportRatio<1 || c.breedingPartner!=0)desiredVelocity=Vector3.zero;
            Vector3 velocity=new Vector3(body.linearVelocity.x,0,body.linearVelocity.z);
            Vector3 desiredForce=-Physics.gravity*body.mass+(desiredVelocity-velocity)*body.mass*5;
            desiredForce+=Vector3.up*body.mass*Mathf.Clamp((targetHeight-body.position.y)*25-body.linearVelocity.y*5,-10,10);
            Vector3 targetMoment=Vector3.Cross(rotation*Vector3.up,normal)*body.mass*8-body.angularVelocity*body.mass*2;
            targetMoment.y+=Vector3.Cross(rotation*Vector3.forward,direction).y*body.mass*c.turnEfficiency;
            var solution=ContactWrenchSolver.SolveInto(driveWorkspace,contacts,center,desiredForce,targetMoment,Mathf.Max(.3f,c.genome.size),60);
            residual=solution.residual;float effort=0;
            for(int i=0;i<contacts.Count;i++){Vector3 force=solution.forces[i];if(force.sqrMagnitude>.0001f)grounded++;body.AddForceAtPosition(force,contacts[i].point);effort+=force.magnitude;}
            float work=(Mathf.Abs(Vector3.Dot(solution.force,body.linearVelocity))+Mathf.Abs(Vector3.Dot(solution.moment,body.angularVelocity)))*dt*.025f+effort*dt*.0001f;
            if(moving>=0){var l=legs[moving];work+=l.mass*frequency*frequency*frequency*l.length*l.length*dt*.04f;}
            c.work+=work;sim.Charge(c,work);
        }
        // A short paired appendage can push against terrain while the belly supports the remaining weight.
        // Stance feet stay in world coordinates; only swing feet are replanted. Force is friction/torque limited.
        void AssistCrawl(Creature c,Simulation sim,float dt,float time,Vector3 direction,float forceBudget,float torqueBudget)
        {
            assisting=false;grounded=0;supportRatio=0;residual=0;
            float effort=0,usedForce=0,upForce=0;bool wantsMotion=direction.sqrMagnitude>.1f&&forceBudget>.000001f&&torqueBudget>.000001f;
            foreach(var l in legs){
                Vector3 hip=(position+rotation*l.anchor);
                if(!wantsMotion){
                    // Resting legs do not execute a swing cycle or spend swing work.
                    if(Ground(hip,l.length,out var rest)){
                        var restTarget=rest.point+rest.normal*l.radius;
                        if((restTarget-hip).magnitude<l.length*.99f){l.foot=restTarget;l.normal=rest.normal;l.initialized=true;grounded++;}
                        else l.foot=hip+Vector3.down*l.length;
                    }else l.foot=hip+Vector3.down*l.length;
                    l.wasStance=false;Draw(l,hip,l.foot);continue;
                }
                Vector3 forward=direction;
                float cycle=Mathf.Repeat((time*c.genome.speed*4+l.phase+c.id*.37f)/(Mathf.PI*2),1),swing=Mathf.Clamp01((cycle-.62f)/.38f);
                bool stance=cycle<.62f&&direction.sqrMagnitude>.1f&&c.breedingPartner==0;
                Vector3 probe=hip+forward*l.length*(stance?.28f:-.28f+.56f*swing);
                if(!Ground(probe,l.length,out var hit)){Draw(l,hip,hip+Vector3.down*l.length);continue;}
                Vector3 target=hit.point+hit.normal*l.radius;
                bool reachable=(target-hip).magnitude<l.length*.99f&&(target-hip).magnitude>=l.length*Mathf.Abs(2*l.gene.upperFraction-1)+.001f;
                stance&=reachable;
                if(stance){
                    if(!l.wasStance||!l.initialized){l.foot=target;l.initialized=true;}
                    if((l.foot-hip).magnitude<l.length*.99f){
                        float normalCapacity=Mathf.Min(forceBudget/Mathf.Max(1,legs.Count),1200*Mathf.PI*Mathf.Pow(l.radius/1.35f,2)*c.genome.muscle*l.bearing);
                        normalCapacity=Mathf.Min(normalCapacity,1200*l.footArea);
                        float targetNormal=Mathf.Min(normalCapacity,body.mass*Physics.gravity.magnitude/(Mathf.Max(1,legs.Count)*1.4f));
                        Vector3 velocity=Vector3.ProjectOnPlane(body.linearVelocity,hit.normal);
                        var contact=new LegContact{point=l.foot,normal=hit.normal,hip=hip,knee=l.knee,friction=.6f,maxNormal=normalCapacity,maxHipTorque=torqueBudget*l.weakAxis/Mathf.Max(1,legs.Count),maxKneeTorque=torqueBudget*l.weakAxis*.7f/Mathf.Max(1,legs.Count)};
                        // Tangential traction is supported by an actual upward normal reaction.
                        // The same friction cone and joint-torque projection as full walking bounds both.
                        Vector3 request=hit.normal*targetNormal+Vector3.ProjectOnPlane(forward*(.12f*c.genome.speed)-velocity,hit.normal)*body.mass*5;
                        Vector3 force=ContactWrenchSolver.Project(contact,request);
                        body.AddForceAtPosition(force,l.foot);grounded++;assisting=force.sqrMagnitude>.000001f||assisting;usedForce+=force.magnitude;upForce+=Mathf.Max(0,force.y);
                        effort+=(Mathf.Abs(Vector3.Dot(force,body.GetPointVelocity(l.foot)))+.04f*force.magnitude)*dt*.06f;
                    }else stance=false;
                }
                if(!stance){Vector3 previous=l.foot;l.foot=target+hit.normal*Mathf.Sin(swing*Mathf.PI)*l.length*.28f;if(l.initialized)footTravel+=Mathf.Min(l.length,(l.foot-previous).magnitude);l.initialized=true;}
                l.wasStance=stance;Draw(l,hip,l.foot);
                effort+=l.mass*l.length*l.length*Mathf.Pow(c.genome.speed,3)*dt*.03f;
            }
            crawlAllocation=Mathf.Clamp01(usedForce/Mathf.Max(.0001f,forceBudget));supportRatio=upForce/Mathf.Max(.001f,body.mass*Physics.gravity.magnitude);
            c.work+=effort;sim.Charge(c,effort);
        }
        static float Cross(Vector2 a,Vector2 b,Vector2 c)=> (b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x);
        bool Inside(List<Vector2> points,Vector2 center,float margin)
        {
            points.Sort(comparePoints);hull.Clear();
            foreach(var p in points){while(hull.Count>=2 && Cross(hull[hull.Count-2],hull[hull.Count-1],p)<=0)hull.RemoveAt(hull.Count-1);hull.Add(p);}
            int lower=hull.Count;for(int i=points.Count-2;i>=0;i--){var p=points[i];while(hull.Count>lower && Cross(hull[hull.Count-2],hull[hull.Count-1],p)<=0)hull.RemoveAt(hull.Count-1);hull.Add(p);}
            if(hull.Count<4)return false;hull.RemoveAt(hull.Count-1);
            for(int i=0;i<hull.Count;i++){var a=hull[i];var b=hull[(i+1)%hull.Count];if(Cross(a,b,center)<margin*(b-a).magnitude)return false;}return true;
        }
        public bool Hit(Ray ray,ref float nearest)
        {
            bool hit=false;foreach(var l in legs)
                if(l.surface.renderer.bounds.IntersectRay(ray,out float distance) && distance<nearest){nearest=distance;hit=true;}
            return hit;
        }
        public void Present()
        {
            rotation=body.rotation;position=body.position;center=body.worldCenterOfMass;
            foreach(var leg in legs){var hip=(position+rotation*leg.anchor);var knee=Knee(hip,leg.visualTarget,leg.length,leg.gene.upperFraction,out var ankle);leg.surface.Update(hip,knee,ankle,leg.normal);}
        }
        public void Dispose(){foreach(var leg in legs)leg.surface.Dispose();}
        public void Read(Creature c)
        {
            c.groundedFeet=grounded;c.supportRatio=supportRatio;c.contactResidual=residual;
            if(!walkingActive&&assisting)c.motion="足部助爬 · 腹部支撑";
            if(walkingActive&&foraging)c.motion="屈足取食 · 接触支撑";
            else if(walkingActive)c.motion=supportRatio<1?"承载不足 · 受阻":grounded==0?"足部未接地":"接触约束步态";
        }
    }
}
