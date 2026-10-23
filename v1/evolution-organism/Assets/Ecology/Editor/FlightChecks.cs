using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
namespace Ecology.Editor
{
    public static class FlightChecks
    {
        static void Check(bool value,string message){if(!value)throw new Exception(message);}
        public static object Rules()
        {
            var shape=FlightExamples.Gene(0).wings[0].Shape;var q=Quaternion.Euler(-10,0,0);
            var load=WingAerodynamics.Evaluate(shape,Vector3.forward*10,Vector3.zero,q,Vector3.right,Vector3.zero);
            var doubled=WingAerodynamics.Evaluate(shape,Vector3.forward*20,Vector3.zero,q,Vector3.right,Vector3.zero);
            Check(Mathf.Abs(doubled.lift/load.lift-4)<.001f,"Lift fails speed squared scaling");Check(Vector3.Dot(load.force,Vector3.forward)<0&&load.force.y>0,"Wrong lift or drag direction");
            Check(WingAerodynamics.Evaluate(shape,Vector3.zero,Vector3.zero,q,Vector3.zero,Vector3.zero).force==Vector3.zero,"Still wing produces free force");
            var sim=new Simulation(20261013);var g=FlightExamples.Gene(0);double wingMass=Simulation.TissueForGenome(g);var bare=g.Copy();bare.wings.Clear();Check(wingMass>Simulation.TissueForGenome(bare),"Wing tissue is free");
            var cross=typeof(Simulation).GetMethod("Cross",BindingFlags.Instance|BindingFlags.NonPublic);int expressed=0;for(int i=0;i<200;i++){object[] args={new Creature{genome=g},new Creature{genome=g},null};var child=(Genome)cross.Invoke(sim,args);foreach(var w in child.wings)WingGene.Validate(w);if(child.WingCount>0)expressed++;Check(child.OrganCount<=Simulation.OrganBudget,"Organ budget exceeded");}
            Check(expressed>100,"Wing inheritance disconnected");
            var c=new Creature{genome=g};c.wingJoints.Add(new WingJointState{innovation=1,side=1,stroke=.5f,damage=.3f});var snapshot=c.Snapshot();snapshot.genome.wings[0].span=.05f;snapshot.wingJoints[0].damage=1;Check(c.genome.wings[0].span==.8f&&c.wingJoints[0].damage==.3f,"Snapshot shares wing state");
            var restored=JsonUtility.FromJson<Creature>(JsonUtility.ToJson(c));Check(restored.wingJoints[0].stroke==.5f&&restored.genome.WingCount==4,"Wing save lost actuator state");
            // A reproducible v6 schema fixture; release checks must not depend on a personal runtime backup.
            var saved=new Simulation(20261013).state.Snapshot();saved.version=6;saved.realismRevision=0;int n=saved.creatures.Count;var migrated=new Simulation(saved);Check(migrated.state.version==9&&migrated.state.creatures.Count==n,"Migration lost population");foreach(var a in migrated.state.creatures)Check(a.genome.WingCount==0,"Migration injected wings into adults");
            var report=new {passed=true,wingedDescendants=expressed,migrationPopulation=n,speedSquared=true,zeroSpeedNoLift=true,wingMassPaid=true,isolatedSnapshot=true,actuatorResume=true};File.WriteAllText("Validation/flight-rules.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
        }
        public static object EcologyLinks()
        {
            var sim=FlightExamples.World();int cell=0;while(cell<VegetationField.Count&&VegetationField.LeafCapacity(cell,sim.state.seed)==0)cell++;Check(cell<VegetationField.Count,"No tree fixture");
            Vector2 tree=VegetationField.TreePoint(cell,sim.state.seed);float ground=Simulation.Height(tree);var c=FlightExamples.Animal(0,new Vector3(tree.x,ground+BodyPlan.BellyDepth(FlightExamples.Gene(0)),tree.y),sim);
            c.energy=Simulation.CapacityForGenome(c.genome)*.5f;sim.state.leaves[cell]=8;sim.Step();Check(c.leafGoal&&c.flightRequested&&c.goalHeight>ground+.8f,"Flyer never seeks canopy resource");
            c.position=tree;c.bodyHeight=ground+VegetationField.LeafHeight(cell,sim.state.seed)+.35f;float before=c.energy;double leafBefore=sim.state.leaves[cell];sim.Graze(c,.1f);Check(c.energy<=before&&Simulation.GutStock(c)>0&&sim.state.leaves[cell]<leafBefore,"Canopy contact fails to transfer leaf energy");
            sim.state.leaves[cell]=0;sim.state.grass[cell]=5;before=c.energy;sim.Graze(c,.1f);Check(c.energy==before,"Airborne animal eats ground grass remotely");
            c.age=120;c.cooldown=0;c.energy=Simulation.CapacityForGenome(c.genome);Check(sim.ReproductionBlocker(c)=="需要先着陆","Airborne mating ignores landing");
            var prey=c.Snapshot();prey.id=90;prey.bodyHeight+=100;var see=typeof(Simulation).GetMethod("CanSee",BindingFlags.Instance|BindingFlags.NonPublic);Check(!(bool)see.Invoke(sim,new object[]{c,prey}),"Detection ignores vertical distance");
            var report=new {passed=true,canopyTarget=true,leafContactPaid=true,noRemoteGrazing=true,landingBeforeMating=true,threeDimensionalDetection=true};File.WriteAllText("Validation/flight-ecology-links.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
        }
        public static object PassiveIntegration()
        {
            int count=0;for(int i=0;i<1000;i++){
                float angle=i*.137f;Vector3 v=new Vector3(0,Mathf.Sin(angle),Mathf.Cos(angle))*(1+i%70);var shape=FlightExamples.Gene(0).wings[0].Shape;var raw=WingAerodynamics.Evaluate(shape,v,Vector3.zero,Quaternion.identity,Vector3.zero,Vector3.zero);
                float mass=.001f+(i%20)*.03f,dt=i%2==0?.01f:.005f;Vector3 f=WingAerodynamics.StableForce(raw.force,v,Vector3.right,mass,dt);Check((v+f*dt/mass).sqrMagnitude<=v.sqrMagnitude+.01f,"Passive air solver creates kinetic energy");count++;
            }
            var report=new {passed=true,samples=count};File.WriteAllText("Validation/flight-passive-energy.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
        }
        [Serializable] public class Case {public string name;public float mass,maxHeight,heightAt4,heightAt8,endHeight,energySpent,maxSpeed,airborneSeconds,maxUpForce,maxRoll,damage;}
        [Serializable] public class Report {public Case[] cases;public double energyError;}
        public static object Dynamics(float along=0,float dt=.01f)
        {
            var demo=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();demo.paused=true;var flags=BindingFlags.Instance|BindingFlags.NonPublic;var blob=(Mesh)typeof(EcologyDemo).GetField("blobMesh",flags).GetValue(demo);var sphere=(Mesh)typeof(EcologyDemo).GetField("sphereMesh",flags).GetValue(demo);
            var sim=FlightExamples.World();var root=new GameObject("Flight force verification");root.transform.position=new Vector3(350,80,350);root.AddComponent<BoxCollider>().size=new Vector3(200,1,200);var reports=new List<Case>();var views=new List<PhysicsCreature>();var trace=new System.Text.StringBuilder("t,height,stroke,strokeSpeed,pitch,pitchSpeed,upForce,power\n");
            try{
                for(int i=0;i<4;i++){
                    float belly=BodyPlan.BellyDepth(FlightExamples.Gene(i));var c=FlightExamples.Animal(i,new Vector3(350+i*8,80.5f+belly+.04f,350),sim);if(along!=0)c.genome.wings[0].along=along;if(i==3){sim.Charge(c,c.energy);c.energySpent=0;}var view=PhysicsCreature.Create(c,root.transform,blob,sphere,demo.slime,demo.dark,demo.light,true);view.flightRig.GroundHeight=_=>80.5f;views.Add(view);reports.Add(new Case{name=i==3?"轻体四翼 · 无能量":FlightExamples.Name(i),mass=view.body.mass});
                }
                Physics.SyncTransforms();for(int tick=0;tick<Mathf.RoundToInt(15/dt);tick++){
                    for(int i=0;i<4;i++){var c=sim.state.creatures[i];views[i].Read(c);views[i].Drive(c,sim,dt,tick*dt);}
                    Physics.Simulate(dt);
                    for(int i=0;i<4;i++){var c=sim.state.creatures[i];var view=views[i];var r=reports[i];float height=view.body.position.y-80.5f-BodyPlan.BellyDepth(c.genome);if(i==0&&tick<250){var joint=c.wingJoints[0];trace.AppendLine($"{tick*dt},{height},{joint.stroke},{joint.strokeSpeed},{joint.pitch},{joint.pitchSpeed},{c.aeroUpForce},{c.flightPower}");}r.maxHeight=Mathf.Max(r.maxHeight,height);r.maxSpeed=Mathf.Max(r.maxSpeed,view.body.linearVelocity.magnitude);r.maxUpForce=Mathf.Max(r.maxUpForce,c.aeroUpForce);r.maxRoll=Mathf.Max(r.maxRoll,Vector3.Angle(view.body.rotation*Vector3.up,Vector3.up));if(height>.2f)r.airborneSeconds+=dt;if(tick==Mathf.RoundToInt(4/dt)-1)r.heightAt4=height;if(tick==Mathf.RoundToInt(8/dt)-1)r.heightAt8=height;r.endHeight=height;r.energySpent=c.energySpent;r.damage=c.wingDamage;Check(float.IsFinite(height)&&height>-2,"Invalid flight physics: case="+i+" tick="+tick+" height="+height+" position="+view.body.position+" velocity="+view.body.linearVelocity+" up="+c.aeroUpForce+" joints="+JsonUtility.ToJson(c));}
                }
                File.WriteAllText("Validation/flight-trace.csv",trace.ToString());sim.AssertInvariants();Check(reports[0].airborneSeconds>8&&reports[0].maxHeight>.5f,"Balanced powered fixture failed to fly");Check(reports[1].airborneSeconds<.1f&&reports[2].airborneSeconds<.1f&&reports[3].airborneSeconds<.1f,"Undersized, overweight or unfuelled fixture flies");var report=new Report{cases=reports.ToArray(),energyError=sim.EnergyError()};File.WriteAllText("Validation/flight-dynamics.json",JsonUtility.ToJson(report,true));return report;
            }finally{foreach(var v in views){v.Retire();UnityEngine.Object.DestroyImmediate(v.gameObject);}UnityEngine.Object.DestroyImmediate(root);}
        }
    }
}
