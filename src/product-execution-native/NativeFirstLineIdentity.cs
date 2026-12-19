using System;
using System.IO;
using System.Security.Cryptography;
using Fungus;
using UnityEngine;
namespace Xunji.ExecutionNative
{
    internal static class NativeFirstLineIdentity
    {
        internal const string FungusHash="16DCD300966F3CB747E693B3BD7996AD6C36303B9112B81F9696D2B4C8BC0114";
        internal const string FungusMvid="66c35b04-83cf-40b9-ac9a-b19f2c71f699";
        internal static void Verify()
        {
            // 当前发行包把MoonSharp一并编入Fungus；没有独立MoonSharp.Interpreter.dll。
            if(typeof(LuaEnvironment).Assembly.ManifestModule.ModuleVersionId.ToString("D")!=FungusMvid)
                throw new InvalidOperationException("首句协程/解释器运行身份未核定");
            using(var input=File.OpenRead(Path.Combine(Application.dataPath,"Managed","Fungus.dll")))
            using(var hash=SHA256.Create())
                if(BitConverter.ToString(hash.ComputeHash(input)).Replace("-","")!=FungusHash)throw new InvalidOperationException("首句协程程序集原文已变化");
        }
    }
}
