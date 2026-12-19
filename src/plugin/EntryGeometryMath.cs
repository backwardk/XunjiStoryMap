using System;

namespace MortalStoryMap
{
    internal static class EntryGeometryMath
    {
        internal static float UpperLeftCenterOffset(float parentSize, float childSize, float inset, bool vertical)
            => vertical ? parentSize / 2 - inset - childSize / 2 : inset + childSize / 2 - parentSize / 2;
        internal static float PivotOffset(float size, float pivot) => size * (pivot - .5f);
        internal static float AspectInset(float width, float height, float spriteWidth, float spriteHeight, float pivot, bool horizontal)
        {
            float ratio = spriteWidth / spriteHeight;
            return horizontal ? Math.Max(0, width - height * ratio) * pivot : Math.Max(0, height - width / ratio) * pivot;
        }
        internal static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        internal static bool HasArea(float width, float height) => Finite(width) && Finite(height) && width >= 1 && height >= 1;
        internal static bool Fits(float x, float y, float width, float height, float left, float bottom, float right, float top)
        {
            return HasArea(width, height) && Finite(x) && Finite(y) && Finite(left) && Finite(bottom) && Finite(right) && Finite(top)
                && right > left && top > bottom && x - width / 2 >= left && x + width / 2 <= right
                && y - height / 2 >= bottom && y + height / 2 <= top;
        }
    }
}
