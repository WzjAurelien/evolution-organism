using UnityEngine;
namespace Ecology
{
    public enum ReproductionStatus {Ready,Budget,Breeding,Airborne,Young,Old,Recovery,Injured,Energy,Food}
    public partial class Simulation
    {
        void ReleaseMate(Creature c)
        {
            var other=Find(c.mateTarget);c.mateTarget=0;
            if(other!=null&&other.breedingPartner==0&&other.mateTarget==c.id){other.mateTarget=0;other.decisionTimer=0;}
        }
        bool ValidMate(Creature c,Creature other)
        {
            return c!=other&&CanMate(c)&&CanMate(other)&&other.preyTarget==0&&other.threatTarget==0&&other.action!="远离记忆中的危险"&&
                other.id!=c.mother&&other.id!=c.father&&c.id!=other.mother&&c.id!=other.father&&
                Mathf.Abs(c.genome.size-other.genome.size)<=.2f&&
                (other.mateTarget==0||other.mateTarget==c.id)&&!ExperienceMemory.RouteBlocked(c,other.position)&&
                !ExperienceMemory.RouteBlocked(other,c.position)&&CanSee(c,other)&&CanSee(other,c);
        }
        bool TryMateBehavior(Creature c)
        {
            if(!CanMate(c)){ReleaseMate(c);c.mateSearchUntil=0;return false;}
            var mate=Find(c.mateTarget);
            if(mate==null||!ValidMate(c,mate)){
                ReleaseMate(c);mate=null;float best=float.MaxValue;
                foreach(var other in state.creatures){
                    float distance=(other.position-c.position).sqrMagnitude;
                    if(distance>=best||!ValidMate(c,other))continue;
                    // Both participants must perceive and accept the pair, rather than chasing through terrain.
                    best=distance;mate=other;
                }
            }
            if(mate!=null){
                c.mateTarget=mate.id;mate.mateTarget=c.id;c.mateSearchUntil=mate.mateSearchUntil=0;
                c.goal=mate.position;mate.goal=c.position;c.action=mate.action="寻偶";return true;
            }
            EmitMateCall(c);
            if(TrySignalInvestigation(c))return true;
            if(c.age<c.mateSearchUntil){
                if((c.mateSearchGoal-c.position).sqrMagnitude>Mathf.Pow(LocomotionIntent.ArrivalRadius(c.genome),2)){
                    c.goal=c.mateSearchGoal;c.action="寻找同伴";return true;
                }
                c.mateSearchUntil=0;
            }
            // A bounded local search spends the animal's own reserves. It has no knowledge of distant mates.
            if(c.age<c.nextMateSearchAt||c.energy<Capacity(c)*.82f)return false;
            c.nextMateSearchAt=c.age+90;
            float speed=Mathf.Max(.01f,c.learnedGroundSpeed>0?c.learnedGroundSpeed:c.actualSpeed>.003f?c.actualSpeed:.04f*c.genome.speed);
            float reserve=c.energy-Capacity(c)*.65f,cost=Maintenance(c)+(c.learnedGroundCost>0?speed*c.learnedGroundCost:.002f*MassScale(c.genome)+speed*.025f);
            float seconds=Mathf.Clamp(reserve/Mathf.Max(.0001f,cost)*.5f,5,45);
            float distanceLimit=Mathf.Min(DetectionRange(c)*.8f,5,speed*seconds*.8f);
            if(distanceLimit<.2f)return false;
            for(int i=0;i<8;i++){
                float angle=Unit()*Mathf.PI*2;var goal=c.position+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*distanceLimit;
                if(goal.magnitude>470||GroundHeight(goal)<=.3f||GroundSlope(goal)>.6f||ExperienceMemory.RouteBlocked(c,goal)||ExperienceMemory.Risk(c,goal)>.2f)continue;
                bool blocked=false;for(int j=1;j<=4;j++){var at=Vector2.Lerp(c.position,goal,j*.25f);if(GroundHeight(at)<=.3f||GroundSlope(at)>.8f){blocked=true;break;}}
                if(blocked)continue;
                c.mateSearchGoal=c.goal=goal;c.mateSearchUntil=c.age+seconds;c.action="寻找同伴";return true;
            }
            return false;
        }
    }
}
