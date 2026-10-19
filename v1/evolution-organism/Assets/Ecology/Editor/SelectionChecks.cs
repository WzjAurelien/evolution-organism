using System;
using System.IO;
using System.Reflection;
using UnityEngine;
namespace Ecology.Editor
{
    public static class SelectionChecks
    {
        static void Check(bool value,string message){if(!value)throw new Exception(message);}
        static Genome Gene()=>new Genome{size=.42f,speed=1,sense=12,metabolism=1,hue=.35f};
        static Creature Animal(int id,Genome gene,Vector2 position)=>new Creature{id=id,genome=gene,position=position,goal=position,energy=Simulation.CapacityForGenome(gene)*.75f,generation=1,age=120,cooldown=100000,decisionTimer=100000};
        public static object Rules()
        {
            var sim=new Simulation(20261013);var a=new Creature{genome=Gene()};var b=new Creature{genome=Gene()};
            a.genome.appendages.Add(new Appendage{innovation=101,paired=false,along=-.5f,height=-.4f,length=.26f,thickness=.045f,phase=.73f});
            b.genome.appendages.Add(new Appendage{innovation=102,paired=true,along=.5f,height=-.4f,length=.26f,thickness=.045f});
            var cross=typeof(Simulation).GetMethod("Cross",BindingFlags.Instance|BindingFlags.NonPublic);int fromA=0,fromB=0,unchangedPhase=0;float mean=0;
            for(int i=0;i<2000;i++){
                object[] args={a,b,null};var child=(Genome)cross.Invoke(sim,args);var organ=child.appendages.Find(x=>x.innovation==101);
                if(organ!=null){fromA++;Check(!organ.paired,"Single appendage forcibly converted to pair");if(organ.phase==.73f)unchangedPhase++;}
                if(child.appendages.Exists(x=>x.innovation==102))fromB++;mean+=child.LimbCount;
            }
            mean/=2000;Check(fromA>850&&fromA<1150&&fromB>850&&fromB<1150,"Biased nonhomologous inheritance");Check(unchangedPhase>fromA*.75f,"Locomotor phase erased each generation");Check(mean<1.8f,"Union inheritance inflates appendage count");
            var rich=sim.state.creatures[0];rich.age=150;rich.cooldown=0;rich.energy=Simulation.CapacityForGenome(rich.genome)*.9f;rich.plantEaten=20;rich.recoveryFood=0;rich.distance=0;rich.mobilityAverage=0;rich.supportRatio=0;
            Check(sim.ReproductionBlocker(rich)==null,"Anatomy/distance score still gates a well-fed animal");
            rich.energy=.1f;Check(sim.ReproductionBlocker(rich)!=null,"Energy-starved animal eligible for reproduction");
            Vector2 point=Vector2.zero;for(int i=0;i<VegetationField.Count;i++)if(VegetationField.GrassCapacity(i,20261013)>0&&Simulation.Slope(VegetationField.Center(i))<.05f){point=VegetationField.Center(i);break;}
            int cell=VegetationField.Index(point);var small=Animal(1,Gene(),point);var largeGene=Gene();largeGene.size=.9f;largeGene.density=1.4f;var large=Animal(1,largeGene,point);
            var smallReport=Stationary(small,cell);var largeReport=Stationary(large,cell);
            Check(smallReport.food>0&&largeReport.food>0,"No genuine resource consumption");Check(largeReport.cost>smallReport.cost*3,"Body cost does not scale with morphology");
            Check(largeReport.dead&&largeReport.deathTime<smallReport.deathTime,"Costly body is subsidized by stationary grazing");
            var r=new Report{passed=true,inheritedA=fromA,inheritedB=fromB,meanAppendages=mean,preservedPhase=unchangedPhase,small=smallReport,large=largeReport};
            Directory.CreateDirectory("Validation");File.WriteAllText("Validation/selection-v7-rules.json",JsonUtility.ToJson(r,true));return r;
        }
        [Serializable] public class Outcome {public bool dead;public float energy,food,cost,deathTime,remainingGrass;public double error;}
        static Outcome Stationary(Creature animal,int cell)
        {
            var state=new WorldState{seed=20261013,rng=123,nextId=2,injectedEnergy=animal.energy};state.creatures.Add(animal);var sim=new Simulation(state){externalMotion=true};
            // Controlled feeding comparison: place each mouth at the same valid grass contact height.
            // This is a physiology fixture, not a feasible whole-body posture or locomotion test.
            var mouthPoint=animal.position+Vector2.up*(animal.genome.size*animal.genome.length);
            animal.bodyHeight=sim.GroundHeight(mouthPoint)+.18f+animal.genome.size*.1f*animal.genome.bodyDepth;
            float deathTime=1200;
            for(int i=0;i<12000;i++){
                sim.Step();if(sim.Find(1)==null){deathTime=(float)sim.state.time;break;}
            }
            sim.AssertInvariants();return new Outcome{dead=sim.Find(1)==null,energy=animal.energy,food=(float)(animal.plantEaten+animal.meatEaten),cost=animal.energySpent,deathTime=deathTime,remainingGrass=(float)state.grass[cell],error=sim.EnergyError()};
        }
        [Serializable] public class Report {public bool passed;public int inheritedA,inheritedB,preservedPhase;public float meanAppendages;public Outcome small,large;}
        public static object Presentation()
        {
            var rect=new Rect(20,30,200,180);var world=new Vector2(-111,126);Check((EcologyDemo.MapWorld(EcologyDemo.MapPosition(world,rect),rect)-world).magnitude<.001f,"Map click coordinate mismatch");
            var sim=new Simulation(123);var c=sim.state.creatures[0];c.threatTarget=17;Check(ObservationReadout.Reason(sim,c).Contains("#17"),"Wrong threat explanation");c.threatTarget=0;c.energy=.01f;Check(ObservationReadout.Reason(sim,c).Contains("偏低"),"Low energy explanation absent");
            var shader=Shader.Find("Ecology/Habitat");Check(shader&&shader.isSupported,"Habitat shader unsupported");
            var errors=UnityEditor.ShaderUtil.GetShaderMessages(shader);foreach(var error in errors)Check(error.severity!=UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error,error.message);
            return "Map inverse, live diagnoses, habitat shader passed";
        }
    }
}
