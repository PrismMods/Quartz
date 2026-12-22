using GTweens.Builders;
using GTweens.Easings;
using GTweens.Extensions;
using Quartz.Core;
using Quartz.Localization;
using Quartz.Resource;
using Quartz.UI.Factory;
using Quartz.UI.Generator;
using Quartz.UI.Objects.Impl;
using Quartz.UI.Utility;
using Quartz.Utility;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using TMPro;
namespace Quartz.UI.Search;
/// <summary>Settings search on the top bar: results drop down under the box; Enter or a click jumps to the setting.</summary>
internal static class SettingsSearch {
    private sealed class Entry {
        public int State;
        public string Text;
        public string Key;
        public string English;
        public string Section;
        public string SectionEnglish;
        public RectTransform Target;
        public SearchTip Tip;
        public bool IsCategory;
        public bool IsPage;
        public SearchText[] Label;
        public SearchText[] Context;
        public SearchText Detail;
        public int Score;
    }
    private const int MAX_RESULTS = 8;
    private const float BOX_WIDTH = 320f;
    private const float MIN_BOX_WIDTH = 160f;
    private const float POPUP_WIDTH = 480f;
    private const float ROW_HEIGHT = 40f;
    private const float ROW_SPACING = 4f;
    // Popup padding (8 + 6), the footer row and the gap above it.
    private const float POPUP_CHROME = 8f + 6f + 26f + ROW_SPACING;
    // Clear of the close button.
    private const float RIGHT_OFFSET = 66f;
    private const float INDEX_TTL_SECONDS = 10f;
    private const int MAX_LABEL_LENGTH = 60;
    private static List<Entry> cachedIndex;
    private static float cachedIndexTime;
    private static string cachedIndexLang;
    private static Entry topMatch;
    private static readonly List<Entry> shownEntries = [];
    private static int selected;
    private sealed class ResultRow {
        public RectTransform Row;
        public UIButton Button;
    }
    private static readonly List<ResultRow> resultRows = [];
    private static UIInput input;
    private static RectTransform box;
    private static RectTransform bar;
    private static RectTransform panelRect;
    private static TMP_Text wordmark;
    private static float lastBarWidth = -1f;
    private static float cachedWordmarkRight = -1f;
    private static RectTransform popup;
    private static RectTransform footer;
    private static TextMeshProUGUI footerText;
    public static void CreateBar(RectTransform topBar, RectTransform panel) {
        cachedIndex = null;
        topMatch = null;
        resultRows.Clear();
        bar = topBar;
        panelRect = panel;
        lastBarWidth = -1f;
        cachedWordmarkRight = -1f;
        Transform mark = topBar.Find("Wordmark");
        wordmark = mark != null ? mark.GetComponent<TMP_Text>() : null;
        GameObject boxObj = new("Search");
        boxObj.transform.SetParent(topBar, false);
        RectTransform boxRect = boxObj.AddComponent<RectTransform>();
        box = boxRect;
        boxRect.anchorMin = new(1f, 0.5f);
        boxRect.anchorMax = new(1f, 0.5f);
        boxRect.pivot = new(1f, 0.5f);
        boxRect.anchoredPosition = new(-RIGHT_OFFSET, 0f);
        boxRect.sizeDelta = new(BOX_WIDTH, 40f);
        input = GenerateUI.Input(
            boxRect, "", "", RunSearch, "Search",
            MainCore.Spr.Get(UISprite.MagnifyingGlass128), "search_query", 0f
        );
        input.Placeholder.gameObject.AddComponent<TextLocalization>().Init("SEARCH", "Search");
        input.InputField.characterLimit = 40;
        input.InputField.onSubmit.AddListener(_ => {
            if(topMatch != null) Go(topMatch);
        });
        input.InputField.onSelect.AddListener(RunSearch);
        // Deselect also fires on the click that picks a result, so only a click elsewhere closes the list.
        input.InputField.onDeselect.AddListener(_ => {
            if(!PointerOver(popup)) HidePopup();
        });
        popup = CreatePopup(panel, topBar.sizeDelta.y);
    }
    private static RectTransform CreatePopup(RectTransform panel, float topBarHeight) {
        GameObject obj = new("SearchResults");
        obj.transform.SetParent(panel, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = new(1f, 1f);
        rect.anchorMax = new(1f, 1f);
        rect.pivot = new(1f, 1f);
        rect.anchoredPosition = new(-RIGHT_OFFSET, -topBarHeight - 4f);
        rect.sizeDelta = new(POPUP_WIDTH, 0f);
        Image bg = obj.AddComponent<Image>();
        bg.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P2048);
        bg.type = Image.Type.Sliced;
        bg.color = UIColors.TopBar;
        GenerateUI.FitVertical(obj, ROW_SPACING).padding = new RectOffset(8, 8, 8, 6);
        footer = GenerateUI.Row(rect, 26f);
        footerText = GenerateUI.AddMutedText(footer, 15f);
        obj.SetActive(false);
        return rect;
    }
    // Per frame from UICore. Deselect can't close a list whose own background took the click, so any later press
    // elsewhere does, and so does the panel closing. Also keeps the box clear of the wordmark on narrow panels.
    internal static void Tick() {
        if(box == null) return;
        FitBox();
        if(popup == null || !popup.gameObject.activeSelf) return;
        if(input != null && input.InputField.isFocused && shownEntries.Count > 1) {
            if(Input.GetKeyDown(KeyCode.DownArrow)) Select(selected + 1);
            else if(Input.GetKeyDown(KeyCode.UpArrow)) Select(selected - 1);
        }
        if(!UICore.IsOpen || (Input.GetMouseButtonDown(0) && !PointerOver(popup) && !PointerOver(box))) HidePopup();
    }
    private static void FitBox() {
        float barWidth = bar.rect.width;
        if(cachedWordmarkRight >= 0f && Mathf.Abs(barWidth - lastBarWidth) <= 0.5f) return;
        lastBarWidth = barWidth;
        float left = cachedWordmarkRight;
        if(left < 0f) {
            if(wordmark == null) {
                left = cachedWordmarkRight = 0f;
            } else {
                float preferred = wordmark.preferredWidth;
                left = wordmark.rectTransform.anchoredPosition.x + preferred + 16f;
                if(preferred > 0f) cachedWordmarkRight = left;
            }
        }
        float width = Mathf.Clamp(barWidth - RIGHT_OFFSET - left, MIN_BOX_WIDTH, BOX_WIDTH);
        if(Mathf.Abs(box.sizeDelta.x - width) > 0.5f) box.sizeDelta = new Vector2(width, box.sizeDelta.y);
    }
    // The panel's mask clips past its bottom edge, so list only the rows that fit under the bar.
    private static int RowsThatFit() {
        float room = panelRect.rect.height + popup.anchoredPosition.y - POPUP_CHROME;
        return Mathf.Clamp(Mathf.FloorToInt((room + ROW_SPACING) / (ROW_HEIGHT + ROW_SPACING)), 1, MAX_RESULTS);
    }
    private static bool PointerOver(RectTransform rect) =>
        rect != null && rect.gameObject.activeInHierarchy
        && RectTransformUtility.RectangleContainsScreenPoint(rect, Input.mousePosition, null);
    private static void ShowPopup() {
        popup.gameObject.SetActive(true);
        popup.SetAsLastSibling();
        footer.SetAsLastSibling();
        LayoutRebuilder.ForceRebuildLayoutImmediate(popup);
    }
    internal static void HidePopup() {
        if(popup != null && popup.gameObject.activeSelf) popup.gameObject.SetActive(false);
    }
    private static void Go(Entry e) {
        HidePopup();
        input.Set("", false);
        if(EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        Navigate(e);
    }
    private static (string Local, string English) CategoryName(int state) {
        Quartz.UI.Nav.NavPage page = Quartz.UI.Nav.NavRegistry.ByState(state);
        Quartz.UI.Nav.NavCategory category = page == null ? null : Quartz.UI.Nav.NavRegistry.Category(page.CategoryKey);
        return category == null ? (null, null) : (GenerateUI.Tr(category.LocaleKey, category.Title), category.Title);
    }
    private static string TabName(int state) {
        Quartz.UI.Nav.NavPage page = Quartz.UI.Nav.NavRegistry.ByState(state);
        if(page == null) return "?";
        return page.SearchLabel != null ? page.SearchLabel() : GenerateUI.Tr(page.LocaleKey, page.Title);
    }
    private static void RunSearch(string query) {
        if(popup == null) return;
        topMatch = null;
        shownEntries.Clear();
        string[][] tokens = SearchMatcher.Tokens(query ?? "", StringUtils.Normalize);
        if(tokens.Length == 0) {
            HidePopup();
            return;
        }
        string phrase = StringUtils.Normalize(query);
        List<Entry> index = Index();
        List<Entry> matches = Match(index, tokens, phrase, false);
        if(matches.Count == 0) matches = Match(index, tokens, phrase, true);
        if(matches.Count == 0) {
            HideRowsFrom(0);
            footerText.text = GenerateUI.Tr("SEARCH_NO_RESULTS", "No results.");
            ShowPopup();
            return;
        }
        matches.Sort((a, b) => {
            if(a.Score != b.Score) return b.Score.CompareTo(a.Score);
            if(a.IsCategory != b.IsCategory) return a.IsCategory ? -1 : 1;
            if(a.Text.Length != b.Text.Length) return a.Text.Length.CompareTo(b.Text.Length);
            return string.Compare(a.Text, b.Text, StringComparison.OrdinalIgnoreCase);
        });
        int shown = Mathf.Min(matches.Count, RowsThatFit());
        for(int i = 0; i < shown; i++) {
            ShowResultRow(i, matches[i]);
            shownEntries.Add(matches[i]);
        }
        HideRowsFrom(shown);
        Select(0);
        string enter = shown > 1
            ? GenerateUI.Tr("SEARCH_ARROW_HINT", "Up/Down to pick, Enter to jump.")
            : GenerateUI.Tr("SEARCH_ENTER_HINT", "Press Enter to jump to the top result.");
        footerText.text = matches.Count > shown
            ? string.Format(GenerateUI.Tr("SEARCH_RESULTS_CAPPED", "{0} results (showing first {1})"), matches.Count, shown) + " · " + enter
            : enter;
        ShowPopup();
    }
    private static List<Entry> Match(List<Entry> index, string[][] tokens, string phrase, bool fuzzy) {
        List<Entry> matches = [];
        foreach(Entry e in index) {
            e.Score = SearchMatcher.Score(tokens, phrase, e.Label, e.Context, e.Detail, fuzzy);
            if(e.Score > 0) matches.Add(e);
        }
        return matches;
    }
    private static void ShowResultRow(int index, Entry e) {
        while(resultRows.Count <= index) {
            var row = GenerateUI.Row(popup, ROW_HEIGHT);
            var btn = GenerateUI.Button(row, null, "", "search_result", 0f).SetSecondary();
            btn.Label.overflowMode = TextOverflowModes.Ellipsis;
            btn.Label.fontSize = 17f;
            TextLocalization loc = btn.Label.GetComponent<TextLocalization>();
            if(loc != null) Object.Destroy(loc);
            resultRows.Add(new ResultRow { Row = row, Button = btn });
        }
        ResultRow slot = resultRows[index];
        string text = e.Text.Length > 60 ? e.Text[..57] + "…" : e.Text;
        string path = e.IsPage ? CategoryName(e.State).Local
            : string.IsNullOrEmpty(e.Section) ? TabName(e.State)
            : $"{TabName(e.State)} › {e.Section}";
        slot.Button.OnClick = () => Go(e);
        slot.Button.Label.text = string.IsNullOrEmpty(path) || path == text ? text : $"<alpha=#77>{path} ›<alpha=#FF> {text}";
        slot.Row.gameObject.SetActive(true);
    }
    private static void Select(int index) {
        if(shownEntries.Count == 0) return;
        selected = Mathf.Clamp(index, 0, shownEntries.Count - 1);
        topMatch = shownEntries[selected];
        for(int i = 0; i < shownEntries.Count && i < resultRows.Count; i++) {
            if(i == selected) resultRows[i].Button.SetNeutral();
            else resultRows[i].Button.SetSecondary();
        }
    }
    private static void HideRowsFrom(int from) {
        for(int i = from; i < resultRows.Count; i++)
            if(resultRows[i].Row != null) resultRows[i].Row.gameObject.SetActive(false);
    }
    private static List<Entry> Index() {
        if(cachedIndex != null
            && cachedIndexLang == MainCore.Conf.Language
            && Time.unscaledTime - cachedIndexTime < INDEX_TTL_SECONDS) {
            return cachedIndex;
        }
        cachedIndex = BuildIndex();
        bool korean = MainCore.Conf.Language == "ko-KR";
        Dictionary<int, SearchText[]> pages = [];
        foreach(Entry e in cachedIndex) {
            if(!pages.TryGetValue(e.State, out SearchText[] page))
                pages[e.State] = page = Texts(korean, TabName(e.State), Quartz.UI.Nav.NavRegistry.ByState(e.State)?.Title);
            // Label in the UI language and in English, so a Korean menu still answers "note rain".
            e.Label = Texts(korean, e.Text, e.English);
            if(e.IsPage) {
                (string local, string english) = CategoryName(e.State);
                e.Context = Texts(korean, local, english);
            } else {
                e.Context = [.. Texts(korean, e.Section, e.SectionEnglish), .. page];
            }
            string tip = null;
            if(e.Tip != null && e.Tip.Text != null) {
                try { tip = e.Tip.Text(); } catch(Exception ex) { Diag.Ignore(ex); }
            }
            e.Detail = string.IsNullOrWhiteSpace(tip) ? null : new SearchText(tip, StringUtils.Normalize);
        }
        cachedIndexTime = Time.unscaledTime;
        cachedIndexLang = MainCore.Conf.Language;
        return cachedIndex;
    }
    // Each distinct string, plus its 초성 form in Korean so "ㄴㅌ" still finds 노트 while full syllables match exactly.
    private static SearchText[] Texts(bool korean, params string[] raws) {
        List<SearchText> list = [];
        HashSet<string> seen = [];
        foreach(string raw in raws) {
            if(string.IsNullOrWhiteSpace(raw) || !seen.Add(raw)) continue;
            list.Add(new SearchText(raw, StringUtils.Normalize));
            if(!korean) continue;
            string chosung = StringUtils.NormalizeToHangulChosung(raw);
            if(chosung != raw) list.Add(new SearchText(chosung, StringUtils.Normalize));
        }
        return [.. list];
    }
    private static List<(string Key, string English, int State)> cachedRows;
    private static int cachedRowsVersion = -1;
    /// <summary>
    /// The rows of the classic pages (their page entries left out) as Lang key, English and page state, for the new menu's
    /// search. Builds every classic page not built yet; the rows are kept until NavRegistry.Version moves, since a Lang key
    /// does not depend on the language and a page state stays valid until then.
    /// </summary>
    // ponytail: classic content that changes without a Version bump goes stale, the same limit the Nav index has.
    internal static List<(string Key, string English, int State)> Rows() {
        int version = Quartz.UI.Nav.NavRegistry.Version;
        if(cachedRowsVersion != version || cachedRows == null) {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            cachedRows = [.. BuildIndex().Where(e => !e.IsPage).Select(e => (e.Key, e.English ?? e.Text, e.State))];
            cachedRowsVersion = version;
            MainCore.Log.Msg($"[perf] classic rows for the new menu's search: {cachedRows.Count} rows built in {clock.ElapsedMilliseconds} ms");
        }
        return cachedRows;
    }
    private static List<Entry> BuildIndex() {
        Quartz.UI.Factory.PageFactory.EnsureAllBuilt();
        List<Entry> list = [];
        foreach(KeyValuePair<int, RectTransform> page in UICore.Pages) {
            if(page.Value == null) continue;
            // The page itself, so a tab's name opens that tab rather than whichever row elsewhere also says it.
            Quartz.UI.Nav.NavPage nav = Quartz.UI.Nav.NavRegistry.ByState(page.Key);
            if(nav != null) {
                list.Add(new Entry {
                    State = page.Key,
                    Text = TabName(page.Key),
                    English = nav.Title,
                    Target = page.Value,
                    IsCategory = true,
                    IsPage = true,
                });
            }
            Walk(page.Value, page.Key, null, null, list);
        }
        return list;
    }
    private static void Walk(Transform t, int state, string section, string sectionEnglish, List<Entry> list) {
        for(int i = 0; i < t.childCount; i++) {
            Transform child = t.GetChild(i);
            string name = child.name;
            if(name == "List") continue;
            if(name.StartsWith("Section_")) {
                Transform header = child.Find("Header/Bar/Label");
                TMP_Text headerLabel = header != null ? header.GetComponent<TMP_Text>() : null;
                TextLocalization headerLoc = header != null ? LastLocalization(header) : null;
                string title = headerLabel != null ? headerLabel.text : name["Section_".Length..];
                string titleEnglish = headerLoc != null ? headerLoc.Default : null;
                list.Add(new Entry {
                    State = state,
                    Text = title,
                    Key = headerLoc != null ? headerLoc.Key : null,
                    English = titleEnglish,
                    Section = section,
                    SectionEnglish = sectionEnglish,
                    Target = (RectTransform)child,
                    IsCategory = true,
                });
                Transform body = child.Find("Body");
                if(body != null) Walk(body, state, title, titleEnglish, list);
                continue;
            }
            // Any localized label, whatever the control named it (ColorLabel, BindLabel…); long ones are hints, not settings,
            // and an input's placeholder ("Name") names nothing.
            if(child.TryGetComponent(out TMP_Text tmp) && LastLocalization(child) is TextLocalization loc && !IsPlaceholder(child, tmp)) {
                string text = tmp.text;
                if(!string.IsNullOrWhiteSpace(text) && text.Length <= MAX_LABEL_LENGTH) {
                    RectTransform target = RowTarget(child, state);
                    if(target != null) {
                        list.Add(new Entry {
                            State = state,
                            Text = text,
                            Key = loc.Key,
                            English = loc.Default,
                            Section = section,
                            SectionEnglish = sectionEnglish,
                            Target = target,
                            Tip = target.GetComponentInChildren<SearchTip>(true),
                        });
                    }
                }
            }
            Walk(child, state, section, sectionEnglish, list);
        }
    }
    // A page built and walked in one frame can still hold a TextLocalization Init is about to destroy; Init keeps the last.
    private static TextLocalization LastLocalization(Transform t) {
        TextLocalization[] all = t.GetComponents<TextLocalization>();
        return all.Length > 0 ? all[^1] : null;
    }
    private static bool IsPlaceholder(Transform label, TMP_Text tmp) =>
        label.parent != null && label.parent.TryGetComponent(out TMP_InputField field) && ReferenceEquals(field.placeholder, tmp);
    private static RectTransform RowTarget(Transform label, int state) {
        RectTransform page = UICore.Pages[state];
        Transform cur = label;
        while(cur.parent != null && cur != page) {
            if(cur.parent.GetComponent<VerticalLayoutGroup>() != null) return cur as RectTransform;
            cur = cur.parent;
        }
        return null;
    }
    private static void Navigate(Entry e) {
        if(e.Target == null) return;
        // Open what the row sits in, outermost first: a tab that only shows it on demand, then collapsed sections.
        SearchReveal[] reveals = e.Target.GetComponentsInParent<SearchReveal>(true);
        for(int i = reveals.Length - 1; i >= 0; i--) {
            try { reveals[i].Reveal?.Invoke(); } catch(Exception ex) { Diag.Warn(ex, "Search/Reveal"); }
        }
        foreach(GenerateUI.CollapsibleSection s in GenerateUI.Sections) {
            if(s.Body == null) continue;
            if(e.Target == s.Section || e.Target.IsChildOf(s.Body)) s.SetExpanded(true, false, false);
        }
        MenuFactory.SetState(e.State);
        if(e.IsPage) {
            UIScrollController pageScroll = e.Target.GetComponentInChildren<UIScrollController>(true);
            if(pageScroll != null) pageScroll.ScrollTo(0f);
            return;
        }
        // Innermost scroller brings the row into view, each outer one brings the inner scroller's viewport.
        RectTransform focus = e.Target;
        foreach(UIScrollController scroller in e.Target.GetComponentsInParent<UIScrollController>(true)) {
            if(scroller.content == null) continue;
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroller.content);
            Vector3 worldCenter = focus.TransformPoint(focus.rect.center);
            float localY = scroller.content.InverseTransformPoint(worldCenter).y;
            scroller.ScrollTo(-localY - focus.rect.height * 0.5f - 8f);
            if(scroller.viewport != null) focus = scroller.viewport;
        }
        Flash(e.Target);
    }
    // Blink, hold, fade: a single soft fade was easy to miss.
    private static void Flash(RectTransform target) {
        GameObject flash = new("SearchFlash");
        flash.transform.SetParent(target, false);
        RectTransform rect = flash.AddComponent<RectTransform>();
        // Rows with a layout group would otherwise lay the flash out as one more cell.
        flash.AddComponent<LayoutElement>().ignoreLayout = true;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Image img = flash.AddComponent<Image>();
        img.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P2048);
        img.type = Image.Type.Sliced;
        Color accent = UIColors.ObjectActive;
        img.color = new Color(accent.r, accent.g, accent.b, 0.55f);
        img.raycastTarget = false;
        GTweens.Tweens.GTween Alpha(float to, float duration) => GTweenExtensions.Tween(
            () => img == null ? 0f : img.color.a,
            a => {
                if(img == null) return;
                Color c = img.color;
                c.a = a;
                img.color = c;
            },
            to,
            duration
        ).SetEasing(Easing.OutSine);
        var seq = GTweenSequenceBuilder.New()
            .AppendTime(0.2f)
            .Append(Alpha(0.1f, 0.18f))
            .Append(Alpha(0.55f, 0.18f))
            .AppendTime(0.9f)
            .Append(Alpha(0f, 1f))
            .AppendCallback(() => {
                if(flash != null) Object.Destroy(flash);
            })
            .Build();
        MainCore.TC.Play(seq);
    }
}
