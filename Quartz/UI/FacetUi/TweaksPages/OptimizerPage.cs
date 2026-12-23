#if !IL2CPP
using Facet;
using Quartz.Features.Optimizer;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi.TweaksPages;
/// <summary>Tweaks ▸ Optimizer in the new menu, row for row as PageOptimizer: every switch applies then saves, except lossy
/// texture compression and the decoration load progress, which only save (read as textures and levels load).</summary>
internal static class OptimizerPage {
    private static OptimizerSettings C => Optimizer.Conf;
    private static readonly OptimizerSettings Def = new();

    internal static void Build(VisualElement p) {
        Optimizer.EnsureConf();
        ShellPage.Feature(p, "optimizer", "SECTION_OPTIMIZER", "OPTIMIZER_DESC", null, Cards);
    }

    private static void Cards(VisualElement p) {
        VisualElement memory = Controls.Card(p, "HEADING_OPT_MEMORY");
        Row(memory, "OPT_SMOOTHGC", () => C.SmoothGC, v => C.SmoothGC = v, Def.SmoothGC);
        Row(memory, "OPT_LEAKGUARD", () => C.LeakGuard, v => C.LeakGuard = v, Def.LeakGuard);
        Row(memory, "OPT_COLLECTONLOAD", () => C.CollectOnLevelLoad, v => C.CollectOnLevelLoad = v, Def.CollectOnLevelLoad);
        Row(memory, "OPT_LOSSYTEXTURE", () => C.LossyTextureCompression, v => C.LossyTextureCompression = v, Def.LossyTextureCompression, false);

        VisualElement loading = Controls.Card(p, "HEADING_OPT_LOADING");
        Row(loading, "OPT_PARALLELDECO", () => C.ParallelDecorationLoading, v => C.ParallelDecorationLoading = v, Def.ParallelDecorationLoading);
        // Only the parallel preload can show progress: the game's own load runs in one frame, which draws nothing until it ends.
        Row(loading, "OPT_DECOPROGRESS", () => C.ShowDecorationLoadProgress, v => C.ShowDecorationLoadProgress = v, Def.ShowDecorationLoadProgress, false,
            () => C.ParallelDecorationLoading);
        Row(loading, "OPT_CACHEFLOORMESHKEYS", () => C.CacheFloorMeshKeys, v => C.CacheFloorMeshKeys = v, Def.CacheFloorMeshKeys);

        VisualElement drawing = Controls.Card(p, "HEADING_OPT_RENDERING");
        Row(drawing, "OPT_FASTBLOOM", () => C.FastBloom, v => C.FastBloom = v, Def.FastBloom);
        Row(drawing, "OPT_SKIPNOOPFILTERS", () => C.SkipNoOpScreenFilters, v => C.SkipNoOpScreenFilters = v, Def.SkipNoOpScreenFilters);
        Row(drawing, "OPT_CACHESCREENSCALE", () => C.CacheScreenScale, v => C.CacheScreenScale = v, Def.CacheScreenScale);
        Row(drawing, "OPT_SKIPIDLEPARTICLES", () => C.SkipIdleParticles, v => C.SkipIdleParticles = v, Def.SkipIdleParticles);
        Row(drawing, "OPT_PAUSEOFFSCREENPARTICLES", () => C.PauseOffscreenParticles, v => C.PauseOffscreenParticles = v, Def.PauseOffscreenParticles);
        Row(drawing, "OPT_SKIPIDLEDECOSHADERS", () => C.SkipIdleDecoShaders, v => C.SkipIdleDecoShaders = v, Def.SkipIdleDecoShaders);
        Row(drawing, "OPT_SKIPIDLEDECOTRANSFORMS", () => C.SkipIdleDecoTransforms, v => C.SkipIdleDecoTransforms = v, Def.SkipIdleDecoTransforms);
        Row(drawing, "OPT_SKIPIDLEHOLDS", () => C.SkipIdleHoldRenderers, v => C.SkipIdleHoldRenderers = v, Def.SkipIdleHoldRenderers);
        Row(drawing, "OPT_SKIPEMPTYTRACKTWEENS", () => C.SkipEmptyTrackSequences, v => C.SkipEmptyTrackSequences = v, Def.SkipEmptyTrackSequences);
        Row(drawing, "OPT_IDLEPAUSECAMERA", () => C.IdlePauseCamera, v => C.IdlePauseCamera = v, Def.IdlePauseCamera);
        Row(drawing, "OPT_CULLTRANSPARENTTILES", () => C.CullTransparentTiles, v => C.CullTransparentTiles = v, Def.CullTransparentTiles);

        VisualElement misc = Controls.Card(p, "HEADING_MISC");
        Row(misc, "OPT_PRIORITY", () => C.BoostProcessPriority, v => C.BoostProcessPriority = v, Def.BoostProcessPriority);
        Row(misc, "OPT_RUNINBG", () => C.RunInBackground, v => C.RunInBackground = v, Def.RunInBackground);
        Row(misc, "OPT_LOWLATENCYQUEUE", () => C.LowLatencyFrameQueue, v => C.LowLatencyFrameQueue = v, Def.LowLatencyFrameQueue);
        Row(misc, "OPT_INDEXDECOLOOKUP", () => C.IndexDecorationLookup, v => C.IndexDecorationLookup = v, Def.IndexDecorationLookup);
        Row(misc, "OPT_RENDERHITSOUNDS", () => C.RenderAllHitSounds, v => C.RenderAllHitSounds = v, Def.RenderAllHitSounds);
    }

    // The classic id is the key in lower case; the tooltip is DESC_<key>. These names are terms of the trade, so each row also
    // carries its description behind an icon: there to see, and to reach from the keyboard.
    private static void Row(VisualElement card, string key, Func<bool> get, Action<bool> set, bool def, bool apply = true,
        Func<bool> visible = null) =>
        ShellRows.Describe(ShellRows.Toggle(card, key, key.ToLowerInvariant(), Bind.To(get, set), apply ? Optimizer.Apply : null, Optimizer.Save, o => {
            o.Default = def;
            o.Tooltip = "DESC_" + key;
            if(visible != null) o.VisibleWhen = visible;
        }).Root, "DESC_" + key);
}
#endif
