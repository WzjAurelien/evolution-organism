using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
namespace Ecology.Editor
{
    public static class RevisionChecks
    {
        static void Require(bool value,string message){if(!value)throw new Exception(message);}
        static Simulation Couple()
        {
            var g=new Genome{size=.42f,width=1,length=1,density=1,muscle=1,speed=1,sense=10,metabolism=1,hue=.94f,saturation=.7f,brightness=.85f};
            var state=new WorldState{seed=20261013,rng=123,nextId=3,injectedEnergy=24};
            for(int i=0;i<2;i++)state.creatures.Add(new Creature{id=i+1,genome=g.Copy(),energy=12,age=120,distance=3,plantEaten=4,meals=2,generation=1,position=new Vector2(i*.3f,0),heading=Vector2.up});
            return new Simulation(state);
        }
        public static object Models()
        {
            var camera=new ObservationCamera{focus=new Vector3(120,4,-80)};camera.Rotate(new Vector2(80000,80000));Require(camera.pitch==8 && camera.yaw>=0 && camera.yaw<360,"Camera lower clamp");
            camera.Rotate(new Vector2(-90000,-90000));Require(camera.pitch==88,"Camera upper clamp");
            Vector3 original=camera.focus;float z=camera.zoom;camera.Zoom(120);Require(camera.zoom<z*.85f,"Wheel too weak");
            camera.following=true;camera.Release();Require(camera.focus==original && !camera.following && camera.zoom>z*.8f,"Release reset focus");
            camera.Pan(new Vector2(100,50),900);Require(camera.focus!=original,"Pan did not move");Require(camera.Position(_=>50).y>=52,"Camera underground");
            var sim=Couple();for(int i=0;i<20;i++)sim.Step();Require(sim.state.births==0 && sim.state.creatures[0].breedingProgress>1.8f,"Birth must take time");
            var restored=new Simulation(JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(sim.state)));
            for(int i=0;i<19;i++){sim.Step();restored.Step();}Require(sim.state.births==0,"Premature child");
            sim.Step();restored.Step();Require(sim.state.births==1 && restored.state.births==1 && sim.state.rng==restored.state.rng,"Timed birth/resume failed");sim.AssertInvariants();
            var boundary=Couple();boundary.externalMotion=true;
            foreach(var c in boundary.state.creatures){float before=c.energy;c.energy=Simulation.CapacityForGenome(c.genome)*.72f+.01f;boundary.state.spentEnergy+=(double)before-c.energy;c.distance=3;c.mobilityAverage=.009f;c.supportRatio=2;for(int j=0;j<2;j++)c.genome.appendages.Add(new Appendage{innovation=j+1,paired=true,length=.5f,thickness=.05f});}
            foreach(var c in boundary.state.creatures){double before=c.tissueEnergy;c.tissueEnergy=Simulation.TissueForGenome(c.genome);boundary.state.injectedEnergy+=c.tissueEnergy-before;}
            boundary.Step();foreach(var c in boundary.state.creatures)c.mobilityAverage=0;
            for(int i=0;i<39;i++)boundary.Step();Require(boundary.state.births==1,"Standing still/upkeep revoked admitted breeding");boundary.AssertInvariants();
            var interrupted=Couple();for(int i=0;i<20;i++)interrupted.Step();interrupted.state.creatures[1].position=new Vector2(8,0);interrupted.Step();Require(interrupted.state.births==0 && interrupted.state.creatures[0].breedingPartner==0,"Separation must cancel");
            var initial=new Simulation(20261013);float minDistance=float.MaxValue,minHue=1,maxHue=0;
            foreach(var a in initial.state.creatures){minHue=Mathf.Min(minHue,a.genome.hue);maxHue=Mathf.Max(maxHue,a.genome.hue);foreach(var b in initial.state.creatures)if(a!=b)minDistance=Mathf.Min(minDistance,(a.position-b.position).magnitude);}
            Require(minDistance>=5.999f && maxHue-minHue>.7f,"Founder spacing/color diversity");
            var wing=new WingShape{span=4,rootChord=1,tipChord=1,efficiency=.85f,stallDegrees=15};Quaternion attitude=Quaternion.Euler(-10,0,0);
            var load=WingAerodynamics.Evaluate(wing,Vector3.forward*10,Vector3.zero,attitude,Vector3.right,Vector3.zero);
            var twice=WingAerodynamics.Evaluate(wing,Vector3.forward*20,Vector3.zero,attitude,Vector3.right,Vector3.zero);
            var zero=WingAerodynamics.Evaluate(wing,Vector3.zero,Vector3.zero,attitude,Vector3.right,Vector3.zero);
            var twin=WingAerodynamics.Evaluate(wing,Vector3.forward*10,Vector3.zero,attitude,Vector3.left,Vector3.zero);
            var peak=WingAerodynamics.Evaluate(wing,Vector3.forward*10,Vector3.zero,Quaternion.Euler(-15,0,0),Vector3.zero,Vector3.zero);
            var stall=WingAerodynamics.Evaluate(wing,Vector3.forward*10,Vector3.zero,Quaternion.Euler(-40,0,0),Vector3.zero,Vector3.zero);
            var larger=wing;larger.span=8;larger.rootChord=larger.tipChord=2;
            var big=WingAerodynamics.Evaluate(larger,Vector3.forward*10,Vector3.zero,attitude,Vector3.zero,Vector3.zero);
            Require(zero.force==Vector3.zero && load.force.y>0 && Vector3.Dot(load.force,Vector3.forward)<0,"Aero directions / still air");
            Require(Mathf.Abs(twice.lift/load.lift-4)<.001f && Mathf.Abs(big.lift/load.lift-4)<.001f,"Aero dynamic pressure / area scaling");
            Require((load.moment+twin.moment).magnitude<.0001f && load.moment.z>0,"Paired wings must cancel roll");
            Require(stall.cl<peak.cl && stall.cd>peak.cd,"Stall polar must lose lift/increase drag");
            var cs=new List<LegContact>();foreach(int x in new[]{-1,1})foreach(int zc in new[]{-1,1})cs.Add(new LegContact{point=new Vector3(x*.3f,0,zc*.3f),normal=Vector3.up,hip=new Vector3(x*.3f,.4f,zc*.3f),knee=new Vector3(x*.3f,.2f,zc*.3f),friction=.6f,maxNormal=20,maxHipTorque=100,maxKneeTorque=100});
            var solution=ContactWrenchSolver.Solve(cs,new Vector3(0,.6f,0),new Vector3(2,10,0),Vector3.zero,.5f,180);
            Require(solution.residual<.03f,"Feasible contact wrench residual too high: "+solution.residual);
            for(int i=0;i<cs.Count;i++){float fn=Vector3.Dot(solution.forces[i],cs[i].normal);Require(fn>=0 && Vector3.ProjectOnPlane(solution.forces[i],cs[i].normal).magnitude<=.6f*fn+.0001f,"Friction cone violated");}
            for(int i=0;i<cs.Count;i++){var c=cs[i];c.maxNormal=1;cs[i]=c;}
            var overload=ContactWrenchSolver.Solve(cs,new Vector3(0,.6f,0),Vector3.up*100,Vector3.zero,.5f);
            var air=ContactWrenchSolver.Solve(new List<LegContact>(),Vector3.zero,Vector3.up*10,Vector3.zero,.5f);
            Require(overload.force.y<=4.001f && overload.residual>90 && air.force==Vector3.zero,"Overload / air thrust not constrained");
            var torqueLimited=new LegContact{normal=Vector3.up,point=Vector3.right,hip=Vector3.zero,knee=Vector3.zero,friction=.6f,maxNormal=100,maxHipTorque=.5f,maxKneeTorque=.25f};
            Require(ContactWrenchSolver.Project(torqueLimited,Vector3.up*10).magnitude<=.2501f,"Joint torque bound violated");
            var result=new {camera=true,timedBirth=true,midBreedingResume=true,cancelOnSeparation=true,colorRange=maxHue-minHue,founderMinDistance=minDistance,aerodynamicScaling=true,stall=true,wingPairBalance=true,contactResidual=solution.residual,overloadConstrained=true};
            Directory.CreateDirectory("Validation");File.WriteAllText("Validation/revision-v5-models.json",JsonUtility.ToJson(new ModelReport{founderMinDistance=minDistance,colorRange=maxHue-minHue,contactResidual=solution.residual,lift=load.lift,drag=load.drag,passed=true},true));return result;
        }
        [Serializable] class ModelReport {public bool passed;public float founderMinDistance,colorRange,contactResidual,lift,drag;}
        public static object InputBindings()
        {
            var d=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();if(d==null)throw new Exception("Enter Play mode first");d.paused=true;d.follow=false;
            var method=typeof(EcologyDemo).GetMethod("InputAndCamera",BindingFlags.Instance|BindingFlags.NonPublic);var mouse=Mouse.current;bool temporaryMouse=mouse==null;if(temporaryMouse)mouse=InputSystem.AddDevice<Mouse>();
            Vector2 pointer=new Vector2(Screen.width*.46f,Screen.height*.5f);
            Action<MouseState> input=state=>{InputSystem.QueueStateEvent(mouse,state);InputSystem.Update();method.Invoke(d,null);};
            float yaw=d.observer.yaw,pitch=d.observer.pitch;Vector3 focus=d.observer.focus;
            try{
                input(new MouseState{position=pointer,delta=new Vector2(30,20)}.WithButton(MouseButton.Middle));
                Require(d.observer.focus!=focus && d.observer.yaw==yaw && d.observer.pitch==pitch,"Middle button binding reversed");
                focus=d.observer.focus;input(new MouseState{position=pointer,delta=new Vector2(30,20)}.WithButton(MouseButton.Right));
                Require(d.observer.focus.x==focus.x && d.observer.focus.z==focus.z && d.observer.yaw!=yaw && d.observer.pitch!=pitch,"Right orbit binding reversed");
                float zoom=d.zoom;input(new MouseState{position=pointer,scroll=new Vector2(0,120)});Require(d.zoom<zoom*.85f,"Real input wheel too weak");
                int id=d.simulation.state.creatures[0].id;d.SearchAndLock("#"+id);Require(d.follow && d.selectedId==id,"ID lock failed");
                input(new MouseState{position=pointer});focus=d.observer.focus;d.ReleaseFollow();Require(!d.follow && d.observer.focus==focus,"Unlock jumped to origin");
                Directory.CreateDirectory("Validation");File.WriteAllText("Validation/revision-v5-input.json","{\"middlePan\":true,\"rightYawPitch\":true,\"wheel\":true,\"idSearch\":true,\"releaseKeepsPosition\":true}");
                return "Input routing passed";
            }finally{input(new MouseState{position=pointer});if(temporaryMouse)InputSystem.RemoveDevice(mouse);}
        }
    }
}
