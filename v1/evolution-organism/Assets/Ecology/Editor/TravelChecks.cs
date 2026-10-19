using System;
using System.IO;
using System.Reflection;
using UnityEngine;
namespace Ecology.Editor
{
    public static class TravelChecks
    {
        static void Check(bool yes,string message){if(!yes)throw new Exception(message);}
        static Creature Animal(Simulation s,Vector2 p)
        {
            var g=new Genome{size=.42f,speed=1,sense=6,metabolism=.7f,muscle=.7f};var c=new Creature{id=s.state.nextId++,genome=g,position=p,goal=p+Vector2.up*50,age=120,energy=Simulation.CapacityForGenome(g)*.95f,generation=1};
            c.tissueEnergy=Simulation.TissueForGenome(g);c.health=Simulation.MaxHealth(c);s.state.injectedEnergy+=c.energy+c.tissueEnergy;s.state.creatures.Add(c);return c;
        }
        public static object Rules()
        {
            Check(MovementEnergy.Posture(2,-100,1)>MovementEnergy.Posture(2,0,1),"Braking cancels propulsion cost");
            var s=FlightExamples.World();int cell=0;while(ResourcePatch.At(cell,s.state).grass<8||ResourcePatch.At(cell,s.state).slope>.05f)cell++;
            var c=Animal(s,VegetationField.Center(cell));c.work=100;c.distance=100;c.actualSpeed=.2f;s.ObserveMovement(c);Check(c.learnedGroundCost==0,"Old lifetime counters create an immediate fictitious lesson");
            float energy=c.energy;for(int i=0;i<120;i++){c.age+=.1f;c.position+=Vector2.up*.02f;c.distance+=.02f;c.work+=.002f;s.ObserveMovement(c);}
            Check(Mathf.Abs(c.learnedGroundCost-.125f)<.002f&&Mathf.Abs(c.learnedGroundSpeed-.2f)<.002f,"Actual movement work or distance overhead is ignored");Check(c.energy==energy,"Observation itself changes energy");
            float groundCost=c.learnedGroundCost;var q=new FoodQuote{accessible=true,cell=VegetationField.Index(c.position),kind=FoodKind.Grass,point=c.position+Vector2.right,stock=1,rawRate=.04f,efficiency=.8f,confidence=1};
            var learned=s.ScoreFood(c,q);c.learnedGroundCost=0;var prior=s.ScoreFood(c,q);c.learnedGroundCost=groundCost;
            Check(learned.travelCost>prior.travelCost&&learned.score<prior.score,"Food plans ignore actual learned transport cost");
            c.genome.wings.Add(new WingGene());double tissue=Simulation.TissueForGenome(c.genome);s.state.injectedEnergy+=tissue-c.tissueEnergy;c.tissueEnergy=tissue;
            for(int i=0;i<120;i++){c.age+=.1f;c.position+=Vector2.up*.02f;c.distance+=.02f;c.work+=.003f;c.bodyHeight=s.GroundHeight(c.position)+BodyPlan.BellyDepth(c.genome);c.flightRequested=true;s.ObserveMovement(c);}
            Check(c.learnedGroundCost==groundCost&&Mathf.Abs(c.learnedAirCost-.175f)<.002f,"Powered takeoff work contaminates ground travel experience");
            var saved=new Simulation(JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(s.state)));Check(saved.state.creatures[0].learnedAirCost==c.learnedAirCost,"Save loses movement knowledge");saved.AssertInvariants();
            c.bodyRevision++;s.ObserveMovement(c);Check(c.learnedGroundCost==0&&c.learnedAirCost==0,"New body keeps costs learned with a previous morphology");
            var report=new{passed=true,brakingCannotCancelPropulsion=true,noFictitiousMigrationLesson=true,groundObservedCost=groundCost,airObservedCost=saved.state.creatures[0].learnedAirCost,foodCostUsesExperience=true,modeSeparation=true,poweredTakeoffSeparated=true,saveResume=true,newBodyRelearns=true,energyError=s.EnergyError()};File.WriteAllText("Validation/travel-rules.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
        }
        public static object Physics()
        {
            if(!UnityEditor.EditorApplication.isPlaying||Time.frameCount<2)throw new Exception("A ticking Play session is required");
            var d=UnityEngine.Object.FindAnyObjectByType<EcologyDemo>();d.paused=true;var flags=BindingFlags.Instance|BindingFlags.NonPublic;var blob=(Mesh)typeof(EcologyDemo).GetField("blobMesh",flags).GetValue(d);var sphere=(Mesh)typeof(EcologyDemo).GetField("sphereMesh",flags).GetValue(d);
            var platform=new GameObject("Travel learning isolated contact test");var floor=platform.AddComponent<BoxCollider>();floor.size=new Vector3(70,1,70);platform.transform.position=new Vector3(350,80,350);var outcomes=new System.Collections.Generic.List<object>();
            try{for(int kind=0;kind<3;kind++){
                var s=FlightExamples.World();var c=Animal(s,new Vector2(340+kind*8,350));if(kind==1)foreach(float along in new[]{-.65f,.65f})c.genome.appendages.Add(new Appendage{innovation=along<0?1:2,paired=true,along=along,height=-.4f,length=.26f,thickness=.045f,phase=along<0?0:Mathf.PI});
                if(kind==2){c.genome.size=.3f;c.genome.sense=8;c.genome.muscle=.625f;c.genome.metabolism=.75f;BodyPlan.Invalidate(c.genome);float initialEnergy=Simulation.CapacityForGenome(c.genome)*.95f;s.state.injectedEnergy+=initialEnergy-c.energy;c.energy=initialEnergy;c.health=Simulation.MaxHealth(c);}
                double tissue=Simulation.TissueForGenome(c.genome);s.state.injectedEnergy+=tissue-c.tissueEnergy;c.tissueEnergy=tissue;
                c.bodyHeight=80.5f+BodyPlan.BellyDepth(c.genome)+.04f;var view=PhysicsCreature.Create(c,platform.transform,blob,sphere,d.slime,d.dark,d.light,true);UnityEngine.Physics.SyncTransforms();
                for(int i=0;i<1500;i++){c.age+=.02f;view.Read(c);s.ObserveMovement(c);view.Drive(c,s,.02f,c.age);UnityEngine.Physics.Simulate(.02f);}
                view.Read(c);float measured=(c.work+c.distance*.025f)/Mathf.Max(.001f,c.distance);float ratio=c.learnedGroundCost/measured;
                Check(c.distance>.2f&&c.learnedGroundCost>0&&c.learnedGroundSpeed>0&&ratio>.5f&&ratio<2,"Learned route cost disagrees with actual physical work");s.AssertInvariants();
                float foodPerStep=8f/LocalGrass.Count*Simulation.Assimilation(c.genome,FoodKind.Grass,.75f);float requiredPerStep=s.MaintenancePerSecond(c)*2/c.learnedGroundSpeed+measured*2;
                outcomes.Add(new{kind=kind==0?"slime":kind==1?"four-foot":"founder-slime",maintenance=s.MaintenancePerSecond(c),idealFreshGrassEnergyPer2m=foodPerStep,actualCostPer2m=requiredPerStep,breakEvenFoodMultiplier=requiredPerStep/foodPerStep,distance=c.distance,work=c.work,measuredEnergyPerMeter=measured,learnedEnergyPerMeter=c.learnedGroundCost,learnedSpeed=c.learnedGroundSpeed,energyError=s.EnergyError()});view.Retire();UnityEngine.Object.DestroyImmediate(view.gameObject);
            }}finally{UnityEngine.Object.DestroyImmediate(platform);}
            var report=new{passed=true,fullPhysX=true,cases=outcomes};File.WriteAllText("Validation/travel-physics.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));return report;
        }
    }
}
