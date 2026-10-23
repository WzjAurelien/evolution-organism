using System;
using System.Collections.Generic;
using UnityEngine;
namespace Ecology
{
    [Serializable] public struct TravelLandmark
    {
        public Vector2 point;public float seenAt;public ulong links;
    }
    // Personal, bounded spatial experience. Only verified ground travel adds links.
    // No terrain samples, food amounts or other animals are revealed by this graph.
    [Serializable] public sealed class TraversalMemory
    {
        public const int Capacity=64;
        public List<TravelLandmark> nodes=new List<TravelLandmark>(8);
        public int last=-1;public float nextObservationAt,distanceAt;
        [NonSerialized] ulong[] blocked;
        [NonSerialized] int blockedRevision=-1;
        public TraversalMemory Copy()=>new TraversalMemory{nodes=new List<TravelLandmark>(nodes),last=last,nextObservationAt=nextObservationAt,distanceAt=distanceAt};
        public int LinkCount {get{int n=0;for(int i=0;i<nodes.Count;i++)for(int j=i+1;j<nodes.Count;j++)if(Linked(i,j))n++;return n;}}
        public bool Linked(int a,int b)=>(nodes[a].links&(1UL<<b))!=0;
        void EnsureBlocks(int revision)
        {
            if(blocked==null)blocked=new ulong[Capacity];
            if(blockedRevision!=revision){Array.Clear(blocked,0,blocked.Length);blockedRevision=revision;}
        }
        public bool Blocked(int a,int b,int revision)=>blockedRevision==revision&&blocked!=null&&(blocked[a]&(1UL<<b))!=0;
        public void Block(int a,int b,int revision)
        {
            if(a<0||b<0||a>=nodes.Count||b>=nodes.Count)return;
            EnsureBlocks(revision);blocked[a]|=1UL<<b;blocked[b]|=1UL<<a;
        }
        void Connect(int a,int b)
        {
            if(a==b)return;var x=nodes[a];x.links|=1UL<<b;nodes[a]=x;var y=nodes[b];y.links|=1UL<<a;nodes[b]=y;
        }
        public void Observe(Creature c,GroundNavigator navigator,bool onGround)
        {
            if(!onGround){last=-1;distanceAt=c.distance;return;}
            if(c.age<nextObservationAt)return;nextObservationAt=c.age+2;
            float horizon=Mathf.Clamp(c.genome.sense*c.genome.caution,2,24);
            if(last>=0&&(nodes[last].point-c.position).sqrMagnitude<4){var n=nodes[last];n.seenAt=c.age;nodes[last]=n;return;}
            int nearest=-1;float distance=4;
            for(int i=0;i<nodes.Count;i++){float d=(nodes[i].point-c.position).sqrMagnitude;if(d<distance){nearest=i;distance=d;}}
            int previous=last;
            if(nearest<0){
                nearest=nodes.Count;
                if(nearest==Capacity){
                    float oldest=float.MaxValue;nearest=-1;
                    for(int i=0;i<nodes.Count;i++)if(i!=previous&&nodes[i].seenAt<oldest){oldest=nodes[i].seenAt;nearest=i;}
                    for(int i=0;i<nodes.Count;i++){var n=nodes[i];n.links&=~(1UL<<nearest);nodes[i]=n;if(blocked!=null)blocked[i]&=~(1UL<<nearest);}
                    if(blocked!=null)blocked[nearest]=0;
                }
                var landmark=new TravelLandmark{point=c.position,seenAt=c.age};
                if(nearest==nodes.Count)nodes.Add(landmark);else nodes[nearest]=landmark;
            }else{var n=nodes[nearest];n.seenAt=c.age;nodes[nearest]=n;}
            if(previous>=0&&previous!=nearest&&(nodes[previous].point-c.position).sqrMagnitude<=horizon*horizon&&c.distance-distanceAt>=(nodes[previous].point-nodes[nearest].point).magnitude*.75f&&navigator.Segment(nodes[previous].point,nodes[nearest].point,GroundMobility.For(c),out _))Connect(previous,nearest);
            last=nearest;distanceAt=c.distance;
        }
        public float Familiarity(Vector2 point,float age)
        {
            float value=0;foreach(var n in nodes)value+=Mathf.Exp(-Mathf.Max(0,age-n.seenAt)/180)/(1+(point-n.point).sqrMagnitude);return value;
        }
        public void Validate()
        {
            if(nodes==null||nodes.Count>Capacity||last< -1||last>=nodes.Count||!float.IsFinite(nextObservationAt)||!float.IsFinite(distanceAt))throw new ArgumentException("Invalid personal travel memory");
            ulong allowed=nodes.Count==64?ulong.MaxValue:(1UL<<nodes.Count)-1;
            for(int i=0;i<nodes.Count;i++){
                var n=nodes[i];if(!float.IsFinite(n.point.x)||!float.IsFinite(n.point.y)||!float.IsFinite(n.seenAt)||n.seenAt<0||(n.links&~allowed)!=0||(n.links&(1UL<<i))!=0)throw new ArgumentException("Invalid travel landmark");
                for(int j=0;j<nodes.Count;j++)if(Linked(i,j)!=Linked(j,i))throw new ArgumentException("Asymmetric remembered path");
            }
        }
    }
    public sealed partial class GroundNavigator
    {
        readonly float[] travelCosts=new float[TraversalMemory.Capacity];
        readonly int[] travelParents=new int[TraversalMemory.Capacity],travelChain=new int[TraversalMemory.Capacity];
        readonly bool[] travelClosed=new bool[TraversalMemory.Capacity];
        public int lastTravelVisits,totalTravelVisits,totalTravelSearches;
        bool RememberedWaypoint(Creature c,GroundMobility profile,float horizon,out Vector2 waypoint,out float length,out int hops,out int edgeFrom,out int edgeTo)
        {
            waypoint=c.goal;length=0;hops=0;edgeFrom=edgeTo=-1;var memory=c.travelMemory;
            if(memory==null||memory.nodes.Count<2)return false;int count=memory.nodes.Count;totalTravelSearches++;
            for(int i=0;i<count;i++){travelCosts[i]=float.PositiveInfinity;travelParents[i]=-1;travelClosed[i]=false;}
            // At most four local attachment probes; distant nodes are never sampled.
            float attachment=Mathf.Min(horizon,4);
            for(int attempt=0;attempt<4;attempt++){
                int nearest=-1;float best=attachment*attachment;
                for(int i=0;i<count;i++){float d=(memory.nodes[i].point-c.position).sqrMagnitude;if(!travelClosed[i]&&d<best){nearest=i;best=d;}}
                if(nearest<0)break;travelClosed[nearest]=true;
                if(Segment(c.position,memory.nodes[nearest].point,profile,out _))travelCosts[nearest]=Mathf.Sqrt(best);
            }
            for(int i=0;i<count;i++)travelClosed[i]=false;
            for(int step=0;step<count;step++){
                int at=-1;float best=float.PositiveInfinity;
                for(int i=0;i<count;i++)if(!travelClosed[i]&&travelCosts[i]<best){best=travelCosts[i];at=i;}
                if(at<0)break;travelClosed[at]=true;lastTravelVisits++;totalTravelVisits++;
                for(int next=0;next<count;next++)if(!travelClosed[next]&&memory.Linked(at,next)&&!memory.Blocked(at,next,c.bodyRevision)){
                    float candidate=best+(memory.nodes[at].point-memory.nodes[next].point).magnitude+ExperienceMemory.Risk(c,memory.nodes[next].point)*2;
                    if(candidate<travelCosts[next]){travelCosts[next]=candidate;travelParents[next]=at;}
                }
            }
            int target=-1;float score=float.PositiveInfinity;
            for(int i=0;i<count;i++){
                float gap=(memory.nodes[i].point-c.goal).magnitude;
                if(gap>Mathf.Max(2.5f,LocomotionIntent.ArrivalRadius(c.genome)*2)||!float.IsFinite(travelCosts[i]))continue;
                float candidate=travelCosts[i]+gap;if(candidate<score){score=candidate;target=i;}
            }
            if(target<0)return false;int n=0;for(int i=target;i>=0&&n<count;i=travelParents[i])travelChain[n++]=i;
            if(n<2)return false;edgeFrom=travelChain[n-1];edgeTo=travelChain[n-2];waypoint=memory.nodes[edgeTo].point;
            if((waypoint-c.position).sqrMagnitude<=Mathf.Pow(LocomotionIntent.ArrivalRadius(c.genome),2))return false;
            length=score;hops=n-1;return true;
        }
    }
}
