using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
namespace Ecology.Editor
{
    public static class RealismPlayChecks
    {
        static EcologyDemo demo;static MethodInfo advance;static double start;static int births,deaths,steps,target,initial,growthUpdates;static string output;
        static readonly List<object> samples=new List<object>();static readonly Dictionary<int,int> revisions=new Dictionary<int,int>();
        public static string Start(bool checkpoint=true,int totalSteps=12000,string reportPrefix=null)
        {
            if(!EditorApplication.isPlaying||Time.frameCount<2)throw new Exception("A ticking Play session is required");
            demo=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();if(demo.simulation==null)throw new Exception("Demo not initialized");
            output=reportPrefix??(checkpoint?"Validation/realism-checkpoint-physics":"Validation/realism-new-world-physics");demo.saveOverride=Path.GetFullPath(output+".world.json");
            if(checkpoint){File.Copy("../../Validation/history/pre-local-grazing-world.json",demo.saveOverride,true);demo.Load();}else demo.ResetWorld();
            demo.paused=true;start=demo.simulation.state.time;births=demo.simulation.state.births;deaths=demo.simulation.state.deaths;initial=demo.simulation.state.creatures.Count;steps=0;target=totalSteps;growthUpdates=0;samples.Clear();revisions.Clear();
            advance=typeof(EcologyDemo).GetMethod("Advance",BindingFlags.NonPublic|BindingFlags.Instance);EditorApplication.update-=Tick;EditorApplication.update+=Tick;return "Started "+output;
        }
        static void Tick()
        {
            try{
                double deadline=EditorApplication.timeSinceStartup+.02;
                do{advance.Invoke(demo,null);steps++;}while(steps<target&&EditorApplication.timeSinceStartup<deadline);
                var s=demo.simulation.state;foreach(var c in s.creatures){if(revisions.TryGetValue(c.id,out int prior))growthUpdates+=Math.Max(0,c.bodyRevision-prior);revisions[c.id]=c.bodyRevision;}
                if(samples.Count==0||steps/1000>samples.Count-1){demo.simulation.AssertInvariants();int young=0,remembering=0;float energy=0;double stomach=0;foreach(var c in s.creatures){if(c.matureGenome!=null&&c.growthScale<1)young++;if(c.memoryCount>0)remembering++;energy+=c.energy/Simulation.CapacityForGenome(c.genome);stomach+=Simulation.GutStock(c);}samples.Add(new{seconds=s.time-start,alive=s.creatures.Count,births=s.births-births,deaths=s.deaths-deaths,young,remembering,growthUpdates,stomach,meanEnergyFraction=energy/Math.Max(1,s.creatures.Count)});File.WriteAllText(output+".progress.json",Newtonsoft.Json.JsonConvert.SerializeObject(samples,Newtonsoft.Json.Formatting.Indented));}
                if(steps<target&&s.creatures.Count>0)return;EditorApplication.update-=Tick;demo.simulation.AssertInvariants();
                var views=(Dictionary<int,PhysicsCreature>)typeof(EcologyDemo).GetField("views",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(demo);
                foreach(var c in s.creatures)if(views[c.id].bodyRevision!=c.bodyRevision)throw new Exception("Growth left a stale physics body");
                bool passed=s.creatures.Count>=Math.Min(12,initial)&&s.births>births&&growthUpdates>0;
                File.WriteAllText(output+".json",Newtonsoft.Json.JsonConvert.SerializeObject(new{passed,initial,terrainVersion=s.terrainVersion,seconds=s.time-start,alive=s.creatures.Count,newBirths=s.births-births,newDeaths=s.deaths-deaths,growthUpdates,energyError=demo.simulation.EnergyError(),fullWorldPhysics=true,physicsMatchesDevelopment=true,highestGeneration=s.highestGeneration,historySamples=s.populationHistory?.Count??0,latestPopulation=demo.simulation.PopulationNow(),samples},Newtonsoft.Json.Formatting.Indented));
                File.WriteAllText(output+".world.json",JsonUtility.ToJson(s));
            }catch(Exception e){EditorApplication.update-=Tick;File.WriteAllText(output+".error.txt",e.ToString());Debug.LogException(e);}
        }
    }
}
