using System;
using UnityEngine;
namespace Ecology
{
    // Identical boundary and save fixtures run in the Editor and the shipped player.
    public static class WingDevelopmentTrial
    {
        [Serializable] public sealed class Report
        {
            public bool passed=true,storedFloat32Boundary=true,oneUlpOutsideRejected=true,invalidScaleRejected=true,juvenileSaveRoundtrip=true;public int checks;
        }
        public static Report Run()
        {
            int checks=0;var gene=new Genome{size=.3f,speed=1,sense=5,metabolism=.8f};gene.wings.Add(new WingGene{span=.04f,rootChord=.025f,membrane=.00003f});
            foreach(float scale in new[]{.82f,.84f,.9f,.999f,.99999994f,1f}){
                var developed=Simulation.DevelopedGenome(gene,scale);var w=developed.wings[0];WingGene.Validate(w,scale);checks++;
                for(int field=0;field<3;field++){
                    var bad=w.Copy();float value=field==0?bad.span:field==1?bad.rootChord:bad.membrane;value=BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value)-1);
                    if(field==0)bad.span=value;else if(field==1)bad.rootChord=value;else bad.membrane=value;
                    bool rejected=false;try{WingGene.Validate(bad,scale);}catch(ArgumentException){rejected=true;}if(!rejected)throw new Exception("One-ULP out-of-domain wing accepted");checks++;
                }
            }
            foreach(float badScale in new[]{float.NaN,float.PositiveInfinity,0f,-1f}){bool rejected=false;try{WingGene.Validate(gene.wings[0],badScale);}catch(ArgumentException){rejected=true;}if(!rejected)throw new Exception("Invalid development scale accepted");checks++;}
            var sim=FlightExamples.World();var g=Simulation.DevelopedGenome(gene,.9f);var c=FlightExamples.Animal(g,1,new Vector3(-100,Simulation.Height(new Vector2(-100,120))+BodyPlan.BellyDepth(g),120),sim,0);c.matureGenome=gene;c.growthScale=.9f;c.flightRequested=false;sim.AssertInvariants();
            var restored=new Simulation(WorldSave.Decode(WorldSave.Encode(sim.state.Snapshot())));restored.AssertInvariants();
            if(BitConverter.SingleToInt32Bits(restored.state.creatures[0].genome.wings[0].rootChord)!=BitConverter.SingleToInt32Bits(g.wings[0].rootChord))throw new Exception("Boundary wing changed during save");
            return new Report{checks=checks};
        }
    }
}
