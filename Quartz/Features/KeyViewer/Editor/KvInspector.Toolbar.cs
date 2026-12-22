using Quartz.Core;
using Quartz.Features.KeyViewer.Layout;
using Quartz.Resource;
using Quartz.UI.Generator;
using Quartz.UI.Objects;
using Quartz.UI.Objects.Impl;
using Quartz.UI.Utility;
using UnityEngine;
namespace Quartz.Features.KeyViewer.Editor;
internal sealed partial class KvInspector {
    private const float StatW = 100f;
    private const float StatH = 30f;
    private const float GraphW = 200f;
    private const float GraphH = 100f;
    private const float ImageW = 120f;
    private const float ImageH = 120f;
    private const float ChevronScale = 2f;
    private UIButton undoButton;
    private UIButton redoButton;
    private UIButton pasteStyleButton;
    private readonly List<UIObject> selectionScoped = [];
    internal void BuildToolbar(RectTransform bar) {
        RectTransform host = PopupHost(bar);
        canvas.AddFirstKey = () => canvas.AddElement(NewElement(KvElementKind.Key));
        RectTransform create = KvToolbar.Pill(bar);
        UIButton add = KvToolbar.Icon(
            create, UISprite.Layer128, "kvi_add", null,
            "DESC_KVI_ADD", "Adds a key, readout, KPS graph or image to the middle of the view, next to anything already there."
        );
        add.OnClick = () => KvPopup.Show(
            host, add.Rect,
            [
                ("KVI_ADD_KEY", "Add Key"),
                ("KVI_ADD_STAT", "Add Stat"),
                ("KVI_ADD_GRAPH", "Add Graph"),
                ("KVI_ADD_IMAGE", "Add Image"),
            ],
            index => canvas.AddElement(NewElement(index switch {
                1 => KvElementKind.Stat,
                2 => KvElementKind.Graph,
                3 => KvElementKind.Image,
                _ => KvElementKind.Key,
            }))
        );
        RectTransform element = KvToolbar.Pill(bar);
        Scoped(KvToolbar.Icon(
            element, UISprite.PlusBold128, "kvi_duplicate", canvas.DuplicateSelection,
            "DESC_KVI_DUPLICATE", "Copies the selected elements into the free space to their right, so pressing it again builds a row. Ctrl+D does the same."
        ));
        Scoped(KvToolbar.Icon(
            element, UISprite.Palette128, "kvi_copy_style", canvas.CopyStyle,
            "DESC_KVI_COPY_STYLE", "Copy the look of the selected element: colors, shape, text, notes and counter. Ctrl+Shift+C does the same."
        ));
        pasteStyleButton = KvToolbar.Icon(
            element, UISprite.Pencil128, "kvi_paste_style", canvas.PasteStyle,
            "DESC_KVI_PASTE_STYLE", "Give the selected elements the copied look. Position, size, key and label stay. Ctrl+Shift+V does the same."
        );
        KvCanvas.StyleClipboardChanged += SyncToolbar;
        UIButton front = KvToolbar.Icon(
            element, UISprite.ChevronDown128, "kvi_z_front", () => canvas.NudgeZ(true),
            "DESC_KVI_Z_FRONT", "Moves the selected elements one step in front of what they overlap. The ] key does the same.",
            ChevronScale
        );
        Scoped(front);
        Scoped(KvToolbar.Icon(
            element, UISprite.ChevronDown128, "kvi_z_back", () => canvas.NudgeZ(false),
            "DESC_KVI_Z_BACK", "Moves the selected elements one step behind what they overlap. The [ key does the same.",
            ChevronScale
        ));
        RectTransform precision = KvToolbar.Pill(bar);
        UIButton snap = KvToolbar.Icon(
            precision, UISprite.Grid128, "kvi_snap", null,
            "DESC_KVI_SNAP",
            "Snap dragging and resizing to the grid and to nearby edges. Turn it off to move and size elements one pixel at a time. The arrow keys always nudge by one pixel, or ten with Shift, and holding Alt while dragging ignores snapping either way."
        );
        snap.RestColor = static () => MainCore.Conf.KvSnapToGrid ? KvPalette.ButtonActive : KvPalette.ButtonPrimary;
        snap.OnClick = () => {
            MainCore.Conf.KvSnapToGrid = !MainCore.Conf.KvSnapToGrid;
            MainCore.ConfMgr.RequestSave();
            snap.UpdateVisual(true);
        };
        snap.UpdateVisual(true);
        RectTransform view = KvToolbar.Pill(bar);
        undoButton = KvToolbar.Icon(
            view, UISprite.TurnArrow128, "kvi_undo", () => UndoTimeline.Undo(),
            "DESC_KVI_UNDO", "Step back through your edits. Ctrl+Z does the same."
        );
        redoButton = KvToolbar.Icon(
            view, UISprite.TurnArrow128, "kvi_redo", () => UndoTimeline.Redo(),
            "DESC_KVI_REDO", "Brings back the edits you undid. Ctrl+Y or Ctrl+Shift+Z does the same."
        );
        KvToolbar.Icon(
            view, UISprite.Minus128, "kvi_zoom_out", () => canvas.ZoomBy(false),
            "DESC_KVI_ZOOM_OUT", "Zoom the view out. The - key over the canvas does the same."
        );
        KvToolbar.Icon(
            view, UISprite.Plus128, "kvi_zoom_in", () => canvas.ZoomBy(true),
            "DESC_KVI_ZOOM_IN", "Zoom the view in. The + key over the canvas does the same."
        );
        KvToolbar.Icon(
            view, UISprite.Reset128, "kvi_zoom_reset", canvas.ResetView,
            "DESC_KVI_ZOOM_RESET", "Back to actual size, at the top-left of the layout. The 0 key does the same."
        );
        KvToolbar.Icon(
            view, UISprite.Move128, "kvi_zoom_fit", canvas.FitToContent,
            "DESC_KVI_ZOOM_FIT", "Frames the selected elements, or every element on this tab when nothing is selected. Handy if you've panned the layout out of sight. The F key does the same."
        );
        RectTransform destructive = KvToolbar.Pill(bar);
        Scoped(KvToolbar.Icon(
            destructive, UISprite.Eraser128, "kvi_delete", canvas.DeleteSelection,
            "DESC_KVI_DELETE", "Removes the selected elements from this tab. Delete or Backspace does the same."
        ));
        Flip(redoButton.Rect, -1f, 1f);
        Flip(front.Rect, 1f, -1f);
    }
    private static RectTransform PopupHost(RectTransform bar) => KvToolbar.RegionOf(bar);
    private static void Flip(RectTransform button, float x, float y) {
        if(button.childCount == 0) return;
        button.GetChild(0).localScale = new Vector3(x, y, 1f);
    }
    internal void SyncToolbar() {
        bool any = canvas.Selection.Count > 0;
        foreach(UIObject obj in selectionScoped) obj.SetBlocked(!any, true);
        pasteStyleButton?.SetBlocked(!any || !canvas.HasStyleClipboard, true);
        undoButton?.SetBlocked(!canvas.CanUndo, true);
        redoButton?.SetBlocked(!canvas.CanRedo, true);
    }
    private void BuildHiddenFlag(RectTransform root, List<UIObject> tracked) {
        UIToggle t = KvWidgets.Toggle(
            GenerateUI.Row(root), false, canvas.SelectionHidden(),
            canvas.SetSelectionHidden, "Disabled", "kvi_hidden"
        );
        t.Rect.AddToolTip(
            "DESC_KVI_HIDDEN",
            "Keep the selected elements in the layout but stop drawing them in game, and stop them counting presses. Disabled elements dim on the canvas, and stay selectable there so you can turn them back on."
        );
        tracked.Add(t);
    }
    private void Scoped(UIObject obj) => selectionScoped.Add(obj);
    private KvElement NewElement(KvElementKind kind) {
        Vector2 at = canvas.ViewCenter();
        if(kind == KvElementKind.Image) {
            Newtonsoft.Json.Linq.JObject raw = new() {
                ["dx"] = Mathf.Round(at.x - (ImageW * 0.5f)),
                ["dy"] = Mathf.Round(at.y - (ImageH * 0.5f)),
                ["width"] = ImageW,
                ["height"] = ImageH,
                ["backgroundColor"] = "rgba(0, 0, 0, 0)",
                ["borderColor"] = "rgba(255, 255, 255, 0)",
                ["borderRadius"] = 0f,
                ["borderWidth"] = 0f,
                ["imageFit"] = "contain",
                ["imageOpacity"] = 100,
            };
            return KvElement.Wrap(raw, KvElementKind.Image);
        }
        float w = kind switch {
            KvElementKind.Graph => GraphW,
            KvElementKind.Stat => StatW,
            _ => 60f,
        };
        float h = kind switch {
            KvElementKind.Graph => GraphH,
            KvElementKind.Stat => StatH,
            _ => 60f,
        };
        KvPresets.KvKeyStyle style = KvPresets.NewElementStyle(kind != KvElementKind.Key);
        KvElement el = KvElement.Wrap(
            KvPresets.NewPosition(Mathf.Round(at.x - (w * 0.5f)), Mathf.Round(at.y - (h * 0.5f)), w, h, style),
            kind
        );
        switch(kind) {
            case KvElementKind.Stat:
                el.StatType = "kps";
                break;
            case KvElementKind.Graph:
                el.Raw["graphType"] = "line";
                el.StatType = "kps";
                break;
        }
        return el;
    }
}
