using System;
using System.IO;
using System.Collections;
using UnityEngine;
namespace Ecology.Editor
{
    public static class Release20Checks
    {
        static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
        static Creature Witness(int id,int mother=0,int father=0)
        {
            var g=new Genome{size=.3f,speed=1,sense=5,metabolism=.8f};if(mother>0)g.appendages.Add(new Appendage{paired=true,length=.2f,thickness=.03f});
            return new Creature{id=id,mother=mother,father=father,genome=g,matureGenome=mother>0?g.Copy():null,growthScale=mother>0?.82f:1,age=mother>0?0:120};
        }
        static IEnumerator FailedTrial(){yield return null;throw new InvalidOperationException("fixture failure");}
        public static object Rules()
        {
            Directory.CreateDirectory("Validation/development-v20");
            int failures=0;var guarded=RuntimeEcologyCheck.Guard(FailedTrial(),e=>failures++);Check(guarded.MoveNext()&&!guarded.MoveNext()&&failures==1,"Failed native trial keeps running or fails silently");
            var s=new WorldState();VegetationField.Initialize(s);var a=Witness(1);var b=Witness(2);s.creatures.Add(a);s.creatures.Add(b);EvolutionEvidence.Initialize(s,true);var audit=new SelectionAudit(s);s.selectionAudit=audit;
            var child=Witness(3,1,2);s.creatures.Add(child);a.children++;b.children++;EvolutionEvidence.Birth(s,child,a,b);
            child.age=80;child.rawConsumed=4;child.plantEaten=2;child.energySpent=1;child.work=.2f;child.distance=3;child.growthScale=1;EvolutionEvidence.Mature(s,child);EvolutionEvidence.Mature(s,child);
            var first=audit.Snapshot(s);Check(first.cohorts[4].born==1&&first.cohorts[4].mature==1&&first.cohorts[0].matureOffspring==2,"Maturity attribution is duplicated or lost");
            Check(first.cohorts[4].rawFood==4&&first.cohorts[4].assimilated==2&&first.cohorts[4].energySpent==1,"Observed food and cost ledger differ");
            var grandchild=Witness(4,3,2);s.creatures.Add(grandchild);child.children++;b.children++;EvolutionEvidence.Birth(s,grandchild,child,b);EvolutionEvidence.Death(s,child,"fixture");s.creatures.Remove(child);
            var report=audit.Snapshot(s);Check(report.cohorts[4].breeders==1&&report.cohorts[0].breedingOffspring==2&&report.cohorts[4].completedBreeders==1,"Reproductive success lost after parent death");
            Check(report.cohorts[4].pendingMaturity==1&&report.cohorts[4].dead==1&&report.liveEntries==3,"Living immature offspring treated as a failed completed life");
            grandchild.growthScale=1;EvolutionEvidence.Mature(s,grandchild);Check(audit.Snapshot(s).cohorts[4].matureOffspring==1,"Retired parent's cohort loses child's maturity");
            for(int i=0;i<1500;i++){var c=Witness(10+i,1,2);s.creatures.Add(c);EvolutionEvidence.Birth(s,c,a,b);EvolutionEvidence.Death(s,c,"fixture");s.creatures.Remove(c);}
            report=audit.Snapshot(s);Check(report.liveEntries==3&&report.maxLiveEntries<=4&&report.cohorts[4].born==1502,"Selection journal grows with dead history or drops old births");
            Check(s.Snapshot().selectionAudit==null,"Worker snapshot retains a live experiment observer");
            string before=WorldSave.Encode(s);audit.Snapshot(s);Check(WorldSave.Encode(s)==before,"Observation mutates serialized world");
            var left=new Simulation(20261023,TerrainGeometry.CurrentVersion);var right=new Simulation(left.state.Snapshot());right.state.selectionAudit=new SelectionAudit(right.state);
            for(int i=0;i<2000;i++){left.Step();right.Step();if(i%50==0)right.state.selectionAudit.Snapshot(right.state);}
            left.AssertInvariants();right.AssertInvariants();Check(WorldSave.Encode(left.state)==WorldSave.Encode(right.state),"Optional observer changes genes, random flow, food, or survival");
            var postureWorld=new Simulation(20261023,TerrainGeometry.CurrentVersion);var c0=postureWorld.state.creatures[0];c0.foodPlanCell=VegetationField.Index(c0.position);c0.foodPlanKind=0;c0.foodPlanUntil=c0.age+60;c0.foodPlanSlot=LocalGrass.Slot(c0.foodPlanCell,c0.position);c0.foodPlanPoint=c0.goal=c0.position;
            c0.bodyHeight=postureWorld.GroundHeight(c0.position)+1;var root=new Vector3(c0.position.x,c0.bodyHeight,c0.position.y);c0.flightRequested=true;Check(!ForagingPosture.Target(c0,postureWorld,root,out _),"Airborne intent requests ground crouch");c0.flightRequested=false;c0.threatTarget=1;Check(!ForagingPosture.Target(c0,postureWorld,root,out _),"Threat response overwritten by crouch");c0.threatTarget=0;c0.foodPlanUntil=c0.age;Check(!ForagingPosture.Target(c0,postureWorld,root,out _),"Expired food memory drives crouch");
            c0.foodPlanUntil=c0.age+60;c0.rotation=Quaternion.identity;var actualMouth=root+Simulation.MouthOffset(c0.genome);c0.foodPlanCell=VegetationField.Index(new Vector2(actualMouth.x,actualMouth.z));c0.foodPlanSlot=LocalGrass.Slot(c0.foodPlanCell,new Vector2(actualMouth.x,actualMouth.z));
            bool firstTarget=ForagingPosture.Target(c0,postureWorld,root,out float target1,Quaternion.identity);c0.bodyHeight+=3;bool secondTarget=ForagingPosture.Target(c0,postureWorld,root,out float target2,Quaternion.identity);Check(firstTarget&&secondTarget&&target1==target2,"Motor mixes current root with an outdated stored mouth pose");
            var result=new{passed=true,observerDoesNotChangeWorld=true,currentPhysicsPoseUsed=true,failedTrialTerminates=true,matchedSteps=2000,entireLifeCohorts=true,immatureOutcomesPending=true,parentCohortRetainedAfterDeath=true,trackedBirths=report.cohorts[4].born,maxLiveEntries=report.maxLiveEntries,snapshotObserverIsolated=true,flightAndDangerOverrideForaging=true,energyError=right.EnergyError()};
            File.WriteAllText("Validation/development-v20/rules.json",Newtonsoft.Json.JsonConvert.SerializeObject(result,Newtonsoft.Json.Formatting.Indented));return result;
        }
        public static object Regression(){WingDevelopmentChecks.Rules();Rules();GrassVisualChecks.Rules();Release19Checks.Regression();return new{passed=true};}
    }
}
