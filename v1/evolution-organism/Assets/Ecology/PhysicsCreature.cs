using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ecology
{
    public class PhysicsCreature : MonoBehaviour
    {
        public int id,bodyRevision;
        public Rigidbody body;
        public Transform skin;
        public GameObject halo;
        [NonSerialized] public GroundLegRig contactRig;
        [NonSerialized] public FlightRig flightRig;
        readonly List<Rigidbody> limbs=new List<Rigidbody>();
        readonly List<Rigidbody> upperLimbs=new List<Rigidbody>();
        readonly List<HingeJoint> knees=new List<HingeJoint>();
        readonly List<HingeJoint> joints=new List<HingeJoint>();
        readonly List<Transform> feet=new List<Transform>();
        readonly List<float> phases=new List<float>();
        readonly List<PhysicsMaterial> grips=new List<PhysicsMaterial>();
        float totalMass,capacity,motorStrength,motorArea,forceArea,bellyArea;
        Mesh individualMesh;Renderer skinRenderer;
        Vector2 previous;
        bool grounded,haloSelected;float idleSeconds;
        int walkingFeet;
        PhysicsScene physicsScene;
        Transform mouth;
        readonly List<BoxCollider> bodyColliders=new List<BoxCollider>();

        public static PhysicsCreature Create(Creature c,Transform parent,Mesh blob,Mesh sphere,Material skinMaterial,Material dark,Material accent,bool reduced=true)
        {
            var go=new GameObject("Creature #"+c.id);go.layer=9;go.transform.SetParent(parent);
            var view=go.AddComponent<PhysicsCreature>();view.physicsScene=go.scene.GetPhysicsScene();view.id=c.id;view.bodyRevision=c.bodyRevision;view.previous=c.position;
            view.capacity=Simulation.CapacityForGenome(c.genome);view.motorStrength=c.genome.muscle*c.genome.metabolism*BodyPlan.Measure(c.genome).strength;float area=Mathf.Pow(c.genome.size/.42f,2);view.motorArea=view.motorStrength*area;view.forceArea=view.motorArea*c.genome.width*c.genome.density;view.bellyArea=c.genome.width*c.genome.length*area;
            float lift=BodyPlan.BellyDepth(c.genome);
            // Start on the belly. Contact forces lift viable walkers instead of spawning above short feet.
            go.transform.position=new Vector3(c.position.x,c.bodyHeight>0?c.bodyHeight:c.GroundHeight(c.position)+lift+.04f,c.position.y);
            go.transform.rotation=c.bodyHeight>0?c.rotation:Quaternion.identity;
            var collider=go.AddComponent<BoxCollider>();collider.size=new Vector3(c.genome.size*c.genome.width*1.6f,c.genome.size*1.5f*c.genome.bodyDepth,c.genome.size*c.genome.length*1.6f);
            var surface=new PhysicsMaterial("Slime contact") {dynamicFriction=.0001f,staticFriction=.0001f,frictionCombine=PhysicsMaterialCombine.Minimum};
            collider.sharedMaterial=surface;view.grips.Add(surface);
            if(BodyPlan.Expressed(c.genome)){
                collider.enabled=false;var measure=BodyPlan.Measure(c.genome);collider.center=measure.bounds.center;collider.size=measure.bounds.size;
                var scale=BodyPlan.Scale(c.genome);const int count=6;float step=(BodyPlan.Max(c.genome)-BodyPlan.Min(c.genome))/count;
                for(int i=0;i<count;i++){
                    float z=BodyPlan.Min(c.genome)+(i+.5f)*step;var section=BodyPlan.Section(c.genome,z);
                    var piece=new GameObject("Axial tissue collision "+i);piece.layer=9;piece.transform.SetParent(go.transform,false);
                    var box=piece.AddComponent<BoxCollider>();box.center=new Vector3(0,section.z*scale.y,z*scale.z);box.size=new Vector3(Mathf.Max(.01f,section.x*scale.x*1.6f),Mathf.Max(.01f,section.y*c.genome.size*c.genome.bodyDepth*1.5f),step*scale.z*1.01f);box.sharedMaterial=surface;view.bodyColliders.Add(box);
                }
            }else view.bodyColliders.Add(collider);
            var bodyObject=new GameObject("Continuous skin");bodyObject.transform.SetParent(go.transform,false);view.skin=bodyObject.transform;
            view.individualMesh=BodyMorphology.MeshFor(blob,c.genome);bodyObject.AddComponent<MeshFilter>().sharedMesh=view.individualMesh;var renderer=bodyObject.AddComponent<MeshRenderer>();view.skinRenderer=renderer;renderer.sharedMaterial=skinMaterial;
            view.individualMesh.UploadMeshData(true); // Shape is immutable until a body-revision rebuild; picking uses render bounds.
            var block=new MaterialPropertyBlock();block.SetColor("_BaseColor",Color.HSVToRGB(c.genome.hue,c.genome.saturation,c.genome.brightness));renderer.SetPropertyBlock(block);
            view.skin.localScale=new Vector3(c.genome.size*c.genome.width,c.genome.size*1.15f*c.genome.bodyDepth,c.genome.size*c.genome.length);
            if(BodyPlan.Expressed(c.genome)){
                float z=Mathf.Lerp(BodyPlan.Min(c.genome),BodyPlan.Max(c.genome),.82f);var face=BodyPlan.Section(c.genome,z);
                for(int side=-1;side<=1;side+=2)Part("Inherited eye",sphere,new Vector3(side*face.x*.65f,face.z+face.y*.76f,z),new Vector3(.09f,.11f,.075f),bodyObject.transform,dark,null);
                view.mouth=Part("Feeding mouth",sphere,new Vector3(0,c.genome.sections[c.genome.sections.Count-1].offsetY,BodyPlan.Max(c.genome)+.015f),new Vector3(.1f,.025f,.025f),bodyObject.transform,dark,null).transform;
            }else{
                for(int side=-1;side<=1;side+=2)Part("Marking",sphere,new Vector3(side*.28f,.3f,1.015f),new Vector3(.12f,.16f,.055f),bodyObject.transform,dark,null);
                view.mouth=Part("Feeding mouth",sphere,new Vector3(0,-.1f,1.01f),new Vector3(.12f,.035f,.025f),bodyObject.transform,dark,null).transform;
            }
            view.halo=new GameObject("Selected ring");view.halo.transform.SetParent(go.transform,false);
            view.halo.transform.localPosition=new Vector3(0,-lift+.05f,0);
            var ring=view.halo.AddComponent<LineRenderer>();ring.useWorldSpace=false;ring.loop=true;ring.positionCount=40;
            ring.sharedMaterial=accent;ring.widthMultiplier=.014f;ring.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            for(int i=0;i<40;i++){float angle=i*Mathf.PI*2/40;ring.SetPosition(i,new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*c.genome.size*1.5f);}
            view.halo.SetActive(false);
            Physics.SyncTransforms();view.body=go.AddComponent<Rigidbody>();
            view.body.mass=Mathf.Max(.12f,Simulation.MassScale(c.genome));
            view.body.ResetCenterOfMass();view.body.ResetInertiaTensor();
            view.body.linearDamping=1.2f;view.body.angularDamping=2;view.body.maxAngularVelocity=3;
            view.body.solverIterations=16;view.body.solverVelocityIterations=8;
            view.body.velocityCompat(c.velocity,c.angularVelocity);
            if(reduced){view.contactRig=new GroundLegRig(view.body,c,sphere,skinMaterial,block);if(c.genome.WingCount>0)view.flightRig=new FlightRig(view.body,c,skinMaterial,block){GroundHeight=c.GroundHeight};view.totalMass=view.body.mass;return view;}
            foreach(var a in c.genome.appendages)
            {
                for(int k=0;k<(a.paired?2:1);k++)
                {
                    float side=k==0?-1:1;
                    Vector3 hip=new Vector3(side*c.genome.size*.78f*c.genome.width,c.genome.size*a.height,a.along*c.genome.size*c.genome.length);
                    float segment=a.length*.5f;
                    Vector3 hipWorld=go.transform.TransformPoint(hip);
                    Quaternion upperRotation=go.transform.rotation*Quaternion.Euler(-35,0,0);
                    Quaternion lowerRotation=go.transform.rotation*Quaternion.Euler(35,0,0);
                    var upper=new GameObject("Upper appendage "+a.innovation+" / "+k);upper.layer=9;upper.transform.SetParent(parent);
                    upper.transform.rotation=upperRotation;upper.transform.position=hipWorld+upperRotation*Vector3.down*segment*.5f;
                    var upperCollider=upper.AddComponent<CapsuleCollider>();upperCollider.radius=a.thickness;upperCollider.height=Mathf.Max(segment,a.thickness*2);upperCollider.sharedMaterial=surface;
                    Part("Upper tissue",sphere,Vector3.zero,new Vector3(a.thickness*2,segment,a.thickness*2),upper.transform,skinMaterial,block);
                    var limb=new GameObject("Lower appendage "+a.innovation+" / "+k);limb.layer=9;limb.transform.SetParent(parent);
                    limb.transform.rotation=lowerRotation;limb.transform.position=hipWorld+upperRotation*Vector3.down*segment+lowerRotation*Vector3.down*segment*.5f;
                    var col=limb.AddComponent<CapsuleCollider>();col.radius=a.thickness;col.height=Mathf.Max(segment,a.thickness*2);col.sharedMaterial=surface;
                    Part("Lower tissue",sphere,Vector3.zero,new Vector3(a.thickness*2,segment,a.thickness*2),limb.transform,skinMaterial,block);
                    var foot=new GameObject("Foot contact").transform;foot.SetParent(limb.transform,false);foot.localPosition=Vector3.down*segment*.5f;
                    foot.gameObject.layer=9;var footCollider=foot.gameObject.AddComponent<SphereCollider>();footCollider.radius=a.thickness*1.35f;
                    var grip=new PhysicsMaterial("Foot grip") {dynamicFriction=.85f,staticFriction=1,frictionCombine=PhysicsMaterialCombine.Minimum};
                    footCollider.sharedMaterial=grip;col.sharedMaterial=grip;view.grips.Add(grip);
                    Part("Foot pad",sphere,Vector3.zero,new Vector3(a.thickness*2.7f,a.thickness*1.8f,a.thickness*3),foot,skinMaterial,block);
                    Physics.SyncTransforms();var upperBody=upper.AddComponent<Rigidbody>();var rb=limb.AddComponent<Rigidbody>();
                    foreach(var segmentBody in new[]{upperBody,rb}){
                        segmentBody.mass=Mathf.Max(.012f,segment*a.thickness*a.thickness*35);segmentBody.angularDamping=.5f;segmentBody.maxAngularVelocity=6;
                        segmentBody.solverIterations=16;segmentBody.solverVelocityIterations=8;segmentBody.ResetCenterOfMass();segmentBody.ResetInertiaTensor();
                    }
                    var joint=upper.AddComponent<HingeJoint>();joint.autoConfigureConnectedAnchor=false;joint.axis=Vector3.right;
                    joint.anchor=Vector3.up*segment*.5f;joint.connectedAnchor=hip;joint.connectedBody=view.body;
                    joint.useLimits=true;joint.limits=new JointLimits{min=-60,max=70};joint.useMotor=false;
                    var knee=limb.AddComponent<HingeJoint>();knee.autoConfigureConnectedAnchor=false;knee.axis=Vector3.right;
                    knee.anchor=Vector3.up*segment*.5f;knee.connectedAnchor=Vector3.down*segment*.5f;knee.connectedBody=upperBody;
                    knee.useLimits=true;knee.limits=new JointLimits{min=-65,max=65};knee.useMotor=false;
                    view.upperLimbs.Add(upperBody);view.limbs.Add(rb);view.joints.Add(joint);view.knees.Add(knee);view.feet.Add(foot);view.phases.Add(a.phase+k*Mathf.PI*.5f);
                    if(a.length>c.genome.size*(.75f*c.genome.bodyDepth+a.height)+.015f)view.walkingFeet++;
                }
            }
            var own=new List<Collider>(go.GetComponentsInChildren<Collider>());
            foreach(var l in view.limbs)own.AddRange(l.GetComponentsInChildren<Collider>());foreach(var l in view.upperLimbs)own.AddRange(l.GetComponentsInChildren<Collider>());
            foreach(var a in own)foreach(var b in own)if(a!=b)Physics.IgnoreCollision(a,b);
            Physics.SyncTransforms();view.body.ResetCenterOfMass();view.body.ResetInertiaTensor();
            view.totalMass=view.body.mass;foreach(var l in view.limbs)view.totalMass+=l.mass;foreach(var l in view.upperLimbs)view.totalMass+=l.mass;
            return view;
        }
        static GameObject Part(string name,Mesh mesh,Vector3 position,Vector3 scale,Transform parent,Material material,MaterialPropertyBlock block)
        {
            var g=new GameObject(name);g.transform.SetParent(parent,false);g.transform.localPosition=position;g.transform.localScale=scale;
            g.AddComponent<MeshFilter>().sharedMesh=mesh;var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=material;if(block!=null)r.SetPropertyBlock(block);return g;
        }
        bool GroundNear(Vector3 position,float distance)
            => physicsScene.Raycast(position+Vector3.up*.025f,Vector3.down,out _,distance+.035f,~(1<<9),QueryTriggerInteraction.Ignore);
        public void Read(Creature c)
        {
            if(body.IsSleeping()){
                c.actualSpeed=0;c.velocity=c.angularVelocity=Vector3.zero;c.mobilityAverage=Mathf.Lerp(c.mobilityAverage,0,.004f);
                c.motion=grounded?(c.feeding!="未进食"?"原地进食 · 腹部着地":"原地停留 · 腹部着地"):(c.feeding!="未进食"?"原地进食 · 足部支撑":"原地停留 · 足部支撑");return;
            }
            Vector3 p=body.position;
            if(float.IsNaN(p.x)||float.IsNaN(p.y)||float.IsNaN(p.z))throw new Exception("Invalid physics for creature "+c.id);
            c.position=new Vector2(p.x,p.z);c.distance+=(c.position-previous).magnitude;previous=c.position;
            c.bodyHeight=p.y;c.rotation=body.rotation;c.velocity=body.linearVelocity;c.angularVelocity=body.angularVelocity;
            if(c.genome.WingCount>0&&c.liftRatio>.65f&&body.linearVelocity.y>-.2f)c.maxFlightHeight=Mathf.Max(c.maxFlightHeight,p.y-c.GroundHeight(c.position));
            c.actualSpeed=new Vector2(body.linearVelocity.x,body.linearVelocity.z).magnitude;c.totalMass=totalMass;
            Vector3 intent=LocomotionIntent.Direction(c,body.position);
            Vector2 goal=new Vector2(intent.x,intent.z);
            float progress=Vector2.Dot(new Vector2(body.linearVelocity.x,body.linearVelocity.z),goal);
            c.mobilityAverage=Mathf.Lerp(c.mobilityAverage,progress,.004f);
            c.groundedFeet=0;
            for(int i=0;i<feet.Count;i++)if(GroundNear(feet[i].position,feet[i].GetComponent<SphereCollider>().radius+.015f))c.groundedFeet++;
            grounded=false;
            foreach(var box in bodyColliders){
                for(int x=-1;x<=1&&!grounded;x+=2)for(int z=-1;z<=1;z+=2){
                    Vector3 bottom=box.transform.TransformPoint(box.center+new Vector3(x*box.size.x,-box.size.y,z*box.size.z)*.5f);
                    if(physicsScene.Raycast(bottom+Vector3.up*.025f,Vector3.down,out _,.06f,~(1<<9),QueryTriggerInteraction.Ignore)){grounded=true;break;}
                }
                if(grounded)break;
            }
            c.motion=walkingFeet>=2?(c.groundedFeet>0?(c.age>10 && c.mobilityAverage<.008f?"关节步态 · 受阻":"关节驱动步行"):"步行失去支撑"):grounded?"缓慢蠕动":"失去支撑";
            c.turnEfficiency=c.genome.flexibility/(1+body.inertiaTensor.y/Mathf.Max(.005f,body.mass*c.genome.size*c.genome.size));
            contactRig?.Read(c);
            if(!LocomotionIntent.Moving(c)&&grounded)c.motion=c.feeding!="未进食"?"原地进食 · 腹部着地":"原地停留 · 腹部着地";
            if(flightRig!=null&&!grounded&&c.groundedFeet==0)c.motion=c.flightState;
        }
        // Isolated local-scene QA supplies the same contact predicate that Read obtains from world raycasts.
        public void DriveContactFixture(Creature c,Simulation sim,float dt,float time,bool contact){grounded=contact;Drive(c,sim,dt,time);}
        public void Drive(Creature c,Simulation sim,float dt,float time)
        {
            bool wantsMotion=LocomotionIntent.Moving(c)||c.flightRequested||c.breedingPartner!=0;
            if(body.IsSleeping()){
                if(!wantsMotion&&!(contactRig!=null&&contactRig.anatomicalSupport&&ForagingPosture.NeedsAdjustment(c,sim,body.position,body.rotation)))return;
                body.WakeUp();idleSeconds=0;
            }
            if(!wantsMotion&&grounded&&body.linearVelocity.sqrMagnitude<.000004f&&body.angularVelocity.sqrMagnitude<.0001f){
                idleSeconds+=dt;if(idleSeconds>1&&!ForagingPosture.NeedsAdjustment(c,sim,body.position,body.rotation)){body.Sleep();return;}
            }else idleSeconds=0;
            flightRig?.Drive(c,sim,dt,grounded);
            if(contactRig!=null){contactRig.Drive(c,sim,dt,time);if(contactRig.walkingActive)return;}
            if(contactRig!=null && !grounded)return;
            Vector3 desired=LocomotionIntent.Direction(c,body.position);
            float energyFactor=Mathf.Clamp01(c.energy/Mathf.Max(.05f,capacity*.2f))*(1-c.flightAllocation);
            Vector3 angular=body.angularVelocity;
            Vector3 yaw=Vector3.Cross(body.rotation*Vector3.forward,desired);
            float turn=Mathf.Clamp(yaw.y*1.6f-angular.y*.45f,-1,1)*c.turnEfficiency*motorStrength*energyFactor;
            body.AddTorque(Vector3.up*turn);
            bool walking=walkingFeet>=2;
            Vector3 surfaceNormal=Vector3.up;
            float reach=c.genome.size+1;
            if(physicsScene.Raycast(body.position,Vector3.down,out var terrain,reach,~(1<<9),QueryTriggerInteraction.Ignore))
                surfaceNormal=walking?terrain.normal:Vector3.up;
            Vector3 upright=Vector3.Cross(body.rotation*Vector3.up,surfaceNormal);
            float posturalBudget=3*motorArea*energyFactor;
            Vector3 balance=Vector3.ClampMagnitude(upright*8-angular*.8f,posturalBudget);
            balance.y=0;body.AddTorque(balance);
            float spent=MovementEnergy.Posture(turn*angular.y,Vector3.Dot(balance,angular),dt);
            if(!walking && grounded)
            {
                // Peristaltic thrust only with ground contact, no rolling rotation or air propulsion.
                Vector3 flat=new Vector3(body.linearVelocity.x,0,body.linearVelocity.z);
                Vector3 error=desired*(.04f*c.genome.speed)-flat;
                // A belly actuator cannot brake propulsion generated by functional feet.
                if(contactRig!=null&&contactRig.assisting&&desired.sqrMagnitude>.1f){float along=Vector3.Dot(error,desired);if(along<0)error-=desired*along;}
                float muscleBudget=3f*forceArea*energyFactor*(1-(contactRig?.crawlAllocation??0));
                Vector3 normal=Vector3.up;
                if(physicsScene.Raycast(body.position,Vector3.down,out var contact,c.genome.size+.15f,~(1<<9),QueryTriggerInteraction.Ignore))normal=contact.normal;
                Vector3 gravityAlongSlope=Vector3.ProjectOnPlane(Physics.gravity*body.mass,normal);
                Vector3 force=Vector3.ClampMagnitude(error*2-gravityAlongSlope,muscleBudget)/(1+limbs.Count*.12f);
                force=Vector3.ProjectOnPlane(force,normal);
                body.AddForce(force);
                spent+=(Mathf.Abs(Vector3.Dot(force,flat))+.04f*force.magnitude)*dt*.15f;
            }
            // Total torque budget is shared across limbs; adding limbs cannot create free muscle power.
            float perLimb=limbs.Count==0?0:7f*motorArea*energyFactor/limbs.Count;
            int supports=0;
            if(walking)for(int i=0;i<limbs.Count;i++)
            {
                float cycle=Mathf.Repeat((time*c.genome.speed*4+phases[i])/(Mathf.PI*2),1);
                if(cycle<.75f && GroundNear(feet[i].position,feet[i].GetComponent<SphereCollider>().radius+.01f))supports++;
            }
            Vector3 traction=Vector3.zero;
            if(supports>0)
            {
                Vector3 flat=new Vector3(body.linearVelocity.x,0,body.linearVelocity.z);
                Vector3 request=(desired*.3f*c.genome.speed-flat)*1.6f-Vector3.ProjectOnPlane(Physics.gravity*totalMass,surfaceNormal);
                float budget=.9f*motorArea*energyFactor/(1+limbs.Count*.03f);
                traction=Vector3.ProjectOnPlane(Vector3.ClampMagnitude(request,budget),surfaceNormal)/supports;
            }
            for(int i=0;i<limbs.Count;i++)
            {
                var lower=limbs[i];var upper=upperLimbs[i];
                float length=Vector3.Distance(feet[i].position,lower.position)*4;
                float segment=length*.5f;
                float phase=time*c.genome.speed*4+phases[i];
                float cycle=Mathf.Repeat(phase/(Mathf.PI*2),1);
                bool stance=cycle<.75f;
                float swing=stance?0:(cycle-.75f)/.25f;
                float z=length*.30f*(stance?1-2*cycle/.75f:-1+2*swing);
                float footLift=stance?0:Mathf.Sin(swing*Mathf.PI)*length*.28f;
                float y=-length*.80f+footLift;
                // Match the foot trajectory to local ground rather than swinging through a horizontal plane.
                Vector3 hip=body.transform.TransformPoint(joints[i].connectedAnchor);
                Vector3 probe=hip+body.rotation*new Vector3(0,0,z);
                float footRadius=feet[i].GetComponent<SphereCollider>().radius;
                if(physicsScene.Raycast(probe+Vector3.up*length,Vector3.down,out var ground,length*3,~(1<<9),QueryTriggerInteraction.Ignore))
                {
                    Vector3 target=new Vector3(probe.x,ground.point.y+footRadius+footLift,probe.z);
                    Vector3 local=Quaternion.Inverse(body.rotation)*(target-hip);
                    y=local.y;z=local.z;
                }
                float distance=Mathf.Clamp(Mathf.Sqrt(z*z+y*y),length*.3f,length*.96f);
                float kneeTarget=Mathf.Acos(Mathf.Clamp((distance*distance-2*segment*segment)/(2*segment*segment),-1,1));
                float hipTarget=Mathf.Atan2(-z,-y)-Mathf.Atan2(segment*Mathf.Sin(kneeTarget),segment+segment*Mathf.Cos(kneeTarget));
                spent+=JointTorque(upper,body,hipTarget*Mathf.Rad2Deg,perLimb*.55f,dt);
                spent+=JointTorque(lower,upper,kneeTarget*Mathf.Rad2Deg,perLimb*.45f,dt);
                var mat=feet[i].GetComponent<Collider>().sharedMaterial;
                mat.dynamicFriction=stance?.9f:.02f;mat.staticFriction=mat.dynamicFriction;
                if(walking && stance && GroundNear(feet[i].position,footRadius+.01f))
                {
                    // A muscle force pair: momentum comes from foot-ground friction, never an air thruster.
                    // Equal and opposite forces keep the body/leg system's internal force sum at zero.
                    body.AddForceAtPosition(traction,hip);
                    lower.AddForceAtPosition(-traction,feet[i].position);
                    Vector3 relativeVelocity=body.GetPointVelocity(hip)-lower.GetPointVelocity(feet[i].position);
                    spent+=(Mathf.Abs(Vector3.Dot(traction,relativeVelocity))+.03f*traction.magnitude)*dt*.15f;
                }
            }
            c.work+=Mathf.Max(0,spent);sim.Charge(c,Mathf.Max(0,spent));
        }
        float JointTorque(Rigidbody limb,Rigidbody parent,float target,float budget,float dt)
        {
            Quaternion relative=Quaternion.Inverse(parent.rotation)*limb.rotation;
            float angle=2*Mathf.Atan2(relative.x,relative.w)*Mathf.Rad2Deg;
            Vector3 axis=parent.rotation*Vector3.right;
            float velocity=Vector3.Dot(limb.angularVelocity-parent.angularVelocity,axis);
            float torque=Mathf.Clamp(Mathf.DeltaAngle(angle,target)*Mathf.Deg2Rad*6-velocity*.3f,-budget,budget);
            limb.AddTorque(axis*torque);parent.AddTorque(-axis*torque);
            return (Mathf.Abs(torque*velocity)+Mathf.Abs(torque)*.03f)*dt*.006f;
        }
        public void Present(Creature c,float time,bool selected,Camera camera=null)
        {
            if(haloSelected!=selected){halo.SetActive(selected);haloSelected=selected;}flightRig?.Present();
            // Ground-level selection ring stays horizontal even when a body tilts.
            if(selected){halo.transform.rotation=Quaternion.identity;
                halo.transform.position=new Vector3(body.position.x,Mathf.Max(0,c.GroundHeight(new Vector2(body.position.x,body.position.z)))+.06f,body.position.z);}
            if(mouth)mouth.localScale=new Vector3(.12f,c.feeding!="未进食"?.055f+.025f*Mathf.Sin(time*13):.025f,.025f);
            // Physics remains active everywhere; update skin only where detail can be seen.
            if(!camera)camera=Camera.main;
            if(contactRig!=null&&(selected || skinRenderer&&skinRenderer.isVisible&&(!camera||camera.orthographicSize<35)))contactRig.Present();
            bool creeping=contactRig==null||!contactRig.anatomicalSupport;
            float pulse=creeping&&!BodyPlan.Expressed(c.genome)?1+Mathf.Sin(c.age*c.genome.speed*5+c.id)*.085f*Mathf.Clamp01(c.actualSpeed/.025f):1;
            skin.localScale=new Vector3(c.genome.size*c.genome.width*pulse,c.genome.size*1.15f*c.genome.bodyDepth/pulse,c.genome.size*c.genome.length);
        }
        public void Retire()
        {
            gameObject.SetActive(false);foreach(var limb in limbs)if(limb)limb.gameObject.SetActive(false);foreach(var limb in upperLimbs)if(limb)limb.gameObject.SetActive(false);
        }
        void OnDestroy()
        {
            foreach(var l in limbs)if(l)Destroy(l.gameObject);foreach(var l in upperLimbs)if(l)Destroy(l.gameObject);
            contactRig?.Dispose();flightRig?.Dispose();
            if(individualMesh){if(Application.isPlaying)Destroy(individualMesh);else DestroyImmediate(individualMesh);}
            foreach(var material in grips)if(material){if(Application.isPlaying)Destroy(material);else DestroyImmediate(material);}
        }
    }
    static class RigidbodyHelpers
    {
        public static void velocityCompat(this Rigidbody body,Vector3 velocity,Vector3 angular)
        {body.linearVelocity=velocity;body.angularVelocity=angular;}
    }
}
