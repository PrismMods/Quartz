using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Object = UnityEngine.Object;
using Quartz.Compat.Game;
namespace Quartz.UI.Utility;
public static class TMPTextShadow {
    private const string RootName = "__QuartzTextShadow";
    private static readonly ConditionalWeakTable<TextMeshProUGUI, ShadowRoot> rootCache = new();
    public static bool UseMaterialUnderlay;
    public static float UnderlayOffsetScale = 6f;
    public static void Apply(
        TextMeshProUGUI text,
        bool enabled,
        float offsetX,
        float offsetY,
        float softness,
        Color color,
        bool isolateCanvas = false
    ) {
        if(text == null) return;
        bool on = enabled && color.a > 0.001f && text.gameObject.activeSelf;
        if(!on) {
            if(!rootCache.TryGetValue(text, out ShadowRoot existing)) return;
            if(existing == null || existing.Rect == null) {
                rootCache.Remove(text);
                return;
            }
            if(UseMaterialUnderlay && !isolateCanvas) {
                if(existing.Rect.gameObject.activeSelf) existing.Rect.gameObject.SetActive(false);
                ApplyUnderlay(text, existing, false, offsetX, offsetY, softness, color);
                return;
            }
            DisableUnderlay(text, existing);
            if(existing.Group != null) {
                if(existing.Group.alpha != 0f) existing.Group.alpha = 0f;
            } else if(existing.Rect.gameObject.activeSelf) {
                existing.Rect.gameObject.SetActive(false);
            }
            return;
        }
        ShadowRoot root = GetOrCreateRoot(text);
        if(root == null) return;
        if(UseMaterialUnderlay && !isolateCanvas) {
            if(root.Rect.gameObject.activeSelf) root.Rect.gameObject.SetActive(false);
            ApplyUnderlay(text, root, true, offsetX, offsetY, softness, color);
            return;
        }
        DisableUnderlay(text, root);
        RectTransform shadowRoot = root.Rect;
        if(isolateCanvas && shadowRoot.GetComponent<Canvas>() == null)
            shadowRoot.gameObject.AddComponent<Canvas>().overrideSorting = false;
        if(root.Group == null) {
            root.Group = shadowRoot.gameObject.GetComponent<CanvasGroup>()
                ?? shadowRoot.gameObject.AddComponent<CanvasGroup>();
            root.Group.interactable = false;
            root.Group.blocksRaycasts = false;
        }
        if(!shadowRoot.gameObject.activeSelf) shadowRoot.gameObject.SetActive(true);
        if(root.Group.alpha != 1f) root.Group.alpha = 1f;
        SyncRootRect(text.rectTransform, shadowRoot);
        KeepRootBehindTarget(text, shadowRoot);
        float soft = Mathf.Clamp(softness, 0f, 50f);
        int layerCount = soft > 0.001f ? 9 : 1;
        string srcText = text.text;
        if(!ReferenceEquals(srcText, root.LastSourceText)) {
            bool same = string.Equals(srcText, root.LastSourceText, StringComparison.Ordinal);
            root.LastSourceText = srcText;
            if(!same) root.StrippedText = StripColorKeepAlpha(srcText);
        }
        ShadowState state = ShadowState.Capture(text, root.StrippedText, layerCount, offsetX, offsetY, soft, color);
        if(root.HasSynced && root.Layers.Count >= layerCount && root.Layers[0] != null && root.Synced.Matches(in state))
            return;
        int prevLayerCount = root.HasSynced ? root.Synced.LayerCount : 0;
        bool wrapChanged = !root.HasSynced || root.Synced.Wrap != state.Wrap;
        EnsureLayerCount(root, layerCount);
        Vector2 baseOffset = new(offsetX, offsetY);
        float spread = soft * 0.25f;
        List<TextMeshProUGUI> layers = root.Layers;
        for(int i = 0; i < layers.Count; i++) {
            TextMeshProUGUI layer = layers[i];
            if(layer == null) continue;
            bool active = i < layerCount;
            if(layer.gameObject.activeSelf != active) layer.gameObject.SetActive(active);
            if(!active) continue;
            Color layerColor = color;
            Vector2 layerOffset = baseOffset;
            if(i > 0) {
                layerOffset += SoftnessOffset(i - 1, spread);
                layerColor.a *= 0.28f;
            }
            SyncLayer(layer, layerColor, layerOffset, in state, wrapChanged || i >= prevLayerCount);
        }
        root.HasSynced = true;
        root.Synced = state;
    }
    public static void Remove(TextMeshProUGUI text) {
        if(text == null) return;
        rootCache.Remove(text);
        ShadowLink link = text.GetComponent<ShadowLink>();
        if(link == null) return;
        if(link.Root != null) Object.Destroy(link.Root.gameObject);
        Object.Destroy(link);
    }
    private static ShadowRoot GetOrCreateRoot(TextMeshProUGUI text) {
        if(rootCache.TryGetValue(text, out ShadowRoot cached)) {
            if(cached != null && cached.Rect != null) return cached;
            rootCache.Remove(text);
        }
        ShadowLink link = text.GetComponent<ShadowLink>();
        if(link != null && link.Root != null && link.Root.Rect != null) {
            rootCache.AddOrUpdate(text, link.Root);
            return link.Root;
        }
        Transform parent = text.transform.parent;
        if(parent == null) return null;
        ShadowRoot root = null;
        foreach(Transform child in parent) {
            ShadowRoot marker = child.GetComponent<ShadowRoot>();
            if(marker != null && marker.Target == text) {
                root = marker;
                root.Rect = (RectTransform)child;
                RebuildLayerCache(root);
                break;
            }
        }
        if(root == null) {
            GameObject obj = new(RootName);
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.AddComponent<RectTransform>();
            LayoutElement le = obj.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            root = obj.AddComponent<ShadowRoot>();
            root.Target = text;
            root.Rect = rect;
            KeepRootBehindTarget(text, rect);
        }
        if(link == null) link = text.gameObject.AddComponent<ShadowLink>();
        link.Root = root;
        rootCache.AddOrUpdate(text, root);
        return root;
    }
    private static void RebuildLayerCache(ShadowRoot root) {
        root.Layers.Clear();
        root.HasSynced = false;
        for(int i = 0; i < root.Rect.childCount; i++) {
            TextMeshProUGUI tmp = root.Rect.GetChild(i).GetComponent<TextMeshProUGUI>();
            if(tmp != null) root.Layers.Add(tmp);
        }
    }
    private static void EnsureLayerCount(ShadowRoot root, int count) {
        while(root.Layers.Count < count) {
            GameObject obj = new("Layer");
            obj.transform.SetParent(root.Rect, false);
            RectTransform rect = obj.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
            tmp.raycastTarget = false;
            tmp.canvasRenderer.cullTransparentMesh = true;
            root.Layers.Add(tmp);
        }
    }
    private static void KeepRootBehindTarget(TextMeshProUGUI text, RectTransform root) {
        int rootIndex = root.GetSiblingIndex();
        int textIndex = text.transform.GetSiblingIndex();
        if(rootIndex > textIndex) root.SetSiblingIndex(textIndex);
        else if(rootIndex < textIndex - 1) root.SetSiblingIndex(textIndex - 1);
    }
    private static void SyncRootRect(RectTransform source, RectTransform root) {
        Vector2 v = source.anchorMin;
        if(root.anchorMin != v) root.anchorMin = v;
        v = source.anchorMax;
        if(root.anchorMax != v) root.anchorMax = v;
        v = source.pivot;
        if(root.pivot != v) root.pivot = v;
        Vector3 scale = source.localScale;
        if(root.localScale != scale) root.localScale = scale;
        Quaternion rot = source.localRotation;
        if(!root.localRotation.Equals(rot)) root.localRotation = rot;
        v = source.offsetMin;
        if(root.offsetMin != v) root.offsetMin = v;
        v = source.offsetMax;
        if(root.offsetMax != v) root.offsetMax = v;
    }
    private static void SyncLayer(TextMeshProUGUI layer, Color color, Vector2 offset, in ShadowState state, bool syncWrap) {
        RectTransform rect = layer.rectTransform;
        if(rect.anchorMin != Vector2.zero) rect.anchorMin = Vector2.zero;
        if(rect.anchorMax != Vector2.one) rect.anchorMax = Vector2.one;
        if(rect.pivot != state.Pivot) rect.pivot = state.Pivot;
        if(rect.localScale != Vector3.one) rect.localScale = Vector3.one;
        if(!rect.localRotation.Equals(Quaternion.identity)) rect.localRotation = Quaternion.identity;
        if(rect.offsetMin != offset) rect.offsetMin = offset;
        if(rect.offsetMax != offset) rect.offsetMax = offset;
        if(layer.font != state.Font) layer.font = state.Font;
        if(!ReferenceEquals(layer.text, state.StrippedText)) layer.text = state.StrippedText;
        if(layer.fontSize != state.FontSize) layer.fontSize = state.FontSize;
        if(layer.fontStyle != state.FontStyle) layer.fontStyle = state.FontStyle;
        if(layer.alignment != state.Alignment) layer.alignment = state.Alignment;
        if(layer.color != color) layer.color = color;
        if(layer.lineSpacing != state.LineSpacing) layer.lineSpacing = state.LineSpacing;
        if(layer.characterSpacing != state.CharacterSpacing) layer.characterSpacing = state.CharacterSpacing;
        if(layer.wordSpacing != state.WordSpacing) layer.wordSpacing = state.WordSpacing;
        if(layer.paragraphSpacing != state.ParagraphSpacing) layer.paragraphSpacing = state.ParagraphSpacing;
        if(layer.richText != state.RichText) layer.richText = state.RichText;
        if(syncWrap && TextCompat.GetWrap(layer) != state.Wrap) TextCompat.SetWrap(layer, state.Wrap);
        if(layer.overflowMode != state.OverflowMode) layer.overflowMode = state.OverflowMode;
        if(layer.enableAutoSizing != state.AutoSizing) layer.enableAutoSizing = state.AutoSizing;
        if(layer.fontSizeMin != state.FontSizeMin) layer.fontSizeMin = state.FontSizeMin;
        if(layer.fontSizeMax != state.FontSizeMax) layer.fontSizeMax = state.FontSizeMax;
        if(layer.margin != state.Margin) layer.margin = state.Margin;
        if(layer.raycastTarget) layer.raycastTarget = false;
    }
    private static string StripColorKeepAlpha(string s) {
        if(string.IsNullOrEmpty(s)) return s;
        int i = s.IndexOf('<');
        if(i < 0) return s;
        int len = s.Length;
        StringBuilder sb = null;
        int copyFrom = 0;
        while(i >= 0) {
            int p = i + 1;
            if(p < len && s[p] == '/') p++;
            if(p + 5 <= len
                && (s[p] | 0x20) == 'c' && (s[p + 1] | 0x20) == 'o' && (s[p + 2] | 0x20) == 'l'
                && (s[p + 3] | 0x20) == 'o' && (s[p + 4] | 0x20) == 'r') {
                int close = s.IndexOf('>', p + 5);
                if(close < 0) break;
                sb ??= new StringBuilder(len);
                if(i > copyFrom) sb.Append(s, copyFrom, i - copyFrom);
                AppendColorTagAlpha(sb, s, i, close);
                copyFrom = close + 1;
                i = s.IndexOf('<', copyFrom);
            } else {
                i = s.IndexOf('<', i + 1);
            }
        }
        if(sb == null) return s;
        if(copyFrom < len) sb.Append(s, copyFrom, len - copyFrom);
        return sb.ToString();
    }
    private static void AppendColorTagAlpha(StringBuilder sb, string s, int tagStart, int tagEnd) {
        int eq = s.IndexOf('=', tagStart, tagEnd - tagStart);
        if(eq < 0) {
            sb.Append("<alpha=#FF>");
            return;
        }
        int start = eq + 1, end = tagEnd;
        while(start < end && char.IsWhiteSpace(s[start])) start++;
        while(end > start && char.IsWhiteSpace(s[end - 1])) end--;
        while(start < end && (s[start] == '"' || s[start] == '\'')) start++;
        while(end > start && (s[end - 1] == '"' || s[end - 1] == '\'')) end--;
        if(start >= end || s[start] != '#') {
            sb.Append("<alpha=#FF>");
            return;
        }
        int hexStart = start + 1, hexLen = end - hexStart;
        if(hexLen >= 8) sb.Append("<alpha=#").Append(s[hexStart + 6]).Append(s[hexStart + 7]).Append('>');
        else if(hexLen is 4 or 5) {
            char a = s[hexStart + 3];
            sb.Append("<alpha=#").Append(a).Append(a).Append('>');
        } else sb.Append("<alpha=#FF>");
    }
    private static Vector2 SoftnessOffset(int index, float spread) {
        if(spread <= 0.001f) return Vector2.zero;
        return index switch {
            0 => new Vector2(spread, 0f),
            1 => new Vector2(-spread, 0f),
            2 => new Vector2(0f, spread),
            3 => new Vector2(0f, -spread),
            4 => new Vector2(spread, spread),
            5 => new Vector2(spread, -spread),
            6 => new Vector2(-spread, spread),
            _ => new Vector2(-spread, -spread),
        };
    }
    private const float UnderlayPaddingEpsilon = 0.01f;
    private static Material ResolveMaterial(TextMeshProUGUI text, ShadowRoot root) {
        Material cached = root.MatInstance;
        if(cached != null && ReferenceEquals(text.fontSharedMaterial, cached)) return cached;
        Material mat = text.fontMaterial;
        root.MatInstance = mat;
        return mat;
    }
    private static void ApplyUnderlay(
        TextMeshProUGUI text, ShadowRoot root, bool on, float offsetX, float offsetY, float softness, Color color
    ) {
        Material shared = text.fontSharedMaterial;
        if(shared == null) return;
        if(!on) {
            if(!ReferenceEquals(shared, root.UnderlayAppliedMat)) return;
            Material off = ResolveMaterial(text, root);
            if(off != null) off.DisableKeyword("UNDERLAY_ON");
            ReleaseExtraPadding(text, root);
            root.UnderlayAppliedMat = null;
            root.UnderlayDisabledMat = null;
            root.UnderlayKeywordMat = null;
            return;
        }
        float fs = text.fontSize <= 0f ? 1f : text.fontSize;
        float ux = Mathf.Clamp(offsetX / fs * UnderlayOffsetScale, -1f, 1f);
        float uy = Mathf.Clamp(offsetY / fs * UnderlayOffsetScale, -1f, 1f);
        float us = Mathf.Clamp01(Mathf.Max(0f, softness) / fs * UnderlayOffsetScale);
        bool sameMat = ReferenceEquals(shared, root.UnderlayAppliedMat);
        if(sameMat
           && ux == root.UnderlayAppliedX && uy == root.UnderlayAppliedY
           && us == root.UnderlayAppliedSoftness
           && color == root.UnderlayAppliedColor) return;
        Material mat = ResolveMaterial(text, root);
        if(mat == null) return;
        if(!ReferenceEquals(mat, root.UnderlayKeywordMat)) {
            mat.EnableKeyword("UNDERLAY_ON");
            mat.DisableKeyword("UNDERLAY_INNER");
            root.UnderlayKeywordMat = mat;
        }
        if(!sameMat || color != root.UnderlayAppliedColor) mat.SetColor("_UnderlayColor", color);
        if(!text.extraPadding) {
            text.extraPadding = true;
            root.OwnsExtraPadding = true;
        }
        mat.SetFloat("_UnderlayOffsetX", ux);
        mat.SetFloat("_UnderlayOffsetY", uy);
        mat.SetFloat("_UnderlaySoftness", us);
        mat.SetFloat("_UnderlayDilate", 0f);
        if(!sameMat
           || Mathf.Abs(ux - root.UnderlayPaddedX) > UnderlayPaddingEpsilon
           || Mathf.Abs(uy - root.UnderlayPaddedY) > UnderlayPaddingEpsilon
           || Mathf.Abs(us - root.UnderlayPaddedSoftness) > UnderlayPaddingEpsilon) {
            text.UpdateMeshPadding();
            root.UnderlayPaddedX = ux;
            root.UnderlayPaddedY = uy;
            root.UnderlayPaddedSoftness = us;
        }
        root.UnderlayAppliedMat = text.fontSharedMaterial;
        root.UnderlayAppliedX = ux;
        root.UnderlayAppliedY = uy;
        root.UnderlayAppliedSoftness = us;
        root.UnderlayAppliedColor = color;
        root.UnderlayDisabledMat = null;
    }
    private static void ReleaseExtraPadding(TextMeshProUGUI text, ShadowRoot root) {
        if(!root.OwnsExtraPadding) return;
        root.OwnsExtraPadding = false;
        text.extraPadding = false;
    }
    private static void DisableUnderlay(TextMeshProUGUI text, ShadowRoot root) {
        Material shared = text.fontSharedMaterial;
        if(shared == null || ReferenceEquals(shared, root.UnderlayDisabledMat)) return;
        Material mat = ResolveMaterial(text, root);
        if(mat == null) return;
        mat.DisableKeyword("UNDERLAY_ON");
        mat.DisableKeyword("UNDERLAY_INNER");
        mat.SetFloat("_UnderlayOffsetX", 0f);
        mat.SetFloat("_UnderlayOffsetY", 0f);
        mat.SetFloat("_UnderlaySoftness", 0f);
        mat.SetFloat("_UnderlayDilate", 0f);
        ReleaseExtraPadding(text, root);
        root.UnderlayDisabledMat = text.fontSharedMaterial;
        root.UnderlayAppliedMat = null;
        root.UnderlayKeywordMat = null;
    }
    private struct ShadowState {
        public int LayerCount;
        public float OffsetX, OffsetY, Softness, FontSize, LineSpacing, CharacterSpacing, WordSpacing, ParagraphSpacing, FontSizeMin, FontSizeMax;
        public Color Color;
        public Vector2 Pivot;
        public TMP_FontAsset Font;
        public string StrippedText;
        public FontStyles FontStyle;
        public TextAlignmentOptions Alignment;
        public bool RichText, Wrap, AutoSizing;
        public TextOverflowModes OverflowMode;
        public Vector4 Margin;
        public static ShadowState Capture(
            TextMeshProUGUI text, string strippedText, int layerCount, float offsetX, float offsetY, float soft, Color color
        ) => new() {
            LayerCount = layerCount, OffsetX = offsetX, OffsetY = offsetY, Softness = soft, Color = color,
            Pivot = text.rectTransform.pivot, Font = text.font, StrippedText = strippedText,
            FontSize = text.fontSize, FontStyle = text.fontStyle, Alignment = text.alignment,
            LineSpacing = text.lineSpacing, CharacterSpacing = text.characterSpacing,
            WordSpacing = text.wordSpacing, ParagraphSpacing = text.paragraphSpacing,
            RichText = text.richText, Wrap = TextCompat.GetWrap(text), OverflowMode = text.overflowMode,
            AutoSizing = text.enableAutoSizing, FontSizeMin = text.fontSizeMin, FontSizeMax = text.fontSizeMax,
            Margin = text.margin,
        };
        public readonly bool Matches(in ShadowState o) =>
            LayerCount == o.LayerCount && OffsetX == o.OffsetX && OffsetY == o.OffsetY && Softness == o.Softness
            && Color == o.Color && Pivot == o.Pivot && ReferenceEquals(Font, o.Font)
            && ReferenceEquals(StrippedText, o.StrippedText) && FontSize == o.FontSize && FontStyle == o.FontStyle
            && Alignment == o.Alignment && LineSpacing == o.LineSpacing && CharacterSpacing == o.CharacterSpacing
            && WordSpacing == o.WordSpacing && ParagraphSpacing == o.ParagraphSpacing && RichText == o.RichText
            && Wrap == o.Wrap && OverflowMode == o.OverflowMode && AutoSizing == o.AutoSizing
            && FontSizeMin == o.FontSizeMin && FontSizeMax == o.FontSizeMax && Margin == o.Margin;
    }
    private sealed class ShadowRoot : MonoBehaviour {
        public TextMeshProUGUI Target;
        public RectTransform Rect;
        public Material UnderlayDisabledMat, UnderlayAppliedMat, UnderlayKeywordMat, MatInstance;
        public float UnderlayAppliedX, UnderlayAppliedY, UnderlayPaddedX, UnderlayPaddedY, UnderlayAppliedSoftness, UnderlayPaddedSoftness;
        public Color UnderlayAppliedColor;
        public bool OwnsExtraPadding;
        public CanvasGroup Group;
        public string LastSourceText, StrippedText;
        public bool HasSynced;
        public ShadowState Synced;
        public readonly List<TextMeshProUGUI> Layers = new();
    }
    private sealed class ShadowLink : MonoBehaviour {
        public ShadowRoot Root;
    }
}
