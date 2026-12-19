using System;
using System.Linq;
using Mortal.Core;
using Xunji.Execution;
using Xunji.Product;
namespace Xunji.ExecutionNative
{
    internal static class NativePendingWorld
    {
        internal static void VerifyPrefix(GameSave before,GameSave waiting)
        {
            ValueGraph.RequireEqual(before,waiting,"StorySave");
            // 仅接受本批原生0->1经历，不能忽略整个经历容器或拿离开世界重放前缀。
            if(before.StorySave==null || before.StorySave.Count!=0 || waiting.StorySave==null || waiting.StorySave.Count!=1 || waiting.StorySave[0].Key!=PendingChoiceContract.StoryKey)
                throw new InvalidOperationException("前缀世界不是核定的原生经历增量");
        }
    }
}
