using System;
namespace Xunji.Product
{
    public static class FirstLineContract
    {
        public const string Script="ch5_2_1",TextKey="D_5_2_1_001";
        public static bool Matches(SourceTraceSnapshot trace,SourceBoundarySnapshot boundary)
        {
            if(trace==null || !trace.Sealed || trace.Build!=ProductBuild.Id || trace.Start.Script!=Script || trace.Start.TextKey!=null ||
                boundary==null || boundary.Kind!=SourceBoundaryKind.DialogueWait || boundary.Cursor.Script!=Script || boundary.Cursor.TextKey!=TextKey ||
                trace.Start.SceneHandle!=boundary.Cursor.SceneHandle || trace.Start.LuaOwnerId!=boundary.Cursor.LuaOwnerId || trace.Start.Generation!=boundary.Cursor.Generation ||
                trace.Events.Count!=1)return false;
            var first=trace.Events[0];return first.Kind=="Text" && first.Key==TextKey && first.Sequence==1 && first.Result=="";
        }
    }
}
