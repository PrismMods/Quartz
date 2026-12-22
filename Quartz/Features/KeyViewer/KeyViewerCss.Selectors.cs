#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
namespace Quartz.Features.KeyViewer;
public sealed partial class KeyViewerStylesheet {
    private static readonly HashSet<string> EmptyClasses = new(StringComparer.OrdinalIgnoreCase);
    private const int ResolveCacheCap = 256;
    private CssKeyStyleSet? _defaultKey;
    private CssCounterStyleSet? _defaultCounter;
    private CssGraphStyle? _defaultGraph;
    private Dictionary<string, (CssKeyStyleSet Key, CssCounterStyleSet Counter)>? _resolvedCache;
    private Dictionary<string, CssGraphStyle>? _graphCache;
    public CssKeyStyleSet ResolveKey(string? className) {
        ResolveKeyAndCounter(className, out CssKeyStyleSet key, out _);
        return key;
    }
    public CssCounterStyleSet ResolveCounter(string? className) {
        ResolveKeyAndCounter(className, out _, out CssCounterStyleSet counter);
        return counter;
    }
    internal void ResolveKeyAndCounter(string? className, out CssKeyStyleSet key, out CssCounterStyleSet counter) {
        if(string.IsNullOrWhiteSpace(className)) {
            key = _defaultKey ??= ResolveKey(EmptyClasses);
            counter = _defaultCounter ??= ResolveCounter(EmptyClasses);
            return;
        }
        _resolvedCache ??= new Dictionary<string, (CssKeyStyleSet, CssCounterStyleSet)>(StringComparer.Ordinal);
        if(_resolvedCache.TryGetValue(className!, out (CssKeyStyleSet Key, CssCounterStyleSet Counter) cached)) {
            key = cached.Key;
            counter = cached.Counter;
            return;
        }
        HashSet<string> classes = ClassSet(className);
        key = ResolveKey(classes);
        counter = ResolveCounter(classes);
        if(_resolvedCache.Count >= ResolveCacheCap) _resolvedCache.Clear();
        _resolvedCache[className!] = (key, counter);
    }
    private CssKeyStyleSet ResolveKey(HashSet<string> classes) {
        var set = new CssKeyStyleSet();
        if(_keyIdle.HasAnyFor(classes)) MapKey(_keyIdle.Flatten(classes), set.Idle);
        if(_keyActive.HasAnyFor(classes)) MapKey(_keyActive.Flatten(classes), set.Active);
        if(_beforeIdle.HasAnyFor(classes)) set.Idle.Before = MapLayer(_beforeIdle.Flatten(classes));
        if(_beforeActive.HasAnyFor(classes)) set.Active.Before = MapLayer(_beforeActive.Flatten(classes));
        if(_afterIdle.HasAnyFor(classes)) set.Idle.After = MapLayer(_afterIdle.Flatten(classes));
        if(_afterActive.HasAnyFor(classes)) set.Active.After = MapLayer(_afterActive.Flatten(classes));
        return set;
    }
    private CssCounterStyleSet ResolveCounter(HashSet<string> classes) {
        var set = new CssCounterStyleSet();
        if(_ctrIdle.HasAnyFor(classes)) MapCounter(_ctrIdle.Flatten(classes), set.Idle);
        if(_ctrActive.HasAnyFor(classes)) MapCounter(_ctrActive.Flatten(classes), set.Active);
        return set;
    }
    public CssGraphStyle ResolveGraph(string? className) {
        if(_graph.IsEmpty) return _defaultGraph ??= new CssGraphStyle();
        if(string.IsNullOrWhiteSpace(className)) {
            if(_defaultGraph != null) return _defaultGraph;
            var defStyle = new CssGraphStyle();
            if(_graph.HasAnyFor(EmptyClasses)) MapGraph(_graph.Flatten(EmptyClasses), defStyle);
            return _defaultGraph = defStyle;
        }
        _graphCache ??= new Dictionary<string, CssGraphStyle>(StringComparer.Ordinal);
        if(_graphCache.TryGetValue(className!, out CssGraphStyle? cached)) return cached;
        var style = new CssGraphStyle();
        HashSet<string> classes = ClassSet(className);
        if(_graph.HasAnyFor(classes)) MapGraph(_graph.Flatten(classes), style);
        if(_graphCache.Count >= ResolveCacheCap) _graphCache.Clear();
        _graphCache[className!] = style;
        return style;
    }
    private static bool HasGraphVar(Dictionary<string, string> decls) {
        foreach(string key in decls.Keys) {
            if(key.StartsWith("--graph-", StringComparison.Ordinal)) { return true; }
        }
        return false;
    }
    private static void MapGraph(Dictionary<string, string> d, CssGraphStyle s) {
        foreach(KeyValuePair<string, string> kv in d) {
            switch(kv.Key) {
                case "--graph-bg":
                    if(TryParseColor(kv.Value, out CssColor bg)) { s.Bg = bg; }
                    break;
                case "--graph-border":
                    ParseGraphBorder(kv.Value, s);
                    break;
                case "--graph-radius":
                    if(TryLen(kv.Value, out float r)) { s.Radius = r; }
                    break;
                case "--graph-color":
                    if(TryParseColor(kv.Value, out CssColor c)) { s.Color = c; }
                    break;
            }
        }
    }
    private static void ParseGraphBorder(string v, CssGraphStyle s) => ParseBorderCore(v, ref s.BorderWidth, ref s.BorderColor);
    private static HashSet<string> ClassSet(string? className) {
        if(string.IsNullOrWhiteSpace(className)) return EmptyClasses;
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(string c in className!.Split(Space, StringSplitOptions.RemoveEmptyEntries)) { set.Add(c); }
        return set;
    }
}
