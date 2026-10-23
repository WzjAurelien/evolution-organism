using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEngine;
namespace Ecology
{
    public static class WorldSave
    {
        const long MaxBytes=64*1024*1024;
        static readonly object Gate=new object();
        static readonly Dictionary<string,string> ValidatedDigests=new Dictionary<string,string>(StringComparer.Ordinal);
        static string Digest(byte[] bytes){using(var hash=SHA256.Create())return Convert.ToBase64String(hash.ComputeHash(bytes));}
        static string FileDigest(string path){using(var hash=SHA256.Create())using(var stream=File.OpenRead(path))return Convert.ToBase64String(hash.ComputeHash(stream));}
        static void Remember(string path,string digest){path=Path.GetFullPath(path);if(ValidatedDigests.Count>=8&&!ValidatedDigests.ContainsKey(path))ValidatedDigests.Clear();ValidatedDigests[path]=digest;}
        sealed class FieldsOnly:DefaultContractResolver
        {
            protected override IList<JsonProperty> CreateProperties(Type type,MemberSerialization serialization)
            {
                var properties=new List<JsonProperty>();
                foreach(var field in type.GetFields(BindingFlags.Public|BindingFlags.Instance)){
                    if(field.IsNotSerialized||field.IsInitOnly)continue;
                    var property=base.CreateProperty(field,MemberSerialization.Fields);property.Readable=property.Writable=true;property.Ignored=false;properties.Add(property);
                }
                return properties;
            }
        }
        static readonly JsonSerializerSettings Settings=new JsonSerializerSettings{ContractResolver=new FieldsOnly(),ObjectCreationHandling=ObjectCreationHandling.Replace,TypeNameHandling=TypeNameHandling.None,MetadataPropertyHandling=MetadataPropertyHandling.Ignore,MaxDepth=64};
        // JsonUtility reconstructs null custom classes as zero-filled objects. A field-only
        // codec preserves absent adult blueprints, and avoids Unity's recursive computed properties.
        public static string Encode(WorldState state)=>JsonConvert.SerializeObject(state,Settings);
        public static WorldState Decode(string json)=>JsonConvert.DeserializeObject<WorldState>(json,Settings);
        static WorldState ReadSingle(string path)
        {
            var file=new FileInfo(path);
            if(!file.Exists||file.Length==0||file.Length>MaxBytes)throw new InvalidDataException("存档不存在、为空或超出64 MiB限制");
            var state=Decode(File.ReadAllText(path));
            if(state==null||!double.IsFinite(state.time)||state.time<0)throw new InvalidDataException("存档时间无效");
            // The restoring constructor already performs the complete invariant check.
            new Simulation(state);Remember(path,FileDigest(path));return state;
        }
        public static bool Exists(string path)=>File.Exists(path)||File.Exists(path+".bak");
        public static WorldState Read(string path,out bool recovered)
        {
            lock(Gate){
                recovered=false;
                try{return ReadSingle(path);}
                catch(Exception primary){
                    try{var state=ReadSingle(path+".bak");recovered=true;return state;}
                    catch(Exception backup){throw new InvalidDataException("主存档和备份均无法读取；原文件已保留。主存档："+primary.Message+"；备份："+backup.Message,primary);}
                }
            }
        }
        // The caller supplies a private snapshot, never the running mutable state.
        public static void Write(WorldState snapshot,string path)
        {
            lock(Gate){
                new Simulation(snapshot);
                path=Path.GetFullPath(path);Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temporary=path+".tmp-"+Guid.NewGuid().ToString("N"),nextDigest=null;
                try{
                    using(var stream=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        byte[] bytes=Encoding.UTF8.GetBytes(Encode(snapshot));nextDigest=Digest(bytes);stream.Write(bytes,0,bytes.Length);stream.Flush(true);
                    }
                    if(File.Exists(path)){
                        // Never rotate a corrupt primary over the last valid recovery point.
                        bool valid=false;try{
                            // Content hashes detect corruption even when file size and timestamps match.
                            // Only unchanged, previously validated bytes can skip a second JSON decode.
                            if(!ValidatedDigests.TryGetValue(path,out string known)||FileDigest(path)!=known)ReadSingle(path);
                            valid=true;
                        }catch(Exception){}
                        File.Replace(temporary,path,valid?path+".bak":null);
                    }else File.Move(temporary,path);
                    Remember(path,nextDigest);
                }finally{if(File.Exists(temporary))File.Delete(temporary);}
            }
        }
    }
}
