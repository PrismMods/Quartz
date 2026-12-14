using UnityEngine;
using UnityEngine.UI;
namespace Quartz.Features.KeyViewer;
public static partial class KeyViewerOverlay {
    public readonly struct KeyPressChangedEventArgs {
        public readonly int Slot;
        public readonly KeyCode Key;
        public readonly bool Pressed;
        public KeyPressChangedEventArgs(int slot, KeyCode key, bool pressed) {
            Slot = slot;
            Key = key;
            Pressed = pressed;
        }
    }
    public static event Action<KeyPressChangedEventArgs> OnKeyPressChanged;
    private static void RaisePressChanged(Box box) =>
        OnKeyPressChanged?.Invoke(new KeyPressChangedEventArgs(box.Slot, box.Key, box.Pressed));
    private static void ApplyBoxColors(Box box) {
        if(box.Dm != null) {
            bool dmPressed = box.Pressed;
            DmNoteSpec spec = box.Dm;
            Color filter = dmPressed ? spec.ActiveFilter : spec.IdleFilter;
            bool hasFilter = filter != Color.white;
            Color borderCol = dmPressed ? spec.ActiveOutline : spec.Outline;
            if(hasFilter) borderCol = Mul(borderCol, filter);
            if(box.Border.color != borderCol) box.Border.color = borderCol;
            Color fillCol = dmPressed ? spec.ActiveBg : spec.Bg;
            float backdrop = dmPressed ? spec.ActiveBackdrop : spec.IdleBackdrop;
            if(backdrop > 0f && spec.FillGradient == null && spec.ActiveFillGradient == null) {
                float frost = Mathf.Clamp01(0.25f + backdrop * 0.03f);
                fillCol = new Color(fillCol.r, fillCol.g, fillCol.b, Mathf.Max(fillCol.a, frost));
            }
            if(box.FillGradMask != null) {
                bool fillGradOn = box.FillGrad != null && (dmPressed ? spec.ActiveFillGradient : spec.FillGradient) != null;
                if(fillGradOn || fillCol.a <= 0.002f) fillCol = Color.white;
            }
            if(box.Fill.color != fillCol) box.Fill.color = fillCol;
            if(box.Label != null && spec.PressedDisplayText.Length > 0) {
                string nextLabel = dmPressed ? spec.PressedDisplayText : spec.DisplayText;
                if(!string.Equals(box.LastLabelText, nextLabel, StringComparison.Ordinal)) {
                    box.LastLabelText = nextLabel;
                    box.Label.text = nextLabel;
                    box.GradLabelText = null;
                }
            }
            if(box.Value != null && !spec.CounterShowWhilePressed && box.Value.gameObject.activeSelf == dmPressed) {
                box.Value.gameObject.SetActive(!dmPressed);
            }
            if(box.Label != null) {
                if((dmPressed ? spec.ActiveLabelGradient : spec.LabelGradient) == null) {
                    Color labelCol = dmPressed ? spec.ActiveText : spec.Text;
                    if(hasFilter) labelCol = Mul(labelCol, filter);
                    if(box.Label.color != labelCol) box.Label.color = labelCol;
                    box.GradLabelText = null;
                } else if(box.Label.color != Color.white) {
                    box.Label.color = Color.white;
                }
            }
            if(box.Value != null) {
                if((dmPressed ? spec.ActiveCounterGradient : spec.CounterGradient) == null) {
                    Color valueCol = dmPressed ? spec.ActiveCounterText : spec.CounterText;
                    if(hasFilter) valueCol = Mul(valueCol, filter);
                    if(box.Value.color != valueCol) box.Value.color = valueCol;
                    box.GradValueText = null;
                } else if(box.Value.color != Color.white) {
                    box.Value.color = Color.white;
                }
            }
            if(box.HasStaticTextGrad) MarkCssPending(box);
            if(spec.NeedsCssState) ApplyCssState(box, dmPressed);
            return;
        }
        bool pressed = box.Pressed;
        int slot = box.Slot;
        box.Border.color = pressed
            ? Conf.PerKeyOr(Conf.PerKeyOutlinePressed, slot, Conf.GetOutlinePressed())
            : Conf.PerKeyOr(Conf.PerKeyOutline, slot, Conf.GetOutline());
        box.Fill.color = pressed
            ? Conf.PerKeyOr(Conf.PerKeyBgPressed, slot, Conf.GetBgPressed())
            : Conf.PerKeyOr(Conf.PerKeyBg, slot, Conf.GetBg());
        Color text = pressed
            ? Conf.PerKeyOr(Conf.PerKeyTextPressed, slot, Conf.GetTextPressed())
            : Conf.PerKeyOr(Conf.PerKeyText, slot, Conf.GetText());
        if(box.Label != null) box.Label.color = text;
        if(box.Value != null) box.Value.color = text;
    }
}
