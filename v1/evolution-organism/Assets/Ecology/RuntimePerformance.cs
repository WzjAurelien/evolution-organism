using System;
using UnityEngine;
namespace Ecology
{
    // Fixed-size timing counters; no per-frame log strings or growing history.
    public sealed class RuntimePerformance
    {
        double previous;public float maxFrameMs,maxUpdateMs,maxStreamingMs,maxSnapshotMs;
        public int frames,over100ms,ecologySteps;public float ecologyMs,driveMs,physicsMs;
        public void BeginFrame()
        {
            double now=Time.realtimeSinceStartupAsDouble;
            if(previous>0&&Time.frameCount>120){float ms=(float)((now-previous)*1000);maxFrameMs=Mathf.Max(maxFrameMs,ms);if(ms>100)over100ms++;frames++;}
            previous=now;
        }
        public void ResetWindow(){maxFrameMs=maxUpdateMs=maxStreamingMs=maxSnapshotMs=ecologyMs=driveMs=physicsMs=0;frames=over100ms=ecologySteps=0;}
    }
    public partial class EcologyDemo
    {
        public float actualSimulationRate;double rateTime=-1,rateSim;
        void ObserveThroughput(){double now=Time.realtimeSinceStartupAsDouble;if(rateTime<0||simulation.state.time<rateSim){rateTime=now;rateSim=simulation.state.time;return;}if(now-rateTime>=2){actualSimulationRate=(float)((simulation.state.time-rateSim)/(now-rateTime));rateTime=now;rateSim=simulation.state.time;}}
        public readonly RuntimePerformance performance=new RuntimePerformance();
        [NonSerialized] public string saveOverride;
        public bool SavePending=>saveTask!=null||deferredSave;
    }
}
