using System;
using System.IO;
using System.Reflection;
using UnityEngine;
namespace Ecology.Editor
{
    public static class GrazingChecks
    {
        static void Check(bool yes,string text){if(!yes)throw new Exception(text);}
        public static void Run()
        {
            try{
                var sim=FlightExamples.World();int cell=0;while(ResourcePatch.At(cell,sim.state.seed).grass<8||ResourcePatch.At(cell,sim.state.seed).leaves>0)cell++;
                var g=new Genome{size=.28f,trophicBias=1,fiberDigest=.9f,speed=1};var p=VegetationField.Center(cell);
                var c=new Creature{id=1,genome=g,position=p,goal=p,energy=1,health=2,age=120,actualSpeed=.08f,bodyHeight=Simulation.Height(p)+BodyPlan.BellyDepth(g)};
                c.tissueEnergy=Simulation.TissueForGenome(g);sim.state.creatures.Add(c);sim.state.injectedEnergy+=c.energy+c.tissueEnergy;
                double total=ResourcePatch.At(cell,sim.state.seed).grass;sim.state.grass[cell]=total;sim.state.injectedEnergy+=total;
                int slot=LocalGrass.Slot(cell,p);double initial=LocalGrass.Stock(sim.state,cell,slot);sim.Graze(c,1000);
                Check(LocalGrass.Stock(sim.state,cell,slot)<1e-6,"Grazing did not empty local patch");Check(sim.state.grass[cell]>total*.9,"One bite consumed remote grass");
                double eaten=c.rawConsumed;sim.Graze(c,100);Check(c.rawConsumed==eaten,"Stationary animal eats remote patch");
                typeof(Simulation).GetMethod("ChoosePlant",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(sim,new object[]{c});Check((c.goal-c.position).magnitude>.3f,"Empty patch does not trigger migration");
                var snap=sim.state.Snapshot();snap.grassPatches[0].stock[slot]=1;Check(LocalGrass.Stock(sim.state,cell,slot)<1e-6,"Snapshot shares grazing patches");
                var restored=new Simulation(JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(sim.state)));Check(LocalGrass.Stock(restored.state,cell,slot)<1e-6,"Save refills depleted grass");
                sim.state.time=ResourcePatch.At(cell,sim.state.seed).grassTime;VegetationField.Regrow(sim.state,cell);Check(Math.Abs(LocalGrass.Stock(sim.state,cell,slot)/initial-.9)<1e-6,"Local grass recovery calibration changed");sim.AssertInvariants();restored.AssertInvariants();
                ResourceChecks.Batch();
                File.WriteAllText("Validation/local-grazing-rules.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{passed=true,patchSize=LocalGrass.Size,initialLocalStock=initial,migrationDistance=(c.goal-c.position).magnitude,energyError=sim.EnergyError(),noRemoteGrass=true,persistentDepletion=true},Newtonsoft.Json.Formatting.Indented));
            }catch(Exception e){File.WriteAllText("Validation/local-grazing-rules-error.txt",e.ToString());Debug.LogException(e);}
        }
    }
}
