namespace Xunji.Product
{
    // CL-004 防连点；CL-008 起用于确认弹框：弹出后这段时间内点「确定进入」不算，
    // 免得一次双击（第一下打开弹框、第二下落在弹框按钮上）就跳过确认。
    public static class ConfirmGate
    {
        public const float MinGapSeconds=.4f;
        public static bool SecondStepAccepted(float openedAt,float now)=>now-openedAt>=MinGapSeconds;
    }
}
