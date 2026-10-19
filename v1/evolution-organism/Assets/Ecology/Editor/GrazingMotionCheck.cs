using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
namespace Ecology.Editor
{
    public static class GrazingMotionCheck
    {
        public static void Run()
        {
            GameObject ground=null;PhysicsCreature view=null;
            try{
                if(!UnityEditor.EditorApplication.isPlaying)throw new InvalidOperationException("Physical checks require running Play mode");var d=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();d.paused=true;
                var c=JsonUtility.FromJson<Creature>(File.ReadAllText("../../Validation/creature-3345-original.json"));
                var source=c.position;c.disperseUntil=c.foodPlanUntil=0;c.foodPlanCell=-1;c.energy=Simulation.CapacityForGenome(c.genome);c.health=Simulation.MaxHealth(c);c.velocity=c.angularVelocity=Vector3.zero;c.wingJoints.Clear();c.distance=c.work=0;c.decisionTimer=0;c.cooldown=10000;c.goal=c.position;c.breedingPartner=c.mateTarget=c.preyTarget=c.threatTarget=0;
                var sim=FlightExamples.World();sim.state.creatures.Add(c);sim.state.injectedEnergy+=c.energy+c.tissueEnergy;
                int cell=VegetationField.Index(c.position);for(int z=-3;z<=3;z++)for(int x=-3;x<=3;x++){
                    int index=cell+z*VegetationField.Side+x;double stock=ResourcePatch.At(index,sim.state.seed).grass;sim.state.grass[index]=stock;sim.state.injectedEnergy+=stock;
                }
                ground=new GameObject("Isolated real-terrain grazing");ground.transform.position=new Vector3(source.x,0,source.y);
                const int n=81;var v=new Vector3[n*n];var triangles=new List<int>();
                for(int z=0;z<n;z++)for(int x=0;x<n;x++){
                    int i=z*n+x;var p=new Vector2((x-40)*.5f,(z-40)*.5f);v[i]=new Vector3(p.x,Simulation.Height(source+p),p.y);
                    if(x<n-1&&z<n-1){triangles.Add(i);triangles.Add(i+n);triangles.Add(i+1);triangles.Add(i+1);triangles.Add(i+n);triangles.Add(i+n+1);}
                }
                var mesh=new Mesh{vertices=v,triangles=triangles.ToArray()};mesh.RecalculateNormals();ground.AddComponent<MeshCollider>().sharedMesh=mesh;
                var flags=BindingFlags.Instance|BindingFlags.NonPublic;var blob=(Mesh)typeof(EcologyDemo).GetField("blobMesh",flags).GetValue(d);var sphere=(Mesh)typeof(EcologyDemo).GetField("sphereMesh",flags).GetValue(d);
                view=PhysicsCreature.Create(c,ground.transform,blob,sphere,d.slime,d.dark,d.light,true);Physics.SyncTransforms();
                var visited=new HashSet<int>();int sleepingFrames=0,wakes=0,movingFrames=0;bool wasSleeping=false;float maxTarget=0;
                for(int i=0;i<15000;i++){
                    view.Read(c);if(i%5==0)sim.Step();if(sim.state.creatures.Count==0)throw new Exception("Forager died in movement fixture");
                    maxTarget=Mathf.Max(maxTarget,(c.goal-c.position).magnitude);view.Drive(c,sim,.02f,c.age);Physics.Simulate(.02f);
                    bool sleeping=view.body.IsSleeping();if(sleeping)sleepingFrames++;if(wasSleeping&&!sleeping)wakes++;wasSleeping=sleeping;if(c.actualSpeed>.02f)movingFrames++;
                    var mouth=sim.Mouth(c);var mouthPoint=new Vector2(mouth.x,mouth.z);int at=VegetationField.Index(mouthPoint);visited.Add(at*LocalGrass.Count+LocalGrass.Slot(at,mouthPoint));
                }
                view.Read(c);sim.AssertInvariants();bool passed=visited.Count>2&&c.distance>3&&wakes>0&&sleepingFrames>0&&movingFrames>100;
                File.WriteAllText("Validation/local-grazing-physics.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{passed,creature=3345,seconds=300,netDistance=(c.position-source).magnitude,path=c.distance,visitedPatches=visited.Count,sleepingFrames,wakes,movingFrames,maxTarget,energy=c.energy,energyError=sim.EnergyError()},Newtonsoft.Json.Formatting.Indented));
                if(!passed)throw new Exception("Grazing motion/wake regression failed");
            }catch(Exception e){File.WriteAllText("Validation/local-grazing-physics-error.txt",e.ToString());Debug.LogException(e);}
            finally{if(view){view.Retire();UnityEngine.Object.DestroyImmediate(view.gameObject);}if(ground){UnityEngine.Object.DestroyImmediate(ground.GetComponent<MeshCollider>().sharedMesh);UnityEngine.Object.DestroyImmediate(ground);}}
        }
    }
}
