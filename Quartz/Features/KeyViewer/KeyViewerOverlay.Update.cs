using Quartz.Core;
using Quartz.Game.Stats;
using Quartz.Resource;
using Quartz.UI;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Quartz.Features.Overlay;
namespace Quartz.Features.KeyViewer;
public static partial class KeyViewerOverlay {
    private sealed class Updater : MonoBehaviour {
        private static bool CanRebuild => !GameStats.InGame || Quartz.UI.UICore.IsOpen;
        private bool focusKnown;
        private bool hasFocus = true;
        private void Awake() {
            hasFocus = Application.isFocused;
            focusKnown = true;
        }
        private void OnApplicationFocus(bool focus) {
            hasFocus = focus;
            focusKnown = true;
        }
        private void LateUpdate() {
            if(cssDownloadArrived && CanRebuild) {
                cssDownloadArrived = false;
                if(Conf != null) {
                    Rebuild();
                    return;
                }
            }
            float now = 0f;
            bool hasNow = false;
            if(layoutRebuildPending) {
                now = KvClock.Now;
                hasNow = true;
                if(now >= layoutRebuildAt && CanRebuild) {
                    layoutRebuildPending = false;
                    if(Conf != null) {
                        Rebuild();
                        return;
                    }
                }
            }
            if(replaying) {
                RefreshReplay();
                return;
            }
            if(cssFx.Count > 0 && lastShow && root != null) {
                if(!hasNow) { now = KvClock.Now; hasNow = true; }
                CssTick(now);
            }
            if(counterBounces.Count > 0) {
                if(!hasNow) now = KvClock.Now;
                TickCounterBounces(now);
            }
        }
        internal static void TickCounterBounces(float now) {
            for(int i = counterBounces.Count - 1; i >= 0; i--) {
                Box box = counterBounces[i];
                DmNoteSpec spec = box.Dm;
                RectTransform rt = box.ValueRect;
                if(rt == null || spec == null) {
                    RemoveBounce(i);
                    continue;
                }
                float t = (now - box.BounceStart) * 1000f / spec.CounterAnimDurationMs;
                if(t >= 1f) {
                    rt.localScale = Vector3.one;
                    if(box.BounceHasPivotOffset) rt.anchoredPosition = box.BounceBasePos;
                    RemoveBounce(i);
                    continue;
                }
                if(t < 0f) t = 0f;
                float eased = CubicBezierEase(spec.CounterAnimBezier, t);
                float scale = 1f + (spec.CounterAnimScale - 1f) * (1f - eased);
                rt.localScale = new Vector3(scale, scale, 1f);
                if(box.BounceHasPivotOffset)
                    rt.anchoredPosition = box.BounceBasePos - box.BouncePivotOffset * (scale - 1f);
            }
        }
        private static void RemoveBounce(int index) {
            counterBounces[index].Bouncing = false;
            int last = counterBounces.Count - 1;
            if(index != last) counterBounces[index] = counterBounces[last];
            counterBounces.RemoveAt(last);
        }
        private static float CubicBezierEase(Vector4 b, float t) {
            if(t <= 0f) return 0f;
            if(t >= 1f) return 1f;
            float s = t;
            for(int i = 0; i < 6; i++) {
                float x = Bez(b.x, b.z, s) - t;
                if(Mathf.Abs(x) < 0.0005f) break;
                float dx = BezDeriv(b.x, b.z, s);
                if(Mathf.Abs(dx) < 0.0001f) break;
                s = Mathf.Clamp01(s - x / dx);
            }
            return Bez(b.y, b.w, s);
        }
        private static float Bez(float p1, float p2, float s) {
            float inv = 1f - s;
            return 3f * inv * inv * s * p1 + 3f * inv * s * s * p2 + s * s * s;
        }
        private static float BezDeriv(float p1, float p2, float s) {
            float inv = 1f - s;
            return 3f * inv * inv * p1 + 6f * inv * s * (p2 - p1) + 3f * s * s * (1f - p2);
        }
        private void Update() {
            if(root == null) return;
            float now = KvClock.Now;
            bool inGame = GameStats.InGame;
            if(gameStateKnown && wasInGame && !inGame) FlushCounts();
            wasInGame = inGame;
            gameStateKnown = true;
            bool isReorganizing = UICore.IsReorganizing;
            bool show = OverlaySwitch.Enabled && Conf.Enabled && (Conf.ShowOutsideGame || inGame) || isReorganizing;
            bool focused = focusKnown ? hasFocus : Application.isFocused;
            bool independent = !replaying && Conf.Enabled && Conf.IndependentInput;
            KvInputQueue.SetWanted(independent);
            KvInputQueue.SetFocused(focused);
            KvInputQueue.Pump(now, independent);
            bool showFoot = show && footBuilt;
            bool showDrag = isReorganizing;
            bool showFootDrag = isReorganizing && footBuilt;
            if(!visStateValid || isReorganizing != lastReorganizing) {
                if(raycaster != null && raycaster.enabled != isReorganizing) raycaster.enabled = isReorganizing;
                if(dragObj != null && dragObj.activeSelf != showDrag) {
                    if(showDrag) {
                        Canvas.ForceUpdateCanvases();
                        RefreshDragBounds();
                    }
                    dragObj.SetActive(showDrag);
                }
                lastReorganizing = isReorganizing;
            }
            if(!visStateValid || show != lastShow) {
                if(rootObj != null && rootObj.activeSelf != show) rootObj.SetActive(show);
                lastShow = show;
            }
            if(!visStateValid || showFoot != lastShowFoot) {
                if(footRootObj != null && footRootObj.activeSelf != showFoot) footRootObj.SetActive(showFoot);
                lastShowFoot = showFoot;
            }
            if(!visStateValid || showFootDrag != lastShowFootDrag) {
                if(footDragObj != null && footDragObj.activeSelf != showFootDrag) footDragObj.SetActive(showFootDrag);
                lastShowFootDrag = showFootDrag;
            }
            visStateValid = true;
            UpdateTabubVisibility(show, isReorganizing);
            // A replay's keys need no focus, and count even while the viewer is hidden.
            if(!replaying && (!show || !focused)) {
                MarkInputInactive(now, clearTransientStats: !show);
                TryFlushCounts(now, inGame);
                return;
            }
            if(isReorganizing) {
                Vector2 stored = OverlayCalibration.Unscale(root.anchoredPosition);
                Conf.DmOffsetX = stored.x;
                Conf.DmOffsetY = stored.y;
                if(footRoot != null) {
                    Vector2 handDelta = root.anchoredPosition - handAnchoredPrev;
                    if(handDelta != Vector2.zero) footRoot.anchoredPosition += handDelta;
                    Vector2 storedFoot = OverlayCalibration.Unscale(footRoot.anchoredPosition);
                    Conf.DmFootOffsetX = storedFoot.x - stored.x;
                    Conf.DmFootOffsetY = storedFoot.y - stored.y;
                }
                handAnchoredPrev = root.anchoredPosition;
            }
            // LateUpdate draws a replay, once this frame's clock and keys are in.
            if(replaying) return;
            EnsureInputPrimed(now);
            UpdateDmNote(now);
            TryFlushCounts(now, inGame);
        }
    }
}
