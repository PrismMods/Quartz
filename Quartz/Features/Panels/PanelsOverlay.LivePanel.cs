using System.Globalization;
using System.Text;
using Quartz.Core;
using Quartz.Features.Interop;
using Quartz.Game.Stats;
using Quartz.IO;
using Quartz.Resource;
using Quartz.UI;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using TMPro;
using Quartz.Overlay;
namespace Quartz.Features.Panels;
public static partial class PanelsOverlay {
    private sealed class LivePanel {
        public PanelConfig Config;
        public RectTransform Rect;
        public Image Background;
        public GameObject DragObj;
        public TextMeshProUGUI Text;
        public string LastBody;
        public bool Dirty = true;
        public bool SizeStale = true;
        public bool ImagesDirty = true;
        public int LastLineCount = -1;
        public string SeparatorSource;
        public LabelSeparatorSpacing SeparatorSpacing;
        public string Separator;
        public Func<string, string> ResolveToken;
        public TMP_SpriteAsset Sprites;
        public Texture2D Atlas;
        public Material SpriteMaterial;
        public int ImageSignature;
        public float ImageRetryAt;
        public readonly Dictionary<StatEntry, string> ImageTags = [];
        /// <summary>The stat on each line of the text as last drawn (null: the prefix's lines); StatAt reads it.</summary>
        public readonly List<StatEntry> Lines = [];
        public readonly Dictionary<StatEntry, PanelTemplate> Templates = [];
        public StatDef[] CachedStats;
        public string[] CachedStatIds;
        public int CachedStatVersion = -1;
    }
    private sealed class Updater : MonoBehaviour {
        private const float TextRefreshInterval = 0.05f;
        private readonly StringBuilder sb = new();
        private readonly StringBuilder textScratch = new(64);
        private char[] copyBuf = new char[128];
        private float nextTextRefresh;
        private bool lastShow;
        private bool lastReorganizing, lastArranging;
        private bool lastUseUnderlay = TMPTextShadow.UseMaterialUnderlay;
        private float lastUnderlayScale = TMPTextShadow.UnderlayOffsetScale;
        internal void Update() {   // also called by a preview's begin
            updaterRan = true;
            bool isReorganizing = UICore.IsReorganizing;
            bool arranging = UICore.IsArranging;
            bool show = ShouldShow();
            if(raycaster != null && raycaster.enabled != isReorganizing) raycaster.enabled = isReorganizing;
            bool useUnderlay = TMPTextShadow.UseMaterialUnderlay;
            float underlayScale = TMPTextShadow.UnderlayOffsetScale;
            bool shadowModeChanged = useUnderlay != lastUseUnderlay || underlayScale != lastUnderlayScale;
            if(shadowModeChanged) {
                lastUseUnderlay = useUnderlay;
                lastUnderlayScale = underlayScale;
            }
            float now = Time.unscaledTime;
            bool stateChanged = show != lastShow || isReorganizing != lastReorganizing || arranging != lastArranging;
            bool refreshText = stateChanged || shadowModeChanged || now >= nextTextRefresh;
            if(refreshText) nextTextRefresh = now + TextRefreshInterval;
            lastShow = show;
            lastReorganizing = isReorganizing;
            lastArranging = arranging;
            foreach(LivePanel p in panels)
                UpdatePanel(p, show, isReorganizing, arranging, refreshText || p.Dirty, shadowModeChanged);
        }
        // SyncPosition copies the RectTransform into Conf while arranging: a shared-editor SetBox must move the RectTransform (or skip this for shared sessions), or it is overwritten.
        private void UpdatePanel(LivePanel p, bool show, bool isReorganizing, bool arranging, bool refreshText, bool shadowModeChanged) {
            if(p?.Text == null || p.Rect == null) return;
            if(p.DragObj != null && p.DragObj.activeSelf != isReorganizing) p.DragObj.SetActive(isReorganizing);
            if(!show || HiddenByPreview(p)) {
                if(p.Rect.gameObject.activeSelf) p.Rect.gameObject.SetActive(false);
                p.Dirty = true;   // drawn at once when it shows again: the preview frames it the frame it is picked
                return;
            }
            if(!refreshText) {
                if(arranging) SyncPosition(p);
                return;
            }
            sb.Clear();
            p.Lines.Clear();
            if(show) {
                PanelConfig c = p.Config;
                SyncPanelImages(p);
                if(p.Separator == null || p.SeparatorSource != c.LabelSeparator || p.SeparatorSpacing != c.LabelSeparatorSpacing) {
                    p.SeparatorSource = c.LabelSeparator;
                    p.SeparatorSpacing = c.LabelSeparatorSpacing;
                    p.Separator = PanelSeparator.Draw(c.LabelSeparator, c.LabelSeparatorSpacing);
                }
                string separator = p.Separator;
                if(!string.IsNullOrEmpty(c.Prefix)) sb.AppendLine(c.Prefix);
                LinesTo(p, null, 0);
                if(p.Templates.Count > c.Stats.Count) p.Templates.Clear();
                for(int i = 0; i < c.Stats.Count; i++) {
                    StatEntry entry = c.Stats[i];
                    if(!entry.Enabled) continue;
                    StatDef stat = ResolveStat(p, i, entry.Id, c.Stats.Count);
                    if(stat == null) continue;
                    string value = null;
                    bool useScratch = false;
                    if(entry.Id == "text") {
                        if(string.IsNullOrEmpty(entry.Text)) continue;
                        if(!p.Templates.TryGetValue(entry, out PanelTemplate template)) {
                            template = new PanelTemplate();
                            p.Templates[entry] = template;
                        }
                        textScratch.Clear();
                        template.Append(textScratch, entry.Text, p.ResolveToken ??= MakeResolver(c));
                        if(textScratch.Length == 0) continue;
                        useScratch = true;
                    } else if(entry.Id == "image") {
                        if(!p.ImageTags.TryGetValue(entry, out value)) continue;
                    } else {
                        try { value = stat.Value(c); }
                        catch(Exception e) { Diag.Ignore(e); continue; }
                        if(value == null) continue;
                    }
                    int start = sb.Length;
                    bool mark = previewing && entry == PreviewStat && c == Focus;
                    if(mark) sb.Append("<mark=#FFFFFF38>");
                    if(entry.ShowLabel) {
                        StatDef labelStat = stat;
                        string custom = entry.Label;
                        if(entry.Id == "musicmaptime") {
                            bool music = GameStats.HasMusic;
                            labelStat = FindStat(music ? "musictime" : "maptime") ?? stat;
                            if(!music) custom = entry.MapLabel;
                        }
                        string label = !string.IsNullOrEmpty(custom) ? custom
                            : c.LocalizeStatLabels ? LocalizedStatLabel(labelStat)
                            : labelStat.Label;
                        sb.Append(label).Append(separator);
                    }
                    StatColor color = entry.Color;
                    if(color is { Enabled: true }) {
                        Color tint = color.Evaluate(
                            ColorRatio(entry.Id, color),
                            IsPercentStat(entry.Id) ? Mathf.Clamp(c.Decimals, 0, 6) : -1
                        );
                        sb.Append("<color=#");
                        AppendHex(sb, tint);
                        sb.Append('>');
                        if(useScratch) AppendBuilder(sb, textScratch);
                        else sb.Append(value);
                        sb.Append("</color>");
                    } else {
                        if(useScratch) AppendBuilder(sb, textScratch);
                        else sb.Append(value);
                    }
                    if(mark) sb.Append("</mark>");
                    sb.AppendLine();
                    LinesTo(p, entry, start);
                }
            }
            int bodyLength = TrimmedBodyLength(sb);
            string body = BuilderEquals(sb, bodyLength, p.LastBody)
                ? p.LastBody
                : bodyLength == 0 ? "" : sb.ToString(0, bodyLength);
            if((arranging || previewing) && body.Length == 0) body = p.Config.Name;   // an empty panel shows its name to be found
            bool active = body.Length > 0 || arranging;
            if(p.Rect.gameObject.activeSelf != active) {
                p.Rect.gameObject.SetActive(active);
                if(active) p.Dirty = true;
            }
            if(!active) {
                p.Dirty = false;
                return;
            }
            TMP_FontAsset font = FontManager.For(FontKey);
            bool fontChanged = p.Text.font != font;
            if(fontChanged) p.Text.font = font;
            bool bodyChanged = body != p.LastBody;
            bool styleChanged = fontChanged || p.Dirty || shadowModeChanged;
            bool needBoxSize = p.Config.BackgroundEnabled || arranging || previewing;
            if(styleChanged || bodyChanged || (p.SizeStale && needBoxSize)) {
                if(bodyChanged || p.Dirty) p.Text.text = body;
                int lines = CountLines(body);
                bool needResize = needBoxSize || styleChanged
                    || (p.Rect.pivot.y != 1f && lines != p.LastLineCount);
                if(needResize) {
                    Vector2 pref = p.Text.GetPreferredValues();
                    Vector2 size = new(pref.x + PadX * 2f, pref.y + PadY * 2f);
                    if(p.Rect.sizeDelta != size) p.Rect.sizeDelta = size;
                    p.SizeStale = false;
                    p.LastLineCount = lines;
                } else {
                    p.SizeStale = true;
                }
                if(styleChanged || (!TMPTextShadow.UseMaterialUnderlay && p.Config.TextShadowEnabled)) {
                    TMPTextShadow.Apply(
                        p.Text,
                        p.Config.TextShadowEnabled,
                        p.Config.TextShadowX,
                        p.Config.TextShadowY,
                        p.Config.TextShadowSoftness,
                        p.Config.GetTextShadowColor()
                    );
                }
                p.LastBody = body;
                p.Dirty = false;
            }
            if(arranging) SyncPosition(p);
        }
        // Each line ended in sb since from is entry's (all of sb when from is 0 and entry null: the prefix).
        private void LinesTo(LivePanel p, StatEntry entry, int from) {
            for(int i = from; i < sb.Length; i++)
                if(sb[i] == '\n') p.Lines.Add(entry);
        }
        private static StatDef FindStat(string id) => PanelsOverlay.FindStat(id);
        private static StatDef ResolveStat(LivePanel p, int index, string id, int count) {
            int version = Quartz.Overlay.StatRegistry.Version;
            if(p.CachedStatVersion != version || p.CachedStats == null || p.CachedStats.Length != count) {
                p.CachedStats = new StatDef[count];
                p.CachedStatIds = new string[count];
                p.CachedStatVersion = version;
            }
            if(ReferenceEquals(p.CachedStatIds[index], id) && p.CachedStats[index] != null) return p.CachedStats[index];
            StatDef stat = PanelsOverlay.FindStat(id);
            p.CachedStatIds[index] = id;
            p.CachedStats[index] = stat;
            return stat;
        }
        private void AppendBuilder(StringBuilder dst, StringBuilder src) {
            int len = src.Length;
            if(len == 0) return;
            if(copyBuf.Length < len) copyBuf = new char[Math.Max(len, copyBuf.Length * 2)];
            src.CopyTo(0, copyBuf, 0, len);
            dst.Append(copyBuf, 0, len);
        }
        private static Func<string, string> MakeResolver(PanelConfig config) =>
            name => ResolveTemplateToken(name, config);
        private static string ResolveTemplateToken(string name, PanelConfig config) {
            if(Quartz.Addons.AddonTags.TryGet(name, out Func<string> tag)) {
                try {
                    return tag() ?? "";
                } catch(Exception e) {
                    MainCore.Log.Err($"[Addons] tag '{name}' threw: {e.Message}");
                    return "";
                }
            }
            return ResolveStatToken(name, config);
        }
        private static string ResolveStatToken(string name, PanelConfig config) {
            if(name == "text" || PanelsOverlay.FindStat(name) is not { } stat) return null;
            try {
                return stat.Value(config) ?? "";
            } catch(Exception e) {
                Diag.Ignore(e);
                return "";
            }
        }
        private static void SyncPosition(LivePanel p) {
            Vector2 stored = OverlayCalibration.Unscale(p.Rect.anchoredPosition);
            p.Config.PosX = stored.x;
            p.Config.PosY = stored.y;
        }
        private static void AppendHex(StringBuilder sb, Color tint) {
            Color32 c = tint;
            AppendHexByte(sb, c.r);
            AppendHexByte(sb, c.g);
            AppendHexByte(sb, c.b);
            AppendHexByte(sb, c.a);
        }
        private static void AppendHexByte(StringBuilder sb, byte b) {
            const string hex = "0123456789ABCDEF";
            sb.Append(hex[b >> 4]).Append(hex[b & 0xF]);
        }
        private static int CountLines(string s) {
            if(string.IsNullOrEmpty(s)) return 0;
            int lines = 1;
            for(int i = 0; i < s.Length; i++)
                if(s[i] == '\n') lines++;
            return lines;
        }
        private static int TrimmedBodyLength(StringBuilder sb) {
            int len = sb.Length;
            while(len > 0 && char.IsWhiteSpace(sb[len - 1])) len--;
            return len;
        }
        private static bool BuilderEquals(StringBuilder sb, int length, string value) {
            if(value == null || value.Length != length) return false;
            for(int i = 0; i < length; i++)
                if(sb[i] != value[i]) return false;
            return true;
        }
        private static bool IsPercentStat(string id) =>
            id is "progress" or "accuracy" or "xaccuracy" or "maxaccuracy" or "best";
        private static float ColorRatio(string id, StatColor color) {
            try {
                switch(id) {
                    case "progress": return GameStats.Progress;
                    case "accuracy": return GameStats.Accuracy;
                    case "xaccuracy": return GameStats.XAccuracy;
                    case "maxaccuracy": return GameStats.MaxXAccuracy;
                    case "musictime": return GameStats.MusicTimeRatio;
                    case "maptime": return GameStats.MapTimeRatio;
                    case "musicmaptime": return GameStats.MusicOrMapTimeRatio;
                    case "best": return GameStats.Best;
                    case "tbpm": {
                        GameStats.GetBpm(out float tbpm, out _);
                        return color.MaxBpm <= 0f ? 0f : tbpm / color.MaxBpm;
                    }
                    case "cbpm":
                    case "kps":
                    case "autokps": {
                        GameStats.GetBpm(out _, out float cbpm);
                        return color.MaxBpm <= 0f ? 0f : cbpm / color.MaxBpm;
                    }
                    default: return 1f;
                }
            } catch(Exception e) {
                Diag.Ignore(e);
                return 1f;
            }
        }
    }
}
