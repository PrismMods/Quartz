using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Quartz.Core;
using UnityEngine;
namespace Quartz.Compat.Game;
public static partial class GameApi {
    private static class RotateApi {
        internal static readonly Type FloorHelperType = Refl.Type("FloorHelper");
        internal static readonly MethodInfo TransformCharMethod = FindTransform(typeof(char));
        internal static readonly MethodInfo TransformFloatMethod = FindTransform(typeof(float));
        internal static readonly object RotateCw90Op = TransformOperation("ClockwiseRotation90");
        internal static readonly object RotateCcw90Op = TransformOperation("ClockwiseRotation270");
        internal static readonly MethodInfo LegacyRotCharMethod = FindLegacyRot(typeof(char));
        internal static readonly MethodInfo LegacyRotFloatMethod = FindLegacyRot(typeof(float));
        private static MethodInfo FindTransform(Type directionType) => FindByFirstArg(FloorHelperType, "Transform", directionType, 2);
        private static MethodInfo FindLegacyRot(Type directionType) => FindByFirstArg(typeof(scrLevelMaker), "GetRotDirection", directionType, 2);
        private static MethodInfo FindByFirstArg(Type owner, string name, Type firstArg, int argCount) {
            if(owner == null) return null;
            try {
                foreach(MethodInfo m in owner.GetMethods(Refl.Any)) {
                    if(m.Name != name) continue;
                    ParameterInfo[] ps = m.GetParameters();
                    if(ps.Length == argCount && ps[0].ParameterType == firstArg) return m;
                }
            } catch(Exception e) { Diag.Ignore(e); }
            return null;
        }
        private static object TransformOperation(string name) {
            try {
                Type op = FloorHelperType?.GetNestedType("TransformOperation", Refl.Any);
                return op is { IsEnum: true } ? Enum.Parse(op, name) : null;
            } catch(Exception e) { Diag.Ignore(e); return null; }
        }
    }
    private static class WorldApi {
        internal static readonly Refl.Member BundleLevelMember = new(typeof(ADOBase), "isBundleLevel");
        internal static readonly Func<bool> BundleLevelFast = BindStaticGet<bool>(typeof(ADOBase), "isBundleLevel");
        internal static readonly Refl.Member WorldDataMember = new(Refl.Type("GCNS"), "worldData");
        internal static readonly Refl.Member WorldDataDictMember = new(Refl.Type("WorldData"), "dict");
        internal static readonly MethodInfo IsInternalLevelMethod = Refl.Method(typeof(scrController), "IsWorldAndLevelInternalLevel", 1);
        internal static readonly Func<string, bool> IsInternalLevelFast = Refl.BindMethod<Func<string, bool>>(IsInternalLevelMethod);
        internal static readonly Refl.Member SceneLevelSelectMember = new(Refl.Type("GCNS"), "sceneLevelSelect");
        internal static readonly Refl.Member LoaderMember = new(typeof(ADOBase), "loader");
        internal static Type WorldEntryType;
        internal static Refl.Member LevelCountMember;
        internal static Func<object, int> LevelCountFast;
        internal static Refl.Member InternalLevelMember;
        internal static Func<object, bool> InternalLevelFast;
        internal static void EnsureWorldEntry(Type type) {
            if(WorldEntryType == type) return;
            WorldEntryType = type;
            LevelCountMember = new Refl.Member(type, "levelCount");
            LevelCountFast = BindGet<int>(type, "levelCount");
            InternalLevelMember = new Refl.Member(type, "internalLevel");
            InternalLevelFast = BindGet<bool>(type, "internalLevel");
        }
    }
    private static class HookKeyApi {
        internal static readonly MethodInfo HookKeyToUnityKeyMethod = ResolveHookKeyMapper();
        internal static readonly Func<SkyHook.KeyLabel, KeyCode> HookKeyToUnityKeyBound =
            Refl.BindMethod<Func<SkyHook.KeyLabel, KeyCode>>(HookKeyToUnityKeyMethod);
        internal static readonly ConcurrentDictionary<SkyHook.KeyLabel, KeyCode> HookKeyCache = new();
        private static MethodInfo ResolveHookKeyMapper() {
            try {
                Assembly skyhook = typeof(SkyHook.SkyHookManager).Assembly;
                Type t = skyhook.GetType("SkyHook.SkyHookKeyMapper") ?? skyhook.GetType("SkyHook.AsyncKeyMapper");
                return Refl.Method(t, "SkyHookKeyToUnityKey", 1) ?? Refl.Method(t, "AsyncKeyToUnityKey", 1);
            } catch(Exception e) { Diag.Ignore(e); return null; }
        }
    }
    public static void WarmHookThreadBindings() =>
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(HookKeyApi).TypeHandle);
    private static class CalibrationApi {
        internal static readonly Type CalibrationType = Refl.Type("scnCalibration") ?? Refl.Type("scrCalibrationPlanet");
        internal static readonly Refl.Member CalibrationOffsetsMember = new(CalibrationType, "listOffsets");
        internal static readonly Func<object, object> CalibrationOffsetsFast = BindGet<object>(CalibrationType, "listOffsets");
        internal static readonly Refl.Member CalibrationDoneMember = new(CalibrationType, "calibrated");
        internal static readonly Func<object, bool> CalibrationDoneFast = BindGet<bool>(CalibrationType, "calibrated");
        internal static Type OffsetItemType;
        internal static Refl.Member OffsetMember;
        internal static Func<object, double> OffsetFast;
        internal static void EnsureOffsetItem(Type type) {
            if(OffsetItemType == type) return;
            OffsetItemType = type;
            OffsetMember = new Refl.Member(type, "offset");
            OffsetFast = BindGet<double>(type, "offset");
        }
    }
    private static class InputApi {
        internal static readonly Refl.Member AsyncKeyboardMember = new(typeof(RDInput), "asyncKeyboard", "asyncKeyboardMouseInput");
        internal static readonly Refl.Member InputActiveMember = new(typeof(RDInputType), "isActive");
        internal static readonly Func<RDInputType> AsyncKeyboardFast = BindStaticGet<RDInputType>(typeof(RDInput), "asyncKeyboard", "asyncKeyboardMouseInput");
        internal static readonly Func<RDInputType, bool> InputActiveFast = InputActiveMember.BindAnyGetter<RDInputType, bool>();
        internal static readonly Func<List<AnyKeyCode>> MainPressKeysReturn = BindMainPressKeys<Func<List<AnyKeyCode>>>(typeof(List<AnyKeyCode>), 0);
        internal static readonly Action<List<AnyKeyCode>> MainPressKeysFill = BindMainPressKeys<Action<List<AnyKeyCode>>>(typeof(void), 1);
        private static TDelegate BindMainPressKeys<TDelegate>(Type returnType, int argCount) where TDelegate : Delegate {
            foreach(MethodInfo m in AccessTools.GetDeclaredMethods(typeof(RDInput)))
                if(m.Name == "GetMainPressKeys" && m.ReturnType == returnType && m.GetParameters().Length == argCount)
                    return Refl.BindMethod<TDelegate>(m);
            return null;
        }
    }
    private static class MiscApi {
        internal static readonly Refl.Member EditorPausedInPlayMode = new(typeof(scnEditor), "pausedInPlayMode");
        internal static readonly Action<object, bool> EditorPausedInPlayModeFast = BindSet<bool>(typeof(scnEditor), "pausedInPlayMode");
        internal static readonly MethodInfo ShowSteamTextInputMethod = Refl.Method(
            Refl.Type("ADOFAI.SteamIntegration.SteamWorkshop") ?? Refl.Type("SteamWorkshop"), "ShowTextInput", 0);
        internal static readonly MethodInfo RdStringGet = Refl.Method(typeof(RDString), "Get", 1);
        internal static readonly Func<string, string> RdStringGetFast = Refl.BindMethod<Func<string, string>>(RdStringGet);
        internal static readonly MethodInfo FindOrLoadClip = Refl.Method(typeof(AudioManager), "FindOrLoadAudioClip", 1);
        internal static readonly Refl.Member CameraInstanceMember = new(typeof(scrCamera), "instance");
        internal static readonly Func<scrCamera> CameraInstanceFast = BindStaticGet<scrCamera>(typeof(scrCamera), "instance");
        internal static readonly Refl.Member FontAssetMaterialMember = new(typeof(TMPro.TMP_Asset), "material");
        internal static readonly Func<TMPro.TMP_Asset, Material> FontAssetMaterialFast = FontAssetMaterialMember.BindAnyGetter<TMPro.TMP_Asset, Material>();
    }
    private static bool CanReturnAs<TValue>(Type source) =>
        source == typeof(TValue) || (!source.IsValueType && typeof(TValue).IsAssignableFrom(source));
    private static TDel Wrap<TDel>(string name, Type[] types, object arg) where TDel : class =>
        typeof(GameApi).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)
            ?.MakeGenericMethod(types).Invoke(null, [arg]) as TDel;
    private static (PropertyInfo Prop, FieldInfo Field) FindMember(Type owner, string[] names) {
        if(owner == null) return default;
        for(int i = 0; i < names.Length; i++) {
            string n = names[i];
            PropertyInfo prop = AccessTools.Property(owner, n);
            if(prop != null && prop.GetIndexParameters().Length == 0) return (prop, null);
            FieldInfo field = AccessTools.Field(owner, n);
            if(field != null) return (null, field);
        }
        return default;
    }
    private static Func<TValue> BindStaticGet<TValue>(Type owner, params string[] names) {
        try {
            (PropertyInfo prop, FieldInfo field) = FindMember(owner, names);
            if(prop is { CanRead: true } && prop.GetGetMethod(true) is { IsStatic: true } g && CanReturnAs<TValue>(g.ReturnType))
                return Delegate.CreateDelegate(typeof(Func<TValue>), g) as Func<TValue>;
            if(field is { IsStatic: true }) {
                if(field.FieldType == typeof(TValue)) return Wrap<Func<TValue>>(nameof(WrapStaticField), [typeof(TValue)], field);
                if(CanReturnAs<TValue>(field.FieldType)) return Wrap<Func<TValue>>(nameof(WrapStaticFieldRef), [field.FieldType, typeof(TValue)], field);
            }
        } catch(Exception e) { Diag.Ignore(e); }
        return null;
    }
    private static Func<object, TValue> BindGet<TValue>(Type owner, params string[] names) {
        try {
            (PropertyInfo prop, FieldInfo field) = FindMember(owner, names);
            if(prop is { CanRead: true } && prop.GetGetMethod(true) is { IsStatic: false, DeclaringType: { IsValueType: false } pd } g
                && CanReturnAs<TValue>(g.ReturnType))
                return Wrap<Func<object, TValue>>(nameof(WrapPropGet), [pd, typeof(TValue)], g);
            if(field is { IsStatic: false, DeclaringType: { IsValueType: false } fd }) {
                if(field.FieldType == typeof(TValue)) return Wrap<Func<object, TValue>>(nameof(WrapFieldGet), [fd, typeof(TValue)], field);
                if(CanReturnAs<TValue>(field.FieldType)) return Wrap<Func<object, TValue>>(nameof(WrapFieldGetRef), [fd, field.FieldType, typeof(TValue)], field);
            }
        } catch(Exception e) { Diag.Ignore(e); }
        return null;
    }
    private static Action<object, TValue> BindSet<TValue>(Type owner, params string[] names) {
        try {
            (PropertyInfo prop, FieldInfo field) = FindMember(owner, names);
            if(prop is { CanWrite: true } && prop.GetSetMethod(true) is { IsStatic: false, DeclaringType: { IsValueType: false } pd } s
                && s.GetParameters() is [{ ParameterType: var pt }] && pt == typeof(TValue))
                return Wrap<Action<object, TValue>>(nameof(WrapPropSet), [pd, typeof(TValue)], s);
            if(field is { IsStatic: false, IsInitOnly: false, DeclaringType: { IsValueType: false } fd } && field.FieldType == typeof(TValue))
                return Wrap<Action<object, TValue>>(nameof(WrapFieldSet), [fd, typeof(TValue)], field);
        } catch(Exception e) { Diag.Ignore(e); }
        return null;
    }
    private static Func<object, TR> BindMethod0<TR>(MethodInfo m) {
        try {
            if(m is { IsStatic: false, DeclaringType: { IsValueType: false } dt }
                && m.GetParameters().Length == 0 && CanReturnAs<TR>(m.ReturnType))
                return Wrap<Func<object, TR>>(nameof(WrapMethod0), [dt, typeof(TR)], m);
        } catch(Exception e) { Diag.Ignore(e); }
        return null;
    }
    private static Func<object, TA, TR> BindMethod1<TA, TR>(MethodInfo m) {
        try {
            if(m is { IsStatic: false, DeclaringType: { IsValueType: false } dt }
                && m.GetParameters() is [{ ParameterType: var pt }] && pt == typeof(TA)
                && CanReturnAs<TR>(m.ReturnType))
                return Wrap<Func<object, TA, TR>>(nameof(WrapMethod1), [dt, typeof(TA), typeof(TR)], m);
        } catch(Exception e) { Diag.Ignore(e); }
        return null;
    }
    private static Func<T> WrapStaticField<T>(FieldInfo f) { var r = AccessTools.StaticFieldRefAccess<T>(f); return r == null ? null : () => r(); }
    private static Func<TV> WrapStaticFieldRef<TF, TV>(FieldInfo f) where TF : class, TV { var r = AccessTools.StaticFieldRefAccess<TF>(f); return r == null ? null : () => r(); }
    private static Func<object, TV> WrapPropGet<TO, TV>(MethodInfo g) where TO : class { var d = (Func<TO, TV>)Delegate.CreateDelegate(typeof(Func<TO, TV>), g); return o => o is TO t ? d(t) : default; }
    private static Func<object, TV> WrapFieldGet<TO, TV>(FieldInfo f) where TO : class { var r = AccessTools.FieldRefAccess<TO, TV>(f); return r == null ? null : o => o is TO t ? r(t) : default; }
    private static Func<object, TV> WrapFieldGetRef<TO, TF, TV>(FieldInfo f) where TO : class where TF : class, TV { var r = AccessTools.FieldRefAccess<TO, TF>(f); return r == null ? null : o => o is TO t ? r(t) : default; }
    private static Action<object, TV> WrapPropSet<TO, TV>(MethodInfo s) where TO : class { var d = (Action<TO, TV>)Delegate.CreateDelegate(typeof(Action<TO, TV>), s); return (o, v) => { if(o is TO t) d(t, v); }; }
    private static Action<object, TV> WrapFieldSet<TO, TV>(FieldInfo f) where TO : class { var r = AccessTools.FieldRefAccess<TO, TV>(f); return r == null ? null : (o, v) => { if(o is TO t) r(t) = v; }; }
    private static Func<object, TR> WrapMethod0<TO, TR>(MethodInfo m) where TO : class { var d = (Func<TO, TR>)Delegate.CreateDelegate(typeof(Func<TO, TR>), m); return o => o is TO t ? d(t) : default; }
    private static Func<object, TA, TR> WrapMethod1<TO, TA, TR>(MethodInfo m) where TO : class { var d = (Func<TO, TA, TR>)Delegate.CreateDelegate(typeof(Func<TO, TA, TR>), m); return (o, a) => o is TO t ? d(t, a) : default; }
}
