using Quartz.UI.Nav;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Credits;
// The credits' first showing has the screen to itself: the window falls away and flies back in as large as the screen,
// and everything else of ours steps back. Once they have opened, both return.
internal sealed class CreditsIntro : MonoBehaviour {
    private const float Fall = 0.75f;
    private const float FallTurn = -15f;
    private const float Gap = 0.14f;
    private const float Arrive = 2.2f;
    private const float ArriveTurn = -10f;
    private const float Landed = Fall + Gap + Arrive;
    // The page's own animation starts half way in.
    private const float Opens = Landed - (Arrive * 0.5f);
    private const float Restore = 1.25f;
    private const float OthersOut = 0.35f;
    private static CreditsIntro instance;
    private readonly List<CanvasGroup> others = [];
    private readonly List<(float Alpha, bool Blocks)> othersWere = [];
    private readonly List<RectMask2D> masks = [];
    private Action swap;
    private RectTransform panel;
    private Vector2 home, homeSize;
    private int heldFrame;
    private float time = -1f, restored = -1f;
    // Holding the window away from its own place and size.
    internal static bool Busy => instance != null && instance.time >= 0f;
    // Too early for the page to start.
    internal static bool Playing => Busy && instance.time < Opens;
    internal static int State => NavRegistry.StateFor("credits.main");
    internal static bool Takes(int state) =>
        state >= 0 && state == State && !CreditsStage.Seen && !Busy && UICore.Panel != null
        && UICore.Panel.gameObject.activeInHierarchy && UICore.PanelInteractive;
    // swap changes what is in the window while it is out of sight.
    internal static void Play(Action swap) {
        Abort();
        if(instance == null) {
            instance = UICore.Panel.gameObject.AddComponent<CreditsIntro>();
            instance.panel = UICore.Panel;
        }
        instance.Begin(swap);
    }
    // Called every frame the page still needs the whole screen.
    internal static void Hold() {
        if(instance != null) instance.heldFrame = Time.frameCount;
    }
    // Puts everything where it belongs at once; the window's place is saved from where it stands.
    internal static void Abort() {
        if(Busy) instance.Finish();
    }
    private void Begin(Action swap) {
        this.swap = swap;
        time = 0f;
        restored = -1f;
        home = panel.anchoredPosition;
        homeSize = panel.sizeDelta;
        UICore.CollectOtherCanvases(others);
        othersWere.Clear();
        foreach(CanvasGroup other in others) othersWere.Add((other.alpha, other.blocksRaycasts));
        ShowOthers(0.999f);
        UICore.SetPanelBlocked(true);
        // They cut along the screen's axes, not the window's; the window's own rounded mask turns with it.
        masks.Clear();
        foreach(RectMask2D mask in panel.GetComponentsInChildren<RectMask2D>(true))
            if(mask.enabled) {
                mask.enabled = false;
                masks.Add(mask);
            }
    }
    private void Swap() {
        Action change = swap;
        swap = null;
        change?.Invoke();
    }
    private void LateUpdate() {
        if(time < 0f) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
        time += dt;
        // It shrinks back into the middle of the screen, wherever it was before.
        if(time >= Landed) home = Vector2.zero;
        if(time >= Landed && restored < 0f && Time.frameCount - heldFrame > 1) restored = 0f;
        if(restored < 0f) {
            ShowOthers(1f - CreditsKit.OutExpo(Mathf.Clamp01(time / OthersOut)));
            Fly();
            return;
        }
        restored += dt;
        if(masks.Count > 0) {
            Pose(Vector2.zero, 0f, 1f);
            Settle();
        }
        ShowOthers(CreditsKit.OutExpo(Mathf.Clamp01(restored / Restore)));
        Put(1f - CreditsKit.InOutExpo(Mathf.Clamp01(restored / Restore)));
        if(restored >= Restore) Finish();
    }
    private void Fly() {
        Vector2 full = UICore.CanvasSize;
        if(time < Fall) {
            float u = CreditsKit.InExpo(time / Fall);
            // Clear of the screen whichever way the window is turned.
            float away = (full.y * 0.5f) + (homeSize.magnitude * 0.5f);
            Pose(new Vector2(home.x, Mathf.Lerp(home.y, -away, u)), FallTurn * u, 1f);
            return;
        }
        if(swap != null) {
            Swap();
            CreditsTitle.ClearNow();
        }
        // At its full size from the start and only scaled, so nothing is laid out again on the way in.
        panel.sizeDelta = full;
        // Flies as the logo and the title do after it: across and down on different clocks, growing along the way.
        float across = CreditsKit.InOutExpo(CreditsKit.Part(time, Fall + Gap, Arrive));
        float down = CreditsKit.InOutExpo(CreditsKit.Part(time, Fall + Gap, Arrive * 0.82f));
        // Never quite 0, which would leave no transform to undo.
        Pose(new Vector2(-full.x * 0.42f * (1f - across), full.y * 0.4f * (1f - down)), ArriveTurn * (1f - across), Mathf.Max(0.001f, across));
        if(time >= Landed) Settle();
    }
    private void Pose(Vector2 at, float turn, float scale) {
        panel.anchoredPosition = at;
        panel.localEulerAngles = new Vector3(0f, 0f, turn);
        panel.localScale = new Vector3(scale, scale, 1f);
    }
    // Upright again: the straight masks can come back, and clicks with them.
    private void Settle() {
        if(masks.Count == 0) return;
        foreach(RectMask2D mask in masks)
            if(mask != null) mask.enabled = true;
        masks.Clear();
        UICore.SetPanelBlocked(false);
    }
    // 0 is the window's own place, 1 the whole screen.
    private void Put(float filled) {
        panel.sizeDelta = Vector2.Lerp(homeSize, UICore.CanvasSize, filled);
        panel.anchoredPosition = home * (1f - filled);
    }
    // Everything of ours outside the window. Unreachable from the first frame, then faded.
    private void ShowOthers(float shown) {
        UICore.SetHubShown(shown);
        for(int i = 0; i < others.Count; i++) {
            if(others[i] == null) continue;
            others[i].alpha = othersWere[i].Alpha * shown;
            others[i].blocksRaycasts = shown >= 1f && othersWere[i].Blocks;
        }
    }
    private void Finish() {
        Swap();
        Settle();
        time = -1f;
        Pose(home, 0f, 1f);
        Put(0f);
        ShowOthers(1f);
        others.Clear();
    }
    private void OnDestroy() {
        if(time < 0f) return;
        time = -1f;
        Settle();
        ShowOthers(1f);
    }
}
