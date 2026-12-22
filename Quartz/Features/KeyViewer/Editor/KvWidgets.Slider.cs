using Quartz.UI.Generator;
using Quartz.UI.Objects.Impl;
using TMPro;
using UnityEngine;
namespace Quartz.Features.KeyViewer.Editor;
internal static partial class KvWidgets {
    internal static UISlider Slider(
        Transform parent,
        float defaultValue,
        float min,
        float max,
        float value,
        Func<float, float> filter,
        Action<float> onChanged,
        Action<float> onComplete,
        string text,
        string id,
        string labelKey = null
    ) {
        RectTransform rect = GenerateUI.BackGround(0f);
        rect.SetParent(parent, false);
        TextMeshProUGUI label = Caption(rect, text, id, ValueReserve, labelKey);
        return GenerateUI.BuildSlider(
            rect, label, LabelSize, Pad, defaultValue, min, max, value, filter, onChanged, onComplete, id);
    }
}
