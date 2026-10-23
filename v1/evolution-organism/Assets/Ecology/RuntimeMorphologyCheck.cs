using System;
using System.Collections;
using System.IO;
using UnityEngine;
namespace Ecology
{
    // Opt-in isolated numerical fixture; its long frames are not a responsiveness test.
    public sealed class RuntimeMorphologyCheck:MonoBehaviour
    {
        public static string Path=>RuntimeEcologyCheck.Argument("-ecology-morphology-check");
        IEnumerator Start()
        {
            var demo=GetComponent<EcologyDemo>();demo.paused=true;yield return null;
            try{
                var wingDevelopment=WingDevelopmentTrial.Run();var movement=MorphologyTrial.Run(demo);var grazing=MorphologyTrial.Run(demo,true,true);bool passed=movement.passed&&grazing.passed;
                File.WriteAllText(Path,JsonUtility.ToJson(new Result{passed=passed,wingDevelopment=wingDevelopment,movement=movement,grazing=grazing},true));Application.Quit(passed?0:2);
            }catch(Exception e){File.WriteAllText(Path+".error.txt",e.ToString());Debug.LogException(e);Application.Quit(2);}
        }
        [Serializable] sealed class Result {public bool passed;public WingDevelopmentTrial.Report wingDevelopment;public MorphologyTrial.Report movement,grazing;}
    }
}
