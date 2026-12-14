using Newtonsoft.Json.Linq;
using Quartz.Core;
namespace Quartz.IO;
public static partial class IOUtils {
    private static JToken Lookup(JToken token, string key) => token is JObject obj ? obj[key] : token?[key];
    public static T Read<T>(JToken token, string key, T fallback) {
        JToken value = Lookup(token, key);
        if(value == null) return fallback;
        try {
            return value.Value<T>();
        } catch(Exception e) {
            Diag.Ignore(e);
            return fallback;
        }
    }
    public static bool Read(JToken token, string key, bool fallback) {
        JToken value = Lookup(token, key);
        if(value == null) return fallback;
        if(value is JValue { Value: bool b }) return b;
        try {
            return value.Value<bool>();
        } catch(Exception e) {
            Diag.Ignore(e);
            return fallback;
        }
    }
    public static int Read(JToken token, string key, int fallback) {
        JToken value = Lookup(token, key);
        if(value == null) return fallback;
        if(value is JValue v) {
            object raw = v.Value;
            if(raw is long l && l is >= int.MinValue and <= int.MaxValue) return (int)l;
            if(raw is int i) return i;
        }
        try {
            return value.Value<int>();
        } catch(Exception e) {
            Diag.Ignore(e);
            return fallback;
        }
    }
    public static float Read(JToken token, string key, float fallback) {
        JToken value = Lookup(token, key);
        if(value == null) return fallback;
        if(value is JValue v) {
            object raw = v.Value;
            if(raw is double d) return (float)d;
            if(raw is long l) return l;
            if(raw is float f) return f;
            if(raw is int i) return i;
        }
        try {
            return value.Value<float>();
        } catch(Exception e) {
            Diag.Ignore(e);
            return fallback;
        }
    }
    public static double Read(JToken token, string key, double fallback) {
        JToken value = Lookup(token, key);
        if(value == null) return fallback;
        if(value is JValue v) {
            object raw = v.Value;
            if(raw is double d) return d;
            if(raw is long l) return l;
            if(raw is float f) return f;
            if(raw is int i) return i;
        }
        try {
            return value.Value<double>();
        } catch(Exception e) {
            Diag.Ignore(e);
            return fallback;
        }
    }
    public static string Read(JToken token, string key, string fallback) {
        JToken value = Lookup(token, key);
        if(value == null) return fallback;
        if(value is JValue v) {
            object raw = v.Value;
            if(raw is string s) return s;
            if(raw == null) return null;
        }
        try {
            return value.Value<string>();
        } catch(Exception e) {
            Diag.Ignore(e);
            return fallback;
        }
    }
    private static float ReadFloatElement(JToken item) {
        if(item is JValue v) {
            object raw = v.Value;
            if(raw is double d) return (float)d;
            if(raw is long l) return l;
            if(raw is float f) return f;
            if(raw is int i) return i;
        }
        return (float)item;
    }
}
