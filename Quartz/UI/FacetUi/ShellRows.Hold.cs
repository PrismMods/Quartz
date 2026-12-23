#if !IL2CPP
using Facet;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi;
internal static partial class ShellRows {
    // The classic menu's HoldToConfirm, so both menus ask the same way.
    private const float HoldSeconds = 0.55f, DrainSeconds = 0.18f;
    private static readonly Color HoldRed = new(0.90f, 0.20f, 0.26f, 0.45f);

    /// <summary>Turns b into a hold-to-confirm button: holding it (the pointer, or Enter or Space while it has the focus) fills it
    /// red from the left and confirms when full, Shift confirms at once, letting go or leaving it drains it. A plain click
    /// does nothing but say so.</summary>
    internal static Button Hold(Button b, Action confirm) {
        b.clickable = null;   // it would capture the pointer and answer a click
        b.userData = confirm;   // the self-tests confirm through it
        Paint.Look(b, Theme.For(b).Looks.DangerButton);
        if(string.IsNullOrEmpty(b.tooltip)) Words.Tip(b, "MENU_HOLD_HINT");
        VisualElement fill = null;
        IDisposable tick = null, hint = null;
        bool holding = false;
        float done = 0f;
        void Stop() {
            tick?.Dispose();
            fill?.RemoveFromHierarchy();
            (tick, fill, holding, done) = (null, null, false, 0f);
        }
        void Unhint() {
            hint?.Dispose();
            hint = null;
            HideInfo(b);
        }
        // Let go too soon: nothing happened, and the button says what it wants.
        void Short() {
            if(!holding || done >= 1f) return;
            holding = false;
            Unhint();
            ShowInfo(b, "MENU_HOLD_HINT");
            float until = Time.unscaledTime + 2.5f;
            hint = Ui.Every(b, 100, () => { if(Time.unscaledTime >= until) Unhint(); });
        }
        void Step() {
            float dt = Time.unscaledDeltaTime;
            bool now = UnityEngine.Input.GetKey(KeyCode.LeftShift) || UnityEngine.Input.GetKey(KeyCode.RightShift);
            done = !holding ? done - (dt / DrainSeconds) : now ? 1f : done + (dt / HoldSeconds);
            if(done >= 1f) {
                Stop();
                confirm();
                QuartzShell.Surface?.Refresh();
            } else if(done <= 0f && !holding) Stop();
            else fill.style.width = b.layout.width * Mathf.Clamp01(done);
        }
        void Begin() {
            if(b.parent == null) return;
            Unhint();
            holding = true;
            if(tick != null) return;
            // Beside the button, not in it: a child would drop the measure of the button's own text.
            fill = Ui.Box(b.parent);
            fill.pickingMode = PickingMode.Ignore;
            fill.style.position = Position.Absolute;
            fill.style.left = b.layout.x;
            fill.style.top = b.layout.y;
            fill.style.height = b.layout.height;
            fill.style.width = 0f;
            Ui.SetRadius(fill, Theme.For(b).Sizes.Radius);
            Paint.Forget(fill);
            fill.style.backgroundColor = HoldRed;
            tick = Ui.Every(b, 0, Step);
        }
        Ui.Pointer(b, (_, button) => { if(button == 0) Begin(); }, at => {
            if(at.x < 0f || at.y < 0f || at.x > b.layout.width || at.y > b.layout.height) holding = false;
        }, (_, _) => Short());
        // From the keyboard: the key repeats while held, and each repeat finds the hold already running.
        static bool Confirms(KeyCode k) => k is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Space;
        b.RegisterCallback<KeyDownEvent>(e => { if(Confirms(e.keyCode)) Begin(); });
        b.RegisterCallback<KeyUpEvent>(e => { if(Confirms(e.keyCode)) Short(); });
        b.RegisterCallback<FocusOutEvent>(_ => holding = false);
        b.RegisterCallback<PointerLeaveEvent>(_ => Unhint());
        Ui.WhileAttached(b, null, () => {
            Stop();
            Unhint();
        });
        return b;
    }
}
#endif
