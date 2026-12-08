using System.Diagnostics;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Utility;
// A vertical list that only keeps the rows around the viewport alive.
// Refill it with Begin/Add/End: rows whose key and signature did not change stay as they are.
internal sealed class VirtualList : MonoBehaviour {
    // Built ahead of the view, and kept behind it, in content units.
    private const float BuildMargin = 300f;
    private const float KeepMargin = 900f;
    private const double BuildMillis = 4.0;
    private sealed class Row {
        public string Key, Signature;
        public float Height, Top, PlacedExtent;
        public Action<RectTransform> Build;
        public RectTransform Rect;
        public LayoutElement Size;
        // Out of date: stays on screen until its turn to be rebuilt.
        public bool Stale;
        public float Extent => Rect == null || Stale ? Height : Size.preferredHeight;
    }
    private RectTransform content, viewport;
    private float spacing;
    private List<Row> rows = [], previous = [];
    private readonly List<Row> liveRows = [];
    private readonly Dictionary<string, Row> byKey = new(StringComparer.Ordinal);
    private readonly HashSet<string> taken = new(StringComparer.Ordinal);
    private bool dirty;
    private bool hasPending;
    private float lastScrollY = float.NaN;
    private float lastViewHeight = -1f;
    private float lastViewWidth = -1f;
    internal static VirtualList Attach(RectTransform content, RectTransform viewport, float spacing) {
        VirtualList list = content.gameObject.AddComponent<VirtualList>();
        list.content = content;
        list.viewport = viewport;
        list.spacing = spacing;
        return list;
    }
    internal void Begin() {
        (rows, previous) = (previous, rows);
        rows.Clear();
        taken.Clear();
        byKey.Clear();
        foreach(Row row in previous) byKey[row.Key] = row;
    }
    // Everything the row shows has to be in its signature. The row's height is fixed unless a GrowRow inside changes it.
    internal void Add(string key, string signature, float height, Action<RectTransform> build) {
        string unique = key;
        for(int i = 2; !taken.Add(unique); i++) unique = key + "~" + i;
        Row row = new() { Key = unique, Signature = signature, Height = height, Build = build };
        if(byKey.TryGetValue(unique, out Row old)) {
            byKey.Remove(unique);
            row.Rect = old.Rect;
            row.Size = old.Size;
            row.PlacedExtent = old.PlacedExtent;
            row.Stale = old.Rect != null && (old.Stale || old.Signature != signature);
            if(old.Rect != null) {
                int idx = liveRows.IndexOf(old);
                if(idx >= 0) liveRows[idx] = row;
                else liveRows.Add(row);
            }
        }
        rows.Add(row);
    }
    internal void End() {
        foreach(Row gone in byKey.Values) Drop(gone);
        byKey.Clear();
        previous.Clear();
        dirty = true;
        Place();
        Sync();
    }
    private void LateUpdate() {
        if(content == null || viewport == null) return;
        Rect viewRect = viewport.rect;
        float scrollY = content.anchoredPosition.y;
        bool needsPlace = dirty || LiveHeightChanged();
        bool needsSync = needsPlace || hasPending
            || scrollY != lastScrollY
            || viewRect.height != lastViewHeight
            || viewRect.width != lastViewWidth;
        if(!needsSync) return;
        if(needsPlace) Place();
        Sync();
    }
    private bool LiveHeightChanged() {
        for(int i = 0; i < liveRows.Count; i++) {
            Row row = liveRows[i];
            if(row.Rect != null && !Mathf.Approximately(row.Extent, row.PlacedExtent)) return true;
        }
        return false;
    }
    private void Place() {
        dirty = false;
        float top = 0f;
        foreach(Row row in rows) {
            float extent = row.Extent;
            row.Top = top;
            if(row.Rect != null) {
                row.PlacedExtent = extent;
                Position(row, extent);
            }
            top += extent + spacing;
        }
        float total = Mathf.Max(0f, top - spacing);
        if(!Mathf.Approximately(content.sizeDelta.y, total)) content.sizeDelta = new Vector2(content.sizeDelta.x, total);
    }
    private static void Position(Row row, float extent) {
        Vector2 at = new(0f, -row.Top), size = new(0f, extent);
        if(row.Rect.anchoredPosition != at) row.Rect.anchoredPosition = at;
        if(row.Rect.sizeDelta != size) row.Rect.sizeDelta = size;
    }
    private void Sync() {
        Rect viewRect = viewport.rect;
        float view = viewRect.height;
        lastScrollY = content.anchoredPosition.y;
        lastViewHeight = view;
        lastViewWidth = viewRect.width;
        if(view <= 1f) {
            hasPending = rows.Count > 0;
            return;
        }
        float top = Mathf.Clamp(lastScrollY, 0f, Mathf.Max(0f, content.sizeDelta.y - view));
        float bottom = top + view;
        long started = Stopwatch.GetTimestamp();
        Row ahead = null;
        bool waiting = false;
        foreach(Row row in rows) {
            // Distance to the view; 0 while any part of the row is in it.
            float away = Mathf.Max(0f, Mathf.Max(top - (row.Top + row.Extent), row.Top - bottom));
            if(away > KeepMargin) {
                Drop(row);
                continue;
            }
            if(row.Rect != null && !row.Stale) continue;
            if(away > 0f) {
                if(away <= BuildMargin) ahead ??= row;
                continue;
            }
            if(waiting) continue;
            Create(row);
            waiting = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency >= BuildMillis;
        }
        // One row ahead per frame, once everything in view is up.
        if(ahead != null && Stopwatch.GetTimestamp() - started < Stopwatch.Frequency / 1000) Create(ahead);
        hasPending = waiting || ahead != null;
    }
    private void Create(Row row) {
        Drop(row);
        GameObject obj = new(row.Key);
        obj.transform.SetParent(content, false);
        row.Rect = obj.AddComponent<RectTransform>();
        row.Rect.anchorMin = new Vector2(0f, 1f);
        row.Rect.anchorMax = Vector2.one;
        row.Rect.pivot = new Vector2(0.5f, 1f);
        row.Size = obj.AddComponent<LayoutElement>();
        row.Size.minHeight = row.Size.preferredHeight = row.Height;
        row.PlacedExtent = row.Height;
        liveRows.Add(row);
        Position(row, row.Height);
        row.Build(row.Rect);
    }
    private void Drop(Row row) {
        row.Stale = false;
        if(row.Rect == null) return;
        liveRows.Remove(row);
        // Destroy waits for the end of the frame; the row must not be drawn until then.
        row.Rect.gameObject.SetActive(false);
        Destroy(row.Rect.gameObject);
        row.Rect = null;
        row.Size = null;
    }
}
