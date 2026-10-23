using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
namespace Ecology
{
    // Isolated mechanical trial: actual production body, contact forces, terrain collider and fixed PhysX ticks.
    public sealed class RuntimeNavigationCheck:MonoBehaviour
    {
        public static string Path=>RuntimeEcologyCheck.Argument("-ecology-navigation-check");
        [Serializable] class Result{public bool passed,noWater=true,energyConserved,memoryCheck,usedMemory;public Vector3 bodyPosition,velocity,direction;public string motion;public bool rayHit;public float work,energy;public float duration,distance,remaining,minGround=9999,routeLength;public int expansions,rememberedLandmarks,memoryVisits;public double energyError;public string route;}
        IEnumerator Start()
        {
            var d=GetComponent<EcologyDemo>();d.paused=true;Application.targetFrameRate=-1;const float floor=2002;var origin=new Vector2(1600,1600);
            bool memoryCheck=Array.IndexOf(Environment.GetCommandLineArgs(),"-ecology-navigation-memory")>=0;
            float Height(Vector2 p){var q=p-origin;return Mathf.Abs(q.x)<(memoryCheck?2:1.5f)&&Mathf.Abs(q.y)<(memoryCheck?12:3)?1999:floor;}
            var nav=new GroundNavigator(Height,2000,false);var root=new GameObject("Isolated terrain navigation check");
            const int side=81;var vertices=new Vector3[side*side];var triangles=new int[(side-1)*(side-1)*6];int at=0;
            for(int z=0;z<side;z++)for(int x=0;x<side;x++){var p=origin+new Vector2((x-40)*.5f,(z-40)*.5f);vertices[z*side+x]=new Vector3(p.x,Height(p),p.y);if(x==side-1||z==side-1)continue;int a=z*side+x,b=a+1,c=a+side,e=c+1;triangles[at++]=a;triangles[at++]=c;triangles[at++]=b;triangles[at++]=b;triangles[at++]=c;triangles[at++]=e;}
            var mesh=new Mesh{vertices=vertices,triangles=triangles};mesh.RecalculateNormals();root.AddComponent<MeshCollider>().sharedMesh=mesh;
            var g=new Genome{size=.3f,muscle=1,metabolism=1,speed=1,sense=20,caution=1};
            if(memoryCheck){g.muscle=.75f;g.metabolism=.8f;g.density=.95f;g.sense=5;g.appendages.Add(new Appendage{innovation=1,paired=true,along=0,height=-.45f,length=.2f,thickness=.035f});}
            var creature=new Creature{id=1,genome=g,energy=Simulation.CapacityForGenome(g)*.95f,position=origin+Vector2.left*(memoryCheck?6:5),goal=origin+Vector2.right*(memoryCheck?6:5),bodyHeight=floor+BodyPlan.BellyDepth(g)+.02f};creature.tissueEnergy=Simulation.TissueForGenome(g);creature.health=Simulation.MaxHealth(creature);
            if(memoryCheck){
                // Explicit mechanical fixture: a pre-learned detour, not natural-world knowledge.
                creature.travelMemory=new TraversalMemory();creature.travelMemory.Observe(creature,nav,true);var start=creature.position;
                foreach(var end in new[]{origin+new Vector2(-6,-16),origin+new Vector2(6,-16),origin+new Vector2(6,0)}){
                    var from=creature.position;int ticks=Mathf.CeilToInt((end-from).magnitude);
                    for(int i=1;i<=ticks;i++){var p=Vector2.Lerp(from,end,i/(float)ticks);creature.distance+=(p-creature.position).magnitude;creature.position=p;creature.age+=2.1f;creature.travelMemory.Observe(creature,nav,true);}
                }
                creature.position=start;creature.distance=creature.age=0;creature.travelMemory.last=-1;creature.travelMemory.nextObservationAt=0;
            }
            var sim=FlightExamples.World();sim.state.creatures.Add(creature);sim.state.injectedEnergy+=creature.energy+creature.tissueEnergy;
            var flags=BindingFlags.NonPublic|BindingFlags.Instance;var view=PhysicsCreature.Create(creature,root.transform,(Mesh)typeof(EcologyDemo).GetField("blobMesh",flags).GetValue(d),(Mesh)typeof(EcologyDemo).GetField("sphereMesh",flags).GetValue(d),d.slime,d.dark,d.light,true);
            var result=new Result{memoryCheck=memoryCheck,rememberedLandmarks=creature.travelMemory?.nodes.Count??0};float dt=memoryCheck?.01f:.02f;float time=0;var list=new List<Creature>{creature};
            while(time<1000&&(creature.goal-creature.position).magnitude>.25f&&creature.energy>.02f){
                double deadline=Time.realtimeSinceStartupAsDouble+.1;
                do{
                    view.Read(creature);if(Mathf.RoundToInt(time/dt)%Mathf.RoundToInt(.1f/dt)==0)nav.Update(list);result.usedMemory|=creature.navigation?.usingMemory==true;view.Drive(creature,sim,dt,time);Physics.Simulate(dt);view.Read(creature);sim.Charge(creature,sim.MaintenancePerSecond(creature)*dt);time+=dt;creature.age=time;
                    float ground=Height(creature.position);result.minGround=Mathf.Min(result.minGround,ground);if(ground<2000)result.noWater=false;
                }while(Time.realtimeSinceStartupAsDouble<deadline&&time<1000&&(creature.goal-creature.position).magnitude>.25f&&creature.energy>.02f);
                yield return null;
            }
            result.bodyPosition=view.body.position;result.velocity=view.body.linearVelocity;result.direction=LocomotionIntent.Direction(creature,view.body.position);result.motion=creature.motion;result.work=creature.work;result.energy=creature.energy;result.rayHit=Physics.Raycast(view.body.position,Vector3.down,1,~(1<<9));
            result.duration=time;result.distance=creature.distance;result.remaining=(creature.goal-creature.position).magnitude;result.expansions=nav.totalExpansions;result.memoryVisits=nav.totalTravelVisits;result.routeLength=creature.navigation?.length??0;result.route=creature.navigation?.Description;result.energyError=sim.EnergyError();result.energyConserved=Math.Abs(result.energyError)<.001;result.passed=result.remaining<.25f&&result.noWater&&result.energyConserved&&(!memoryCheck||result.usedMemory&&result.distance>30);
            File.WriteAllText(Path,JsonUtility.ToJson(result,true));view.Retire();Destroy(view.gameObject);Destroy(root);Destroy(mesh);yield return null;Application.Quit(0);
        }
    }
}
