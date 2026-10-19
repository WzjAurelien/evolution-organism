using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace Ecology.Editor
{
    public static class InitialHabitatChecks
    {
        static void Check(bool ok,string text){if(!ok)throw new Exception(text);}
        public static object Rules()
        {
            var results=new List<object>();
            foreach(int seed in new[]{20261013,20261014,20261015}){
                var s=new Simulation(seed,TerrainGeometry.CurrentVersion);var old=new Simulation(seed,TerrainGeometry.CurrentVersion,false);
                Check(s.state.creatures.Count==32&&s.state.founderHabitats?.Length==4,"Founder population or habitat count changed");
                float minSpacing=float.MaxValue,maxRadius=0,minGrass=float.MaxValue;
                for(int i=0;i<s.state.creatures.Count;i++){
                    var c=s.state.creatures[i];float radius=(c.position-s.InitialHabitat(i/8)).magnitude;maxRadius=Mathf.Max(radius,maxRadius);
                    float grass=ResourcePatch.At(VegetationField.Index(c.position),s.state).grass;minGrass=Mathf.Min(minGrass,grass);
                    Check(radius<14&&grass>=6&&s.GroundSlope(c.position)<=.15f,"Founder scatters outside a validated habitat");
                    for(int j=0;j<i;j++)minSpacing=Mathf.Min(minSpacing,(c.position-s.state.creatures[j].position).magnitude);
                    for(int j=1;j<=4;j++){var p=Vector2.Lerp(s.InitialHabitat(i/8),c.position,j*.25f);Check(s.GroundHeight(p)>.3f&&s.GroundSlope(p)<=.25f,"Initial group separated by water or steep slope");}
                }
                Check(minSpacing>=6,"Founder spacing collapsed");
                for(int i=0;i<VegetationField.Count;i++)Check(s.state.grass[i]==old.state.grass[i]&&s.state.leaves[i]==old.state.leaves[i]&&s.state.fruits[i]==old.state.fruits[i]&&s.state.seeds[i]==old.state.seeds[i],"Habitat placement injects plants");
                var snapshot=s.state.Snapshot();snapshot.founderHabitats[0]=Vector2.zero;Check(s.InitialHabitat(0)!=Vector2.zero,"Snapshot shares habitat metadata");
                var saved=new Simulation(JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(s.state)));Check(saved.InitialHabitat(0)==s.InitialHabitat(0),"Habitat not restored");saved.AssertInvariants();
                var centers=new List<object>();foreach(var p in s.state.founderHabitats)centers.Add(new{x=p.x,y=p.y});
                results.Add(new{seed,minSpacing,maxRadius,minGrass,centers,plantsUnchanged=true});
            }
            var report=new{passed=true,cases=results};File.WriteAllText("Validation/initial-habitat-rules.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
        }
    }
}
