using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace Ecology.Editor
{
    public static class NavigationCapacityChecks
    {
        static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
        static Creature Animal(Vector2 start,Vector2 goal)=>new Creature{genome=new Genome{size=.3f,muscle=1,metabolism=1,sense=20,caution=1},energy=10,position=start,goal=goal};
        static void Plan(GroundNavigator nav,Creature c){var list=new List<Creature>{c};for(int i=0;i<100;i++){nav.Update(list);Check(nav.lastStepExpansions<=GroundNavigator.NodeBudgetPerStep,"Planner exceeds deterministic budget");if(c.navigation.status!=RouteStatus.Waiting&&c.navigation.status!=RouteStatus.Planning)break;}}
        public static void Rules()
        {
            Directory.CreateDirectory("Validation/development-v17");
            var shape=FlightExamples.Gene(0).wings[0].Shape;var polar=WingAerodynamics.Prepare(shape);
            float forward=WingAerodynamics.FlappingIncidence(polar,10,false),reverse=WingAerodynamics.FlappingIncidence(polar,10,true);
            var ahead=WingAerodynamics.EvaluatePrepared(polar,Vector3.forward*6,Vector3.zero,Quaternion.Euler(-forward,0,0),Vector3.zero,Vector3.zero);
            var behind=WingAerodynamics.EvaluatePrepared(polar,Vector3.back*6,Vector3.zero,Quaternion.Euler(180-reverse,0,0),Vector3.zero,Vector3.zero);
            Check(ahead.force.y>0&&behind.force.y>0&&Mathf.Abs(ahead.force.y-behind.force.y)<.0001f,"Cambered reversing wing has unequal effective incidence or opposite control authority");
            var flat=new GroundNavigator(_=>2);var c=Animal(new Vector2(-4,0),new Vector2(4,0));Plan(flat,c);Check(c.navigation.status==RouteStatus.Following&&c.navigation.complete,"Flat route failed");
            float Height(Vector2 p)=>Mathf.Abs(p.x)<1.5f&&Mathf.Abs(p.y)<3?-.5f:2;
            var nav=new GroundNavigator(Height);c=Animal(new Vector2(-5,0),new Vector2(5,0));Plan(nav,c);
            Check(c.navigation.status==RouteStatus.Following&&c.navigation.complete&&c.navigation.length>11,"Water detour failed");
            var at=c.position;for(int i=0;i<c.navigation.count;i++){Check(nav.Segment(at,c.navigation.points[i],GroundMobility.For(c),out _),"Unsafe retained path segment");at=c.navigation.points[i];}
            long allocated=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<1000;i++){nav.Segment(c.position,c.position+Vector2.left,GroundMobility.For(c),out _);}allocated=GC.GetAllocatedBytesForCurrentThread()-allocated;Check(allocated==0,"Terrain path probing allocates on the hot path");
            float detourLength=c.navigation.length;var snapshot=c.Snapshot();Check(snapshot.navigation==null,"Snapshot serializes derived route workspace");
            var enclosed=new GroundNavigator(p=>p.sqrMagnitude<4?2:p.sqrMagnitude<16?-.5f:2);var trapped=Animal(Vector2.zero,Vector2.right*8);Plan(enclosed,trapped);Check(trapped.navigation.status==RouteStatus.Unreachable,"Enclosed animal claims a valid route");
            var horizon=new GroundNavigator(p=>p.x>0?10:2);var uncertain=Animal(Vector2.left*5,Vector2.right*5);Plan(horizon,uncertain);Check(uncertain.navigation.status==RouteStatus.SearchLimit&&!ExperienceMemory.RouteBlocked(uncertain,uncertain.goal),"Knowledge boundary is incorrectly learned as physical impossibility");
            var ramp=new GroundNavigator(p=>2+p.x*.8f);var weak=Animal(Vector2.zero,new Vector2(5,0));Check(!ramp.Segment(weak.position,weak.goal,GroundMobility.For(weak),out _),"Unsupported incline accepted");
            var local=new GroundNavigator(_=>2);var explorer=Animal(Vector2.zero,Vector2.right*60);explorer.genome.sense=6;Plan(local,explorer);Check(!explorer.navigation.complete&&explorer.navigation.status==RouteStatus.Following,"Remote goal uses omniscient path");foreach(var point in explorer.navigation.points)if(point!=Vector2.zero)Check(point.magnitude<=6.1f,"Path escapes sensing horizon");
            var shared=new GroundNavigator(Height);var queue=new List<Creature>();for(int i=0;i<24;i++)queue.Add(Animal(new Vector2(-5,0),new Vector2(5,0)));for(int i=0;i<1000;i++){shared.Update(queue);Check(shared.lastStepExpansions<=GroundNavigator.NodeBudgetPerStep,"Shared budget multiplied per animal");}
            foreach(var a in queue)Check(a.navigation.status==RouteStatus.Following,"Planner starves a queued animal");
            var s=new Simulation(20261014);Check(s.PopulationLimit==128,"New world capacity is not 128");s.SetPopulationLimit(192);var restored=new Simulation(JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(s.state)));Check(restored.PopulationLimit==192,"Capacity lost on save/load");restored.state.populationCapacity=0;Check(restored.PopulationLimit==72,"Legacy capacity silently changes");
            s.SetPopulationLimit(32);int alive=s.state.creatures.Count;Check(alive==32&&s.ReproductionState(s.state.creatures[0])==ReproductionStatus.Budget,"Capacity fails to gate birth");s.SetPopulationLimit(999);Check(s.PopulationLimit==256&&s.state.creatures.Count==alive,"Capacity change removes living creatures or exceeds workspace");
            var stored=new Creature{genome=FlightExamples.Gene(0),flightHeightIntegral=.2f,flightTrimIntegral=Vector3.right};stored.wingJoints.Add(new WingJointState{innovation=1,side=1,trim=.3f});var savedControl=JsonUtility.FromJson<Creature>(JsonUtility.ToJson(stored.Snapshot()));Check(savedControl.flightHeightIntegral==stored.flightHeightIntegral&&savedControl.flightTrimIntegral==stored.flightTrimIntegral&&savedControl.wingJoints[0].trim==.3f,"Saved flight controller loses paid trim state");
            File.WriteAllText("Validation/development-v17/navigation-capacity-rules.json",JsonUtility.ToJson(new Report{passed=true,detourLength=detourLength,hotProbeBytes=allocated,sharedQueries=shared.searches,sharedExpansions=shared.totalExpansions},true));
        }
        [Serializable] class Report{public bool passed;public float detourLength;public long hotProbeBytes;public int sharedQueries,sharedExpansions;}
    }
}
