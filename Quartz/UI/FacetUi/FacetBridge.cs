using System.Runtime.CompilerServices;
using Quartz.Core;
using UnityEngine;
namespace Quartz.UI.FacetUi;
/// <summary>
/// The only door from Quartz into Facet. Facet ships beside Quartz.dll but can be
/// missing or unloadable; on Mono, JIT-compiling a method that names a Facet type
/// throws when the assembly cannot load. So every public entry here is NoInlining and
/// only calls a separate NoInlining method that names Facet types: the throw then
/// happens inside the try, and callers never touch a Facet type themselves.
/// Add new wrappers in the same shape. Internal: it stays out of the addon SDK.
/// </summary>
internal static class FacetBridge {
    private static int state; // 0 = not probed, 1 = available, 2 = unavailable
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Available() {
        if(state == 0) state = Probe() ? 1 : 2;
        return state == 1;
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool Probe() {
#if IL2CPP
        return false; // Facet is not referenced under IL2CPP.
#else
        if(Info.KeyViewerOnly) return false;   // that flavour ships no Facet and has no Facet page: nothing to warm or report
        // Prism's UI Toolkit windows support Unity 6 only; an older game keeps the uGUI menu alone.
        if(!IsUnity6(Application.unityVersion)) {
            MainCore.Log.Wrn($"Facet unavailable: Unity {Application.unityVersion} is older than Unity 6");
            return false;
        }
        try {
            return LoadedFacetName() == "Facet.0.2";
        } catch(Exception e) { // optional-dependency boundary: a mismatched Facet can also throw MissingMethod/TypeInitialization
            MainCore.Log.Wrn($"Facet unavailable: {e}");
            return false;
        }
#endif
    }
    // "6000.3.2f1" is Unity 6; "2022.3.62f1" is not.
    internal static bool IsUnity6(string version) {
        if(string.IsNullOrEmpty(version)) return false;
        int dot = version.IndexOf('.');
        return dot > 0 && int.TryParse(version[..dot], out int major) && major >= 6000;
    }
    /// <summary>
    /// The new menu can exist: Facet loads, and so does a PrismLib.UI with the suite shell. Without it Quartz has the
    /// classic menu alone. Not part of Probe: PrismBridge.UiAvailable probes Facet itself.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool MenuAvailable() => Available() && Quartz.Prism.PrismBridge.ShellAvailable;
    /// <summary>A Facet text field has keyboard focus. False when Facet is unavailable.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TextFocused() {
#if !IL2CPP
        if(Available()) {
            try { return TextFocusedImpl(); } catch(Exception e) { Fail(e); }
        }
#endif
        return false;
    }
    /// <summary>
    /// The game should not see its keys: a blocking Facet window is open, the key that just closed
    /// one is still down this frame, or the user is typing into a Facet field.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool BlocksGameInput() {
#if !IL2CPP
        if(Available()) {
            try { return BlocksGameInputImpl(); } catch(Exception e) { Fail(e); }
        }
#endif
        return false;
    }
    /// <summary>
    /// Offers this frame's Escape to Facet; true means a Facet window took it. Facet answers once
    /// per frame for every loaded mod, so call it from the Escape poll only, never deferred.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool HandleEscape() {
#if !IL2CPP
        if(Available()) {
            try { return HandleEscapeImpl(); } catch(Exception e) { Fail(e); }
        }
#endif
        return false;
    }
    /// <summary>This frame's Escape went to a key capture: Facet's HandleEscape takes it without closing a window. Never probes.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void ConsumeEscape() {
#if !IL2CPP
        if(state == 1) {
            try { ConsumeEscapeImpl(); } catch(Exception e) { Fail(e); }
        }
#endif
    }
    /// <summary>Opens the new menu, on pageKey when given. fromClassic is the classic menu's (IL2CPP and the KeyViewer flavour,
    /// where the new menu never opens); it changes nothing.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void OpenNewMenu(string pageKey = null, bool fromClassic = false) {
#if !IL2CPP
        if(MenuAvailable()) {
            try { OpenNewMenuImpl(pageKey); } catch(Exception e) { Fail(e); }
        }
#endif
    }
    /// <summary>Hides the new menu if it is showing (its Hidden does any hand-back); true when it was.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool HideNewMenu() {
#if !IL2CPP
        if(state == 1) {
            try { return HideNewMenuImpl(); } catch(Exception e) { Fail(e); }
        }
#endif
        return false;
    }
    /// <summary>The new menu is showing. Never probes, so it is cheap per frame.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool NewMenuVisible() {
#if !IL2CPP
        if(state == 1) {
            try { return NewMenuVisibleImpl(); } catch(Exception e) { Fail(e); }
        }
#endif
        return false;
    }
    /// <summary>Builds the new menu hidden, so its first open only shows it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void PrebuildNewMenu() {
#if !IL2CPP
        if(MenuAvailable()) {
            try { PrebuildNewMenuImpl(); } catch(Exception e) { Fail(e); }
        }
#endif
    }
    /// <summary>Builds every page of the new menu detached, as the search index does, so each row registers its hotkey.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void BuildAllPages() {
#if !IL2CPP
        if(MenuAvailable()) {
            try { BuildAllPagesImpl(); } catch(Exception e) { Fail(e); }
        }
#endif
    }
    /// <summary>Per frame: the new menu's page refresh while it shows. Never probes; nothing while it is hidden.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void TickNewMenu() {
#if !IL2CPP
        if(state == 1) {
            try { TickNewMenuImpl(); } catch(Exception e) { Fail(e); }
        }
#endif
    }
    /// <summary>Per frame: the Key Viewer page's editor reads its keys. Never probes; nothing unless the editor is live. The door
    /// catches its own failures, which never take the new menu down.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void TickKvEditor() {
#if !IL2CPP
        if(state == 1) KeyViewerEditor.KvEditorDoor.Tick();
#endif
    }
    /// <summary>Opens the key viewer layout switcher. Nothing unless the editor's door is usable; the door catches its own
    /// failures, which never take the new menu down.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void OpenKvSwitcher() {
#if !IL2CPP
        if(Available()) KeyViewerEditor.KvEditorDoor.OpenSwitcher();
#endif
    }
    /// <summary>Opens the key viewer layout switcher, or hides it when it shows.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void ToggleKvSwitcher() {
#if !IL2CPP
        if(Available()) KeyViewerEditor.KvEditorDoor.ToggleSwitcher();
#endif
    }
    /// <summary>Hides the layout switcher if it was ever opened. Never probes.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void HideKvSwitcher() {
#if !IL2CPP
        if(state == 1) KeyViewerEditor.KvEditorDoor.HideSwitcher();
#endif
    }
    /// <summary>The layout switcher shows. Never probes, so it is cheap per frame.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KvSwitcherVisible() {
#if !IL2CPP
        if(state == 1) return KeyViewerEditor.KvEditorDoor.SwitcherVisible;
#endif
        return false;
    }
    /// <summary>Opens Quartz's shortcut menu (the logo, Settings, Edit layout, Close), centred.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void OpenShortcut() {
#if !IL2CPP
        if(Available()) {
            try { OpenShortcutImpl(); } catch(Exception e) { Fail(e); }
        }
#endif
    }
    /// <summary>Hides the shortcut menu; true when it was showing. Never probes.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool HideShortcut() {
#if !IL2CPP
        if(state == 1) {
            try { return HideShortcutImpl(); } catch(Exception e) { Fail(e); }
        }
#endif
        return false;
    }
    /// <summary>The shortcut menu shows. Never probes, so it is cheap per frame.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ShortcutVisible() {
#if !IL2CPP
        if(state == 1) {
            try { return ShortcutVisibleImpl(); } catch(Exception e) { Fail(e); }
        }
#endif
        return false;
    }
    /// <summary>The layout switcher can open: false under IL2CPP, in the KeyViewer flavour and without a usable PrismLib.UI, so
    /// the every-flavour hub can ask.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KvSwitcherUsable() {
#if !IL2CPP
        return Available() && KeyViewerEditor.KvEditorDoor.Usable;
#else
        return false;
#endif
    }
    /// <summary>Ctrl/Cmd+F: the caret goes to the open menu's search box. Nothing while the menu is shut. Never probes.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void FocusSearch() {
#if !IL2CPP
        if(state == 1) {
            try { FocusSearchImpl(); } catch(Exception e) { Fail(e); }
        }
#endif
    }
#if !IL2CPP
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void FocusSearchImpl() {
        if(QuartzShell.Surface is { Visible: true } && QuartzShell.Window?.Search is { panel: not null } field) field.Focus();
    }
#endif
    /// <summary>Facet's undo chord (Ctrl/Cmd+Z, Shift for redo, Y redoes): none during a canvas drag, a key capture or typing,
    /// and once a frame across mods. True when it acted. Never probes.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool HandleUndo(bool ctrlOrCmd, bool shift, bool z, bool y) {
#if !IL2CPP
        if(state == 1) {
            try { return HandleUndoImpl(ctrlOrCmd, shift, z, y); } catch(Exception e) { Fail(e); }
        }
#endif
        return false;
    }
    /// <summary>Re-tints Quartz's Facet windows with the accent. No-op until Quartz has made one.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Recolour(Color accent) {
#if !IL2CPP
        if(state == 1) {
            try { RecolourImpl(accent); } catch(Exception e) { Fail(e); }
        }
#endif
    }
    /// <summary>
    /// Draws Facet's throwaway warm-up window half a second from now, so the first window Quartz opens
    /// does not pay the ~85 ms first-draw cost on the click. Facet runs it once per session for every mod.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void WarmUp() {
#if !IL2CPP
        if(Available()) _ = Task.Delay(500).ContinueWith(_ => Quartz.Async.MainThread.Enqueue(WarmUpNow));
#endif
    }
    /// <summary>Scrolls the topmost Facet window. Only after Facet has been probed: no probe per frame.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void TickWheel(Vector2 pointer, float delta) {
#if !IL2CPP
        if(state == 1) {
            try { TickWheelImpl(pointer, delta); } catch(Exception e) { Fail(e); }
        }
#endif
    }
    /// <summary>
    /// Per frame from PrismBridge.Tick: Facet's smooth scrolling flag, shared by every loaded Facet, follows PrismLib's setting.
    /// Never probes, and writes only a change. A Facet without the flag (an older copy) loses only this, with one log line:
    /// it never takes the new menu down.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void SetSmoothScroll(bool on) {
#if !IL2CPP
        if(state == 1 && !smoothGone) {
            try { SetSmoothScrollImpl(on); } catch(Exception e) {
                smoothGone = true;
                MainCore.Log.Wrn($"Facet smooth scrolling unavailable: {e.Message}");
            }
        }
#endif
    }
    /// <summary>Drops the language hook and disposes Quartz's Facet surfaces. No-op when Facet never ran.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Shutdown() {
#if !IL2CPP
        if(state == 1) {
            KeyViewerEditor.KvEditorDoor.Shutdown();   // first: its switcher's surface is Quartz's host's
            try { ShutdownImpl(); } catch(Exception e) { Fail(e); }
        }
#endif
    }
#if !IL2CPP
    private static bool smoothGone;   // the flag's own: a Facet without it keeps everything else
    // A Facet failure after a successful probe (a mismatched build): report once, stay off.
    private static void Fail(Exception e) {
        if(state == 2) return;
        state = 2;   // first: anything the hide below calls back into finds the bridge off, never this again
        MainCore.Log.Wrn($"Facet unavailable: {e}");
        try { HideNewMenuImpl(); } catch(Exception h) { Diag.Ignore(h); }   // off, the bridge could never hide a window left showing
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool TextFocusedImpl() => global::Facet.Input.TextFocused;
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool BlocksGameInputImpl() =>
        global::Facet.Input.BlocksGameInput || global::Facet.Input.HeldThisFrame || global::Facet.Input.TextFocused;
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool HandleEscapeImpl() => global::Facet.Input.HandleEscape();
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ConsumeEscapeImpl() => global::Facet.Input.ConsumeEscape();
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void OpenNewMenuImpl(string pageKey) => QuartzShell.Open(pageKey);
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool HideNewMenuImpl() => QuartzShell.Hide();
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool NewMenuVisibleImpl() => QuartzShell.Surface?.Visible == true;
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void OpenShortcutImpl() => QuartzShortcut.Open();
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool HideShortcutImpl() => QuartzShortcut.Hide();
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool ShortcutVisibleImpl() => QuartzShortcut.Visible;
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void PrebuildNewMenuImpl() => QuartzShell.Prebuild();
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void TickNewMenuImpl() => QuartzShell.Tick();
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void BuildAllPagesImpl() => QuartzShell.BuildAll();
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool HandleUndoImpl(bool ctrlOrCmd, bool shift, bool z, bool y) => global::Facet.Input.HandleUndo(ctrlOrCmd, shift, z, y);
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void WarmUpNow() {
        try { WarmUpImpl(); } catch(Exception e) { Fail(e); }
        // The new menu is built a second later, so its first open only shows it (a cold build is ~70 ms).
        _ = Task.Delay(1000).ContinueWith(_ => Quartz.Async.MainThread.Enqueue(() => {
            if(UICore.NewMenuWanted) PrebuildNewMenu();
        }));
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void WarmUpImpl() => global::Facet.WarmUp.Run();
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RecolourImpl(Color accent) => QuartzHost.Recolour(accent);
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void TickWheelImpl(Vector2 pointer, float delta) {
        global::Facet.Input.TickWheel(pointer, delta);   // Facet counts a notch once per frame across mods
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void SetSmoothScrollImpl(bool on) {
        if(global::Facet.Anim.SmoothScroll != on) global::Facet.Anim.SmoothScroll = on;
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ShutdownImpl() => QuartzHost.Shutdown();
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string LoadedFacetName() => typeof(global::Facet.Host).Assembly.GetName().Name;
#endif
}
