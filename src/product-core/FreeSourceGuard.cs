namespace Xunji.Product
{
    // CL-014：新版 Free 有官方回想面板（FreeManager.IsStoryLogOpen；热键 LogActionPerformed、按钮 LogButtonClick、直接 OpenStoryLog）。
    // 这里只放纯判定，宿主读实际状态后调用；不读写游戏、不打开或关闭面板。
    public static class FreeSourceGuard
    {
        // 回想面板打开时算内层面板已开：不开册页、不签来源稳定、已开的册页票据失效。
        public static bool InnerOpen(bool nativePanelVisible,bool storyLogOpen)=>nativePanelVisible || storyLogOpen;
    }
}
