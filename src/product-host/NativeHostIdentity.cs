using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using UnityEngine;
using Xunji.Product;
namespace Xunji.ProductHost
{
#pragma warning disable CS0649
    [DataContract] internal sealed class HostProfile
    {
        [DataMember(Name="schema",IsRequired=true)] public int Schema;
        [DataMember(Name="scope",IsRequired=true)] public string Scope;
        [DataMember(Name="build",IsRequired=true)] public string Build;
        [DataMember(Name="release",IsRequired=true)] public string Release;
        [DataMember(Name="runtimeAcceptance",IsRequired=true)] public bool RuntimeAcceptance;
        [DataMember(Name="assemblies",IsRequired=true)] public Dictionary<string,HostAssembly> Assemblies;
        [DataMember(Name="paper",IsRequired=true)] public PaperSlice Paper;
    }
    [DataContract] internal sealed class HostAssembly
    {
        [DataMember(Name="sha256",IsRequired=true)] public string Sha256;
        [DataMember(Name="mvid",IsRequired=true)] public string Mvid;
    }
    [DataContract] internal sealed class PaperSlice
    {
        [DataMember(Name="name",IsRequired=true)] public string Name;
        [DataMember(Name="source",IsRequired=true)] public string Source;
        [DataMember(Name="sha256",IsRequired=true)] public string Sha256;
        [DataMember(Name="offset",IsRequired=true)] public long Offset;
        [DataMember(Name="size",IsRequired=true)] public int Size;
        [DataMember(Name="width",IsRequired=true)] public int Width;
        [DataMember(Name="height",IsRequired=true)] public int Height;
        [DataMember(Name="format",IsRequired=true)] public int Format;
        [DataMember(Name="colorSpace",IsRequired=true)] public int ColorSpace;
        [DataMember(Name="border",IsRequired=true)] public float[] Border;
    }
#pragma warning restore CS0649
    internal static class NativeHostIdentity
    {
        internal static byte[] Resource(string name)
        {
            using(var input=typeof(NativeHostIdentity).Assembly.GetManifestResourceStream(name))
            {
                if(input==null || input.Length==0 || input.Length>1024*1024)throw new InvalidDataException("候选宿主资料缺失或过大");
                using(var memory=new MemoryStream()){input.CopyTo(memory);return memory.ToArray();}
            }
        }
        internal static HostProfile Verify(BeaconCatalog catalog)
        {
            HostProfile profile;
            using(var input=new MemoryStream(Resource("Xunji.HostProfile.json")))profile=(HostProfile)new DataContractJsonSerializer(typeof(HostProfile),new DataContractJsonSerializerSettings{UseSimpleDictionaryFormat=true}).ReadObject(input);
            if(profile==null || profile.Schema!=1 || profile.Scope!="native-product-host-profile" || profile.RuntimeAcceptance || catalog==null ||
                profile.Build!=catalog.Build || profile.Release!=catalog.Release || IntPtr.Size!=8 || Application.version!=catalog.Release)throw new InvalidDataException("宿主资料、运行版本或x64身份不符");
            var names=new[]{"Mortal.Core.dll","Mortal.Story.dll","Mortal.Free.dll","Fungus.dll","UnityEngine.UI.dll"};
            if(profile.Assemblies==null || profile.Assemblies.Count!=names.Length || names.Any(n=>!profile.Assemblies.ContainsKey(n)))throw new InvalidDataException("宿主依赖身份不完整");
            var loaded=AppDomain.CurrentDomain.GetAssemblies();
            foreach(var name in names)
            {
                var value=profile.Assemblies[name];
                if(value==null || value.Sha256==null || value.Sha256.Length!=64 || !Guid.TryParse(value.Mvid,out var mvid) || mvid==Guid.Empty)throw new InvalidDataException("宿主依赖摘要无效");
                if(catalog.AssemblyHashes.TryGetValue(name,out var hash) && (!Same(value.Sha256,hash) || catalog.AssemblyMvids[name]!=value.Mvid))throw new InvalidDataException("目录与宿主代码资料不符");
                using(var input=File.OpenRead(Path.Combine(Application.dataPath,"Managed",name)))if(!Same(Digest(input),value.Sha256))throw new InvalidDataException("磁盘依赖已变化："+name);
                var matches=loaded.Where(a=>a.GetName().Name+".dll"==name).ToArray();
                if(matches.Length!=1 || matches[0].ManifestModule.ModuleVersionId!=mvid)throw new InvalidDataException("已加载模块不同："+name);
            }
            return profile;
        }
        internal static bool Same(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
        internal static string Digest(Stream source){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(source)).Replace("-","");}
    }
}
