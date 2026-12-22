using Newtonsoft.Json.Linq;
using Quartz.IO;
using Quartz.IO.Interface;
using Quartz.Localization;
using UnityEngine;
namespace Quartz.Features.Restriction;
public sealed class JudgementSection {
    public float Start = 0f;
    public float End = 100f;
    public bool Contains(float percent) =>
        percent >= Mathf.Min(Start, End) && percent <= Mathf.Max(Start, End);
    public JObject Serialize() => new() {
        [nameof(Start)] = Start,
        [nameof(End)] = End,
    };
    public static JudgementSection Deserialize(JToken token) {
        JudgementSection section = new();
        if(token == null) return section;
        section.Start = Mathf.Clamp(IOUtils.Read(token, nameof(Start), section.Start), 0f, 100f);
        section.End = Mathf.Clamp(IOUtils.Read(token, nameof(End), section.End), 0f, 100f);
        return section;
    }
}
public sealed class RestrictionSettings : ISettingsFile {
    public const int MaxSections = 16;
    public bool JRestrictEnabled = true;
    public int JRestrictMode = 1;
    public float JRestrictAccuracy = 96.6741943f;
    public int JRestrictAllowedMask = 0;
    private const string EnglishMessage = "Broke the judgement restriction!!";
    public string JRestrictMessage = EnglishMessage;
    /// <summary>JRestrictMessage as the player reads and writes it: the default in the menu's language.</summary>
    internal string ShownMessage {
        get => DefaultText.Shown(JRestrictMessage, EnglishMessage, "JR_MESSAGE_DEFAULT");
        set => JRestrictMessage = DefaultText.Saved(value, EnglishMessage, "JR_MESSAGE_DEFAULT");
    }
    public bool JRestrictSectionsEnabled = false;
    public readonly List<JudgementSection> JRestrictSections = [];
    public JToken Serialize() {
        return new JObject {
            [nameof(JRestrictEnabled)] = JRestrictEnabled,
            [nameof(JRestrictMode)] = JRestrictMode,
            [nameof(JRestrictAccuracy)] = JRestrictAccuracy,
            [nameof(JRestrictAllowedMask)] = JRestrictAllowedMask,
            [nameof(JRestrictMessage)] = JRestrictMessage,
            [nameof(JRestrictSectionsEnabled)] = JRestrictSectionsEnabled,
            [nameof(JRestrictSections)] =
                new JArray(JRestrictSections.Select(s => s.Serialize()).Cast<object>().ToArray()),
        };
    }
    public void Deserialize(JToken token) {
        JRestrictEnabled = IOUtils.Read(token, nameof(JRestrictEnabled), JRestrictEnabled);
        JRestrictMode = IOUtils.Read(token, nameof(JRestrictMode), JRestrictMode);
        JRestrictAccuracy = IOUtils.Read(token, nameof(JRestrictAccuracy), JRestrictAccuracy);
        JRestrictAllowedMask = IOUtils.Read(token, nameof(JRestrictAllowedMask), JRestrictAllowedMask);
        JRestrictMessage = IOUtils.Read(token, nameof(JRestrictMessage), JRestrictMessage);
        JRestrictSectionsEnabled = IOUtils.Read(token, nameof(JRestrictSectionsEnabled), JRestrictSectionsEnabled);
        JRestrictSections.Clear();
        if(token?[nameof(JRestrictSections)] is JArray sections) {
            foreach(JToken item in sections) {
                if(JRestrictSections.Count >= MaxSections) break;
                JRestrictSections.Add(JudgementSection.Deserialize(item));
            }
        }
    }
}
