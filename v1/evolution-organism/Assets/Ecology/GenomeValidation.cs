using System;
namespace Ecology
{
    public static class GenomeValidation
    {
        public static bool EmptyBlueprint(Genome g)=>g!=null&&g.size==0&&g.speed==0&&g.sense==0&&g.metabolism==0&&(g.sections==null||g.sections.Count==0)&&(g.appendages==null||g.appendages.Count==0)&&(g.wings==null||g.wings.Count==0);
        static void Finite(float x){if(!float.IsFinite(x))throw new ArgumentException("Nonfinite inherited body parameter");}
        public static void Check(Genome g)
        {
            if(g==null||g.appendages==null||g.wings==null)throw new ArgumentException("Incomplete genome");
            Finite(g.size);Finite(g.width);Finite(g.length);Finite(g.bodyDepth);Finite(g.density);Finite(g.speed);Finite(g.sense);Finite(g.metabolism);Finite(g.muscle);Finite(g.flexibility);Finite(g.taper);
            Finite(g.hue);Finite(g.saturation);Finite(g.brightness);Finite(g.plantEfficiency);Finite(g.bite);Finite(g.caution);Finite(g.trophicBias);Finite(g.fiberDigest);Finite(g.gutSize);Finite(g.digestionRate);Finite(g.growthRate);
            if(g.size<=0||g.width<=0||g.length<=0||g.bodyDepth<=0||g.density<=0||g.muscle<0||g.speed<0||g.sense<0||g.metabolism<0||g.flexibility<0)throw new ArgumentException("Invalid body dimensions or physiology");
            foreach(var a in g.appendages){
                if(a==null)throw new ArgumentException("Missing appendage");
                Finite(a.along);Finite(a.height);Finite(a.length);Finite(a.thickness);Finite(a.phase);Finite(a.upperFraction);Finite(a.rootFlare);Finite(a.tipRatio);Finite(a.bulge);Finite(a.aspect);Finite(a.sectionPower);Finite(a.curvature);Finite(a.footWidth);Finite(a.footLength);
                if(a.length<0||a.thickness<0||a.aspect<=0||a.footWidth<=0||a.footLength<=0)throw new ArgumentException("Invalid appendage geometry");
            }
            BodyPlan.Validate(g);
        }
    }
}
