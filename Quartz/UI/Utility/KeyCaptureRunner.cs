using Quartz.Core;
using Quartz.Features.Replay;
using UnityEngine;
namespace Quartz.UI.Utility;
public sealed class KeyCaptureRunner : MonoBehaviour {
    public Func<bool> IsListening;
    public Func<bool> ShouldCancel;
    public Action<KeyCode> OnCaptured;
    public Action OnCancelled;
    private static readonly KeyCode[] allKeys = (KeyCode[])Enum.GetValues(typeof(KeyCode));
    // Unity never reports Caps Lock on macOS; the hook does, as a press per toggle.
    private static int hookCapsPresses;
    static KeyCaptureRunner() {
        if(!Quartz.Game.HookInput.IsMacOSRuntime) return;
        Quartz.Game.HookKeys.KeyEvent += static (key, down) => {
            if(down && key == KeyCode.CapsLock) System.Threading.Interlocked.Increment(ref hookCapsPresses);
        };
    }
    private int prevHookCaps;
    private bool prevHookRAlt;
    private bool prevHookRCtrl;
    private bool wasListening;
    public bool BeginCapture() {
        if(IsListening == null || !IsListening()) {
            EndCapture();
            return false;
        }
        if(KeyCaptureCoordinator.Owns(this)) return true;
        wasListening = false;
        if(ReplaySession.Active) {
            // Refused for the whole replay: cancel, or Update would ask again every frame.
            OnCancelled?.Invoke();
            return false;
        }
        return KeyCaptureCoordinator.Claim(this, CancelForTakeover);
    }
    public void EndCapture() {
        KeyCaptureCoordinator.Release(this);
        wasListening = false;
    }
    private void Update() {
        if(IsListening == null || !IsListening()) {
            EndCapture();
            return;
        }
        if(!KeyCaptureCoordinator.Owns(this) && !BeginCapture()) return;
        bool hookRAlt = Quartz.Game.HookKeys.Held(KeyCode.RightAlt);
        bool hookRCtrl = Quartz.Game.HookKeys.Held(KeyCode.RightControl);
        bool firstListeningFrame = !wasListening;
        wasListening = true;
        bool rAltEdge = !firstListeningFrame && hookRAlt && !prevHookRAlt;
        bool rCtrlEdge = !firstListeningFrame && hookRCtrl && !prevHookRCtrl;
        prevHookRAlt = hookRAlt;
        prevHookRCtrl = hookRCtrl;
        int hookCaps = System.Threading.Volatile.Read(ref hookCapsPresses);
        bool capsEdge = !firstListeningFrame && hookCaps != prevHookCaps;
        prevHookCaps = hookCaps;
        if(Input.GetKeyDown(KeyCode.Escape) || (ShouldCancel?.Invoke() ?? false)) {
            CancelCapture();
            return;
        }
        if(rCtrlEdge) {
            CompleteCapture(KeyCode.RightControl);
            return;
        }
        if(capsEdge) {
            CompleteCapture(KeyCode.CapsLock);
            return;
        }
        if(rAltEdge) {
            CompleteCapture(KeyCode.RightAlt);
            return;
        }
        if(!Input.anyKeyDown) return;
        if(Input.GetKeyDown(KeyCode.KeypadEnter)) {
            CompleteCapture(KeyCode.KeypadEnter);
            return;
        }
        foreach(KeyCode key in allKeys) {
            if(key == KeyCode.None || (key >= KeyCode.Mouse0 && key <= KeyCode.Mouse6)) continue;
            if(Input.GetKeyDown(key)) {
                CompleteCapture(key);
                return;
            }
        }
    }
    private void CompleteCapture(KeyCode key) {
        if(!KeyCaptureCoordinator.Owns(this)) return;
        EndCapture();
        OnCaptured?.Invoke(key);
    }
    private void CancelCapture() {
        if(!KeyCaptureCoordinator.Owns(this)) return;
        EndCapture();
        OnCancelled?.Invoke();
    }
    private void CancelForTakeover() {
        wasListening = false;
        OnCancelled?.Invoke();
    }
    private void OnDisable() {
        if(KeyCaptureCoordinator.Owns(this)) CancelCapture();
        else wasListening = false;
    }
}
public static class KeyCaptureCoordinator {
    private static object owner;
    private static Action cancelOwner;
    public static bool Claim(object claimant, Action cancel) {
        if(claimant == null || cancel == null) return false;
        // A replay presses the run's keys through the OS; none of them may end up as a binding.
        if(ReplaySession.Active) return false;
        if(ReferenceEquals(owner, claimant)) {
            cancelOwner = cancel;
            Keybind.Capturing = true;
            return true;
        }
        Action previousCancel = cancelOwner;
        owner = claimant;
        cancelOwner = cancel;
        Keybind.Capturing = true;
        try {
            previousCancel?.Invoke();
        } catch(Exception e) {
            MainCore.Log.Err($"[Input] cancelling the previous key capture threw: {e.Message}");
        }
        return ReferenceEquals(owner, claimant);
    }
    /// <summary>Cancels a capture that was waiting for a key when a replay began.</summary>
    internal static void CancelCurrent() {
        Action cancel = cancelOwner;
        owner = null;
        cancelOwner = null;
        Keybind.Capturing = false;
        try {
            cancel?.Invoke();
        } catch(Exception e) {
            MainCore.Log.Err($"[Input] cancelling the key capture for a replay threw: {e.Message}");
        }
    }
    public static bool Owns(object claimant) => ReferenceEquals(owner, claimant);
    public static void Release(object claimant) {
        if(!ReferenceEquals(owner, claimant)) return;
        owner = null;
        cancelOwner = null;
        Keybind.Capturing = false;
    }
}
