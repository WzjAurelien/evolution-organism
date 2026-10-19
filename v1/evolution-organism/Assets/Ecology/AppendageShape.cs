using UnityEngine;
namespace Ecology
{
    // Continuous shape genes; no fixed catalogue of ball/box/cone prefabs.
    public static class AppendageShape
    {
        public static float Profile(Appendage a,float t)
        {
            float root=Mathf.Lerp(a.rootFlare,a.bulge,Mathf.SmoothStep(0,1,t/.42f));
            return Mathf.Lerp(root,a.tipRatio,Mathf.SmoothStep(0,1,(t-.42f)/.58f));
        }
        public static Vector2 Section(float angle,float power)
        {
            float x=Mathf.Cos(angle),y=Mathf.Sin(angle),e=2/Mathf.Clamp(power,1.2f,4);
            return new Vector2(Mathf.Sign(x)*Mathf.Pow(Mathf.Abs(x),e),Mathf.Sign(y)*Mathf.Pow(Mathf.Abs(y),e));
        }
        static float Area(float power)
        {
            float area=0;for(int i=0;i<16;i++){var a=Section(i*Mathf.PI/8,power);var b=Section((i+1)*Mathf.PI/8,power);area+=a.x*b.y-a.y*b.x;}return area*.5f;
        }
        static float Volume(Appendage a)
        {
            float sum=0;for(int i=0;i<24;i++){float r=Profile(a,(i+.5f)/24);sum+=r*r/24;}
            return (sum+.18f*a.footWidth*a.footLength)*Area(a.sectionPower)*(1+2*a.curvature*a.curvature);
        }
        static readonly float referenceVolume=Volume(new Appendage());
        static readonly float referenceArea=Area(2);
        static Vector2 Moments(Appendage a)
        {
            float sum=0,first=0,second=0;
            for(int i=0;i<24;i++){float t=(i+.5f)/24,r=Profile(a,t),w=r*r/24;sum+=w;first+=w*t;second+=w*t*t;}
            float foot=.18f*a.footWidth*a.footLength,at=1+.16f*a.footLength;
            sum+=foot;first+=foot*at;second+=foot*at*at;
            float center=first/sum;return new Vector2(center,Mathf.Max(0,second/sum-center*center));
        }
        static readonly Vector2 referenceMoments=Moments(new Appendage());
        static void Cache(Appendage a)
        {
            int key=a.rootFlare.GetHashCode();unchecked{
                key=key*31+a.tipRatio.GetHashCode();key=key*31+a.bulge.GetHashCode();key=key*31+a.aspect.GetHashCode();key=key*31+a.sectionPower.GetHashCode();
                key=key*31+a.curvature.GetHashCode();key=key*31+a.footWidth.GetHashCode();key=key*31+a.footLength.GetHashCode();}
            if(a.shapeKey==key&&a.shapeVolume>0)return;
            a.shapeKey=key;a.shapeVolume=Volume(a)/referenceVolume;
            float minimum=Mathf.Min(a.rootFlare,Mathf.Min(a.tipRatio,a.bulge));
            a.shapeArea=Mathf.Pow(minimum/.55f,2)*Area(a.sectionPower)/referenceArea;
            a.shapeWeak=Mathf.Sqrt(Mathf.Min(a.aspect,1/a.aspect))/(1+2*Mathf.Abs(a.curvature));
            var moments=Moments(a);a.shapeCenter=Mathf.Clamp(.45f+moments.x-referenceMoments.x,.2f,.85f);
            a.shapeVariance=Mathf.Clamp(1f/12+moments.y-referenceMoments.y,.02f,.3f);
        }
        public static float VolumeFactor(Appendage a){Cache(a);return a.shapeVolume;}
        public static float BearingFactor(Appendage a){Cache(a);return a.shapeArea;}
        public static float WeakAxis(Appendage a){Cache(a);return a.shapeWeak;}
        public static float Mass(Appendage a)=>Mathf.Max(.024f,a.length*a.thickness*a.thickness*35*VolumeFactor(a));
        public static float CenterFraction(Appendage a){Cache(a);return a.shapeCenter;}
        public static float LongitudinalVariance(Appendage a){Cache(a);return a.shapeVariance;}
        public static float FootArea(Appendage a)=>Mathf.PI*Mathf.Pow(a.thickness*1.35f,2)*a.footWidth*a.footLength;
    }
}
