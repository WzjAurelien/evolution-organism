using UnityEngine;
namespace Ecology
{
    // Local physical clearance only. This does not choose a fitter genome or a rich food site.
    public static class BirthSite
    {
        public static bool TryFind(Simulation sim,Genome newborn,Creature a,Creature b,out Vector2 point)
        {
            var center=(a.position+b.position)*.5f;var probe=new Creature{genome=newborn,energy=Simulation.CapacityForGenome(newborn)*.6f};var mobility=GroundMobility.For(probe);
            float radius=Mathf.Max(.6f,newborn.size+a.genome.size+b.genome.size);
            for(int trial=0;trial<32;trial++){
                float angle=(a.id*.73f+b.id*.31f+trial*2.399963f),distance=radius*(1+trial/8*.35f);
                var candidate=center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*distance;
                if(Mathf.Abs(candidate.x)>510||Mathf.Abs(candidate.y)>510||sim.GroundHeight(candidate)<=.3f)continue;
                if(!sim.Navigation.Segment(center,candidate,mobility,out _))continue;
                bool clear=true;foreach(var other in sim.state.creatures){float gap=newborn.size*Mathf.Max(newborn.width,newborn.length)+other.genome.size*Mathf.Max(other.genome.width,other.genome.length)+.08f;if((other.position-candidate).sqrMagnitude<gap*gap){clear=false;break;}}
                if(clear){point=candidate;return true;}
            }
            point=center;return false;
        }
    }
}
