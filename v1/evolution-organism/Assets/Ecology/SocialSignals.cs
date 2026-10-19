using UnityEngine;
namespace Ecology
{
    public partial class Simulation
    {
        // Explicitly switchable for counterfactual QA, not a replacement motion model.
        [System.NonSerialized] public bool socialSignalsEnabled=true;
        public const float CallInterval=12,CallLifetime=2,HeardLifetime=30,CallDuration=.25f;
        static bool ValidSignal(Creature c)=>float.IsFinite(c.callRange)&&c.callRange>=0&&float.IsFinite(c.callHeight)&&float.IsFinite(c.signalEnergySpent)&&c.signalEnergySpent>=0&&
            double.IsFinite(c.callAt)&&double.IsFinite(c.callUntil)&&double.IsFinite(c.heardCallAt)&&double.IsFinite(c.heardCallUntil)&&
            float.IsFinite(c.callPoint.x)&&float.IsFinite(c.callPoint.y)&&float.IsFinite(c.heardCallPoint.x)&&float.IsFinite(c.heardCallPoint.y)&&c.callsEmitted>=0&&c.callsHeard>=0;
        public void EmitMateCall(Creature c)
        {
            if(!socialSignalsEnabled||c.age<c.nextCallAt||!CanMate(c)||c.mateTarget!=0||c.preyTarget!=0||c.threatTarget!=0||c.energy<Capacity(c)*.82f)return;
            c.nextCallAt=c.age+CallInterval;
            c.callRange=Mathf.Clamp(28*Mathf.Sqrt(c.genome.size/.3f),8,40);
            // A short pulse costs additional metabolic work, scaling with range squared.
            // The cap prevents unusual physiology from consuming its mating reserve in one call.
            float cost=Mathf.Min(Capacity(c)*.006f,Maintenance(c)*2*CallDuration*Mathf.Pow(c.callRange/28,2));
            float before=c.energy;Charge(c,cost);c.signalEnergySpent+=before-c.energy;
            c.callAt=state.time;c.callUntil=state.time+CallLifetime;
            // A snapshot of a coarse source position, never a live target coordinate.
            c.callPoint=new Vector2(Mathf.Round(c.position.x/1.5f)*1.5f,Mathf.Round(c.position.y/1.5f)*1.5f);
            c.callHeight=SignalHeight(c);
            c.callsEmitted++;
        }
        float SignalHeight(Creature c)=>(c.bodyHeight>0?c.bodyHeight:GroundHeight(c.position)+BodyPlan.BellyDepth(c.genome))+c.genome.size*.2f;
        bool HearLocalCall(Creature listener)
        {
            float best=0;Creature source=null;
            foreach(var c in state.creatures){
                if(c==listener||c.callUntil<=state.time||c.callAt<=0||c.callRange<=0)continue;
                float start=SignalHeight(listener),vertical=c.callHeight-start;
                float distance=Mathf.Sqrt((c.callPoint-listener.position).sqrMagnitude+vertical*vertical);
                float range=Mathf.Min(40,c.callRange*Mathf.Sqrt(Mathf.Clamp(DetectionRange(listener)/8,.25f,2)));
                if(distance>range)continue;
                // Simplified terrain attenuation; this is not a wave-acoustics solver.
                for(int i=1;i<8;i++)if(GroundHeight(Vector2.Lerp(listener.position,c.callPoint,i/8f))>Mathf.Lerp(start,c.callHeight,i/8f)+.15f){range*=.3f;break;}
                float strength=range/Mathf.Max(1,distance);
                if(strength<1||strength<=best||ExperienceMemory.RouteBlocked(listener,c.callPoint)||ExperienceMemory.Risk(listener,c.callPoint)>.2f)continue;
                best=strength;source=c;
            }
            if(source==null)return false;
            if(listener.heardCallAt!=source.callAt||listener.heardCallSource!=source.id){
                listener.heardCallAt=source.callAt;listener.heardCallSource=source.id;listener.heardCallPoint=source.callPoint;
                listener.heardCallUntil=state.time+HeardLifetime;listener.callsHeard++;
            }
            return listener.heardCallUntil>state.time;
        }
        bool TrySignalInvestigation(Creature c,bool hunting=false)
        {
            if(!socialSignalsEnabled)return false;
            string action=hunting?"循声探查":"循声寻伴";bool continuing=c.action==action;
            if(c.energy<Capacity(c)*(hunting?.15f:continuing?.72f:.82f))return false;
            HearLocalCall(c);
            if(c.heardCallUntil<=state.time||ExperienceMemory.RouteBlocked(c,c.heardCallPoint)||ExperienceMemory.Risk(c,c.heardCallPoint)>.2f)return false;
            if((c.heardCallPoint-c.position).sqrMagnitude<1){c.heardCallUntil=0;return false;}
            if(continuing&&c.age<c.mateSearchUntil&&LocomotionIntent.Moving(c)){c.goal=c.mateSearchGoal;return true;}
            float speed=Mathf.Max(.01f,c.learnedGroundSpeed>0?c.learnedGroundSpeed:c.actualSpeed>.003f?c.actualSpeed:.04f*c.genome.speed);
            float rate=Maintenance(c)+speed*(c.learnedGroundCost>0?c.learnedGroundCost:.025f)+.002f*MassScale(c.genome);
            float seconds=Mathf.Min(45,Mathf.Max(0,c.energy-Capacity(c)*(hunting?.1f:.65f))/Mathf.Max(.0001f,rate)*.5f);
            float distance=Mathf.Min((c.heardCallPoint-c.position).magnitude,speed*seconds*.8f);
            if(seconds<5||distance<.2f)return false;
            var goal=c.position+(c.heardCallPoint-c.position).normalized*distance;
            if(!SafeSocialSegment(c,goal))return false;
            c.mateSearchGoal=c.goal=goal;c.mateSearchUntil=c.age+seconds;c.action=action;return true;
        }
        bool SafeSocialSegment(Creature c,Vector2 goal)
        {
            if(goal.magnitude>470||ExperienceMemory.RouteBlocked(c,goal)||ExperienceMemory.Risk(c,goal)>.2f)return false;
            for(int i=1;i<=4;i++){var p=Vector2.Lerp(c.position,goal,i*.25f);if(GroundHeight(p)<=.3f||GroundSlope(p)>.6f)return false;}
            return true;
        }
    }
}
