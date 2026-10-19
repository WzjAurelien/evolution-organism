using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
namespace Ecology.Editor
{
    public static class GrazingEcologyCheck
    {
        static EcologyDemo demo;static MethodInfo advance;static double startTime;static int births,deaths,steps;static readonly List<object> samples=new List<object>();
        public static void Start()
        {
            demo=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();demo.saveOverride=Path.GetFullPath("Validation/local-grazing-ecology-copy.json");
            File.Copy("../../Validation/history/pre-local-grazing-world.json",demo.saveOverride,true);demo.Load();demo.paused=true;startTime=demo.simulation.state.time;births=demo.simulation.state.births;deaths=demo.simulation.state.deaths;steps=0;samples.Clear();advance=typeof(EcologyDemo).GetMethod("Advance",BindingFlags.Instance|BindingFlags.NonPublic);EditorApplication.update+=Tick;
        }
        static void Tick()
        {
            try{
                double deadline=EditorApplication.timeSinceStartup+.03;
                do{advance.Invoke(demo,null);steps++;}while(steps<12000&&EditorApplication.timeSinceStartup<deadline);
                var s=demo.simulation.state;
                if(samples.Count==0||steps/1000>samples.Count-1){float mean=0;int moving=0;foreach(var c in s.creatures){mean+=c.energy/Simulation.CapacityForGenome(c.genome);if(LocomotionIntent.Moving(c))moving++;}samples.Add(new{seconds=s.time-startTime,alive=s.creatures.Count,births=s.births-births,deaths=s.deaths-deaths,meanEnergyFraction=mean/Math.Max(1,s.creatures.Count),moving});File.WriteAllText("Validation/local-grazing-ecology-progress.json",Newtonsoft.Json.JsonConvert.SerializeObject(samples,Newtonsoft.Json.Formatting.Indented));}
                if(steps<12000&&s.creatures.Count>0)return;EditorApplication.update-=Tick;demo.simulation.AssertInvariants();
                bool passed=s.creatures.Count>=12&&s.births>births;
                File.WriteAllText("Validation/local-grazing-ecology.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{passed,seconds=s.time-startTime,alive=s.creatures.Count,newBirths=s.births-births,newDeaths=s.deaths-deaths,energyError=demo.simulation.EnergyError(),samples},Newtonsoft.Json.Formatting.Indented));
                File.WriteAllText("Validation/local-grazing-ecology-final-world.json",JsonUtility.ToJson(s));
            }catch(Exception e){EditorApplication.update-=Tick;File.WriteAllText("Validation/local-grazing-ecology-error.txt",e.ToString());}
        }
    }
}
