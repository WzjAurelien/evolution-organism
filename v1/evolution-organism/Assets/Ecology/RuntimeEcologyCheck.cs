using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
namespace Ecology
{
    // Explicit isolated QA mode; fixed real PhysX substeps and all living bodies.
    // The intentionally long QA frames are not a responsiveness benchmark.
    public sealed class RuntimeEcologyCheck:MonoBehaviour
    {
        public static string Argument(string key){var a=Environment.GetCommandLineArgs();for(int i=0;i<a.Length-1;i++)if(a[i]==key)return a[i+1];return null;}
        public static string Path=>Argument("-ecology-check");
        [Serializable] public class Result
        {
            public bool populationGatePassed,fullWorldPhysics=true,bodyRevisionsMatch,signalsEnabled,cohesiveFounders;
            public int capacity,seed,resourceRevision,initial,initialNextId,alive,births,deaths,highestGeneration,growthUpdates,callsEmitted,callsHeard,adultsWithChildren,descendantsWithChildren;
            public double simulationSeconds,wallSeconds,energyError,initialEnergyError,signalEnergySpent;
            public SelectionAudit.Report selection;public PopulationSample population;public List<PopulationSample> samples=new List<PopulationSample>();
        }
        IEnumerator Start()=>Guard(Run(),Fail);
        public static IEnumerator Guard(IEnumerator run,Action<Exception> fail)
        {
            while(true){
                bool next=false;object item=null;Exception failure=null;
                try{next=run.MoveNext();if(next)item=run.Current;}catch(Exception e){failure=e;}
                if(failure!=null){fail(failure);yield break;}
                if(!next)yield break;yield return item;
            }
        }
        void Fail(Exception error)
        {
            try{
                var demo=GetComponent<EcologyDemo>();
                File.WriteAllText(Path+".error.txt",error.ToString());
                File.WriteAllText(Path,JsonUtility.ToJson(new Failure{error=error.ToString()},true));
                if(demo?.simulation!=null)File.WriteAllText(Path+".invalid-state.json",WorldSave.Encode(demo.simulation.state.Snapshot()));
            }catch(Exception outputError){Debug.LogError("QA error report: "+outputError.Message);}
            Debug.LogException(error);Application.Quit(2);
        }
        [Serializable] sealed class Failure{public bool populationGatePassed=false;public string error;}
        IEnumerator Run()
        {
            var d=GetComponent<EcologyDemo>();d.paused=true;d.follow=false;d.observer.following=false;
            d.saveOverride=Path+".world.json";
            bool enabled=Array.IndexOf(Environment.GetCommandLineArgs(),"-ecology-check-no-signals")<0;
            var s=d.simulation;if(int.TryParse(Argument("-ecology-check-capacity"),out int capacity))s.SetPopulationLimit(capacity);s.socialSignalsEnabled=enabled;s.AssertInvariants();
            double target=double.TryParse(Argument("-ecology-check-seconds"),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double seconds)?seconds:4800;
            var selection=new SelectionAudit(s.state);s.state.selectionAudit=selection;
            double begin=s.state.time,wall=Time.realtimeSinceStartupAsDouble;int births=s.state.births,deaths=s.state.deaths;
            var result=new Result{capacity=s.PopulationLimit,seed=s.state.seed,resourceRevision=s.state.resourceRevision,signalsEnabled=enabled,cohesiveFounders=s.state.founderHabitats!=null,initial=s.state.creatures.Count,initialNextId=s.state.nextId,initialEnergyError=s.EnergyError()};
            var revisions=new Dictionary<int,int>();var calls=new Dictionary<int,int>();var heard=new Dictionary<int,int>();var paid=new Dictionary<int,float>();
            var advance=(Action)Delegate.CreateDelegate(typeof(Action),d,typeof(EcologyDemo).GetMethod("Advance",BindingFlags.Instance|BindingFlags.NonPublic));
            var views=(Dictionary<int,PhysicsCreature>)typeof(EcologyDemo).GetField("views",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(d);
            foreach(var c in s.state.creatures){revisions[c.id]=c.bodyRevision;calls[c.id]=c.callsEmitted;heard[c.id]=c.callsHeard;paid[c.id]=c.signalEnergySpent;}
            double nextReport=begin;Application.targetFrameRate=-1;
            while(s.state.time-begin<target&&s.state.creatures.Count>0){
                double deadline=Time.realtimeSinceStartupAsDouble+.15;
                do{
                    advance();
                    foreach(var c in s.state.creatures){
                        if(revisions.TryGetValue(c.id,out int prior))result.growthUpdates+=Math.Max(0,c.bodyRevision-prior);revisions[c.id]=c.bodyRevision;
                        calls.TryGetValue(c.id,out int nc);heard.TryGetValue(c.id,out int nh);paid.TryGetValue(c.id,out float np);
                        result.callsEmitted+=c.callsEmitted-nc;result.callsHeard+=c.callsHeard-nh;result.signalEnergySpent+=c.signalEnergySpent-np;
                        calls[c.id]=c.callsEmitted;heard[c.id]=c.callsHeard;paid[c.id]=c.signalEnergySpent;
                    }
                }while(Time.realtimeSinceStartupAsDouble<deadline&&s.state.time-begin<target&&s.state.creatures.Count>0);
                if(s.state.time>=nextReport){
                    nextReport=s.state.time+120;s.AssertInvariants();result.samples.Add(s.PopulationNow());
                    result.selection=selection.Snapshot(s.state);File.WriteAllText(Path+".progress.json",JsonUtility.ToJson(result,true));
                }
                yield return null;
            }
            s.AssertInvariants();result.bodyRevisionsMatch=true;
            foreach(var c in s.state.creatures){
                if(!views.TryGetValue(c.id,out var v)||v.bodyRevision!=c.bodyRevision)result.bodyRevisionsMatch=false;
                if(c.children>0){result.adultsWithChildren++;if(c.generation>1)result.descendantsWithChildren++;}
            }
            result.alive=s.state.creatures.Count;result.births=s.state.births-births;result.deaths=s.state.deaths-deaths;result.highestGeneration=s.state.highestGeneration;
            result.population=s.PopulationNow();result.simulationSeconds=s.state.time-begin;result.wallSeconds=Time.realtimeSinceStartupAsDouble-wall;result.energyError=s.EnergyError();
            result.populationGatePassed=result.alive>=Math.Min(12,result.initial)&&result.births>0&&result.bodyRevisionsMatch;
            result.selection=selection.Snapshot(s.state);s.state.selectionAudit=null;WorldSave.Write(s.state.Snapshot(),d.saveOverride);File.WriteAllText(Path,JsonUtility.ToJson(result,true));Application.Quit(0);
        }
    }
}
