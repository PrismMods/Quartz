using Quartz.UI.Utility;
using UnityEngine;
namespace Quartz.UI.Objects.Impl;
public sealed partial class UIColorPicker {
    public void ValidateHex(string text) {
        if(IsDisposed || suppressHex) return;
        string candidate = text.StartsWith("#") ? text : "#" + text;
        bool validLength = candidate.Length is 7 or 9;
        Color parsed = default;
        bool valid = validLength && ColorUtility.TryParseHtmlString(candidate, out parsed);
        pendingHexColor = valid ? parsed : null;
        preview.color = valid ? parsed : Value;
        UpdateLabelColor(preview.color);
        Color stateColor = valid
            ? UIColors.ObjectActiveMathOk
            : IsPartialHex(text)
                ? UIColors.ObjectActiveMathWarn
                : UIColors.ObjectActiveMathErr;
        SetHexValidationColor(stateColor);
    }
    public void CompleteHex(string text) {
        if(IsDisposed) return;
        ValidateHex(text);
        if(pendingHexColor.HasValue) {
            Set(pendingHexColor.Value);
            onComplete?.Invoke(Value);
        } else {
            SetHexText();
        }
        pendingHexColor = null;
        SetHexValidationColor(UIColors.ObjectActive, true);
    }
    private void UpdateLabelColor(Color background) {
        if(previewLabel == null) return;
        Color composite = Color.Lerp(UIColors.PanelBG, background, background.a);
        float luminance = RelativeLuminance(composite);
        float blackContrast = (luminance + 0.05f) / 0.05f;
        float whiteContrast = 1.05f / (luminance + 0.05f);
        previewLabel.color = whiteContrast >= blackContrast ? Color.white : Color.black;
    }
    private static float RelativeLuminance(Color color) {
        static float Linearize(float channel) => channel <= 0.03928f
            ? channel / 12.92f
            : Mathf.Pow((channel + 0.055f) / 1.055f, 2.4f);
        return 0.2126f * Linearize(color.r)
            + 0.7152f * Linearize(color.g)
            + 0.0722f * Linearize(color.b);
    }
    private void SetHexText() {
        suppressHex = true;
        hexInput.Set(CanonicalHex(Value), false);
        suppressHex = false;
    }
    private static string CanonicalHex(Color value) => value.a >= 0.999f
        ? "#" + ColorUtility.ToHtmlStringRGB(value)
        : "#" + ColorUtility.ToHtmlStringRGBA(value);
    private void SetHexValidationColor(Color color, bool resetText = false) {
        if(hexOutline != null) {
            validationTween?.Kill();
            float alpha = 1f;
            if(resetText) {
                RectTransform header = hexOutline.rectTransform.parent as RectTransform;
                Camera camera = UICore.Canvas != null ? UICore.Canvas.worldCamera : null;
                alpha = header != null && RectTransformUtility.RectangleContainsScreenPoint(
                    header, Input.mousePosition, camera
                ) ? 1f : 0f;
            }
            validationTween = UITween.Color(hexOutline, new Color(color.r, color.g, color.b, alpha), 0.2f);
        }
        if(hexInput.InputField != null && hexInput.InputField.textComponent != null)
            hexInput.InputField.textComponent.color = Color.white;
    }
    private static bool IsPartialHex(string text) {
        if(string.IsNullOrEmpty(text)) return true;
        int start = text[0] == '#' ? 1 : 0;
        if(text.Length - start > 8) return false;
        for(int i = start; i < text.Length; i++) {
            char c = text[i];
            bool isHex = c is (>= '0' and <= '9') or (>= 'a' and <= 'f') or (>= 'A' and <= 'F');
            if(!isHex) return false;
        }
        return true;
    }
}
