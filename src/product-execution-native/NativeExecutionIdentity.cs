using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    internal static class NativeExecutionIdentity
    {
        internal static void Verify(BeaconCatalog catalog)
        {
            if(catalog==null || catalog.Build!=ProductBuild.Id || IntPtr.Size!=8 || Application.version!=catalog.Release)throw new InvalidOperationException("执行适配器只核定当前x64构建");
            foreach(var item in catalog.AssemblyHashes)
            {
                var modules=AppDomain.CurrentDomain.GetAssemblies().Where(a=>a.GetName().Name+".dll"==item.Key).ToArray();
                if(modules.Length!=1 || modules[0].ManifestModule.ModuleVersionId.ToString("D")!=catalog.AssemblyMvids[item.Key])throw new InvalidOperationException("加载程序集身份不同："+item.Key);
                using(var stream=File.OpenRead(Path.Combine(Application.dataPath,"Managed",item.Key)))
                using(var sha=SHA256.Create())if(!string.Equals(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-",""),item.Value,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("磁盘程序集身份不同："+item.Key);
            }
        }
    }
}
