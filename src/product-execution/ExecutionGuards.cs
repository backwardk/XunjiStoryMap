namespace Xunji.Execution
{
    // CL-003：Free 地点点击（主线/支线/地点活动都经原版 PositionController.OnPositionClick）在点击当下就同步改写故事脚本，
    // 随后自己切到剧情场景。产品装载目标存档到目标首指令之间，旧 Free 场景仍可点；放行就会把已装载的目标脚本改成地点脚本（259c880e：ch2_3_2→kitchen_001）。
    // 只在没有执行在途时放行；交还原版后（Idle/FollowingNative/Invalidated）照常。
    public static class ExecutionGuards
    {
        // CL-004：册页已武装交接（确认后、提交执行前）也拒绝，防止确认键连点落到地图上。
        public static bool AllowsFreeActivity(ExecutionPhase phase,bool restoring,bool continuationLoading,bool handoffArmed=false)
            =>!handoffArmed && !restoring && !continuationLoading && (phase==ExecutionPhase.Idle || phase==ExecutionPhase.FollowingNative || phase==ExecutionPhase.Invalidated);
    }
}
