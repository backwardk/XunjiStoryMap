using System;
namespace Xunji.Product
{
    // 只有已核定的玩家拒绝原因使用此类型；内部异常不按文字猜测分类。
    public sealed class MenuExecutionRejectedException:InvalidOperationException
    {
        public MenuExecutionRejectedException(string reason):base(reason){}
    }
    public static class MenuExecutionFeedback
    {
        public const string Unexpected="这次出了些岔子，先别再次动身。";
        public static string ForPlayer(Exception error)
            =>error is MenuExecutionRejectedException && !string.IsNullOrEmpty(error.Message)?error.Message:Unexpected;
        public static void Report(Action<string> log,string context,Exception error)
        {
            // 诊断失败不能取代原异常，也不能改变执行或清理结果。
            try{log?.Invoke(context+Environment.NewLine+error);}catch{}
        }
    }
}
