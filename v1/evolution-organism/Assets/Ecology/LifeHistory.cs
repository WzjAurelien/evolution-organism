using System;
using UnityEngine;
namespace Ecology
{
    [Serializable] public class DeathRecord
    {
        public int id,generation,children;public double time;
        public float age,distance,energy,health;public string cause,lastAction;
        public float capacity,growthScale;public int limbs,wings;public bool adultReached;
        public DeathRecord Copy()=>(DeathRecord)MemberwiseClone();
    }
    public partial class Simulation
    {
        void RecordDeath(Creature c,bool hunted)
        {
            if(state.recentDeaths==null)state.recentDeaths=new System.Collections.Generic.List<DeathRecord>();
            state.recentDeaths.Add(new DeathRecord{id=c.id,generation=c.generation,children=c.children,time=state.time,age=c.age,distance=c.distance,energy=c.energy,health=c.health,lastAction=c.action,
                capacity=Capacity(c),growthScale=c.growthScale,limbs=c.genome.LimbCount,wings=c.genome.WingCount,adultReached=c.matureGenome==null||c.growthScale>=.999f,
                cause=hunted?"被捕食":c.health<=0?"伤势致死":c.energy<=.001f?"能量耗尽":c.age>c.lifespan?"寿命结束":"其他"});
            if(state.recentDeaths.Count>48)state.recentDeaths.RemoveAt(0);
            EvolutionEvidence.Death(state,c,state.recentDeaths[state.recentDeaths.Count-1].cause);
        }
        void RecoverInjury(Creature c,float dt)
        {
            float max=MaxHealth(c);if(c.health>=max||c.health<=0||c.energy<Capacity(c)*.6f||c.preyTarget!=0||c.threatTarget!=0)return;
            float repair=Mathf.Min(max-c.health,max*.002f*dt);Charge(c,repair*.1f);c.health+=repair;
        }
    }
}
