using Quartz.Core;
using Quartz.Features.KeyViewer.Layout;
using Quartz.UI.Generator;
using Quartz.UI.Objects;
using Quartz.UI.Objects.Impl;
using UnityEngine;
using UnityEngine.UI;
using Quartz.UI.Utility;
namespace Quartz.Features.KeyViewer.Editor;
internal sealed partial class KvInspector {
    private static string MixedText => MainCore.Tr.Get("KVI_MIXED", "Mixed");
    private static readonly Color MixedSwatch = new(0.4f, 0.4f, 0.4f, 1f);
    private static bool Mixed<T>(KvElement[] batch, Func<KvElement, T> read) {
        if(batch == null || batch.Length < 2) return false;
        T first = read(batch[0]);
        for(int i = 1; i < batch.Length; i++)
            if(!EqualityComparer<T>.Default.Equals(first, read(batch[i]))) return true;
        return false;
    }
    private static void MarkMixed(UISlider s) => s?.ShowText(MixedText);
    private static void MarkMixed(UIColorPicker p) {
        if(p == null) return;
        if(p.PreviewLabel != null) p.PreviewLabel.text = MixedText;
        if(p.Preview != null) p.Preview.color = MixedSwatch;
    }
    private UISlider Num(
        RectTransform root, List<UIObject> tracked, string label, string id,
        float def, float min, float max, string format, float step,
        KvElement[] batch, Func<KvElement, float> read, Action<KvElement, float> write
    ) {
        UISlider s = Num(
            root, tracked, label, id, def, min, max, read(batch[0]), format, step,
            v => {
                foreach(KvElement el in batch) write(el, v);
            }
        );
        if(Mixed(batch, read)) MarkMixed(s);
        return s;
    }
    private UIToggle Flag(
        RectTransform root, List<UIObject> tracked, string label, string id,
        bool def, KvElement[] batch, Func<KvElement, bool> read, Action<KvElement, bool> write,
        bool rebuild = false
    ) => Flag(
        root, tracked, label, id, def, read(batch[0]),
        v => {
            foreach(KvElement el in batch) write(el, v);
        },
        rebuild
    );
    private UIColorPicker Colour(
        RectTransform root, List<UIObject> tracked, string label, string id, Color def,
        KvElement[] batch, Func<KvElement, Color> read, Action<KvElement, Color> write, bool showAlpha
    ) {
        UIColorPicker p = Colour(
            root, tracked, label, id, def, read(batch[0]),
            c => {
                foreach(KvElement el in batch) write(el, c);
            },
            showAlpha
        );
        if(Mixed(batch, read)) MarkMixed(p);
        return p;
    }
    private static string MatchMulti(string[] known, KvElement[] batch, Func<KvElement, string> read, string fallback) {
        string first = Match(known, read(batch[0]), fallback);
        for(int i = 1; i < batch.Length; i++)
            if(!string.Equals(Match(known, read(batch[i]), fallback), first, StringComparison.Ordinal)) return null;
        return first;
    }
    private static KvElement[] OfKind(KvElement[] batch, KvElementKind kind) {
        List<KvElement> hits = [];
        foreach(KvElement el in batch)
            if(el.Kind == kind) hits.Add(el);
        return [.. hits];
    }
    private static KvElement[] KeyLike(KvElement[] batch) {
        List<KvElement> hits = [];
        foreach(KvElement el in batch)
            if(el.Kind is KvElementKind.Key or KvElementKind.Stat) hits.Add(el);
        return [.. hits];
    }
    private static KvElement[] NonGraphs(KvElement[] batch) {
        List<KvElement> hits = [];
        foreach(KvElement el in batch)
            if(el.Kind is not (KvElementKind.Graph or KvElementKind.Image)) hits.Add(el);
        return [.. hits];
    }
    private static bool AllOf(KvElement[] batch, KvElementKind kind) {
        foreach(KvElement el in batch)
            if(el.Kind != kind) return false;
        return true;
    }
    private static bool AllGraphs(KvElement[] batch) => AllOf(batch, KvElementKind.Graph);
    private static bool AllImages(KvElement[] batch) => AllOf(batch, KvElementKind.Image);
    private void BuildArrange(RectTransform root, List<UIObject> tracked, KvElement[] batch) {
        Header(root, "KVI_SEC_ARRANGE", "Arrange");
        RectTransform across = ArrangeRow(root);
        AlignBtn(across, tracked, batch, "Left", "kvi_snap_left", KvAlign.Left,
            "DESC_KVI_SNAP_LEFT", "Line up the left edges of the selected elements.");
        AlignBtn(across, tracked, batch, "Center", "kvi_align_center_x", KvAlign.CenterX,
            "DESC_KVI_ALIGN_CENTER_X", "Line up the selected elements on one vertical center line.");
        AlignBtn(across, tracked, batch, "Right", "kvi_snap_right", KvAlign.Right,
            "DESC_KVI_SNAP_RIGHT", "Line up the right edges of the selected elements.");
        RectTransform down = ArrangeRow(root);
        AlignBtn(down, tracked, batch, "Top", "kvi_snap_top", KvAlign.Top,
            "DESC_KVI_SNAP_TOP", "Line up the top edges of the selected elements.");
        AlignBtn(down, tracked, batch, "Middle", "kvi_align_center_y", KvAlign.CenterY,
            "DESC_KVI_ALIGN_CENTER_Y", "Line up the selected elements on one horizontal center line.");
        AlignBtn(down, tracked, batch, "Bottom", "kvi_snap_bottom", KvAlign.Bottom,
            "DESC_KVI_SNAP_BOTTOM", "Line up the bottom edges of the selected elements.");
        RectTransform spread = ArrangeRow(root);
        ArrangeBtn(spread, tracked, "Space Across", "kvi_spread_h", () => KvArrange.Spread(batch, true),
            "DESC_KVI_SPREAD_H", "Keep the leftmost and rightmost elements in place and space the rest evenly between them. Needs three or more.");
        ArrangeBtn(spread, tracked, "Space Down", "kvi_spread_v", () => KvArrange.Spread(batch, false),
            "DESC_KVI_SPREAD_V", "Keep the top and bottom elements in place and space the rest evenly between them. Needs three or more.");
    }
    private static RectTransform ArrangeRow(RectTransform root) {
        RectTransform row = GenerateUI.Row(root, 44f);
        HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 4f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = true;
        return row;
    }
    private void AlignBtn(
        RectTransform row, List<UIObject> tracked, KvElement[] batch, string label, string id, KvAlign edge,
        string tipKey, string tip
    ) => ArrangeBtn(row, tracked, label, id, () => KvArrange.Align(batch, edge), tipKey, tip);
    private void ArrangeBtn(
        RectTransform row, List<UIObject> tracked, string label, string id, Action apply, string tipKey, string tip
    ) {
        UIButton b = KvWidgets.Button(row, () => Edit(apply), label, id);
        LayoutElement le = b.Rect.gameObject.AddComponent<LayoutElement>();
        le.minWidth = 0f;
        le.preferredWidth = 0f;
        le.flexibleWidth = 1f;
        b.SetNeutral();
        b.Rect.AddToolTip(tipKey, tip);
        tracked.Add(b);
    }
}
