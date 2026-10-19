using System;
using System.Runtime.InteropServices;
namespace Ecology
{
    // A user-requested simulation may continue while its window is covered.
    // Keep normal computer idle sleep available; release when simulation pauses.
    public sealed class MacSimulationActivity:IDisposable
    {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        const string ObjC="/usr/lib/libobjc.A.dylib";
        [DllImport(ObjC)] static extern IntPtr objc_getClass(string name);
        [DllImport(ObjC)] static extern IntPtr sel_registerName(string name);
        [DllImport(ObjC,EntryPoint="objc_msgSend")] static extern IntPtr Message(IntPtr receiver,IntPtr selector);
        [DllImport(ObjC,EntryPoint="objc_msgSend")] static extern IntPtr Text(IntPtr receiver,IntPtr selector,string text);
        [DllImport(ObjC,EntryPoint="objc_msgSend")] static extern IntPtr Begin(IntPtr receiver,IntPtr selector,ulong options,IntPtr reason);
        [DllImport(ObjC,EntryPoint="objc_msgSend")] static extern void End(IntPtr receiver,IntPtr selector,IntPtr activity);
        IntPtr process,token;public bool Active=>token!=IntPtr.Zero;
        public MacSimulationActivity()
        {
            process=Message(objc_getClass("NSProcessInfo"),sel_registerName("processInfo"));
            var reason=Text(objc_getClass("NSString"),sel_registerName("stringWithUTF8String:"),"Evolution Organism continuous simulation");
            // NSActivityUserInitiatedAllowingIdleSystemSleep, from Foundation SDK.
            token=Begin(process,sel_registerName("beginActivityWithOptions:reason:"),0x00EFFFFFUL,reason);
            if(token!=IntPtr.Zero)Message(token,sel_registerName("retain"));
        }
        public void Dispose(){if(token==IntPtr.Zero)return;End(process,sel_registerName("endActivity:"),token);Message(token,sel_registerName("release"));token=IntPtr.Zero;}
#else
        public bool Active=>false;
        public void Dispose(){}
#endif
    }
    public partial class EcologyDemo
    {
        MacSimulationActivity operatingActivity;
        public bool OperatingActivityActive=>operatingActivity?.Active??false;
        void SustainSimulationActivity()
        {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            bool active=!paused&&(!previewMode||stressMode);
            if(active&&operatingActivity==null)operatingActivity=new MacSimulationActivity();
            else if(!active&&operatingActivity!=null){operatingActivity.Dispose();operatingActivity=null;}
#endif
        }
    }
}
