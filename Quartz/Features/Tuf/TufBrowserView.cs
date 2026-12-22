using System.Text;
using Quartz.Core;
using Quartz.Localization;
using Quartz.Resource;
using Quartz.Tween;
using Quartz.UI.Generator;
using Quartz.UI.Utility;
using GTweens.Builders;
using GTweens.Easings;
using GTweens.Tweens;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Quartz.Compat.Game;
namespace Quartz.Features.Tuf;
internal sealed partial class TufBrowserView : MonoBehaviour {
    private TufService service;
    private RectTransform content;
    private UIScrollController scroll;
    private TMP_InputField search;
    private readonly List<(TufSort Sort, Image Image)> sortChips = [];
    private readonly List<(string Name, Image Image)> difficultyChips = [];
    private Image directionChip;
    private TMP_Text directionLabel;
    private TufDifficultyRangeBar difficultyRange;
    private TufDifficultyRangeBar quantumRange;
    private RectTransform quantumRow;
    private RectTransform viewport;
    private RectTransform specialChecks;
    private CanvasGroup specialChecksCg;
    private RectTransform specialArrowRect;
    private Image specialArrow;
    private GTween specialArrowSeq;
    private GTween filterLayoutSeq;
    private VirtualList list;
    private bool specialExpanded;
    private bool lastQuantumOn;
    private float quantumLayout;
    private float specialChecksScale = 0.82f;
    private const float MetaGap = 12f;
    private const float GridMinWidth = 268f;
    private const float GridGap = 8f;
    private const float GridCardHeight = 176f;
    private readonly Dictionary<int, TMP_Text> cardLabels = [];
    private TufPreviewGroup previews;
    private Image installedChip;
    private TMP_Text installedLabel;
    private Image gridChip;
    private Image updatesChip;
    private TMP_Text updatesLabel;
    private int gridColumns = 2;
    private bool built;
    private bool pendingRebuild;
    private readonly StringBuilder sigBuilder = new(96);
    private readonly StringBuilder gridSigBuilder = new(256);
    // One refill per frame, however many changes land in it; none while the page is hidden.
    private void OnChanged() => pendingRebuild = true;
    private void OnProgressChanged(TufLevel level) {
        if(!built || pendingRebuild || level == null) return;
        if(!cardLabels.TryGetValue(level.Id, out TMP_Text label) || label == null) return;
        string text = ActionLabel(level);
        if(label.text != text) label.text = text;
    }
    public void Build(RectTransform parent) {
        service = TufService.Instance;
        if(service == null) return;
        RectTransform pad = Rect("TUF Browser", parent, Vector2.zero, Vector2.one, new(18f, 18f), new(-18f, -18f));
        BuildHeader(pad);
        viewport = Rect("Level Viewport", pad, Vector2.zero, Vector2.one, Vector2.zero, new(0f, -266f));
        viewport.gameObject.AddComponent<EmptyGraphic>().raycastTarget = true;
        viewport.gameObject.AddComponent<RectMask2D>();
        lastQuantumOn = service.QuantumEnabled;
        quantumLayout = lastQuantumOn ? 1f : 0f;
        ApplyFilterLayout();
        content = Rect("Level Cards", viewport, new(0f, 1f), new(1f, 1f), Vector2.zero, Vector2.zero);
        content.pivot = new(0.5f, 1f);
        list = VirtualList.Attach(content, viewport, 8f);
        scroll = pad.gameObject.AddComponent<UIScrollController>();
        scroll.SetContent(content, viewport);
        scroll.gutter = -pad.offsetMax.x;
        built = true;
        previews = new TufPreviewGroup();
        service.Changed += OnChanged;
        service.ProgressChanged += OnProgressChanged;
        service.EnsureLoaded();
        Rebuild();
    }
    private void Update() {
        if(!built || service == null || content == null || viewport == null) return;
        previews?.Tick();
        if(pendingRebuild) Rebuild();
        if(service.GridView) {
            int columns = ComputeColumns();
            if(columns != gridColumns) {
                gridColumns = columns;
                Rebuild();
            }
        }
        if(!service.HasMore || service.LoadingMore || service.State != TufListState.Ready) return;
        float max = content.rect.height - viewport.rect.height;
        if(max <= 0f || content.anchoredPosition.y >= max - 400f) service.LoadMore();
    }
    private void OnDestroy() {
        if(service != null) {
            service.Changed -= OnChanged;
            service.ProgressChanged -= OnProgressChanged;
        }
        previews?.Dispose();
        filterLayoutSeq?.Kill();
        specialArrowSeq?.Kill();
    }
}
