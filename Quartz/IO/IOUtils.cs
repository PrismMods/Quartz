using Newtonsoft.Json.Linq;
using UnityEngine;
using Quartz.Core;
namespace Quartz.IO;
public static partial class IOUtils {
    #region Vector2
    public static Vector2 Read(JToken token, string key, Vector2 fallback) {
        JToken value = Lookup(token, key);
        if(value == null || value is not JArray arr || arr.Count < 2) return fallback;
        try {
            return new Vector2(ReadFloatElement(arr[0]), ReadFloatElement(arr[1]));
        } catch(Exception e) {
            Diag.Ignore(e);
            return fallback;
        }
    }
    public static JArray Write(Vector2 v) => new(v.x, v.y);
    #endregion
    #region Vector3
    public static Vector3 Read(JToken token, string key, Vector3 fallback) {
        JToken value = Lookup(token, key);
        if(value == null || value is not JArray arr || arr.Count < 3) return fallback;
        try {
            return new Vector3(ReadFloatElement(arr[0]), ReadFloatElement(arr[1]), ReadFloatElement(arr[2]));
        } catch(Exception e) {
            Diag.Ignore(e);
            return fallback;
        }
    }
    public static JArray Write(Vector3 v) => new(v.x, v.y, v.z);
    #endregion
    #region Vector4
    public static Vector4 Read(JToken token, string key, Vector4 fallback) {
        JToken value = Lookup(token, key);
        if(value == null || value is not JArray arr || arr.Count < 4) return fallback;
        try {
            return new Vector4(ReadFloatElement(arr[0]), ReadFloatElement(arr[1]), ReadFloatElement(arr[2]), ReadFloatElement(arr[3]));
        } catch(Exception e) {
            Diag.Ignore(e);
            return fallback;
        }
    }
    public static JArray Write(Vector4 v) => new(v.x, v.y, v.z, v.w);
    #endregion
    #region Rect
    public static Rect Read(JToken token, string key, Rect fallback) {
        JToken value = Lookup(token, key);
        if(value == null || value is not JArray arr || arr.Count < 4) return fallback;
        try {
            return new Rect(ReadFloatElement(arr[0]), ReadFloatElement(arr[1]), ReadFloatElement(arr[2]), ReadFloatElement(arr[3]));
        } catch(Exception e) {
            Diag.Ignore(e);
            return fallback;
        }
    }
    public static JArray Write(Rect rect) => new(rect.x, rect.y, rect.width, rect.height);
    #endregion
    #region Quaternion
    public static Quaternion Read(JToken token, string key, Quaternion fallback) {
        JToken value = Lookup(token, key);
        if(value == null || value is not JArray arr || arr.Count < 4) return fallback;
        try {
            return new Quaternion(ReadFloatElement(arr[0]), ReadFloatElement(arr[1]), ReadFloatElement(arr[2]), ReadFloatElement(arr[3]));
        } catch(Exception e) {
            Diag.Ignore(e);
            return fallback;
        }
    }
    public static JArray Write(Quaternion q) => new(q.x, q.y, q.z, q.w);
    #endregion
    #region Color
    public static Color Read(JToken token, string key, Color fallback) {
        JToken value = Lookup(token, key);
        if(value == null || value is not JArray arr || arr.Count < 4) return fallback;
        try {
            return new Color(ReadFloatElement(arr[0]), ReadFloatElement(arr[1]), ReadFloatElement(arr[2]), ReadFloatElement(arr[3]));
        } catch(Exception e) {
            Diag.Ignore(e);
            return fallback;
        }
    }
    public static JArray Write(Color c) => new(c.r, c.g, c.b, c.a);
    public static Color Rgba(float r, float g, float b, float a) =>
        new(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), Mathf.Clamp01(a));
    public static void SetRgba(Color c, ref float r, ref float g, ref float b, ref float a) {
        r = Mathf.Clamp01(c.r); g = Mathf.Clamp01(c.g);
        b = Mathf.Clamp01(c.b); a = Mathf.Clamp01(c.a);
    }
    public static void ReadRgba(JToken token, string name, ref float r, ref float g, ref float b, ref float a) {
        r = Read(token, name + "R", r); g = Read(token, name + "G", g);
        b = Read(token, name + "B", b); a = Read(token, name + "A", a);
    }
    #endregion
}
