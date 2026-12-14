using Quartz.Compat.Game;
using TMPro;
using Quartz.UI.Generator;
using Quartz.UI.Objects.Impl;
using UnityEngine;
using Quartz.UI.Factory;
namespace Quartz.Features.Countdown;
internal static class PageCountdown {
    public static void Create(RectTransform parent) {
        CountdownFeature.EnsureConf();
        CountdownSettings conf = CountdownFeature.Conf;
        CountdownSettings def = new();
        RectTransform content = PageFactory.CreateScrollablePage(parent);
        void Save() => CountdownFeature.Save();
        GenerateUI.Localize(
            GenerateUI.AddTextH1(GenerateUI.Row(content.transform)),
            "SECTION_COUNTDOWN",
            "Countdown"
        );
        TextMeshProUGUI hint = GenerateUI.AddMutedText(GenerateUI.Row(content.transform, 30f), 17f, 0.45f, true);
        TextCompat.Wrap(hint);
        hint.rectTransform.offsetMax = new Vector2(-250f, 0f);
        GenerateUI.WrapGrow(hint);
        GenerateUI.Localize(hint, "COUNTDOWN_HINT",
            "Doubles or halves the countdown before a level or checkpoint until it ticks between these two tempos. The level itself keeps its timing.");
        UISlider min = GenerateUI.Slider(
            GenerateUI.Row(content.transform),
            def.MinBpm,
            100f, 1000f, conf.MinBpm, Mathf.Round, null, null,
            "Minimum Countdown Tempo", "countdown_minbpm"
        );
        UISlider max = GenerateUI.Slider(
            GenerateUI.Row(content.transform),
            def.MaxBpm,
            100f, 1000f, conf.MaxBpm, Mathf.Round, null, null,
            "Maximum Countdown Tempo", "countdown_maxbpm"
        );
        min.Format = "0 BPM";
        max.Format = "0 BPM";
        min.OnChanged = v => conf.MinBpm = v;
        min.OnComplete = v => {
            conf.MinBpm = v;
            if(conf.MaxBpm < v) {
                conf.MaxBpm = v;
                max.Set(v, invoke: false);
            }
            Save();
        };
        max.OnChanged = v => conf.MaxBpm = v;
        max.OnComplete = v => {
            conf.MaxBpm = v;
            if(conf.MinBpm > v) {
                conf.MinBpm = v;
                min.Set(v, invoke: false);
            }
            Save();
        };
    }
}
