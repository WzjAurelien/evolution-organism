using System;
using UnityEngine;
namespace Ecology
{
    [Serializable] public class WingGene
    {
        public int innovation;
        public bool paired=true;
        public int side=1;
        public float along, height=.55f, span=.15f, rootChord=.1f, tipRatio=.45f;
        public float sweep=15, camber=.035f, membrane=.00008f, stiffness=1;
        public float amplitude=45, frequency=2.5f, incidence=10, dihedral=20, strokePlane=25, phase;
        public WingGene Copy()=>(WingGene)MemberwiseClone();
        public WingShape Shape=>new WingShape{span=span,rootChord=rootChord,tipChord=rootChord*tipRatio,sweepDegrees=sweep,camber=camber,
            efficiency=Mathf.Clamp(.9f-.25f*Mathf.Abs(tipRatio-.45f)-.002f*Mathf.Abs(sweep),.45f,.92f),stallDegrees=14+camber*25};
        public float Mass=>Shape.Area*(.008f+membrane*1000)+span*rootChord*rootChord*.025f*stiffness;
        public Vector3 Socket(Genome g)=>BodyMorphology.Socket(g,new Appendage{along=along,height=height},1);
        // Compare the actual stored float32 dimensions with float32-scaled bounds.
        // Mono may otherwise compare a rounded field against an extended-precision
        // product, rejecting an exactly legal juvenile at the lower boundary.
        static bool BelowScaled(float value,float adultMinimum,float scale)
            =>BitConverter.SingleToInt32Bits(value)<BitConverter.SingleToInt32Bits(adultMinimum*scale);
        public static void Validate(WingGene w,float developmentScale=1)
        {
            foreach(float v in new[]{w.along,w.height,w.span,w.rootChord,w.tipRatio,w.sweep,w.camber,w.membrane,w.stiffness,w.amplitude,w.frequency,w.incidence,w.dihedral,w.strokePlane,w.phase})if(!float.IsFinite(v))throw new ArgumentException("Nonfinite wing gene");
            if(!float.IsFinite(developmentScale)||developmentScale<=0||developmentScale>1||BelowScaled(w.span,.04f,developmentScale)||w.span>2.4f||BelowScaled(w.rootChord,.025f,developmentScale)||w.rootChord>1.1f||w.tipRatio<.12f||w.tipRatio>1||BelowScaled(w.membrane,.00003f,developmentScale)||w.membrane>.0015f||w.stiffness<.3f||w.stiffness>2.5f||w.frequency<.4f||w.frequency>5||w.amplitude<5||w.amplitude>65||Mathf.Abs(w.along)>.8f||w.height<-.5f||w.height>1||Mathf.Abs(w.sweep)>60||Mathf.Abs(w.camber)>.12f||Mathf.Abs(w.incidence)>30||Mathf.Abs(w.dihedral)>40||w.strokePlane<0||w.strokePlane>90||Mathf.Abs(w.side)!=1)throw new ArgumentException("Wing gene outside model domain; scale="+developmentScale.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+"; gene="+JsonUtility.ToJson(w));
        }
    }
    [Serializable] public class WingJointState
    {
        public int innovation,side;
        public float stroke,strokeSpeed,pitch,pitchSpeed,phase,damage,airTorque,trim;
        public WingJointState Copy()=>(WingJointState)MemberwiseClone();
    }
    public static class WingSurface
    {
        // A cambered, tapered membrane with a closed rim, not a sphere scaled flat.
        public static Mesh Build(WingGene w,int side)
        {
            const int rows=13,cols=9;int layer=rows*cols;var points=new Vector3[layer*2];var uv=new Vector2[points.Length];var tris=new System.Collections.Generic.List<int>();
            for(int k=0;k<2;k++)for(int r=0;r<rows;r++)for(int j=0;j<cols;j++){
                float t=r/(float)(rows-1),u=j/(float)(cols-1),chord=Mathf.Lerp(w.rootChord,w.rootChord*w.tipRatio,t),x=t*w.span;
                int i=k*layer+r*cols+j;points[i]=new Vector3(side*x,4*w.camber*chord*u*(1-u)+(k==0?1:-1)*w.membrane*.5f,-x*Mathf.Tan(w.sweep*Mathf.Deg2Rad)-u*chord+w.rootChord*.25f);uv[i]=new Vector2(t,u);
                if(r==rows-1||j==cols-1)continue;int b=i+cols;Add(i,b,i+1,k==1);Add(i+1,b,b+1,k==1);
            }
            void Add(int a,int b,int c,bool flip){if((side<0)^flip){int q=b;b=c;c=q;}tris.Add(a);tris.Add(b);tris.Add(c);}
            void Edge(int a,int b){Add(a,b,a+layer,false);Add(b,b+layer,a+layer,false);}
            for(int r=0;r<rows-1;r++){Edge(r*cols,(r+1)*cols);Edge((r+1)*cols+cols-1,r*cols+cols-1);}for(int j=0;j<cols-1;j++){Edge(j+1,j);Edge((rows-1)*cols+j,(rows-1)*cols+j+1);}
            var mesh=new Mesh{name="Inherited cambered wing",vertices=points,uv=uv};mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
    }
}
