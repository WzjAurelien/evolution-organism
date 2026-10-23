using UnityEngine;
namespace Ecology
{
    public static class ForagingPosture
    {
        // A local motor target, not permission to eat: the mouth still has to make
        // real contact. The existing constrained leg forces do all posture work.
        public static bool Target(Creature c,Simulation sim,Vector3 root,out float rootHeight,Quaternion? orientation=null)
        {
            rootHeight=root.y;
            if(c.flightRequested||c.breedingPartner!=0||c.mateTarget!=0||c.threatTarget!=0||c.preyTarget!=0||c.age>=c.foodPlanUntil||c.foodPlanCell<0||c.foodPlanKind!=0&&c.foodPlanKind!=3)return false;
            if((c.goal-c.foodPlanPoint).sqrMagnitude>1)return false;
            var mouth=root+(orientation??c.rotation)*Simulation.MouthOffset(c.genome);var flat=new Vector2(mouth.x,mouth.z);int cell=VegetationField.Index(flat);
            if(cell!=c.foodPlanCell)return false;
            if(c.foodPlanKind==0){int slot=LocalGrass.Slot(cell,flat);if(slot!=c.foodPlanSlot||LocalGrass.Stock(sim.state,cell,slot)<LocalGrass.MinStock)return false;}
            else if((flat-VegetationField.Center(cell)).sqrMagnitude>1.2f*1.2f||sim.state.seeds[cell]<.005)return false;
            float ground=sim.GroundHeight(flat);if(ground<=.3f)return false;
            rootHeight=Mathf.Max(sim.GroundHeight(new Vector2(root.x,root.z))+BodyPlan.BellyDepth(c.genome)+.025f,root.y+ground+.35f-mouth.y);
            return true;
        }
        public static bool NeedsAdjustment(Creature c,Simulation sim,Vector3 root,Quaternion? orientation=null)=>Target(c,sim,root,out float y,orientation)&&root.y-y>.04f;
    }
}
