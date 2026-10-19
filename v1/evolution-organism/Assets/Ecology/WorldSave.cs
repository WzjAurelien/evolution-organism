using System.IO;
using UnityEngine;
namespace Ecology
{
    public static class WorldSave
    {
        // The caller supplies a private snapshot, never the running mutable state.
        public static void Write(WorldState snapshot,string path)
        {
            new Simulation(snapshot).AssertInvariants();
            string json=JsonUtility.ToJson(snapshot);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path+".tmp",json);
            if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);
        }
    }
}
