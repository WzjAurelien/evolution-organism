using System;
using System.IO;
using System.Reflection;
using UnityEngine;
namespace Ecology.Editor
{
    public static class SocialSignalChecks
    {
        static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
        static object Call(Simulation s,string name,params object[] args)=>typeof(Simulation).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(s,args);
        static Creature Add(Simulation s,Vector2 p)
        {
            var g=new Genome{size=.3f,sense=8,speed=1,muscle=.6f,metabolism=.7f};
            var c=new Creature{id=s.state.nextId++,generation=1,genome=g,terrain=s.Terrain,position=p,goal=p,age=120,plantEaten=10,energy=Simulation.CapacityForGenome(g)};
            c.health=Simulation.MaxHealth(c);c.tissueEnergy=Simulation.TissueForGenome(g);s.state.creatures.Add(c);s.state.injectedEnergy+=c.energy+c.tissueEnergy;return c;
        }
        public static object Rules()
        {
            var s=FlightExamples.World();Vector2 point=default;bool found=false;
            for(int cell=0;cell<VegetationField.Count;cell++){
                var p=VegetationField.Center(cell);bool flat=true;for(int i=0;i<=28;i++)if(s.GroundHeight(p+Vector2.right*i)<=.4f||s.GroundSlope(p+Vector2.right*i)>.03f){flat=false;break;}
                if(flat){point=p;found=true;break;}
            }
            Check(found,"No flat hearing fixture");s.state.time=10;var source=Add(s,point);var receiver=Add(s,point+Vector2.right*20);s.lineOfSight=(a,b)=>false;
            double error=s.EnergyError();float before=source.energy;s.EmitMateCall(source);
            Check(source.callsEmitted==1&&source.energy<before&&source.signalEnergySpent>0,"Calls have no energy cost");
            Check(source.signalEnergySpent<=s.MaintenancePerSecond(source)*.51f,"A brief nominal-range pulse exceeds its work budget");
            float paid=source.signalEnergySpent;s.EmitMateCall(source);Check(source.signalEnergySpent==paid,"Call cadence is unbounded");
            Check((bool)Call(s,"TrySignalInvestigation",receiver,false)&&receiver.callsHeard==1&&receiver.mateTarget==0&&source.mateTarget==0,"Hearing either fails locally or remotely forms a pair");
            receiver.bodyHeight=source.callHeight+80;Check(!(bool)Call(s,"HearLocalCall",receiver),"Hearing ignores vertical separation");receiver.bodyHeight=0;
            var oldPoint=source.callPoint;var oldGoal=receiver.goal;source.position+=Vector2.right*100;
            receiver.age+=.7f;Call(s,"TrySignalInvestigation",receiver,false);
            Check(receiver.heardCallPoint==oldPoint&&receiver.goal==oldGoal&&receiver.callsHeard==1,"Listener tracks live coordinates or recounts the same pulse");
            receiver.position=point+Vector2.right*100;receiver.heardCallUntil=0;Check(!(bool)Call(s,"TrySignalInvestigation",receiver,false),"Local pulse can be heard across the world");
            receiver.position=point+Vector2.right*20;s.state.time=50;receiver.heardCallUntil=0;Check(!(bool)Call(s,"TrySignalInvestigation",receiver,false),"Expired pulse creates a fresh position fix");
            source.position=point;source.age+=12;source.cooldown=0;s.EmitMateCall(source);s.Charge(receiver,receiver.energy-Simulation.CapacityForGenome(receiver.genome)*.35f);receiver.action="觅食";
            Check(!(bool)Call(s,"TrySignalInvestigation",receiver,false),"Hungry adult prioritizes courtship over survival");
            Check((bool)Call(s,"TrySignalInvestigation",receiver,true)&&receiver.preyTarget==0,"Predator cannot investigate sound or sees prey through sound");
            var saved=new Simulation(JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(s.state)));Check(saved.Find(source.id).callsEmitted==source.callsEmitted&&saved.Find(receiver.id).heardCallPoint==receiver.heardCallPoint,"Signal or finite memory lost on resume");
            s.socialSignalsEnabled=false;Check(!(bool)Call(s,"TrySignalInvestigation",receiver,true),"Counterfactual cannot disable signal navigation");
            var navigation=FlightExamples.World();var walker=Add(navigation,point+Vector2.right*.6f);walker.travelOrigin=point;walker.travelGoal=point+Vector2.right;walker.goal=point+Vector2.right*1.6f;walker.travelCheckAt=walker.age-1;
            Call(navigation,"MonitorTravel",walker);Check(ExperienceMemory.Count(walker,ExperienceKind.FailedRoute)==0&&walker.travelGoal==walker.goal,"An advancing goal falsely poisons the route memory");
            walker.age+=21;Call(navigation,"MonitorTravel",walker);Check(ExperienceMemory.Count(walker,ExperienceKind.FailedRoute)==1,"Genuinely blocked stable goal is no longer detected");
            while(s.state.creatures.Count<s.PopulationLimit){var clone=source.Snapshot();clone.id=s.state.nextId++;s.state.creatures.Add(clone);s.state.injectedEnergy+=clone.energy+clone.tissueEnergy;}
            Check(s.ReproductionState(source)==ReproductionStatus.Budget&&s.ReproductionState(source,true)==ReproductionStatus.Ready&&s.PopulationNow().capacityLimited>0,"Capacity masks biological readiness or accidentally permits extra births");
            Check(Math.Abs(s.EnergyError()-error)<.00001,"Signal creates energy");s.AssertInvariants();
            var report=new{passed=true,paidEmission=true,boundedCadence=true,localCoarseSnapshot=true,threeDimensionalHearing=true,noRemotePairing=true,noLiveTracking=true,expiry=true,lowReserveProtection=true,predatorExposure=true,saveResume=true,advancingGoalNotBlocked=true,stationaryGoalStillDetected=true,capacityReportedSeparately=true,energyError=s.EnergyError()};
            File.WriteAllText("Validation/social-signal-rules.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
        }
        public static void BatchRules()
        {
            Directory.CreateDirectory("Validation");Rules();InitialHabitatChecks.Rules();ForageBudgetChecks.Rules();LifecycleChecks.Rules();TravelChecks.Rules();ResourceChecks.Rules();RealismChecks.Rules();
        }
        public static void BuildValidated(){BatchRules();DemoTools.Build();}
    }
}
