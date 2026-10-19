using System.Collections.Generic;
using UnityEngine;
namespace Ecology
{
    public partial class Simulation
    {
        public Genome[] PreviewDescendants(Genome first,Genome second,int generations=8)
        {
            var sandbox=new Simulation(state.Snapshot());var result=new Genome[6];
            for(int sample=0;sample<result.Length;sample++){
                var a=first.Copy();var b=second.Copy();
                for(int generation=0;generation<generations;generation++){
                    var one=sandbox.Cross(new Creature{genome=a},new Creature{genome=b},out _);
                    var two=sandbox.Cross(new Creature{genome=a},new Creature{genome=b},out _);a=one;b=two;
                }
                result[sample]=a;
            }
            return result;
        }
        // Mutation is occasional; most inherited loci survive a generation unchanged.
        float Drift(float value,float amount,float min,float max)=>Mathf.Clamp(value+(Unit()<.12f?Range(-amount,amount):0),min,max);
        Genome Cross(Creature a,Creature b,out string change)
        {
            var geneA=InheritedGenome(a);var geneB=InheritedGenome(b);
            // Keep co-adapted body proportions together; recombine physiology separately.
            Genome body=Unit()<.5f?geneA:geneB;
            var g=body.Copy();g.appendages.Clear();
            g.size=Drift(body.size,.015f,.28f,1.05f);g.width=Drift(body.width,.035f,.45f,1.35f);
            g.length=Drift(body.length,.04f,.7f,1.8f);g.bodyDepth=Drift(body.bodyDepth,.03f,.65f,1.25f);g.taper=Drift(body.taper,.03f,-.4f,.4f);
            Genome motor=Unit()<.5f?geneA:geneB;
            g.muscle=Drift(motor.muscle,.04f,.5f,1.8f);g.density=Drift(motor.density,.035f,.35f,1.5f);
            g.speed=Drift(motor.speed,.04f,.45f,1.5f);g.metabolism=Drift(motor.metabolism,.025f,.65f,1.3f);g.flexibility=Drift(motor.flexibility,.04f,.4f,1.6f);
            Genome diet=Unit()<.5f?geneA:geneB;
            g.trophicBias=Mathf.Clamp01(diet.trophicBias+(Unit()<.2f?Range(-.08f,.08f):0));g.fiberDigest=Mathf.Clamp01(diet.fiberDigest+(Unit()<.2f?Range(-.08f,.08f):0));
            g.gutSize=Drift(diet.gutSize,.06f,.6f,2);g.digestionRate=Drift(diet.digestionRate,.06f,.6f,1.8f);g.growthRate=Drift(body.growthRate,.04f,.6f,1.5f);
            g.plantEfficiency=Drift(diet.plantEfficiency,.03f,.6f,1.35f);g.bite=Drift(diet.bite,.03f,.5f,1.5f);
            Genome senses=Unit()<.5f?geneA:geneB;
            g.sense=Drift(senses.sense,.35f,3,20);g.caution=Drift(senses.caution,.03f,.7f,1.35f);
            g.hue=Mathf.Repeat(body.hue+(Unit()<.12f?Range(-.025f,.025f):0),1);
            g.saturation=Drift(body.saturation,.025f,0,1);g.brightness=Drift(body.brightness,.025f,.35f,1);
            bool bodyChanged=MutateBody(g);
            // At a homologous locus, inherit one intact organ. A locus present in only
            // one parent is expressed half the time, so crossing never simply unions two bodies.
            var loci=new SortedSet<int>();foreach(var organ in geneA.appendages)loci.Add(organ.innovation);foreach(var organ in geneB.appendages)loci.Add(organ.innovation);
            foreach(int locus in loci){
                var first=geneA.appendages.Find(x=>x.innovation==locus);var second=geneB.appendages.Find(x=>x.innovation==locus);
                var source=Unit()<.5f?first:second;if(source==null)continue;
                var organ=source.Copy();
                organ.length=Drift(organ.length,.015f,.06f,.85f);organ.thickness=Drift(organ.thickness,.003f,.02f,.14f);
                organ.along=Drift(organ.along,.025f,-.75f,.75f);organ.height=Drift(organ.height,.04f,-.72f,-.15f);
                if(Unit()<.12f)organ.phase=Mathf.Repeat(organ.phase+Range(-.12f,.12f),Mathf.PI*2);
                MutateShape(organ,null);g.appendages.Add(organ);
            }
            change=bodyChanged?"躯干轮廓变异":"双亲重组";
            float structural=Unit();
            if(structural<.04f&&g.OrganCount+2<=OrganBudget){
                Appendage organ;
                if(g.appendages.Count>0&&Unit()<.5f){organ=g.appendages[Index(g.appendages.Count)].Copy();change="附肢复制";}
                else{organ=new Appendage{paired=true,height=-Range(.6f,.7f)*g.bodyDepth,length=g.size*Range(.22f,.38f),thickness=g.size*Range(.07f,.10f),rootFlare=1.3f};change="微小附肢表达";}
                organ.along=Range(-.75f,.75f);organ.phase=Range(0,Mathf.PI*2);organ.innovation=state.nextInnovation++;
                g.appendages.Add(organ);
            }else if(structural<.08f&&g.appendages.Count>0){g.appendages.RemoveAt(Index(g.appendages.Count));change="附肢表达关闭";}
            MutateWings(g,geneA,geneB,ref change);
            // No forced bilateral conversion, phase reset or positional pruning after inheritance.
            return g;
        }
        void MutateWings(Genome g,Genome a,Genome b,ref string change)
        {
            g.wings.Clear();var loci=new SortedSet<int>();foreach(var w in a.wings)loci.Add(w.innovation);foreach(var w in b.wings)loci.Add(w.innovation);
            foreach(int id in loci){var first=a.wings.Find(w=>w.innovation==id);var second=b.wings.Find(w=>w.innovation==id);var source=Unit()<.5f?first:second;
                if(source==null||g.OrganCount+(source.paired?2:1)>OrganBudget)continue;var w=source.Copy();
                if(Unit()<.55f){
                    w.span=Mathf.Clamp(w.span*Mathf.Exp(Range(-.18f,.18f)),.04f,2.4f);w.rootChord=Mathf.Clamp(w.rootChord*Mathf.Exp(Range(-.15f,.15f)),.025f,1.1f);
                    w.tipRatio=Mathf.Clamp(w.tipRatio+Range(-.06f,.06f),.12f,1);w.along=Drift(w.along,.06f,-.8f,.8f);w.height=Drift(w.height,.07f,-.5f,1);
                    w.sweep=Drift(w.sweep,4,-20,60);w.camber=Drift(w.camber,.012f,-.12f,.12f);w.membrane=Drift(w.membrane,.00002f,.00003f,.0015f);w.stiffness=Drift(w.stiffness,.12f,.3f,2.5f);
                    w.amplitude=Drift(w.amplitude,5,5,65);w.frequency=Drift(w.frequency,.25f,.4f,5);w.incidence=Drift(w.incidence,3,-30,30);w.dihedral=Drift(w.dihedral,4,-40,40);w.strokePlane=Drift(w.strokePlane,6,0,90);w.phase=Mathf.Repeat(w.phase+Range(-.15f,.15f),Mathf.PI*2);
                    change=change=="双亲重组"?"翼形微调":change+" · 翼形微调";
                }
                if(Unit()<.01f&&g.OrganCount+2<=OrganBudget){w.paired=!w.paired;w.side=Unit()<.5f?-1:1;}
                WingGene.Validate(w);g.wings.Add(w);
            }
            float structural=Unit();
            if(structural<.035f&&g.OrganCount+2<=OrganBudget){
                WingGene w;if(g.wings.Count>0&&Unit()<.5f){w=g.wings[Index(g.wings.Count)].Copy();w.along=Range(-.8f,.8f);change="翼面复制";}
                else{w=new WingGene{span=g.size*Range(.25f,.5f),rootChord=g.size*Range(.15f,.3f),height=Range(.1f,.85f),along=Range(-.7f,.7f),strokePlane=Range(0,90),phase=Range(0,Mathf.PI*2)};change="微小翼面表达";}
                w.innovation=state.nextInnovation++;g.wings.Add(w);
            }else if(structural<.07f&&g.wings.Count>0){g.wings.RemoveAt(Index(g.wings.Count));change="翼面关闭";}
        }
        bool MutateBody(Genome g)
        {
            bool activated=false;
            if(!BodyPlan.Expressed(g)){
                if(Unit()>=.22f)return false;
                BodyPlan.Neutral(g);activated=true;
            }else if(Unit()>=.55f)return false;
            int index=1+Index(g.sections.Count-2);var node=g.sections[index];
            float factor=activated?(Unit()<.5f?Range(.5f,.72f):Range(1.28f,1.55f)):Mathf.Exp(Range(-.23f,.23f));
            node.radiusX=Mathf.Clamp(node.radiusX*factor,.12f,1.8f);
            node.radiusY=Mathf.Clamp(node.radiusY*(activated?factor:Mathf.Exp(Range(-.23f,.23f))),.12f,1.8f);
            if(Unit()<.3f)node.offsetY=Mathf.Clamp(node.offsetY+Range(-.07f,.07f),-.45f,.45f);
            if(!activated&&Unit()<.12f){
                float low=g.sections[index-1].position+.1f,high=g.sections[index+1].position-.1f;
                node.position=Mathf.Clamp(node.position+Range(-.07f,.07f),low,high);
            }
            if(g.sections.Count<12&&Unit()<.12f){
                int gap=Index(g.sections.Count-1);float z=(g.sections[gap].position+g.sections[gap+1].position)*.5f;
                if(g.sections[gap+1].position-g.sections[gap].position>.24f){var left=g.sections[gap];var right=g.sections[gap+1];g.sections.Insert(gap+1,new BodySection{position=z,radiusX=Mathf.Clamp(Mathf.Sqrt((left.radiusX*left.radiusX+right.radiusX*right.radiusX)*.5f),.12f,1.8f),radiusY=Mathf.Clamp(Mathf.Sqrt((left.radiusY*left.radiusY+right.radiusY*right.radiusY)*.5f),.12f,1.8f),offsetY=(left.offsetY+right.offsetY)*.5f});}
            }
            if(Unit()<.15f){var tip=Unit()<.5f?g.sections[0]:g.sections[g.sections.Count-1];tip.position+=Mathf.Sign(tip.position)*Range(-.03f,.12f);tip.position=Mathf.Sign(tip.position)*Mathf.Clamp(Mathf.Abs(tip.position),.9f,1.8f);}
            g.sections[0].position=Mathf.Min(g.sections[0].position,g.sections[1].position-.1f);
            int last=g.sections.Count-1;g.sections[last].position=Mathf.Max(g.sections[last].position,g.sections[last-1].position+.1f);
            if(g.sections.Count>5&&Unit()<.06f)g.sections.RemoveAt(1+Index(g.sections.Count-2));
            BodyPlan.Invalidate(g);BodyPlan.Validate(g);return true;
        }
        void MutateShape(Appendage a,Appendage unused)
        {
            a.upperFraction=Drift(a.upperFraction,.02f,.3f,.7f);a.rootFlare=Drift(a.rootFlare,.05f,.85f,2.3f);
            a.tipRatio=Drift(a.tipRatio,.04f,.22f,1.15f);a.bulge=Drift(a.bulge,.05f,.6f,1.8f);
            a.aspect=Drift(a.aspect,a.aspect*.04f,.35f,2.8f);a.sectionPower=Drift(a.sectionPower,.07f,1.2f,4);
            a.curvature=Drift(a.curvature,.018f,-.3f,.3f);a.footWidth=Drift(a.footWidth,a.footWidth*.04f,.6f,2.5f);
            a.footLength=Drift(a.footLength,a.footLength*.05f,.6f,2.4f);a.shapeKey=0;a.shapeVolume=0;
        }
    }
}
