using System;
using System.Linq;
namespace Xunji.Product
{
    public static class PendingChoiceContract
    {
        public const string Script="ch5_2_1",TextKey="D_5_2_1_028",StoryKey="Ch_5_2_1_001";
        public const string ScriptSha256="588C590F8B82E99AD8AF4FE11614D4B849540F67D18BE9A98FB026CBC6611F6B";
        // 当前有限路径的真实回执顺序，不能用仅计数相同替代顺序/分支核对。
        private const string Prefix="Text:D_5_2_1_001:|Switch:Ch_5_2_1_001:2|Text:D_5_2_1_004:|Text:D_5_2_1_005:|Text:D_5_2_1_006:|Switch:S_Beh_GE_60:2|Text:T_5_2_1_001:|Text:D_5_2_1_008:|Text:D_5_2_1_009:|Text:D_5_2_1_010:|Text:D_5_2_1_011:|Text:D_5_2_1_012:|Switch:Ch_5_2_1_002:2|Text:D_5_2_1_013:|Text:D_5_2_1_014:|Text:D_5_2_1_015:|Text:D_5_2_1_016:|Switch:Lover_Sister_001:1|Text:D_5_2_1_017:|Text:D_5_2_1_018:|Text:D_5_2_1_019:|Text:D_5_2_1_020:|Text:D_5_2_1_021:|Text:D_5_2_1_022:|Text:D_5_2_1_023:|Text:D_5_2_1_024:|Text:D_5_2_1_025:|Text:D_5_2_1_026:|Text:T_5_2_1_002:|Text:D_5_2_1_027:|Text:D_5_2_1_028:|AddStory:Ch_5_2_1_001:0->1;count=0->1|Switch:Lover_Sister_001:1";
        public static string[] TextKeys()=>Prefix.Split('|').Where(x=>x.StartsWith("Text:",StringComparison.Ordinal)).Select(x=>x.Split(':')[1]).ToArray();
        public static bool Matches(SourceTraceSnapshot trace,SourceBoundarySnapshot boundary)
        {
            if(trace==null || !trace.Sealed || trace.Build!=ProductBuild.Id || trace.ScriptSha256!=ScriptSha256 || trace.Start.Script!=Script || trace.Start.TextKey!=null ||
                boundary==null || boundary.Kind!=SourceBoundaryKind.ChoiceWait || boundary.Cursor.Script!=Script || boundary.Cursor.TextKey!=TextKey || boundary.OptionCount!=2 ||
                trace.Start.SceneHandle!=boundary.Cursor.SceneHandle || trace.Start.LuaOwnerId!=boundary.Cursor.LuaOwnerId || trace.Start.Generation!=boundary.Cursor.Generation)return false;
            return string.Join("|",trace.Events.Select(e=>e.Kind+":"+e.Key+":"+e.Result))==Prefix && trace.Events.Select((e,i)=>e.Sequence==i+1).All(x=>x);
        }
    }
}
