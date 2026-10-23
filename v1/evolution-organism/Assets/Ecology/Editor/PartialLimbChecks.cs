using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace Ecology.Editor
{
    public static class PartialLimbChecks
    {
        [Serializable] public class Result {public string name;public float forward,path,mass,muscle,energySpent,remainingEnergy,footTravel,maxTilt,supportRatio,contactResidual;public int contacts;public bool walking,assisting;public double energyError;}
        static Genome Gene(int index)
        {
            var g=new Genome{size=.3f,width=1,length=1,density=.95f,muscle=.75f,metabolism=.8f,speed=1,sense=10,hue=.4f};
            if(index==1)g.appendages.Add(new Appendage{innovation=1,paired=true,along=0,height=0,length=.04f,thickness=.025f});
            if(index==2)g.appendages.Add(new Appendage{innovation=1,paired=true,along=0,height=-.45f,length=.2f,thickness=.035f});
            if(index==3)for(int i=0;i<12;i++)g.appendages.Add(new Appendage{innovation=i+1,paired=true,along=-.7f+i*.12f,height=-.45f,length=.2f,thickness=.08f,phase=i*.6f});
            if(index>=4)for(int i=0;i<2;i++)g.appendages.Add(new Appendage{innovation=i+1,paired=true,along=i==0?-.55f:.55f,height=0,length=index==4?.5f:.4f,thickness=.05f,phase=i*Mathf.PI});
            if(index==5)g.muscle=1.6f;
            return g;
        }
        public static object Run()
        {
            if(!Application.isPlaying)throw new Exception("Partial limb dynamics requires Play mode.");
            Directory.CreateDirectory("Validation/development-v18");var demo=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();
            var scene=SceneManager.CreateScene("Partial appendage force verification / "+Guid.NewGuid().ToString("N"),new CreateSceneParameters(LocalPhysicsMode.Physics3D));var physics=scene.GetPhysicsScene();var root=new GameObject("Partial limb verification");SceneManager.MoveGameObjectToScene(root,scene);
            var makeBlob=typeof(EcologyDemo).GetMethod("MakeBlob",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            var blob=(Mesh)makeBlob.Invoke(demo,new object[]{false});var sphere=(Mesh)makeBlob.Invoke(demo,new object[]{true});var views=new List<PhysicsCreature>();var worlds=new List<Simulation>();var results=new List<Result>();
            try{
                var platform=GameObject.CreatePrimitive(PrimitiveType.Cube);platform.transform.SetParent(root.transform);platform.transform.position=new Vector3(2040,999.9f,2040);platform.transform.localScale=new Vector3(240,.2f,240);
                for(int i=0;i<6;i++){
                    var sim=FlightExamples.World();worlds.Add(sim);var g=Gene(i);var c=FlightExamples.Animal(g,i+1,new Vector3(2000+i*8,1000+BodyPlan.BellyDepth(g)+.04f,2000),sim,0,30);c.flightRequested=false;
                    var view=PhysicsCreature.Create(c,root.transform,blob,sphere,demo.slime,demo.dark,demo.light,true);views.Add(view);results.Add(new Result{name=new[]{"bare","unreachable-stubs","functional-pair","heavy-24-legs","four-leg-low-support","four-leg-supported-walker"}[i],mass=view.body.mass,muscle=g.muscle});
                }
                Physics.SyncTransforms();
                for(int tick=0;tick<6000;tick++){
                    for(int i=0;i<6;i++){var c=worlds[i].state.creatures[0];views[i].Read(c);views[i].Drive(c,worlds[i],.01f,tick*.01f);worlds[i].Charge(c,worlds[i].MaintenancePerSecond(c)*.01f);worlds[i].state.time+=.01f;}
                    physics.Simulate(.01f);
                    for(int i=0;i<6;i++){var v=views[i];var r=results[i];r.maxTilt=Mathf.Max(r.maxTilt,Vector3.Angle(v.body.rotation*Vector3.up,Vector3.up));if(v.contactRig.grounded>0)r.contacts++;}
                }
                for(int i=0;i<6;i++){var c=worlds[i].state.creatures[0];views[i].Read(c);worlds[i].AssertInvariants();var r=results[i];r.forward=c.position.y-2000;r.path=c.distance;r.energySpent=c.energySpent;r.remainingEnergy=c.energy;r.footTravel=views[i].contactRig.footTravel;r.energyError=worlds[i].EnergyError();r.supportRatio=c.supportRatio;r.contactResidual=c.contactResidual;r.walking=views[i].contactRig.walkingActive;r.assisting=views[i].contactRig.assisting;}
                bool passed=results[0].forward>1&&results[2].forward>results[0].forward*1.15f&&results[2].footTravel>.2f&&results[2].contacts>0&&results[1].forward<results[2].forward&&results[4].forward>1&&results[5].forward>1&&results[5].footTravel>.5f;
                var report=new{passed,seconds=60,dt=.01f,artificialSpeedBonus=false,sharedMuscleBudget=true,normalReactionAndFriction=true,cases=results};File.WriteAllText("Validation/development-v18/partial-limb-motion.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
            }finally{foreach(var v in views){v.Retire();UnityEngine.Object.DestroyImmediate(v.gameObject);}UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(blob);UnityEngine.Object.DestroyImmediate(sphere);SceneManager.UnloadSceneAsync(scene);}
        }
    }
}
