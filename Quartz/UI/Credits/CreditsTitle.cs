using TMPro;
using UnityEngine;
namespace Quartz.UI.Credits;
// On the window's title text. The credits page takes the title and its logo away for itself; off that page they fade back.
// The logo's click area is not part of what goes.
internal sealed class CreditsTitle : MonoBehaviour {
    private const float FadeSeconds = 0.45f;
    private const float RailOut = 0.3f;
    private const float RailIn = 1.1f;
    private static CreditsTitle instance;
    private TextMeshProUGUI label;
    private RectTransform logo;
    private CanvasGroup logoGroup;
    private float shown = 1f, appliedShown = 1f, rest;
    private int takenFrame = -10, clearedFrame = -10;
    // 1 is the rail as usual; going out it only fades, coming back it also slides in.
    private float rail = 1f;
    private bool returning;
    internal static TextMeshProUGUI Label => instance == null ? null : instance.label;
    internal static void Attach(TextMeshProUGUI label, RectTransform logo) {
        instance = label.gameObject.AddComponent<CreditsTitle>();
        instance.label = label;
        instance.rest = label.alpha;
        instance.logo = logo;
        // Only drawn less: an invisible group still takes clicks.
        instance.logoGroup = logo.gameObject.AddComponent<CanvasGroup>();
    }
    // Called every frame the title is on the page.
    internal static void Take(bool atOnce) {
        if(instance == null) return;
        instance.takenFrame = Time.frameCount;
        if(atOnce) instance.shown = 0f;
    }
    // Called every frame the rail is to be out of the way.
    internal static void Clear() {
        if(instance != null) instance.clearedFrame = Time.frameCount;
    }
    internal static void ClearNow() {
        if(instance == null) return;
        Clear();
        instance.rail = 0f;
        UICore.SetRailShown(0f, 1f, 0f);
    }
    // Where the title's letters are, in world space, and how large.
    internal static bool Letter(int i, out Vector3 world, out float size) {
        world = default;
        size = 0f;
        TextMeshProUGUI text = Label;
        if(text == null || i >= text.text.Length) return false;
        float before = i == 0 ? 0f : text.GetPreferredValues(text.text[..i]).x;
        float after = text.GetPreferredValues(text.text[..(i + 1)]).x;
        Rect area = text.rectTransform.rect;
        world = text.rectTransform.TransformPoint(new Vector3(area.xMin + ((before + after) * 0.5f), area.center.y));
        size = text.fontSize;
        return true;
    }
    internal static bool Logo(out Vector3 world, out float size) {
        world = default;
        size = 0f;
        if(instance == null || instance.logo == null) return false;
        world = instance.logo.TransformPoint(instance.logo.rect.center);
        size = instance.logo.rect.height;
        return true;
    }
    private void LateUpdate() {
        MoveRail();
        bool away = Time.frameCount - takenFrame <= 1;
        shown = Mathf.MoveTowards(shown, away ? 0f : 1f, Time.unscaledDeltaTime / FadeSeconds);
        if(shown == appliedShown) return;
        appliedShown = shown;
        float eased = CreditsKit.OutExpo(shown), alpha = rest * eased;
        if(logoGroup != null && !Mathf.Approximately(logoGroup.alpha, eased)) logoGroup.alpha = eased;
        if(!Mathf.Approximately(label.alpha, alpha)) label.alpha = alpha;
    }
    private void MoveRail() {
        bool cleared = Time.frameCount - clearedFrame <= 1;
        if(!cleared && rail >= 1f) return;
        // Back from a full clear only; a short one just fades in again.
        if(cleared) returning = false;
        else if(rail <= 0f) returning = true;
        rail = Mathf.MoveTowards(rail, cleared ? 0f : 1f, Time.unscaledDeltaTime / (cleared ? RailOut : RailIn));
        float eased = CreditsKit.OutExpo(rail);
        UICore.SetRailShown(eased, returning ? eased : 1f, eased);
    }
}
