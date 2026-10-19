using UnityEngine;
namespace Ecology
{
    public static class MovementEnergy
    {
        // Braking effort has a cost. It cannot cancel simultaneous propulsion expenditure.
        public static float Posture(float yawPower,float balancePower,float dt)=>(Mathf.Abs(yawPower)+Mathf.Abs(balancePower)*.02f)*dt*.025f;
        public static bool Valid(Creature c)=>float.IsFinite(c.learnedGroundCost)&&c.learnedGroundCost>=0&&float.IsFinite(c.learnedAirCost)&&c.learnedAirCost>=0&&float.IsFinite(c.learnedGroundSpeed)&&c.learnedGroundSpeed>=0&&float.IsFinite(c.learnedAirSpeed)&&c.learnedAirSpeed>=0;
    }
    public partial class Simulation
    {
        static void ClearMovementWindow(Creature c)
        {c.movementSampleWork=c.movementSampleDistance=c.movementSampleProgress=c.movementSampleTime=0;}
        public void ObserveMovement(Creature c)
        {
            int mode=c.genome.WingCount>0&&(c.flightRequested||c.flightAllocation>.05f||c.bodyHeight-GroundHeight(c.position)-BodyPlan.BellyDepth(c.genome)>.3f)?1:0;
            bool reset=!c.movementObservationReady||c.movementRevision!=c.bodyRevision;
            if(reset){
                if(c.movementObservationReady){c.learnedGroundCost=c.learnedAirCost=c.learnedGroundSpeed=c.learnedAirSpeed=c.learnedTravelSpeed=0;}
                c.movementObservationReady=true;c.movementRevision=c.bodyRevision;ClearMovementWindow(c);c.movementMode=mode;
            }
            float elapsed=c.age-c.movementAgeAt,distance=c.distance-c.movementDistanceAt,work=c.work-c.movementWorkAt;
            var offset=c.position-c.movementPositionAt;
            c.movementWorkAt=c.work;c.movementDistanceAt=c.distance;c.movementAgeAt=c.age;c.movementPositionAt=c.position;
            if(reset||elapsed<=0||elapsed>2||distance<0||work<0){ClearMovementWindow(c);return;}
            if(mode!=c.movementMode){ClearMovementWindow(c);c.movementMode=mode;return;}
            if(!LocomotionIntent.Moving(c)||c.breedingPartner!=0||c.energy<Capacity(c)*.1f)return;
            var direction=(SteeringTarget(c)-c.position).normalized;
            c.movementSampleWork+=work+distance*.025f; // Actual rig work plus the ecology's distance maintenance term.
            c.movementSampleDistance+=distance;c.movementSampleProgress+=Mathf.Max(0,Vector2.Dot(offset,direction));c.movementSampleTime+=elapsed;
            if(c.movementSampleTime<10)return;
            if(c.movementSampleDistance>=.05f&&c.movementSampleProgress>=.02f){
                float cost=c.movementSampleWork/c.movementSampleDistance,speed=c.movementSampleProgress/c.movementSampleTime;
                if(mode==0){c.learnedGroundCost=c.learnedGroundCost>0?Mathf.Lerp(c.learnedGroundCost,cost,.25f):cost;c.learnedGroundSpeed=c.learnedGroundSpeed>0?Mathf.Lerp(c.learnedGroundSpeed,speed,.25f):speed;}
                else{c.learnedAirCost=c.learnedAirCost>0?Mathf.Lerp(c.learnedAirCost,cost,.25f):cost;c.learnedAirSpeed=c.learnedAirSpeed>0?Mathf.Lerp(c.learnedAirSpeed,speed,.25f):speed;}
            }
            ClearMovementWindow(c);
        }
    }
}
