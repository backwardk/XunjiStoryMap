using System;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;
namespace Xunji.StoryMap
{
    // SLIM-01：替代一次性票、消费记录和六模块身份核对。只看两件事：游戏 Build/版本是不是测过的那一版，配置开关开没开。
    // 版本不符就整个停用，原游戏照常；给玩家一句话，不写日志刷屏。
    internal static class VersionGate
    {
        // 测过的版本。游戏更新后这里不会自动放行，要重新测完再加。
        internal static readonly string[] TestedVersions={Key(Xunji.Product.ProductBuild.Id,Xunji.Product.ProductBuild.Release)};
        internal const string Mismatch="寻迹江湖：当前游戏版本（{0}）还没适配，已自动停用，原游戏不受影响。";
        internal const string Disabled="寻迹江湖：已在配置里关闭。";
        internal static string Key(string build,string version)=>(build??"")+"/"+(version??"");
        // Steam 安装目录可读取实际 Build。同版本号的 Steam 热更新也须经过版本门。
        internal static string ReadInstalledBuild(string dataPath)
        {
            try
            {
                var game=new DirectoryInfo(dataPath).Parent;
                var common=game?.Parent;
                var steamApps=common?.Parent;
                if(!string.Equals(common?.Name,"common",StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(steamApps?.Name,"steamapps",StringComparison.OrdinalIgnoreCase))
                    return Xunji.Product.ProductBuild.Id; // 隔离副本与独立目录继续由资源身份核对。
                var manifest=File.ReadAllText(Path.Combine(steamApps.FullName,"appmanifest_1859910.acf"));
                var app=Regex.Match(manifest,@"(?m)^\s*""appid""[ \t]+""1859910""\s*$");
                var folder=Regex.Match(manifest,@"(?m)^\s*""installdir""[ \t]+""([^""\r\n]+)""\s*$");
                var build=Regex.Matches(manifest,@"(?m)^\s*""buildid""[ \t]+""([0-9]+)""\s*$");
                return app.Success && folder.Success && string.Equals(game.Name,folder.Groups[1].Value,StringComparison.OrdinalIgnoreCase) &&
                    build.Count==1?build[0].Groups[1].Value:null;
            }
            catch(IOException){return null;}
            catch(UnauthorizedAccessException){return null;}
        }

        // 返回 null 表示可以启用；否则返回给玩家看的一句话。
        internal static string Check(string build,string version,bool enabled,string[] tested=null)
        {
            if(!enabled)return Disabled;
            var key=Key(build,version);
            if(string.IsNullOrWhiteSpace(build) || string.IsNullOrWhiteSpace(version) || !(tested??TestedVersions).Contains(key,StringComparer.Ordinal))
                return string.Format(Mismatch,string.IsNullOrWhiteSpace(version)?"未知":version);
            return null;
        }
    }
}
