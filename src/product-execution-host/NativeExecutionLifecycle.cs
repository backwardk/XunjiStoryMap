using Xunji.Execution;
namespace Xunji.ExecutionNative
{
    // CL-020：只读生命周期能力，条件与本类 Dispose 拒绝释放的条件逐项相同（tools/Verify-ExecutionHost.ps1 核 IL）。
    public sealed partial class NativeExecutionConnection
    {
        internal bool CanDetach=>!(session.Protected || Phase==ExecutionPhase.RecoveryRequired || ContinuationActive || continuation?.Protected==true);
    }
}
