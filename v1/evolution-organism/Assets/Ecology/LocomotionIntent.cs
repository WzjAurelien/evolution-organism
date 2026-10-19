using UnityEngine;
namespace Ecology
{
    public static class LocomotionIntent
    {
        // A target inside the body-scale arrival radius is reached. Normalizing a
        // floating-point position error here otherwise turns grazing into a full-speed gait.
        public static float ArrivalRadius(Genome g)=>Mathf.Max(.06f,g.size*.35f);
        public static Vector3 Direction(Creature c,Vector3 position)
        {
            if(c.breedingPartner!=0)return Vector3.zero;
            var offset=new Vector3(Simulation.SteeringTarget(c).x-position.x,0,Simulation.SteeringTarget(c).y-position.z);
            return offset.sqrMagnitude>ArrivalRadius(c.genome)*ArrivalRadius(c.genome)?offset.normalized:Vector3.zero;
        }
        public static bool Moving(Creature c)=>Direction(c,new Vector3(c.position.x,0,c.position.y)).sqrMagnitude>.1f;
    }
}
