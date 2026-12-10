using Quartz.Features;
using static Asserts;
static class FeatureToggleTests {
    public static void TestLegacyJsonWithoutActiveTreatsLoadedFeaturesAsActive() {
        FeatureState state = FeatureState.Parse("""{"features":{"restriction":false,"chatterblocker":true},"categories":{}}""");
        Assert(state.IsEnabled("chatterblocker"), "a feature switched on in Features is enabled");
        Assert(state.IsActive("chatterblocker"), "an enabled feature with no active override starts active");
        Assert(state.IsEnabled("keyviewer") && state.IsActive("keyviewer"), "a default-on feature starts enabled and active");
        Assert(!state.IsEnabled("restriction") && !state.IsActive("restriction"), "a feature switched off in Features is neither enabled nor active");
        Assert(!state.IsEnabled("uihider") && !state.IsActive("uihider"), "a default-off feature starts neither enabled nor active");
    }
    public static void TestInTabOffKeepsFeatureEnabledAndRoundTrips() {
        FeatureState state = new();
        Assert(state.SetActive("chatterblocker", false), "pausing an enabled feature succeeds");
        Assert(state.IsEnabled("chatterblocker"), "turning a feature off inside its tab keeps its tab visible");
        Assert(!state.IsActive("chatterblocker"), "turning a feature off inside its tab deactivates it");
        FeatureState reloaded = FeatureState.Parse(state.ToJson());
        Assert(reloaded.IsEnabled("chatterblocker"), "tab visibility survives serialization");
        Assert(!reloaded.IsActive("chatterblocker"), "in-tab off state survives serialization");
        Assert(reloaded.SetActive("chatterblocker", true), "turning a paused feature back on succeeds");
        Assert(reloaded.IsActive("chatterblocker"), "turning it back on activates it again");
        Assert(!reloaded.Active.ContainsKey("chatterblocker"), "active override clears once turned back on");
    }
    public static void TestFeaturesTabSwitchClearsPausedState() {
        FeatureState state = new();
        state.SetActive("chatterblocker", false);
        state.SetEnabled("chatterblocker", false);
        Assert(!state.IsEnabled("chatterblocker") && !state.IsActive("chatterblocker"),
            "switching off in Features hides and deactivates the feature");
        Assert(!state.Active.ContainsKey("chatterblocker"), "hiding a feature clears its paused override");
        state.SetEnabled("chatterblocker", true);
        Assert(state.IsEnabled("chatterblocker") && state.IsActive("chatterblocker"),
            "switching a hidden feature back on in Features shows its tab and activates it");
        FeatureState handEdited = FeatureState.Parse("""{"features":{"chatterblocker":false},"active":{"chatterblocker":false}}""");
        Assert(!handEdited.IsActive("chatterblocker"), "a hidden feature is never active");
        handEdited.SetEnabled("chatterblocker", true);
        Assert(handEdited.IsEnabled("chatterblocker") && handEdited.IsActive("chatterblocker"),
            "enabling from Features clears even a pre-existing false active entry");
    }
    public static void TestSetActiveRejectsHiddenFeaturesAndIgnoresBadJson() {
        FeatureState state = FeatureState.Parse("""{"features":{"restriction":false},"active":{"chatterblocker":"no","keylimiter":false}}""");
        Assert(state.IsActive("chatterblocker"), "a non-boolean active entry is ignored");
        Assert(!state.IsActive("keylimiter") && state.IsEnabled("keylimiter"), "a valid boolean active entry is kept");
        Assert(!state.SetActive("restriction", true), "activating a hidden feature is a no-op");
        Assert(!state.SetActive("restriction", false), "pausing a hidden feature is a no-op");
        Assert(!state.Active.ContainsKey("restriction"), "rejected SetActive leaves no stale entry");
    }
    public static void TestFreshInstallStartsOptInFeaturesOffAndKeepsCoreOn() {
        FeatureState fresh = FeatureState.Parse(FeatureState.CreateFresh().ToJson());
        foreach(string id in new[] {
            "restriction", "deathlimit", "keylimiter", "chatterblocker", "countdown",
            "effectremover", "hidejudgements", "planetcolors", "ottoicon", "visualtweaks",
            "calibration", "mainmenu", "uihider", "practice", "autodeafen", "tilearc",
        }) {
            Assert(!fresh.IsEnabled(id) && !fresh.IsActive(id), $"fresh install starts '{id}' off");
        }
        foreach(string id in new[] {
            "overlay", "keyviewer", "panels", "combo", "progressbar", "songtitle",
            "judgement", "tweaks", "optimizer", "specialdays", "editor", "tuf",
        }) {
            Assert(fresh.IsEnabled(id) && fresh.IsActive(id), $"fresh install keeps core feature '{id}' on");
        }
    }
}
