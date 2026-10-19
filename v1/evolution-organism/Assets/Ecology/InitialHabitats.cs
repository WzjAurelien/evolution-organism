using System;
using UnityEngine;
namespace Ecology
{
    public partial class Simulation
    {
        static readonly Vector2[] FounderOffsets={new Vector2(-9,-9),new Vector2(0,-9),new Vector2(9,-9),new Vector2(-9,0),new Vector2(9,0),new Vector2(-9,9),new Vector2(0,9),new Vector2(9,9)};
        public Vector2 InitialHabitat(int group)=>state.founderHabitats!=null&&state.founderHabitats.Length==Colonies.Length?state.founderHabitats[group]:Colonies[group];
        bool InitialSite(Vector2 point,Vector2 center)
        {
            int cell=VegetationField.Index(point);
            if(cell<0)return false;var patch=ResourcePatch.At(cell,state);
            if(patch.biome!="草甸"||patch.grass<6||GroundHeight(point)<1.1f||GroundHeight(point)>12||GroundSlope(point)>.15f)return false;
            for(int i=1;i<=4;i++){var p=Vector2.Lerp(center,point,i*.25f);if(GroundHeight(p)<=.3f||GroundSlope(p)>.25f)return false;}
            return true;
        }
        void InitializeHabitats()
        {
            state.founderHabitats=new Vector2[Colonies.Length];
            for(int group=0;group<Colonies.Length;group++){
                bool found=false;float best=float.MaxValue;Vector2 chosen=default;
                for(int cell=0;cell<VegetationField.Count;cell++){
                    var center=VegetationField.Center(cell);float distance=(center-Colonies[group]).sqrMagnitude;
                    if(distance>=best||center.magnitude>420||!InitialSite(center,center))continue;
                    bool clear=true;for(int other=0;other<group;other++)if((center-state.founderHabitats[other]).sqrMagnitude<64*64){clear=false;break;}
                    if(!clear)continue;float grass=0;
                    foreach(var offset in FounderOffsets){var p=center+offset;if(!InitialSite(p,center)){clear=false;break;}grass+=ResourcePatch.At(VegetationField.Index(p),state).grass;}
                    if(!clear||grass/FounderOffsets.Length<7.5f)continue;
                    chosen=center;best=distance;found=true;
                }
                if(!found)throw new InvalidOperationException("No connected starting habitat for colony "+group+" (seed "+state.seed+")");
                state.founderHabitats[group]=chosen;
            }
        }
        Vector2 FounderPoint(int group,int index)
        {
            var center=InitialHabitat(group);var baseline=center+FounderOffsets[index];
            for(int attempt=0;attempt<16;attempt++){
                var p=baseline+new Vector2(Range(-.65f,.65f),Range(-.65f,.65f));if(!InitialSite(p,center))continue;
                bool clear=true;foreach(var other in state.creatures)if((other.position-p).sqrMagnitude<36){clear=false;break;}
                if(clear)return p;
            }
            return baseline; // All eight baseline sites were validated together.
        }
    }
}
