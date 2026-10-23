using System;
using UnityEngine;
namespace Ecology
{
    public enum RouteStatus { Idle, Waiting, Planning, Following, Arrived, Unreachable, SearchLimit }
    public sealed class GroundRoute
    {
        public readonly Vector2[] points=new Vector2[64];
        public Vector2 deferredGoal;public float deferredUntil;
        public int count,cursor,revision;public Vector2 goal,start;public float length,ascent,retryAt,nextProbeAt;public bool complete;
        public RouteStatus status;
        public bool usingMemory;public float rememberedLength;public int rememberedHops,memoryFrom=-1,memoryTo=-1;
        public string Description=>status==RouteStatus.Following?(usingMemory?$"沿已走路线 · {rememberedHops} 段记忆":$"地形绕行 · {Mathf.Max(0,count-cursor)} 个路点"):status==RouteStatus.Waiting||status==RouteStatus.Planning?"规划局部路线":status==RouteStatus.Unreachable?"当前地形不可达":status==RouteStatus.SearchLimit?"局部规划范围受限":status==RouteStatus.Arrived?"已到达":"直达 / 无需移动";
        public float Remaining(Vector2 position){float sum=0;for(int i=cursor;i<count;i++){sum+=(points[i]-position).magnitude;position=points[i];}return sum;}
        public bool Matches(Creature c)=>revision==c.bodyRevision&&(goal-c.goal).sqrMagnitude<.04f;
    }
    public readonly struct GroundMobility
    {
        public readonly float grade,width,length;
        public GroundMobility(float grade,float width,float length){this.grade=grade;this.width=width;this.length=length;}
        public static GroundMobility For(Creature c)
        {
            var g=c.genome;var bounds=BodyPlan.Measure(g).bounds;
            float muscle=g.muscle*g.metabolism*g.width*g.density*BodyPlan.Measure(g).strength*Mathf.Pow(g.size/.42f,2),mass=Simulation.MassScale(g);
            foreach(var a in g.appendages)mass+=AppendageShape.Mass(a)*(a.paired?2:1);foreach(var w in g.wings)mass+=w.Mass*(w.paired?2:1);
            if(c.totalMass>0)mass=c.totalMass;
            float energy=Mathf.Clamp01(c.energy/Mathf.Max(.05f,Simulation.CapacityForGenome(g)*.2f));
            float grade=Mathf.Clamp(3*muscle*energy/Mathf.Max(.01f,mass*Physics.gravity.magnitude)*.8f,.015f,.4f),normal=0;int usable=0;
            foreach(var a in g.appendages)if(a.length>BodyPlan.BellyDepth(g)+BodyMorphology.Socket(g,a,1).y+.015f){int n=a.paired?2:1;usable+=n;normal+=n*Mathf.Min(1200*AppendageShape.FootArea(a),1200*Mathf.PI*a.thickness*a.thickness*g.muscle*AppendageShape.BearingFactor(a));}
            normal=Mathf.Min(normal,18*muscle*energy);
            if(usable>=4&&normal>mass*Physics.gravity.magnitude*1.15f)grade=Mathf.Max(grade,Mathf.Min(.45f,.6f*(normal/(mass*Physics.gravity.magnitude)-1)));
            return new GroundMobility(grade,Mathf.Max(.08f,bounds.extents.x),Mathf.Max(.08f,bounds.extents.z));
        }
    }
    // One shared bounded A* workspace per world. Terrain knowledge stays inside the animal's current sense horizon.
    public sealed partial class GroundNavigator
    {
        public const int Side=51,Nodes=Side*Side,NodeBudgetPerStep=96,MaxExpansions=2048;
        readonly Func<Vector2,float> height;readonly float water;readonly bool worldBounds;
        readonly float[] costs=new float[Nodes],scores=new float[Nodes];readonly int[] parents=new int[Nodes],stamp=new int[Nodes],closed=new int[Nodes],heap=new int[Nodes],heapSlot=new int[Nodes],chain=new int[Nodes];
        int epoch,heapCount,expanded,startNode,endNode,bestNode,scanCursor,directBudget;Creature actor;GroundRoute route;GroundMobility mobility;Vector2 origin,endpoint;float radius;bool partial,touchedHorizon;
        public int totalExpansions,searches,failed,completed,lastStepExpansions;
        public GroundNavigator(Func<Vector2,float> height,float water=0,bool worldBounds=true){this.height=height;this.water=water;this.worldBounds=worldBounds;}
        bool Land(Vector2 p)=>!worldBounds||Mathf.Abs(p.x)<511&&Mathf.Abs(p.y)<511;
        public bool Segment(Vector2 a,Vector2 b,GroundMobility profile,out float ascent)
        {
            ascent=0;var delta=b-a;float distance=delta.magnitude;if(distance<.001f)return true;
            Vector2 along=delta/distance,side=new Vector2(-along.y,along.x);float previous=height(a);int samples=Mathf.Max(1,Mathf.CeilToInt(distance/.5f));
            for(int i=1;i<=samples;i++){
                var p=Vector2.Lerp(a,b,i/(float)samples);if(!Land(p))return false;float h=height(p),grade=Mathf.Abs(h-previous)/(distance/samples);
                if(h<=water+.25f||grade>profile.grade+.015f)return false;
                float left=height(p-side*profile.width),right=height(p+side*profile.width),front=height(p+along*profile.length),back=height(p-along*profile.length);
                if(Mathf.Min(Mathf.Min(left,right),Mathf.Min(front,back))<=water+.2f||Mathf.Max(Mathf.Abs(left-h),Mathf.Abs(right-h))/profile.width>profile.grade+.03f||Mathf.Max(Mathf.Abs(front-h),Mathf.Abs(back-h))/profile.length>profile.grade+.03f)return false;
                ascent+=Mathf.Max(0,h-previous);previous=h;
            }
            return true;
        }
        Vector2 Point(int node)=>node==startNode?route.start:origin+new Vector2(node%Side,node/Side);
        int Node(Vector2 p)=>Mathf.Clamp(Mathf.RoundToInt(p.y-origin.y),0,Side-1)*Side+Mathf.Clamp(Mathf.RoundToInt(p.x-origin.x),0,Side-1);
        bool Less(int a,int b)=>scores[a]<scores[b]||scores[a]==scores[b]&&a<b;
        void Swap(int a,int b){int x=heap[a];heap[a]=heap[b];heap[b]=x;heapSlot[heap[a]]=a;heapSlot[heap[b]]=b;}
        void Push(int node)
        {
            int i=heapCount++;heap[i]=node;heapSlot[node]=i;
            while(i>0){int p=(i-1)/2;if(!Less(heap[i],heap[p]))break;Swap(i,p);i=p;}
        }
        void Improve(int node){int i=heapSlot[node];while(i>0){int p=(i-1)/2;if(!Less(heap[i],heap[p]))break;Swap(i,p);i=p;}}
        int Pop()
        {
            int first=heap[0];heapCount--;if(heapCount==0)return first;heap[0]=heap[heapCount];heapSlot[heap[0]]=0;int i=0;
            while(i*2+1<heapCount){int j=i*2+1;if(j+1<heapCount&&Less(heap[j+1],heap[j]))j++;if(!Less(heap[j],heap[i]))break;Swap(i,j);i=j;}return first;
        }
        void Start(Creature c)
        {
            actor=c;route=c.navigation;mobility=GroundMobility.For(c);radius=Mathf.Clamp(c.genome.sense*c.genome.caution,2,24);route.start=c.position;
            origin=new Vector2(Mathf.Round(c.position.x)-25,Mathf.Round(c.position.y)-25);startNode=Node(c.position);endpoint=c.goal;
            route.usingMemory=RememberedWaypoint(c,mobility,radius,out endpoint,out route.rememberedLength,out route.rememberedHops,out route.memoryFrom,out route.memoryTo);
            partial=(endpoint-c.position).magnitude>radius-1;if(partial)endpoint=c.position+(endpoint-c.position).normalized*Mathf.Max(1,radius-1);
            touchedHorizon=false;endNode=Node(endpoint);bestNode=startNode;heapCount=expanded=0;epoch++;if(epoch==int.MaxValue){Array.Clear(stamp,0,stamp.Length);Array.Clear(closed,0,closed.Length);epoch=1;}
            costs[startNode]=0;scores[startNode]=(endpoint-c.position).magnitude;parents[startNode]=-1;stamp[startNode]=epoch;Push(startNode);route.status=RouteStatus.Planning;searches++;
        }
        void Finish(int node,bool reached,bool limit)
        {
            if(reached){
                int n=0;for(int at=node;at>=0&&n<Nodes;at=parents[at])chain[n++]=at;
                route.count=route.cursor=0;route.length=route.ascent=0;Vector2 previous=actor.position;
                // Greedy string pulling keeps every retained segment under the same body/slope/water rules.
                for(int at=n-2;at>=0;){
                    int best=at;for(int candidate=at-1;candidate>=0;candidate--)if(Segment(previous,Point(chain[candidate]),mobility,out _))best=candidate;else break;
                    var p=Point(chain[best]);if(route.count>=route.points.Length-1){reached=false;limit=true;break;}
                    route.points[route.count++]=p;Segment(previous,p,mobility,out float rise);route.length+=(p-previous).magnitude;route.ascent+=rise;previous=p;at=best-1;
                }
                if(reached&&!partial&&Segment(previous,endpoint,mobility,out float finalRise)){
                    route.points[route.count++]=endpoint;route.length+=(endpoint-previous).magnitude;route.ascent+=finalRise;route.complete=!route.usingMemory;
                }else route.complete=false;
                if(reached&&route.count>0){route.status=RouteStatus.Following;completed++;}
                else{route.status=RouteStatus.SearchLimit;route.retryAt=actor.age+3;}
            }else{
                if(!limit&&route.usingMemory){actor.travelMemory.Block(route.memoryFrom,route.memoryTo,actor.bodyRevision);limit=true;}
                route.status=limit?RouteStatus.SearchLimit:RouteStatus.Unreachable;route.retryAt=actor.age+(limit?3:30);failed++;
                if(limit){route.deferredGoal=actor.goal;route.deferredUntil=actor.age+5;actor.foodPlanUntil=0;actor.decisionTimer=0;}
                if(!limit){ExperienceMemory.FailedRoute(actor,actor.goal);actor.foodPlanUntil=0;actor.decisionTimer=0;}
            }
            actor=null;route=null;heapCount=0;
        }
        void Search(int budget)
        {
            while(actor!=null&&budget-->0){
                if(heapCount==0||expanded>=MaxExpansions){if(partial&&bestNode!=startNode)Finish(bestNode,true,false);else Finish(-1,false,heapCount>0||touchedHorizon);break;}
                int current=Pop();closed[current]=epoch;expanded++;totalExpansions++;lastStepExpansions++;
                var p=Point(current);if((p-endpoint).sqrMagnitude<(Point(bestNode)-endpoint).sqrMagnitude)bestNode=current;
                if(current==endNode&&Segment(p,endpoint,mobility,out _)){Finish(current,true,false);break;}
                int x=current%Side,z=current/Side;
                for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++){
                    if(dx==0&&dz==0||x+dx<0||x+dx>=Side||z+dz<0||z+dz>=Side)continue;int next=(z+dz)*Side+x+dx;if(closed[next]==epoch)continue;var q=Point(next);
                    if((q-actor.position).sqrMagnitude>radius*radius){touchedHorizon=true;continue;}if(!Segment(p,q,mobility,out float rise))continue;
                    if(dx!=0&&dz!=0&&(!Segment(p,p+new Vector2(dx,0),mobility,out _)||!Segment(p,p+new Vector2(0,dz),mobility,out _)))continue;
                    float g=costs[current]+(q-p).magnitude+rise*3+ExperienceMemory.Risk(actor,q)*.5f;
                    if(stamp[next]==epoch&&g>=costs[next])continue;bool fresh=stamp[next]!=epoch;stamp[next]=epoch;parents[next]=current;costs[next]=g;scores[next]=g+(q-endpoint).magnitude;if(fresh)Push(next);else Improve(next);
                }
            }
        }
        public void Update(System.Collections.Generic.List<Creature> creatures)
        {
            lastStepExpansions=lastTravelVisits=0;directBudget=24;
            if(actor!=null&&(!creatures.Contains(actor)||!route.Matches(actor)||actor.flightRequested||actor.breedingPartner!=0||route.status==RouteStatus.Arrived)){if(route.status==RouteStatus.Planning)route.status=RouteStatus.Waiting;actor=null;route=null;heapCount=0;}
            for(int visit=0;visit<creatures.Count;visit++){
                var c=creatures[(scanCursor+visit)%creatures.Count];if(c.flightRequested||c.breedingPartner!=0)continue;
                var r=c.navigation??(c.navigation=new GroundRoute());float arrival=LocomotionIntent.ArrivalRadius(c.genome);
                if((c.goal-c.position).sqrMagnitude<=arrival*arrival){r.status=RouteStatus.Arrived;r.goal=c.goal;r.revision=c.bodyRevision;continue;}
                if(!r.Matches(c)){r.goal=c.goal;r.revision=c.bodyRevision;r.status=RouteStatus.Waiting;r.count=r.cursor=0;}
                if(r.status==RouteStatus.Following){
                    while(r.cursor<r.count&&(r.points[r.cursor]-c.position).sqrMagnitude<Mathf.Pow(r.complete&&r.cursor==r.count-1?arrival:Mathf.Max(arrival,.2f),2))r.cursor++;
                    if(r.cursor<r.count){
                        bool safe=true;if(c.age>=r.nextProbeAt&&directBudget>0){directBudget--;r.nextProbeAt=c.age+1;safe=Segment(c.position,r.points[r.cursor],GroundMobility.For(c),out _);}
                        if(safe&&(c.position-r.start).sqrMagnitude<Mathf.Pow(Mathf.Clamp(c.genome.sense*c.genome.caution,2,24)+2,2))continue;
                    }r.status=RouteStatus.Waiting;
                }
                if((r.status==RouteStatus.Unreachable||r.status==RouteStatus.SearchLimit)&&c.age<r.retryAt)continue;
                if(r.status==RouteStatus.Planning)continue;
                if(directBudget<=0)continue;directBudget--;
                if((c.goal-c.position).sqrMagnitude<=Mathf.Pow(Mathf.Clamp(c.genome.sense*c.genome.caution,2,24),2)&&Segment(c.position,c.goal,GroundMobility.For(c),out float ascent)){
                    r.usingMemory=false;
                    r.points[0]=c.goal;r.count=1;r.cursor=0;r.start=c.position;r.length=(c.goal-c.position).magnitude;r.ascent=ascent;r.complete=true;r.status=RouteStatus.Following;continue;
                }
                r.status=RouteStatus.Waiting;if(actor==null)Start(c);
            }
            if(creatures.Count>0)scanCursor=(scanCursor+1)%creatures.Count;Search(NodeBudgetPerStep);
        }
    }
    public partial class Simulation
    {
        GroundNavigator groundNavigator;public GroundNavigator Navigation=>groundNavigator??(groundNavigator=new GroundNavigator(GroundHeight));
        public static Vector2 SteeringTarget(Creature c)
        {
            var r=c.navigation;if(!c.flightRequested&&r!=null&&r.Matches(c))return r.status==RouteStatus.Following&&r.cursor<r.count?r.points[r.cursor]:c.position;
            return c.goal;
        }
    }
}
