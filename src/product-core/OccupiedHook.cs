using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Xunji.Product
{
    // 只写本机诊断，不把第三方提供的任意文字带入游戏界面或可复制报告。
    public sealed class OccupiedHook : InvalidOperationException
    {
        public OccupiedHook(string area, MethodBase method, IEnumerable<string> owners)
            : base(area+"已有补丁，未叠加。位置 "+method.DeclaringType?.FullName+"."+method.Name+
                "，来源 "+string.Join("、", owners.Select(SafeId).Distinct().Take(4))) {}
        private static string SafeId(string value)
        {
            return !string.IsNullOrEmpty(value) && value.Length<=96 &&
                value.All(c=>c>='a' && c<='z' || c>='A' && c<='Z' || c>='0' && c<='9' || c=='.' || c=='_' || c=='-')
                ? value : "未识别";
        }
    }
}
