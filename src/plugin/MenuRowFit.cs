using System;
namespace MortalStoryMap
{
    internal static class MenuRowFit
    {
        internal static bool Spacing(float available, float totalHeight, int count, float original, out float fitted)
        {
            fitted = original;
            if (!EntryGeometryMath.Finite(available) || !EntryGeometryMath.Finite(totalHeight) || !EntryGeometryMath.Finite(original) ||
                count < 1 || totalHeight <= 0) return false;
            // STAGE1 实测：新版游戏内菜单的行距是负数（行与行有意重叠），旧规则因此一律判“放不下”。
            // 负行距照原样保留，只要按原行距排下也放得下就插进列表。
            if (original < 0) { if (available < totalHeight + original * (count - 1)) return false; fitted = original; return true; }
            if (available < totalHeight) return false;
            fitted = count == 1 ? 0 : Math.Min(original, (available - totalHeight) / (count - 1));
            return true;
        }
        internal static bool InNativeBand(float x, float y, float width, float height, float nativeLeft, float nativeRight, float screenWidth, float screenHeight)
            => EntryGeometryMath.Fits(x, y, width, height, Math.Min(0, nativeLeft), 0, Math.Max(screenWidth, nativeRight), screenHeight);
        // LINK-30：列表里放不下时，入口放到菜单最上一行的上方。上方也要留出 18 的屏幕边距，否则仍拒绝。
        internal static bool AboveSlot(float parentTop, float canvasTop, float height, float gap, out float bottom)
        {
            bottom = parentTop + gap;
            return EntryGeometryMath.Finite(parentTop) && EntryGeometryMath.Finite(canvasTop) && EntryGeometryMath.Finite(gap) &&
                height >= 1 && gap >= 0 && bottom + height <= canvasTop - 18;
        }
        internal static bool MayRestore(float current, float owned) => Math.Abs(current - owned) < .001f;
    }
}
