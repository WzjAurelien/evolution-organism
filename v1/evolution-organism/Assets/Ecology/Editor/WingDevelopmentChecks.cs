using System;
using System.IO;
using System.Reflection;
using UnityEngine;
namespace Ecology.Editor
{
    public static class WingDevelopmentChecks
    {
        public static object Rules()
        {
            var report=WingDevelopmentTrial.Run();Directory.CreateDirectory("Validation/development-v20");File.WriteAllText("Validation/development-v20/wing-development-rules.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
        }
        public static object Reproduce(string path)
        {
            var sim=new Simulation(WorldSave.Decode(File.ReadAllText(path)));var cross=typeof(Simulation).GetMethod("Cross",BindingFlags.Instance|BindingFlags.NonPublic);int checkedWings=0;
            for(int i=0;i<30000;i++){
                var a=sim.state.creatures[i%sim.state.creatures.Count];var b=sim.state.creatures[(i*17+11)%sim.state.creatures.Count];object[] args={a,b,null};Genome g;
                try{g=(Genome)cross.Invoke(sim,args);}catch(Exception e){return new{passed=false,iteration=i,error=e.ToString()};}
                foreach(float scale in new[]{.82f,.84f,.9f,.999f,.99999994f,1f}){
                    var developed=Simulation.DevelopedGenome(g,scale);
                    foreach(var wing in developed.wings){try{WingGene.Validate(wing,scale);checkedWings++;}catch(Exception e){return new{passed=false,iteration=i,scale,adult=JsonUtility.ToJson(g),error=e.ToString()};}}
                }
            }
            return new{passed=true,checkedWings};
        }
    }
}
