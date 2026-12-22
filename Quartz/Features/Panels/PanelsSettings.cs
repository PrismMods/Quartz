using Newtonsoft.Json.Linq;
using Quartz.IO;
using Quartz.Overlay;
using Quartz.IO.Interface;
using UnityEngine;
namespace Quartz.Features.Panels;
public sealed class StatEntry {
    public string Id = "";
    public bool Enabled = true;
    public bool ShowLabel = true;
    public string Label = "";
    public string MapLabel = "";
    public string Text = "";
    public string Image = "";
    public float ImageScale = 1f;
    public StatColor Color;
    public StatEntry() { }
    public StatEntry(string id) => Id = id;
    public StatColor EnsureColor() => Color ??= StatColor.DefaultFor(Id);
    public JToken Serialize() {
        JObject obj = new() {
            [nameof(Id)] = Id,
            [nameof(Enabled)] = Enabled,
            [nameof(ShowLabel)] = ShowLabel,
        };
        if(!string.IsNullOrEmpty(Label)) obj[nameof(Label)] = Label;
        if(!string.IsNullOrEmpty(MapLabel)) obj[nameof(MapLabel)] = MapLabel;
        if(!string.IsNullOrEmpty(Text)) obj[nameof(Text)] = Text;
        if(!string.IsNullOrEmpty(Image)) obj[nameof(Image)] = Image;
        if(Mathf.Abs(ImageScale - 1f) > 0.0001f) obj[nameof(ImageScale)] = ImageScale;
        if(Color != null) obj[nameof(Color)] = Color.Serialize();
        return obj;
    }
    public static StatEntry Deserialize(JToken token) {
        if(token is JValue) return new StatEntry(token.ToString());
        StatEntry e = new();
        e.Id = IOUtils.Read(token, nameof(Id), e.Id);
        e.Enabled = IOUtils.Read(token, nameof(Enabled), e.Enabled);
        e.ShowLabel = IOUtils.Read(token, nameof(ShowLabel), e.ShowLabel);
        e.Label = IOUtils.Read(token, nameof(Label), e.Label);
        e.MapLabel = IOUtils.Read(token, nameof(MapLabel), e.MapLabel);
        e.Text = IOUtils.Read(token, nameof(Text), e.Text);
        e.Image = IOUtils.Read(token, nameof(Image), e.Image);
        e.ImageScale = IOUtils.Read(token, nameof(ImageScale), e.ImageScale);
        if(token[nameof(Color)] is JObject color) e.Color = StatColor.Deserialize(color);
        return e;
    }
}
public enum PanelAnchor {
    TopLeft,
    TopCenter,
    TopRight,
    MiddleLeft,
    MiddleCenter,
    MiddleRight,
    BottomLeft,
    BottomCenter,
    BottomRight,
}
public sealed class PanelConfig {
    public string Name = "Panel";
    public int Anchor = (int)PanelAnchor.TopLeft;
    public bool AnchorClosest = true;
    public float PosX = 24f;
    public float PosY = -24f;
    public float Rotation = 0f;
    public static Vector2 DefaultOffset(PanelAnchor anchor) => OverlayAnchors.DefaultOffset((OverlayAnchor)anchor);
    public static Vector2 AnchorVector(PanelAnchor anchor) => OverlayAnchors.Vector(OverlayAnchors.Parse((int)anchor));
    public List<StatEntry> Stats = [];
    public string Prefix = "";
    public int Decimals = 2;
    public bool TrimZeros = false;
    public float FontSize = 22f;
    public string LabelSeparator = "|";
    public LabelSeparatorSpacing LabelSeparatorSpacing = LabelSeparatorSpacing.Both;
    public float LineSpacing = 0f;
    public bool BackgroundEnabled = true;
    public float BgR = 0.165f;
    public float BgG = 0.161f;
    public float BgB = 0.196f;
    public float BgA = 1f;
    public bool LocalizeStatLabels = false;
    public float TextR = 1f;
    public float TextG = 1f;
    public float TextB = 1f;
    public float TextA = 1f;
    public bool TextShadowEnabled = true;
    public float TextShadowX = 2f;
    public float TextShadowY = -2f;
    public float TextShadowSoftness = 0f;
    public float TextShadowR = 0f;
    public float TextShadowG = 0f;
    public float TextShadowB = 0f;
    public float TextShadowA = 0.75f;
    public Color GetTextColor() => IOUtils.Rgba(TextR, TextG, TextB, TextA);
    public void SetTextColor(Color c) => IOUtils.SetRgba(c, ref TextR, ref TextG, ref TextB, ref TextA);
    public Color GetBackgroundColor() => IOUtils.Rgba(BgR, BgG, BgB, BgA);
    public void SetBackgroundColor(Color c) => IOUtils.SetRgba(c, ref BgR, ref BgG, ref BgB, ref BgA);
    public Color GetTextShadowColor() => IOUtils.Rgba(TextShadowR, TextShadowG, TextShadowB, TextShadowA);
    public void SetTextShadowColor(Color c) =>
        IOUtils.SetRgba(c, ref TextShadowR, ref TextShadowG, ref TextShadowB, ref TextShadowA);
    public JToken Serialize() {
        JArray stats = [];
        foreach(StatEntry e in Stats) stats.Add(e.Serialize());
        return new JObject {
            [nameof(Name)] = Name,
            [nameof(Anchor)] = Anchor,
            [nameof(AnchorClosest)] = AnchorClosest,
            [nameof(PosX)] = PosX,
            [nameof(PosY)] = PosY,
            [nameof(Rotation)] = Rotation,
            [nameof(Stats)] = stats,
            [nameof(Prefix)] = Prefix,
            [nameof(Decimals)] = Decimals,
            [nameof(TrimZeros)] = TrimZeros,
            [nameof(FontSize)] = FontSize,
            [nameof(LabelSeparator)] = LabelSeparator,
            [PanelSeparator.Key] = (int)LabelSeparatorSpacing,
            [nameof(LineSpacing)] = LineSpacing,
            [nameof(BackgroundEnabled)] = BackgroundEnabled,
            [nameof(BgR)] = BgR,
            [nameof(BgG)] = BgG,
            [nameof(BgB)] = BgB,
            [nameof(BgA)] = BgA,
            [nameof(LocalizeStatLabels)] = LocalizeStatLabels,
            [nameof(TextR)] = TextR,
            [nameof(TextG)] = TextG,
            [nameof(TextB)] = TextB,
            [nameof(TextA)] = TextA,
            [nameof(TextShadowEnabled)] = TextShadowEnabled,
            [nameof(TextShadowX)] = TextShadowX,
            [nameof(TextShadowY)] = TextShadowY,
            [nameof(TextShadowSoftness)] = TextShadowSoftness,
            [nameof(TextShadowR)] = TextShadowR,
            [nameof(TextShadowG)] = TextShadowG,
            [nameof(TextShadowB)] = TextShadowB,
            [nameof(TextShadowA)] = TextShadowA,
        };
    }
    public static PanelConfig Deserialize(JToken token) {
        PanelConfig p = new();
        if(token == null) return p;
        p.Name = IOUtils.Read(token, nameof(Name), p.Name);
        p.Anchor = IOUtils.Read(token, nameof(Anchor), p.Anchor);
        p.AnchorClosest = IOUtils.Read(token, nameof(AnchorClosest), p.AnchorClosest);
        p.PosX = IOUtils.Read(token, nameof(PosX), p.PosX);
        p.PosY = IOUtils.Read(token, nameof(PosY), p.PosY);
        p.Rotation = Mathf.DeltaAngle(0f, IOUtils.Read(token, nameof(Rotation), p.Rotation));
        if(token[nameof(Stats)] is JArray arr) {
            p.Stats = [];
            foreach(JToken t in arr) {
                StatEntry e = StatEntry.Deserialize(t);
                if(!string.IsNullOrEmpty(e.Id)) p.Stats.Add(e);
            }
        }
        p.Prefix = IOUtils.Read(token, nameof(Prefix), p.Prefix);
        p.Decimals = IOUtils.Read(token, nameof(Decimals), p.Decimals);
        p.TrimZeros = IOUtils.Read(token, nameof(TrimZeros), p.TrimZeros);
        p.FontSize = IOUtils.Read(token, nameof(FontSize), p.FontSize);
        p.LabelSeparator = IOUtils.Read(token, nameof(LabelSeparator), p.LabelSeparator);
        p.LabelSeparatorSpacing = PanelSeparator.Read(token, p.LabelSeparator);   // after the text: a panel saved without it keeps its look
        p.LineSpacing = IOUtils.Read(token, nameof(LineSpacing), p.LineSpacing);
        p.BackgroundEnabled = IOUtils.Read(token, nameof(BackgroundEnabled), p.BackgroundEnabled);
        IOUtils.ReadRgba(token, "Bg", ref p.BgR, ref p.BgG, ref p.BgB, ref p.BgA);
        p.LocalizeStatLabels = IOUtils.Read(token, nameof(LocalizeStatLabels), p.LocalizeStatLabels);
        IOUtils.ReadRgba(token, "Text", ref p.TextR, ref p.TextG, ref p.TextB, ref p.TextA);
        p.TextShadowEnabled = IOUtils.Read(token, nameof(TextShadowEnabled), p.TextShadowEnabled);
        p.TextShadowX = IOUtils.Read(token, nameof(TextShadowX), p.TextShadowX);
        p.TextShadowY = IOUtils.Read(token, nameof(TextShadowY), p.TextShadowY);
        p.TextShadowSoftness = IOUtils.Read(token, nameof(TextShadowSoftness), p.TextShadowSoftness);
        IOUtils.ReadRgba(token, "TextShadow", ref p.TextShadowR, ref p.TextShadowG, ref p.TextShadowB, ref p.TextShadowA);
        return p;
    }
}
public sealed class PanelsSettings : ISettingsFile {
    public bool Enabled = true;
    public List<PanelConfig> Panels = [
        new PanelConfig {
            Name = "left",
            Anchor = (int)PanelAnchor.TopLeft,
            PosX = 0f,
            PosY = -3.911255f,
            Stats = [new("progress"), new("best"), new("xaccuracy"), new("maxaccuracy"), new("fps")],
            LabelSeparator = "|",
            BackgroundEnabled = false,
            TextShadowX = 1.5f,
            TextShadowY = -1.5f,
            TextShadowA = 0.5f,
        },
        new PanelConfig {
            Name = "right",
            Anchor = (int)PanelAnchor.TopRight,
            PosX = 1.5f,
            PosY = 0f,
            Stats = [new("tbpm"), new("cbpm"), new("kps")],
            LabelSeparator = "|",
            BackgroundEnabled = false,
            TextShadowX = 1.5f,
            TextShadowY = -1.5f,
            TextShadowA = 0.5f,
        },
        new PanelConfig {
            Name = "attempts",
            Anchor = (int)PanelAnchor.BottomRight,
            PosX = 0f,
            PosY = 127.929993f,
            Stats = [new("attempt"), new("totalattempts")],
            LabelSeparator = "|",
            BackgroundEnabled = false,
            TextShadowX = 1.5f,
            TextShadowY = -1.5f,
        },
    ];
    public JToken Serialize() {
        JArray panels = [];
        foreach(PanelConfig p in Panels) panels.Add(p.Serialize());
        return new JObject {
            [nameof(Enabled)] = Enabled,
            [nameof(Panels)] = panels,
        };
    }
    public void Deserialize(JToken token) {
        Enabled = IOUtils.Read(token, nameof(Enabled), Enabled);
        if(token?[nameof(Panels)] is JArray arr) {
            Panels = [];
            foreach(JToken t in arr) Panels.Add(PanelConfig.Deserialize(t));
        }
    }
}
