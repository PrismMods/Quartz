using Quartz.Features.EffectRemover;
using static Asserts;
static class EffectRemoverSaveGuardTests {
    public static void TestReopenAfterDisableRestoresSaveAndButtons() {
        EffectRemoverSaveGuardState guard = new();
        object editor = new();
        guard.OnEditorSceneLoaded(editor);
        Assert(!guard.CanSave(enhancedActive: true, allowSave: false, editor), "enhanced active blocks save");
        Assert(guard.ShouldUpdateButtons(editor, false), "buttons disable when save is blocked");
        guard.OnDecodeStart();
        guard.OnLevelStripped(editor);
        Assert(guard.LevelStripped, "stripped decode marks level stripped");
        // Disabling Effect Remover while the stripped chart is still open keeps save blocked.
        Assert(!guard.CanSave(enhancedActive: false, allowSave: false, editor), "stripped chart stays blocked after disable");
        Assert(guard.ShouldUpdateButtons(editor, false), "buttons stay disabled while stripped");
        // Reopening the chart cleanly while Effect Remover is off restores save and buttons.
        guard.OnDecodeStart();
        Assert(!guard.LevelStripped, "clean decode clears stripped state");
        Assert(guard.CanSave(enhancedActive: false, allowSave: false, editor), "clean chart allows saving when disabled");
        Assert(guard.ShouldUpdateButtons(editor, true), "clean decode restores previously disabled buttons");
        Assert(!guard.ShouldUpdateButtons(editor, true), "restore is idempotent once buttons are re-enabled");
    }
    public static void TestNewEditorSceneClearsPriorStrippedState() {
        EffectRemoverSaveGuardState guard = new();
        object editorA = new();
        object editorB = new();
        guard.OnDecodeStart();
        guard.OnLevelStripped(editorA);
        Assert(guard.ShouldUpdateButtons(editorA, false), "editor A buttons disabled");
        guard.OnEditorSceneLoaded(editorB);
        Assert(!guard.LevelStripped, "new editor instance drops prior stripped state");
        Assert(guard.CanSave(enhancedActive: false, allowSave: false, editorB), "new editor instance allows saving when disabled");
        Assert(!guard.ShouldUpdateButtons(editorB, true), "untouched new editor buttons are left alone");
    }
    public static void TestSameEditorLoadGameScenePreservesStrippedState() {
        EffectRemoverSaveGuardState guard = new();
        object editor = new();
        guard.OnDecodeStart();
        guard.OnLevelStripped(editor);
        guard.OnEditorSceneLoaded(editor);
        Assert(guard.LevelStripped, "same editor scene load keeps stripped state");
        Assert(!guard.CanSave(enhancedActive: false, allowSave: false, editor), "stripped level stays blocked on same editor");
    }
    public static void TestNonEditorStripDoesNotBlockFutureEmptyEditor() {
        EffectRemoverSaveGuardState guard = new();
        object editor = new();
        guard.OnDecodeStart();
        guard.OnLevelStripped(null);
        Assert(!guard.LevelStripped, "non-editor decode does not mark editor stripped");
        Assert(guard.CanSave(enhancedActive: false, allowSave: false, editor), "empty editor allows saving after non-editor play");
    }
    public static void TestSwitchToSimpleKeepsStrippedBlockedUntilCleanDecode() {
        EffectRemoverSaveGuardState guard = new();
        object editor = new();
        guard.OnDecodeStart();
        guard.OnLevelStripped(editor);
        guard.ShouldUpdateButtons(editor, false);
        Assert(!guard.CanSave(enhancedActive: false, allowSave: false, editor), "switching to Simple does not unblock already-stripped chart");
        guard.OnDecodeStart();
        Assert(guard.CanSave(enhancedActive: false, allowSave: false, editor), "reopening chart in Simple mode unblocks save");
        Assert(guard.ShouldUpdateButtons(editor, true), "reopening chart in Simple mode restores buttons");
    }
    public static void TestAllowSaveOverridesBlockAndRestoresButtons() {
        EffectRemoverSaveGuardState guard = new();
        object editor = new();
        guard.OnDecodeStart();
        guard.OnLevelStripped(editor);
        guard.ShouldUpdateButtons(editor, false);
        Assert(guard.CanSave(enhancedActive: true, allowSave: true, editor), "allowSave permits saving even while enhanced and stripped");
        Assert(guard.ShouldUpdateButtons(editor, true), "enabling allowSave restores buttons");
        Assert(!guard.CanSave(enhancedActive: true, allowSave: false, editor), "disabling allowSave blocks again");
        Assert(guard.ShouldUpdateButtons(editor, false), "disabling allowSave disables buttons again");
    }
    public static void TestNeverDisabledEditorLeavesButtonsUntouched() {
        EffectRemoverSaveGuardState guard = new();
        object editor = new();
        Assert(guard.CanSave(enhancedActive: false, allowSave: false, editor), "clean editor allows save");
        Assert(!guard.ShouldUpdateButtons(editor, true), "buttons are never overwritten if Quartz never disabled them");
    }
}
