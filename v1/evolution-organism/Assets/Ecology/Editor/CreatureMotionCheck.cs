using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
namespace Ecology.Editor
{
    public static class CreatureMotionCheck
    {
        [Serializable] public class Case
        {
            public string name,motion;public float seconds,netDistance,forward,path,footTravel,work,supportRatio,meanSpeed,remaining;public int contactFrames,supportingLegs;public bool anatomicalSupport;
        }
        [Serializable] public class Report {public int creature=3345;public bool passed;public Case[] cases;}
        public static void Run(string suffix)
        {
            try {
                var d=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();d.paused=true;
                var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                var blob=(Mesh)typeof(EcologyDemo).GetField("blobMesh",flags).GetValue(d);var sphere=(Mesh)typeof(EcologyDemo).GetField("sphereMesh",flags).GetValue(d);
                string json=File.ReadAllText("../../Validation/creature-3345-original.json");var original=JsonUtility.FromJson<Creature>(json);var reports=new List<Case>();
                for(int kind=0;kind<5;kind++){
                    var c=JsonUtility.FromJson<Creature>(json);Vector2 source=c.position;
                    var ground=new GameObject("3345 isolated terrain");ground.transform.position=new Vector3(350,80,350);
                    if(kind!=3){var box=ground.AddComponent<BoxCollider>();box.center=new Vector3(0,-.5f,0);box.size=new Vector3(80,1,80);}
                    else {
                        const int n=81;var verts=new Vector3[n*n];var tris=new List<int>();
                        for(int z=0;z<n;z++)for(int x=0;x<n;x++){
                            var p=new Vector2((x-40)*.5f,(z-40)*.5f);int i=z*n+x;verts[i]=new Vector3(p.x,Simulation.Height(source+p)-Simulation.Height(source),p.y);
                            if(x<n-1&&z<n-1){tris.Add(i);tris.Add(i+n);tris.Add(i+1);tris.Add(i+1);tris.Add(i+n);tris.Add(i+n+1);}
                        }
                        var mesh=new Mesh{vertices=verts,triangles=tris.ToArray()};mesh.RecalculateNormals();ground.AddComponent<MeshCollider>().sharedMesh=mesh;
                    }
                    c.position=new Vector2(350,350);c.goal=c.position+(kind==0?Vector2.zero:kind==1?new Vector2(-.00009f,-.00007f):Vector2.up*(kind==4?1:15));
                    c.velocity=c.angularVelocity=Vector3.zero;c.bodyHeight=80+BodyPlan.BellyDepth(c.genome)+.04f;
                    c.energy=Simulation.CapacityForGenome(c.genome);c.work=0;c.distance=0;c.mobilityAverage=0;c.breedingPartner=0;
                    var state=new WorldState{seed=20261013,rng=123};state.creatures.Add(c);state.injectedEnergy=(double)c.energy+c.tissueEnergy;
                    var sim=new Simulation(state){externalMotion=true};var view=PhysicsCreature.Create(c,ground.transform,blob,sphere,d.slime,d.dark,d.light,true);Physics.SyncTransforms();
                    var report=new Case{name=new[]{"idle flat","epsilon target flat","15m target flat","15m target natural terrain","1m target arrival"}[kind],seconds=60,anatomicalSupport=view.contactRig.anatomicalSupport,supportingLegs=Simulation.SupportingLegs(c.genome)};
                    Vector2 start=c.position;
                    for(int i=0;i<6000;i++){
                        view.Read(c);view.Drive(c,sim,.01f,(float)(original.age+i*.01));Physics.Simulate(.01f);view.Present(c,i*.01f,false);
                        if(view.contactRig.grounded>0)report.contactFrames++;report.meanSpeed+=c.actualSpeed/6000;
                    }
                    view.Read(c);report.remaining=(c.goal-c.position).magnitude;report.netDistance=(c.position-start).magnitude;report.forward=c.position.y-start.y;report.path=c.distance;report.footTravel=view.contactRig.footTravel;report.work=c.work;report.motion=c.motion;report.supportRatio=c.supportRatio;
                    reports.Add(report);view.Retire();UnityEngine.Object.DestroyImmediate(view.gameObject);
                    if(kind==3)UnityEngine.Object.DestroyImmediate(ground.GetComponent<MeshCollider>().sharedMesh);UnityEngine.Object.DestroyImmediate(ground);
                }
                bool passed=reports[0].path<.05f&&reports[1].path<.05f&&reports[0].footTravel<.01f&&reports[1].footTravel<.01f&&reports[2].forward>5&&reports[3].forward>3&&reports[4].remaining<LocomotionIntent.ArrivalRadius(original.genome)+.03f;
                File.WriteAllText("Validation/creature-3345-motion-"+suffix+".json",JsonUtility.ToJson(new Report{passed=passed,cases=reports.ToArray()},true));
                if(suffix!="before"&&!passed)throw new Exception("3345 locomotion regression failed");
            }catch(Exception e){File.WriteAllText("Validation/creature-3345-motion-"+suffix+"-error.txt",e.ToString());Debug.LogException(e);}
        }
    }
}
