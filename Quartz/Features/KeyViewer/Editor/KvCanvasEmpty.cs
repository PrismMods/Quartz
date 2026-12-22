using Quartz.UI.Generator;
using Quartz.UI.Objects.Impl;
using Quartz.UI.Utility;
using TMPro;
using UnityEngine;
namespace Quartz.Features.KeyViewer.Editor;
internal sealed partial class KvCanvas {
    private const float EmptyW = 360f;
    private const float EmptyTextH = 56f;
    private const float EmptyButtonW = 180f;
    private const float EmptyButtonH = 44f;
    private RectTransform emptyState;
    internal Action AddFirstKey { get; set; }
    private void BuildEmptyState() {
        GameObject obj = new("EmptyState");
        obj.transform.SetParent(viewport, false);
        emptyState = obj.AddComponent<RectTransform>();
        emptyState.anchorMin = new Vector2(0.5f, 0.5f);
        emptyState.anchorMax = new Vector2(0.5f, 0.5f);
        emptyState.pivot = new Vector2(0.5f, 0.5f);
        emptyState.sizeDelta = new Vector2(EmptyW, EmptyTextH + EmptyButtonH);
        TextMeshProUGUI text = GenerateUI.AddLocalizedMutedText(
            emptyState, "KVI_CANVAS_EMPTY",
            "This tab has no elements yet. Start with a key, then press Ctrl+D to copy it along a row.",
            16f, 0.55f, true
        );
        text.alignment = TextAlignmentOptions.Top;
        text.raycastTarget = false;
        RectTransform textRect = text.rectTransform;
        textRect.anchorMin = new Vector2(0f, 1f);
        textRect.anchorMax = new Vector2(1f, 1f);
        textRect.pivot = new Vector2(0.5f, 1f);
        textRect.offsetMin = new Vector2(0f, -EmptyTextH);
        textRect.offsetMax = Vector2.zero;
        UIButton add = KvWidgets.Button(emptyState, () => AddFirstKey?.Invoke(), "Add Key", "kvi_add_key");
        RectTransform addRect = add.Rect;
        addRect.anchorMin = new Vector2(0.5f, 0f);
        addRect.anchorMax = new Vector2(0.5f, 0f);
        addRect.pivot = new Vector2(0.5f, 0f);
        addRect.anchoredPosition = Vector2.zero;
        addRect.sizeDelta = new Vector2(EmptyButtonW, EmptyButtonH);
        addRect.AddToolTip("DESC_KVI_ADD", "Adds a key, readout, KPS graph or image to the middle of the view, next to anything already there.");
        obj.SetActive(false);
    }
    private void SyncEmptyState() {
        if(emptyState == null) return;
        bool show = doc != null && !string.IsNullOrEmpty(tab) && visuals.Count == 0;
        if(emptyState.gameObject.activeSelf != show) emptyState.gameObject.SetActive(show);
    }
}
