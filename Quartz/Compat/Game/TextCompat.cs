using System;
#if !IL2CPP
using System.Linq.Expressions;
#endif
using System.Reflection;
using TMPro;
using Quartz.Core;
namespace Quartz.Compat.Game;
public static class TextCompat {
    private const int WrapNoWrap = 0;
    private const int WrapNormal = 1;
    private static bool resolved;
    private static PropertyInfo modeProp;
    private static Type modeType;
    private static object modeWrapNoWrap;
    private static object modeWrapNormal;
    private static PropertyInfo legacyProp;
    private static Func<TMP_Text, bool> fastGetWrap;
    private static Action<TMP_Text, bool> fastSetWrap;
    public static void SetWrap(TMP_Text text, bool wrap) {
        if(text == null) return;
        if(!resolved) Resolve();
        if(fastSetWrap != null) {
            try {
                fastSetWrap(text, wrap);
                return;
            } catch(Exception e) { Diag.Ignore(e); }
        }
        if(modeProp != null && modeType != null) {
            try {
                modeProp.SetValue(text, wrap ? modeWrapNormal : modeWrapNoWrap, null);
                return;
            } catch(Exception e) { Diag.Ignore(e); }
        }
        try {
            legacyProp?.SetValue(text, wrap, null);
        } catch(Exception e) { Diag.Ignore(e); }
    }
    public static object CaptureWrap(TMP_Text text) {
        if(text == null) return null;
        if(!resolved) Resolve();
        try {
            if(modeProp != null) return modeProp.GetValue(text, null);
            return legacyProp?.GetValue(text, null);
        } catch(Exception e) {
            Diag.Ignore(e);
            return null;
        }
    }
    public static void RestoreWrap(TMP_Text text, object captured) {
        if(text == null || captured == null) return;
        if(!resolved) Resolve();
        try {
            if(modeProp != null && modeType != null && captured.GetType() == modeType) {
                modeProp.SetValue(text, captured, null);
                return;
            }
            if(legacyProp != null && captured is bool b) legacyProp.SetValue(text, b, null);
        } catch(Exception e) { Diag.Ignore(e); }
    }
    public static bool GetWrap(TMP_Text text) {
        if(text == null) return true;
        if(!resolved) Resolve();
        if(fastGetWrap != null) {
            try {
                return fastGetWrap(text);
            } catch(Exception e) { Diag.Ignore(e); }
        }
        try {
            if(modeProp != null) return Convert.ToInt32(modeProp.GetValue(text, null)) != WrapNoWrap;
            return legacyProp?.GetValue(text, null) is not bool b || b;
        } catch(Exception e) {
            Diag.Ignore(e);
            return true;
        }
    }
    public static void NoWrap(TMP_Text text) => SetWrap(text, false);
    public static void Wrap(TMP_Text text) => SetWrap(text, true);
    private static void Resolve() {
        if(resolved) return;
        resolved = true;
        try {
            modeProp = typeof(TMP_Text).GetProperty("textWrappingMode", Refl.Any);
            modeType = modeProp?.PropertyType;
            if(modeType != null && !modeType.IsEnum) {
                modeProp = null;
                modeType = null;
            }
            legacyProp = typeof(TMP_Text).GetProperty("enableWordWrapping", Refl.Any);
            if(modeProp != null && modeType != null) {
                modeWrapNoWrap = Enum.ToObject(modeType, WrapNoWrap);
                modeWrapNormal = Enum.ToObject(modeType, WrapNormal);
#if !IL2CPP
                BuildModeDelegates();
#endif
            } else if(legacyProp != null) {
                BuildLegacyDelegates();
            }
        } catch(Exception e) {
            Diag.Ignore(e);
            modeProp = null;
            modeType = null;
            modeWrapNoWrap = null;
            modeWrapNormal = null;
            legacyProp = null;
            fastGetWrap = null;
            fastSetWrap = null;
        }
    }
#if !IL2CPP
    private static void BuildModeDelegates() {
        try {
            MethodInfo getter = modeProp.GetGetMethod(true);
            if(getter != null) {
                ParameterExpression target = Expression.Parameter(typeof(TMP_Text), "text");
                Expression body = Expression.NotEqual(
                    Expression.Convert(Expression.Call(target, getter), typeof(int)),
                    Expression.Constant(WrapNoWrap)
                );
                fastGetWrap = Expression.Lambda<Func<TMP_Text, bool>>(body, target).Compile();
            }
        } catch(Exception e) {
            Diag.Ignore(e);
            fastGetWrap = null;
        }
        try {
            MethodInfo setter = modeProp.GetSetMethod(true);
            if(setter != null) {
                ParameterExpression target = Expression.Parameter(typeof(TMP_Text), "text");
                ParameterExpression wrap = Expression.Parameter(typeof(bool), "wrap");
                Expression value = Expression.Condition(
                    wrap,
                    Expression.Constant(modeWrapNormal, modeType),
                    Expression.Constant(modeWrapNoWrap, modeType)
                );
                Expression body = Expression.Call(target, setter, value);
                fastSetWrap = Expression.Lambda<Action<TMP_Text, bool>>(body, target, wrap).Compile();
            }
        } catch(Exception e) {
            Diag.Ignore(e);
            fastSetWrap = null;
        }
    }
#endif
    private static void BuildLegacyDelegates() {
        try {
            MethodInfo getter = legacyProp.GetGetMethod(true);
            if(getter != null && getter.ReturnType == typeof(bool))
                fastGetWrap = (Func<TMP_Text, bool>)Delegate.CreateDelegate(typeof(Func<TMP_Text, bool>), null, getter, false);
        } catch(Exception e) {
            Diag.Ignore(e);
            fastGetWrap = null;
        }
        try {
            MethodInfo setter = legacyProp.GetSetMethod(true);
            if(setter != null)
                fastSetWrap = (Action<TMP_Text, bool>)Delegate.CreateDelegate(typeof(Action<TMP_Text, bool>), null, setter, false);
        } catch(Exception e) {
            Diag.Ignore(e);
            fastSetWrap = null;
        }
    }
}
