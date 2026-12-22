using Quartz.Core;
using Quartz.UI.Factory;
using Quartz.UI.Generator;
using UnityEngine;
namespace Quartz.Features.Optimizer;
public static class PageOptimizer {
    public static void Create(RectTransform parent) {
        RectTransform content = Quartz.UI.Factory.PageFactory.CreateScrollablePage(parent);
        Optimizer.EnsureConf();
        OptimizerSettings opt = Optimizer.Conf;
        OptimizerSettings optDef = new();
        var optimizerSec = GenerateUI.FlatSection(content.transform, "Optimizer");
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.SmoothGC,
            opt.SmoothGC,
            v => { opt.SmoothGC = v; Optimizer.Apply(); Optimizer.Save(); },
            "Smooth GC",
            "opt_smoothgc",
            "Holds off garbage collection while a level is playing and runs it when the run ends, so a GC pause can't land mid-run and nudge your timing. The heap grows during the run (a safety collect kicks in on very long levels). Best paired with Clean Heap On Load."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.LeakGuard,
            opt.LeakGuard,
            v => { opt.LeakGuard = v; Optimizer.Apply(); Optimizer.Save(); },
            "Fix Game Memory Leaks",
            "opt_leakguard",
            "Patches known memory leaks in the game itself: decoration render textures and materials that survive level unloads, frame-rate-effect screen buffers, workshop thumbnails, practice-mode waveforms, and internal caches that only ever grow. Reduces RAM creep during long sessions."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.CollectOnLevelLoad,
            opt.CollectOnLevelLoad,
            v => { opt.CollectOnLevelLoad = v; Optimizer.Apply(); Optimizer.Save(); },
            "Clean Heap On Load",
            "opt_collectonload",
            "Runs a garbage collection every time a scene loads, so each run starts from a clean heap. The load screen already hitches, so the collection is free here."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.BoostProcessPriority,
            opt.BoostProcessPriority,
            v => { opt.BoostProcessPriority = v; Optimizer.Apply(); Optimizer.Save(); },
            "Boost Process Priority",
            "opt_priority",
            "Asks the OS to give the game more consistent CPU time (Above Normal priority). Takes effect on Windows; ignored where the system doesn't allow it (usually macOS/Linux)."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.RunInBackground,
            opt.RunInBackground,
            v => { opt.RunInBackground = v; Optimizer.Apply(); Optimizer.Save(); },
            "Run In Background",
            "opt_runinbg",
            "Keeps the game running at full speed when its window loses focus, so a run or practice session doesn't stall when you alt-tab."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.LossyTextureCompression,
            opt.LossyTextureCompression,
            v => { opt.LossyTextureCompression = v; Optimizer.Save(); },
            "Lossy Texture Compression",
            "opt_lossytexture",
            "Compresses custom textures loaded from disk (DXT) to cut their memory use ~4-8x, with a small visual quality cost. Applies to textures loaded after it's turned on."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.ParallelDecorationLoading,
            opt.ParallelDecorationLoading,
            v => { opt.ParallelDecorationLoading = v; Optimizer.Apply(); Optimizer.Save(); },
            "Parallel Decoration Loading",
            "opt_paralleldeco",
            "Decodes a custom level's decoration images on worker threads, many at once, before the level loads, instead of one by one on the main thread while it loads. Cuts the load hitch on decoration-heavy levels. Any image it can't handle is loaded the normal way."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.ShowDecorationLoadProgress,
            opt.ShowDecorationLoadProgress,
            v => { opt.ShowDecorationLoadProgress = v; Optimizer.Save(); },
            "Show Decoration Load Progress",
            "opt_decoprogress",
            "Shows a progress bar at the bottom of the screen while Parallel Decoration Loading is decoding a level's images."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.FastBloom,
            opt.FastBloom,
            v => { opt.FastBloom = v; Optimizer.Apply(); Optimizer.Save(); },
            "Fast Bloom",
            "opt_fastbloom",
            "Forces ADOFAI's bloom post-process to use its cheaper low-quality render path while bloom is active. This targets real GPU work and can improve FPS on bloom-heavy levels, with softer/less precise bloom."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.SkipNoOpScreenFilters,
            opt.SkipNoOpScreenFilters,
            v => { opt.SkipNoOpScreenFilters = v; Optimizer.Apply(); Optimizer.Save(); },
            "Skip No-Op Screen Filters",
            "opt_skipnoopfilters",
            "Skips ADOFAI full-screen screen-tile/screen-scroll shader passes when their current values are visually identity, replacing the shader pass with a plain copy. This removes real render work without wrapping an existing game setting."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.CacheScreenScale,
            opt.CacheScreenScale,
            v => { opt.CacheScreenScale = v; Optimizer.Apply(); Optimizer.Save(); },
            "Skip Redundant Screen Rescales",
            "opt_cachescreenscale",
            "The game rescales its four full-screen flash quads every single frame from the camera's size and aspect, even when neither has changed. This skips that frame's work whenever both are identical to the last one, and lets the game run normally the moment either moves."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.SkipIdleParticles,
            opt.SkipIdleParticles,
            v => { opt.SkipIdleParticles = v; Optimizer.Apply(); Optimizer.Save(); },
            "Skip Idle Particle Updates",
            "opt_skipidleparticles",
            "Each particle decoration writes its shape scale and simulation speed into Unity every frame, whether or not they changed. This skips those writes while the values and the song pitch are unchanged. Paused during editing and re-armed whenever a particle event reloads, so nothing goes stale."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.SkipIdleDecoShaders,
            opt.SkipIdleDecoShaders,
            v => { opt.SkipIdleDecoShaders = v; Optimizer.Apply(); Optimizer.Save(); },
            "Skip Idle Decoration Shader Updates",
            "opt_skipidledecoshaders",
            "Every image decoration rewrites its material color, opacity, tile scale, mesh scale, and texture every frame even when nothing changed or it is hidden. This skips those redundant Unity writes while no filter or alpha mask is active and all values stay the same."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.SkipIdleDecoTransforms,
            opt.SkipIdleDecoTransforms,
            v => { opt.SkipIdleDecoTransforms = v; Optimizer.Apply(); Optimizer.Save(); },
            "Skip Idle Decoration Transform Updates",
            "opt_skipidledecotransforms",
            "Every visible decoration rewrites its position, parallax, rotation, and scale into Unity every frame (and floor object decorations rebuild their polygon collider) even when nothing moved. This skips those writes while inputs and relevant camera state stay unchanged."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.SkipIdleHoldRenderers,
            opt.SkipIdleHoldRenderers,
            v => { opt.SkipIdleHoldRenderers = v; Optimizer.Apply(); Optimizer.Save(); },
            "Skip Idle Hold Updates",
            "opt_skipidleholds",
            "Every hold tile in the level redraws its mesh bounds and rewrites about ten shader values every frame, even far off screen and long after it was played. This skips that work while the hold's tiles, colors, opacity, and progress stay the same, and runs it normally the moment any of them change. Off by default."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.SkipEmptyTrackSequences,
            opt.SkipEmptyTrackSequences,
            v => { opt.SkipEmptyTrackSequences = v; Optimizer.Apply(); Optimizer.Save(); },
            "Skip Empty Track Tweens",
            "opt_skipemptytracktweens",
            "Tiles with the Volume track color and no pulse start a new, empty tween every frame that does nothing and is thrown away. This stops creating it. The tiles look exactly the same, with less CPU and garbage on levels that use Volume coloring."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.IdlePauseCamera,
            opt.IdlePauseCamera,
            v => { opt.IdlePauseCamera = v; Optimizer.Apply(); Optimizer.Save(); },
            "Stop Idle Pause Camera",
            "opt_idlepausecamera",
            "The first time you pause, the game turns on a camera that draws the pause-menu planets into a full-screen texture, and it never turns it off again, so it keeps rendering every frame of every run after that. This switches that camera off while the pause menu is closed and back on the moment it opens. The pause menu looks the same."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.CullTransparentTiles,
            opt.CullTransparentTiles,
            v => { opt.CullTransparentTiles = v; Optimizer.Apply(); Optimizer.Save(); },
            "Skip Drawing Invisible Tiles",
            "opt_culltransparenttiles",
            "Tiles faded to fully transparent (opacity 0, common on charts that hide the track) are still drawn by the game: each one is its own draw call and blends over the whole tile area, adding nothing to the image. This skips drawing a tile while the value its shader actually uses is exactly 0, and brings it back the moment its opacity changes, before that frame is drawn. Should look identical; off by default until it has been checked in-game."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.LowLatencyFrameQueue,
            opt.LowLatencyFrameQueue,
            v => { opt.LowLatencyFrameQueue = v; Optimizer.Apply(); Optimizer.Save(); },
            "Low-Latency Frame Queue",
            "opt_lowlatencyqueue",
            "Lets the CPU prepare at most one frame ahead of the GPU instead of the default two or more. What you see on screen lags your key presses less, which some players feel in hit timing, but when the GPU is the bottleneck your FPS can drop. This changes display latency only, not the game's timing or judgement, and does not change how anything looks. Some graphics APIs ignore it. Off by default."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.PauseOffscreenParticles,
            opt.PauseOffscreenParticles,
            v => { opt.PauseOffscreenParticles = v; Optimizer.Apply(); Optimizer.Save(); },
            "Pause Off-Screen Particles",
            "opt_pauseoffscreenparticles",
            "Forces particle decorations to stop simulating on the CPU while they are off camera, instead of the game's default of deciding per system. Saves real CPU on particle-heavy levels, but a system that scrolls back into view resumes where it paused rather than catching up, so its timing can differ. Off by default."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.CacheFloorMeshKeys,
            opt.CacheFloorMeshKeys,
            v => { opt.CacheFloorMeshKeys = v; Optimizer.Apply(); Optimizer.Save(); },
            "Cache Floor Mesh Keys",
            "opt_cachefloormeshkeys",
            "Replaces per-tile string formatting in floor mesh lookups with a zero-allocation key cache. Cuts GC pressure and speeds up level loads and editor path rebuilds on large charts."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.IndexDecorationLookup,
            opt.IndexDecorationLookup,
            v => { opt.IndexDecorationLookup = v; Optimizer.Apply(); Optimizer.Save(); },
            "Index Decoration Lookups",
            "opt_indexdecolookup",
            "Replaces linear decoration list scans in GetDecoration and GetDecorationIndex with an O(1) self-validating index, and skips empty editor border passes. Speeds up editor selection, reordering, and decoration lists on decoration-heavy charts."
        );
        GenerateUI.ToggleTip(
            optimizerSec.Body,
            optDef.RenderAllHitSounds,
            opt.RenderAllHitSounds,
            v => { opt.RenderAllHitSounds = v; Optimizer.Apply(); Optimizer.Save(); },
            "Render All Hit Sounds",
            "opt_renderhitsounds",
            "At very high note density (Hz / high-KPS charts) the game can't fire every hit-sound voice, so overlapping hits get dropped. This mixes all of a level's scheduled hit sounds into a continuous rendered audio track and plays that instead, so none are lost. It replaces the game's own hit sounds while active and costs a little CPU and memory during play. Off by default."
        );
    }
}
