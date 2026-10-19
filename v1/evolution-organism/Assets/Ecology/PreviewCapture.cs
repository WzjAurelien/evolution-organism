using System.Collections;
using System.IO;
using UnityEngine;
namespace Ecology
{
    // Opt-in visual QA: render the real player GUI without advancing or saving the user's world.
    public sealed class PreviewCapture:MonoBehaviour
    {
        public static string Path
        {
            get{var args=System.Environment.GetCommandLineArgs();for(int i=0;i<args.Length-1;i++)if(args[i]=="-ecology-preview")return args[i+1];return null;}
        }
        public static string Source {get{var args=System.Environment.GetCommandLineArgs();for(int i=0;i<args.Length-1;i++)if(args[i]=="-ecology-preview-source")return args[i+1];return null;}}
        IEnumerator Start()
        {
            var demo=GetComponent<EcologyDemo>();demo.paused=true;if(Source!=null)demo.status="独立生态验证样本 · 只读，不覆盖原世界";
            // A wide habitat view still keeps a real individual selected for the inspector.
            demo.zoom=14;demo.observer.zoom=14;
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-ecology-preview-report")>=0)demo.OpenEcologyReport();
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-ecology-preview-overview")>=0)demo.WorldOverview();
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-ecology-preview-morphology")>=0)demo.CompareMorphology();
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-ecology-preview-heritage")>=0)demo.OpenBodyPreview();
            bool flight=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-ecology-preview-flight")>=0;if(flight){demo.OpenFlightLab();yield return new WaitForSecondsRealtime(4);}
            for(int i=0;i<150;i++)yield return null;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path);
            yield return new WaitForSecondsRealtime(2);
            if(File.Exists(Path))Application.Quit(0);else Application.Quit(2);
        }
    }
}
