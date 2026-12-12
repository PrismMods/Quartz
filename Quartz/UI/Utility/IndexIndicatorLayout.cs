namespace Quartz.UI.Utility;
// Ported from O5Kit's O5Dropdown (LGPLv3, see THIRD-PARTY-NOTICES.md). Unity-free for tests.
internal static class IndexIndicatorLayout {
    internal const float SelectedWidth = 18f;
    internal const float UnselectedWidth = 8f;
    internal const float Gap = 4f;
    internal const float BarDotWidth = 14f;
    internal static float RequiredWidth(int count) =>
        count <= 0 ? 0f : SelectedWidth + ((count - 1) * (UnselectedWidth + Gap));
    // Too many items for one pill each: a track with a single dot instead.
    internal static bool UseBar(int count, float width) =>
        count > 1 && width > 0f && RequiredWidth(count) > width;
    internal static float BarDotX(int index, int count, float width) {
        if(count <= 1 || index < 0 || width <= 0f) return 0f;
        float t = Math.Min(1f, index / (float)(count - 1));
        return t * Math.Max(0f, width - BarDotWidth);
    }
}
