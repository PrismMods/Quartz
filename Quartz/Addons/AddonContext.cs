using HarmonyLib;
using Quartz.Core;
using UnityEngine;
namespace Quartz.Addons;
public enum QuartzLoader {
    MelonLoader,
    UnityModManager,
}
public sealed class AddonContext {
    public static QuartzLoader Loader =>
#if QUARTZ_UMM
        QuartzLoader.UnityModManager;
#else
        QuartzLoader.MelonLoader;
#endif
    public static bool IsMelonLoader => Loader == QuartzLoader.MelonLoader;
    public static bool IsUnityModManager => Loader == QuartzLoader.UnityModManager;
    public string Id { get; }
    public string DataPath {
        get {
            string path = Path.Combine(MainCore.Paths.AddonsPath, Id);
            Directory.CreateDirectory(path);
            return path;
        }
    }
    private HarmonyLib.Harmony harmony;
    private readonly List<string> statIds = [];
    private readonly List<string> tagNames = [];
    private readonly List<string> keyViewerImages = [];
    private readonly List<GameObject> overlays = [];
    private readonly List<(string Label, Action Run)> actions = [];
    internal IReadOnlyList<(string Label, Action Run)> Actions => actions;
    private object settings;
    private object settingsData;
    private object settingsDefaults;
    private bool mergedTranslations;
    internal AddonContext(string id) => Id = id;
    public static bool IsAddonLoaded(string id) => AddonService.FindLoaded(id) != null;
    public static object GetAddonApi(string id) => AddonService.ApiOf(id);
    public static object CallAddon(string id, params object[] args)
        => AddonService.FindLoaded(id)?.OnCall(args ?? []);
    public void Msg(string message) => MainCore.Log.Msg($"[Addon:{Id}] {message}");
    public void Wrn(string message) => MainCore.Log.Wrn($"[Addon:{Id}] {message}");
    public void Err(string message) => MainCore.Log.Err($"[Addon:{Id}] {message}");
    public HarmonyLib.Harmony Harmony => harmony ??= new HarmonyLib.Harmony("quartz.addon." + Id);
    public void PatchAll(Type anyTypeInAddon) {
        Harmony.PatchAll(anyTypeInAddon.Assembly);
        OrderOwnPatchesAfterQuartz();
    }
    private static bool IsQuartzOwner(string owner) =>
        owner == Info.Name || owner.StartsWith("quartz.feature.", StringComparison.Ordinal);
    private void OrderOwnPatchesAfterQuartz() {
        foreach(System.Reflection.MethodBase original in Harmony.GetPatchedMethods().ToList()) {
            HarmonyLib.Patches info = HarmonyLib.Harmony.GetPatchInfo(original);
            if(info == null) continue;
            string[] quartzOwners = info.Owners.Where(IsQuartzOwner).ToArray();
            if(quartzOwners.Length == 0) continue;
            Reapply(original, info.Prefixes, quartzOwners, hm => Harmony.Patch(original, prefix: hm));
            Reapply(original, info.Postfixes, quartzOwners, hm => Harmony.Patch(original, postfix: hm));
            Reapply(original, info.Transpilers, quartzOwners, hm => Harmony.Patch(original, transpiler: hm));
            Reapply(original, info.Finalizers, quartzOwners, hm => Harmony.Patch(original, finalizer: hm));
        }
    }
    private void Reapply(System.Reflection.MethodBase original, IEnumerable<HarmonyLib.Patch> patches, string[] quartzOwners, Action<HarmonyMethod> apply) {
        foreach(HarmonyLib.Patch p in patches.Where(p => p.owner == Harmony.Id).ToList()) {
            string[] after = p.after ?? [];
            if(quartzOwners.All(o => after.Contains(o))) continue;
            try {
                Harmony.Unpatch(original, p.PatchMethod);
                apply(new HarmonyMethod(p.PatchMethod) {
                    priority = p.priority,
                    before = p.before,
                    after = after.Union(quartzOwners).ToArray(),
                });
            } catch(Exception e) {
                Err($"couldn't reorder patch {p.PatchMethod?.Name} on {original.Name}: {e.Message}");
            }
        }
    }
    public T GetSettings<T>() where T : class, new() {
        if(settings is AddonSettings<T> existing) return existing.Data;
        if(settings != null) throw new InvalidOperationException($"addon '{Id}' already loaded settings of type {settings.GetType()}");
        AddonSettings<T> file = new(Path.Combine(MainCore.Paths.RootPath, $"Addon.{Id}.json"));
        file.Load();
        settings = file;
        settingsData = file.Data;
        settingsDefaults = new T();
        return file.Data;
    }
    public void SaveSettings() {
        switch(settings) {
            case null: return;
            case IO.ISettingsHandle handle: handle.Save(); break;
        }
    }
    public void RegisterStat(string statId, string label, string category, Func<string> valueProvider) {
        bool reported = false;
        Quartz.Overlay.StatRegistry.Register(new Quartz.Overlay.StatSource {
            Id = statId,
            Label = label,
            Category = string.IsNullOrEmpty(category) ? "Addons" : category,
            Value = () => {
                try {
                    return valueProvider();
                } catch(Exception e) {
                    if(!reported) {
                        reported = true;
                        Err($"stat '{statId}' threw (line hidden): {e}");
                    }
                    return null;
                }
            },
        });
        statIds.Add(statId);
    }
    public void RegisterTag(string name, Func<string> valueProvider) {
        if(valueProvider == null) throw new ArgumentNullException(nameof(valueProvider));
        AddonTags.Register(name, () => {
            try {
                return valueProvider();
            } catch(Exception e) {
                Err($"tag '{name}' threw: {e.Message}");
                return "";
            }
        });
        tagNames.Add(name);
    }
    // A live picture for the key viewer: its editor's Add menu gets "Add <label>", and the element shows whatever
    // texture returns, followed every frame (null draws nothing). uv picks a part of the texture; negative sizes mirror it.
    public void RegisterKeyViewerImage(string name, string label, Func<Texture> texture, Func<Rect> uv = null) {
        if(texture == null) throw new ArgumentNullException(nameof(texture));
        string source = Quartz.Features.KeyViewer.KvLiveImages.SourceOf(Id, name);
        Quartz.Features.KeyViewer.KvLiveImages.Register(source, label, texture, uv);
        keyViewerImages.Add(source);
    }
    // True while the player arranges Quartz's overlays: an addon's overlay shows then, whatever its own rules say.
    public static bool Arranging => Quartz.UI.UICore.IsArranging;
    // An empty overlay the player can move, resize and turn like Quartz's own. The addon fills the returned rect, sets its
    // size and switches its GameObject on and off; Quartz keeps place up to date and removes the overlay with the addon.
    public RectTransform CreateOverlay(string name, string label, OverlayPlacement place) {
        if(place == null) throw new ArgumentNullException(nameof(place));
        RectTransform root = AddonOverlay.Create(Id + "." + name, label, place, SaveSettings, out GameObject canvas);
        overlays.Add(canvas);
        return root;
    }
    public void RegisterAction(string label, Action action) {
        if(action == null) throw new ArgumentNullException(nameof(action));
        actions.Add((label, () => {
            try {
                action();
            } catch(Exception e) {
                Err($"action '{label}' threw: {e}");
            }
        }));
    }
    public bool RegisterTranslations(string json) {
        mergedTranslations = true;
        return MainCore.Tr.Merge(json, "addon " + Id);
    }
    public bool RegisterTranslations(Type anyTypeInAddon, string resourceName) {
        try {
            using Stream stream = anyTypeInAddon.Assembly.GetManifestResourceStream(resourceName);
            if(stream == null) {
                Wrn($"translation resource '{resourceName}' not found");
                return false;
            }
            using StreamReader reader = new(stream);
            mergedTranslations = true;
            return MainCore.Tr.Merge(reader.ReadToEnd(), "addon " + Id + " " + resourceName);
        } catch(Exception e) {
            Err($"couldn't read translations '{resourceName}': {e.Message}");
            return false;
        }
    }
    public void RegisterSettingsTab(string title = null) {
        if(settingsData == null)
            throw new InvalidOperationException($"addon '{Id}' must call GetSettings<T>() before RegisterSettingsTab()");
        object data = settingsData;
        object defaults = settingsDefaults;
        RegisterTab(title ?? Id, ClassicForm(data, defaults));
        AddonSettingsTabs.Register(new AddonSettingsTabs.Tab(TabKey(title ?? Id), Id, data, defaults, SaveSettings, Wrn));
    }
    private string TabKey(string title) => "addon." + Id + "." + Quartz.Localization.LocaleKeys.FromText("", title);
    private string TopTabKey(string title) => "addon." + Id + ".top." + Quartz.Localization.LocaleKeys.FromText("", title);
    public void RegisterTab(string title, Action<Transform> build) {
        // A custom page under a settings tab's title replaces it: the new menu draws it as the custom page it is.
        AddonSettingsTabs.Remove(TabKey(title));
        Quartz.UI.Nav.NavRegistry.AddPage(new Quartz.UI.Nav.NavPage {
            Key = TabKey(title),
            CategoryKey = Quartz.UI.Nav.CorePages.AddonsCategoryKey,
            Order = 100 + tabCount++,
            Title = title,
            LocaleKey = Quartz.Localization.LocaleKeys.FromText("ADDON_", title),
            OwnerId = Id,
            OwnScroll = false,
            Build = build == null ? null : content => build(content),
        });
    }
    // The settings form in the classic menu; a build without that menu draws the tab in the new one only (AddonSettingsTabs).
    private Action<Transform> ClassicForm(object data, object defaults) =>
#if QUARTZ_CLASSIC_UI
        content => AddonSettingsUI.Build(content, this, data, defaults, SaveSettings);
#else
        null;
#endif
    public void BuildSettingsUI(Transform content) {
        if(settingsData == null)
            throw new InvalidOperationException($"addon '{Id}' must call GetSettings<T>() before BuildSettingsUI()");
#if QUARTZ_CLASSIC_UI
        AddonSettingsUI.Build(content, this, settingsData, settingsDefaults, SaveSettings);
#else
        Wrn("BuildSettingsUI draws into the classic menu, which this build of Quartz does not have; use RegisterSettingsTab");
#endif
    }
    public void RegisterTopLevelSettingsTab(string title = null, byte[] iconPng = null) {
        if(settingsData == null)
            throw new InvalidOperationException($"addon '{Id}' must call GetSettings<T>() before RegisterTopLevelSettingsTab()");
        object data = settingsData;
        object defaults = settingsDefaults;
        RegisterTopLevelTab(title ?? Id, ClassicForm(data, defaults), iconPng);
        AddonSettingsTabs.Register(new AddonSettingsTabs.Tab(TopTabKey(title ?? Id), Id, data, defaults, SaveSettings, Wrn));
    }
    public void RegisterTopLevelTab(string title, Action<Transform> build, byte[] iconPng = null) {
        string key = TopTabKey(title);
        AddonSettingsTabs.Remove(key);
        string iconKey = null;
        if(iconPng != null) {
            iconKey = key + ".icon";
            Quartz.Resource.SpriteRegistry.Register(iconKey, iconPng);
            spriteKeys.Add(iconKey);
        }
        Quartz.UI.Nav.NavRegistry.AddCategory(new Quartz.UI.Nav.NavCategory {
            Key = key,
            Title = title,
            LocaleKey = Quartz.Localization.LocaleKeys.FromText("ADDON_", title),
            Icon = Quartz.Resource.UISprite.Layer128,
            IconAsset = iconKey,
            Order = 75 + topCount++,
            OwnerId = Id,
            Visible = static () => !Info.KeyViewerOnly,
        });
        Quartz.UI.Nav.NavRegistry.AddPage(new Quartz.UI.Nav.NavPage {
            Key = key,
            CategoryKey = key,
            Order = 0,
            Title = title,
            LocaleKey = Quartz.Localization.LocaleKeys.FromText("ADDON_", title),
            OwnerId = Id,
            OwnScroll = false,
            Build = build == null ? null : content => build(content),
        });
    }
    private int tabCount;
    private int topCount;
    private readonly List<string> spriteKeys = [];
    internal void Cleanup() {
        try {
            Quartz.Compat.HarmonyCompat.UnpatchOwn(harmony);
        } catch(Exception e) {
            MainCore.Log.Err($"[Addon:{Id}] unpatch failed: {e}");
        }
        harmony = null;
        foreach(string statId in statIds) Quartz.Overlay.StatRegistry.Unregister(statId);
        statIds.Clear();
        foreach(string tagName in tagNames) AddonTags.Unregister(tagName);
        tagNames.Clear();
        foreach(string source in keyViewerImages) Quartz.Features.KeyViewer.KvLiveImages.Unregister(source);
        keyViewerImages.Clear();
        foreach(GameObject canvas in overlays) UnityEngine.Object.Destroy(canvas);
        overlays.Clear();
        actions.Clear();
        if(mergedTranslations) {
            MainCore.Tr.Forget("addon " + Id);
            mergedTranslations = false;
        }
        Quartz.UI.Nav.NavRegistry.RemoveOwner(Id);
        AddonSettingsTabs.RemoveAddon(Id);
        foreach(string spriteKey in spriteKeys) Quartz.Resource.SpriteRegistry.Unregister(spriteKey);
        spriteKeys.Clear();
        if(settings is IO.ISettingsHandle handle) {
            handle.Save();
            IO.SettingsRegistry.Unregister(handle);
        }
        settings = null;
        settingsData = null;
        settingsDefaults = null;
    }
}
