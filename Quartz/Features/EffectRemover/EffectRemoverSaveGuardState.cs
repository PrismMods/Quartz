using System;
namespace Quartz.Features.EffectRemover;
// Pure state machine for editor save blocking so transitions are unit-testable without Unity.
internal sealed class EffectRemoverSaveGuardState {
    private WeakReference<object> strippedEditor;
    private WeakReference<object> disabledEditor;
    internal bool LevelStripped => GetTarget(strippedEditor) != null;
    internal bool CanSave(bool enhancedActive, bool allowSave, object currentEditor) {
        if(allowSave) return true;
        if(enhancedActive) return false;
        return !IsStrippedFor(currentEditor);
    }
    internal bool IsStrippedFor(object currentEditor) {
        object stripped = GetTarget(strippedEditor);
        return stripped != null && (currentEditor == null || ReferenceEquals(stripped, currentEditor));
    }
    internal void OnDecodeStart() => strippedEditor = null;
    internal void OnLevelStripped(object editor) {
        if(editor == null) return;
        if(!SameTarget(strippedEditor, editor)) strippedEditor = new WeakReference<object>(editor);
    }
    internal void OnEditorSceneLoaded(object editor) {
        object stripped = GetTarget(strippedEditor);
        if(stripped != null && !ReferenceEquals(stripped, editor)) strippedEditor = null;
        object disabled = GetTarget(disabledEditor);
        if(disabled != null && !ReferenceEquals(disabled, editor)) disabledEditor = null;
    }
    internal bool ShouldUpdateButtons(object editor, bool saveAllowed) {
        if(editor == null) return false;
        if(!saveAllowed) {
            if(!SameTarget(disabledEditor, editor)) disabledEditor = new WeakReference<object>(editor);
            return true;
        }
        if(!SameTarget(disabledEditor, editor)) return false;
        disabledEditor = null;
        return true;
    }
    private static object GetTarget(WeakReference<object> weak)
        => weak != null && weak.TryGetTarget(out object target) ? target : null;
    private static bool SameTarget(WeakReference<object> weak, object value)
        => ReferenceEquals(GetTarget(weak), value);
}
