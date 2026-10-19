using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace Ecology
{
    // Explicit opt-in, real-player QA. All writes use a separate test path.
    public sealed class RuntimeStress:MonoBehaviour
    {
        public static string Path {get{var args=Environment.GetCommandLineArgs();for(int i=0;i<args.Length-1;i++)if(args[i]=="-ecology-stress")return args[i+1];return null;}}
        [Serializable] class Report {public bool passed,syntheticBodyPlanStress,syntheticWingStress,sustained16;public double elapsed,measuredRate;public float requestedRate;public int frames,over100ms,saves,activityFrames,focusedFrames;public long allocatedBytes,monoUsedBytes,monoHeapBytes,meshBytes,reservedBytes,unusedReservedBytes;public int meshCount,readableMeshes,gen0Collections;public int initialPopulation;public float maxFrameMs,p95FrameMs,maxUpdateMs,maxStreamingMs,maxSnapshotMs,maxActualRate;public double simulationAdvanced,energyError,normalSeconds,fastestSeconds,normalAdvance,fastestAdvance;}
        IEnumerator Start()
        {
            var demo=GetComponent<EcologyDemo>();demo.saveOverride=Path+".world.json";demo.follow=false;demo.observer.following=false;demo.zoom=14;demo.paused=false;
            bool sustained16=Array.IndexOf(Environment.GetCommandLineArgs(),"-ecology-stress-16")>=0;
            bool physicsPriority=Array.IndexOf(Environment.GetCommandLineArgs(),"-ecology-stress-physics")>=0;
            bool allBodies=Array.IndexOf(Environment.GetCommandLineArgs(),"-ecology-stress-bodyplans")>=0;if(allBodies)demo.PrepareBodyPlanStress();bool allWings=Array.IndexOf(Environment.GetCommandLineArgs(),"-ecology-stress-wings")>=0;if(allWings)demo.PrepareWingStress();
            yield return new WaitForSecondsRealtime(2);int gcBegin=GC.CollectionCount(0);var report=new Report{initialPopulation=demo.simulation.state.creatures.Count,syntheticBodyPlanStress=allBodies,syntheticWingStress=allWings};var samples=new List<float>();double begin=Time.realtimeSinceStartupAsDouble,last=begin,simBegin=demo.simulation.state.time,nextSave=begin+3;int phase=-1;double previousSim=simBegin;
            double duration=22;if(double.TryParse(RuntimeEcologyCheck.Argument("-ecology-stress-seconds"),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double requestedSeconds))duration=Math.Max(2,Math.Min(600,requestedSeconds));
            while(Time.realtimeSinceStartupAsDouble-begin<duration){
                double now=Time.realtimeSinceStartupAsDouble;float ms=(float)((now-last)*1000);last=now;double simNow=demo.simulation.state.time;if(phase>=0){if(phase%2==0){report.normalSeconds+=ms/1000;report.normalAdvance+=simNow-previousSim;}else{report.fastestSeconds+=ms/1000;report.fastestAdvance+=simNow-previousSim;}}previousSim=simNow;samples.Add(ms);report.maxFrameMs=Mathf.Max(report.maxFrameMs,ms);if(ms>100)report.over100ms++;report.frames++;if(demo.OperatingActivityActive)report.activityFrames++;if(Application.isFocused)report.focusedFrames++;
                int p=(int)((now-begin)/4);if(p!=phase){phase=p;demo.simulationSpeed=sustained16||physicsPriority?16:p%2==0?4:64;var position=Simulation.Colonies[p%4];demo.observer.focus=new Vector3(position.x,0,position.y);}
                demo.observer.Pan(new Vector2(12,Mathf.Sin((float)now)*3),Screen.height);
                if(now>=nextSave){demo.Save();report.saves++;nextSave=now+3;}
                report.maxActualRate=Mathf.Max(report.maxActualRate,demo.actualSimulationRate);var timing=demo.performance;report.maxUpdateMs=Mathf.Max(report.maxUpdateMs,timing.maxUpdateMs);report.maxStreamingMs=Mathf.Max(report.maxStreamingMs,timing.maxStreamingMs);report.maxSnapshotMs=Mathf.Max(report.maxSnapshotMs,timing.maxSnapshotMs);
                yield return null;
            }
            while(demo.SavePending)yield return null;
            report.sustained16=sustained16;report.requestedRate=sustained16||physicsPriority?16:0;report.elapsed=Time.realtimeSinceStartupAsDouble-begin;samples.Sort();report.p95FrameMs=samples[(int)((samples.Count-1)*.95f)];report.simulationAdvanced=demo.simulation.state.time-simBegin;report.energyError=demo.simulation.EnergyError();
            report.measuredRate=report.simulationAdvanced/report.elapsed;report.allocatedBytes=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            report.reservedBytes=UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();report.unusedReservedBytes=UnityEngine.Profiling.Profiler.GetTotalUnusedReservedMemoryLong();report.monoUsedBytes=UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();report.monoHeapBytes=UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong();report.gen0Collections=GC.CollectionCount(0)-gcBegin;
            // Diagnostics run after the timed workload, not on the frame/physics hot path.
            foreach(var mesh in Resources.FindObjectsOfTypeAll<Mesh>()){report.meshCount++;if(mesh.isReadable)report.readableMeshes++;report.meshBytes+=UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(mesh);}
            report.passed=report.simulationAdvanced>5&&report.maxFrameMs<250&&report.over100ms<Mathf.Max(2,report.frames/100)&&File.Exists(demo.SavePath)&&(!sustained16||report.measuredRate>=15);
            File.WriteAllText(Path,JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
        }
    }
    public partial class EcologyDemo
    {
        public void PrepareWingStress()
        {
            foreach(var c in simulation.state.creatures){
                var g=c.genome.Copy();g.wings=FlightExamples.Gene(0).wings;double tissue=Simulation.TissueForGenome(g);simulation.state.injectedEnergy+=tissue-c.tissueEnergy;c.tissueEnergy=tissue;c.genome=g;c.wingJoints.Clear();
                c.leafGoal=true;c.plantTarget=VegetationField.Index(c.position);c.goal=c.position+Vector2.up*12;c.decisionTimer=100;c.flightRequested=true;
            }
            ClearViews();RefreshViews();simulation.AssertInvariants();
        }
        public void PrepareBodyPlanStress()
        {
            // An explicit performance fixture on the already isolated stress world.
            int index=0;foreach(var c in simulation.state.creatures){
                var g=c.genome.Copy();BodyPlan.Neutral(g);int node=1+index++%3;g.sections[node].radiusX*=.55f;g.sections[node].radiusY*=.65f;BodyPlan.Invalidate(g);
                double tissue=Simulation.TissueForGenome(g);simulation.state.injectedEnergy+=tissue-c.tissueEnergy;c.tissueEnergy=tissue;c.genome=g;c.health=Simulation.MaxHealth(c);
                simulation.Charge(c,Mathf.Max(0,c.energy-Simulation.CapacityForGenome(g)));
            }
            ClearViews();RefreshViews();simulation.AssertInvariants();
        }
    }

}
