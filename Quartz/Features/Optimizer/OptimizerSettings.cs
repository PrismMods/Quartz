using Newtonsoft.Json.Linq;
using Quartz.IO;
using Quartz.IO.Interface;
namespace Quartz.Features.Optimizer;
public sealed class OptimizerSettings : ISettingsFile {
    public bool SmoothGC = true;
    public bool LeakGuard = true;
    public bool CollectOnLevelLoad = true;
    public bool BoostProcessPriority = true;
    public bool RunInBackground = true;
    public bool LossyTextureCompression = true;
    public bool FastBloom = true;
    public bool SkipNoOpScreenFilters = true;
    public bool LightTextShadows = true;
    public float ShadowUnderlayOffsetScale = 6f;
    public bool RenderAllHitSounds = true;
    public bool CacheScreenScale = true;
    public bool SkipIdleParticles = true;
    public bool PauseOffscreenParticles = false;
    public bool ParallelDecorationLoading = true;
    public bool ShowDecorationLoadProgress = true;
    public bool CacheFloorMeshKeys = true;
    public bool IndexDecorationLookup = true;
    public bool SkipIdleDecoShaders = false;
    public bool SkipIdleDecoTransforms = false;
    public bool SkipIdleHoldRenderers = false;
    public bool SkipEmptyTrackSequences = true;
    public bool IdlePauseCamera = true;
    public bool CullTransparentTiles = false;
    public bool LowLatencyFrameQueue = false;
    public JToken Serialize() => new JObject {
        [nameof(SmoothGC)] = SmoothGC,
        [nameof(LeakGuard)] = LeakGuard,
        [nameof(CollectOnLevelLoad)] = CollectOnLevelLoad,
        [nameof(BoostProcessPriority)] = BoostProcessPriority,
        [nameof(RunInBackground)] = RunInBackground,
        [nameof(LossyTextureCompression)] = LossyTextureCompression,
        [nameof(FastBloom)] = FastBloom,
        [nameof(SkipNoOpScreenFilters)] = SkipNoOpScreenFilters,
        [nameof(LightTextShadows)] = LightTextShadows,
        [nameof(ShadowUnderlayOffsetScale)] = ShadowUnderlayOffsetScale,
        [nameof(RenderAllHitSounds)] = RenderAllHitSounds,
        [nameof(CacheScreenScale)] = CacheScreenScale,
        [nameof(SkipIdleParticles)] = SkipIdleParticles,
        [nameof(PauseOffscreenParticles)] = PauseOffscreenParticles,
        [nameof(ParallelDecorationLoading)] = ParallelDecorationLoading,
        [nameof(ShowDecorationLoadProgress)] = ShowDecorationLoadProgress,
        [nameof(CacheFloorMeshKeys)] = CacheFloorMeshKeys,
        [nameof(IndexDecorationLookup)] = IndexDecorationLookup,
        [nameof(SkipIdleDecoShaders)] = SkipIdleDecoShaders,
        [nameof(SkipIdleDecoTransforms)] = SkipIdleDecoTransforms,
        [nameof(SkipIdleHoldRenderers)] = SkipIdleHoldRenderers,
        [nameof(SkipEmptyTrackSequences)] = SkipEmptyTrackSequences,
        [nameof(IdlePauseCamera)] = IdlePauseCamera,
        [nameof(CullTransparentTiles)] = CullTransparentTiles,
        [nameof(LowLatencyFrameQueue)] = LowLatencyFrameQueue,
    };
    public void Deserialize(JToken token) {
        SmoothGC = IOUtils.Read(token, nameof(SmoothGC), SmoothGC);
        LeakGuard = IOUtils.Read(token, nameof(LeakGuard), LeakGuard);
        CollectOnLevelLoad = IOUtils.Read(token, nameof(CollectOnLevelLoad), CollectOnLevelLoad);
        BoostProcessPriority = IOUtils.Read(token, nameof(BoostProcessPriority), BoostProcessPriority);
        RunInBackground = IOUtils.Read(token, nameof(RunInBackground), RunInBackground);
        LossyTextureCompression = IOUtils.Read(token, nameof(LossyTextureCompression), LossyTextureCompression);
        FastBloom = IOUtils.Read(token, nameof(FastBloom), FastBloom);
        SkipNoOpScreenFilters = IOUtils.Read(token, nameof(SkipNoOpScreenFilters), SkipNoOpScreenFilters);
        LightTextShadows = IOUtils.Read(token, nameof(LightTextShadows), LightTextShadows);
        ShadowUnderlayOffsetScale = IOUtils.Read(token, nameof(ShadowUnderlayOffsetScale), ShadowUnderlayOffsetScale);
        RenderAllHitSounds = IOUtils.Read(token, nameof(RenderAllHitSounds), RenderAllHitSounds);
        CacheScreenScale = IOUtils.Read(token, nameof(CacheScreenScale), CacheScreenScale);
        SkipIdleParticles = IOUtils.Read(token, nameof(SkipIdleParticles), SkipIdleParticles);
        PauseOffscreenParticles = IOUtils.Read(token, nameof(PauseOffscreenParticles), PauseOffscreenParticles);
        ParallelDecorationLoading = IOUtils.Read(token, nameof(ParallelDecorationLoading), ParallelDecorationLoading);
        ShowDecorationLoadProgress = IOUtils.Read(token, nameof(ShowDecorationLoadProgress), ShowDecorationLoadProgress);
        CacheFloorMeshKeys = IOUtils.Read(token, nameof(CacheFloorMeshKeys), CacheFloorMeshKeys);
        IndexDecorationLookup = IOUtils.Read(token, nameof(IndexDecorationLookup), IndexDecorationLookup);
        SkipIdleDecoShaders = IOUtils.Read(token, nameof(SkipIdleDecoShaders), SkipIdleDecoShaders);
        SkipIdleDecoTransforms = IOUtils.Read(token, nameof(SkipIdleDecoTransforms), SkipIdleDecoTransforms);
        SkipIdleHoldRenderers = IOUtils.Read(token, nameof(SkipIdleHoldRenderers), SkipIdleHoldRenderers);
        SkipEmptyTrackSequences = IOUtils.Read(token, nameof(SkipEmptyTrackSequences), SkipEmptyTrackSequences);
        IdlePauseCamera = IOUtils.Read(token, nameof(IdlePauseCamera), IdlePauseCamera);
        CullTransparentTiles = IOUtils.Read(token, nameof(CullTransparentTiles), CullTransparentTiles);
        LowLatencyFrameQueue = IOUtils.Read(token, nameof(LowLatencyFrameQueue), LowLatencyFrameQueue);
    }
}
