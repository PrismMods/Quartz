using System.Globalization;
using Quartz.UI.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Objects.Impl;
public interface IValueControl {
    RectTransform Rect { get; }
    void SetOnlyValue(float value, bool noAnimate = false);
    void SetBlocked(bool blocked, bool noAnimate = false);
}
public sealed class UIStepper : UIObject, IValueControl {
    private const float HoldDelay = 0.4f;
    private const float HoldInterval = 0.06f;
    public float DefaultValue { get; }
    public float Min { get; }
    public float Max { get; }
    public float Step { get; }
    public float Value { get; private set; }
    public string Format {
        get;
        set {
            field = value;
            UpdateText();
        }
    }
    public Action<float> OnChanged;
    public Action<float> OnComplete;
    public TextMeshProUGUI Label { get; }
    public Image ChangedImage { get; }
    public TMP_InputField EditField => input.Field;
    private readonly RectTransform wheelZone;
    private readonly UIInputCore input;
    private bool dirty;
    private int holdDirection;
    private float nextHold;
    private float scrubStart = float.NaN;
    internal UIStepper(
        string id, RectTransform rect, RectTransform wheelZone, TextMeshProUGUI label, TMP_InputField field, Image changedImage,
        float defaultValue, float min, float max, float step, float value, string format
    ) : base(id, rect) {
        this.wheelZone = wheelZone;
        Label = label;
        ChangedImage = changedImage;
        Min = Mathf.Min(min, max);
        Max = Mathf.Max(min, max);
        Step = step;
        DefaultValue = Snap(defaultValue);
        Value = Snap(value);
        input = new UIInputCore(field, null, string.Empty, null, Commit);
        field.onSelect.AddListener(_ => input.SetValue(Value.ToString("0.######", CultureInfo.InvariantCulture)));
        Format = format;
        UIScrollController.AddInputCapture(wheelZone);
        RegisterTick();
        UpdateDot();
    }
    private float Snap(float v) => StepperMath.Snap(v, Min, Max, Step);
    public void Set(float value, bool invoke = true) {
        if(IsDisposed || float.IsNaN(value)) return;
        float next = Snap(value);
        bool changed = next != Value;
        Value = next;
        UpdateText();
        UpdateDot();
        if(changed && invoke) {
            dirty = true;
            OnChanged?.Invoke(Value);
        }
        FlashIfExternal(changed, invoke);
    }
    public void SetOnlyValue(float value, bool noAnimate = false) {
        if(IsDisposed || float.IsNaN(value)) return;
        Value = Snap(value);
        UpdateText();
        UpdateDot();
    }
    public void Complete() {
        if(IsDisposed || !dirty) return;
        dirty = false;
        OnComplete?.Invoke(Value);
    }
    public void Reset() {
        Set(DefaultValue);
        Complete();
    }
    public void StepBy(int direction) => Set(StepperMath.Step(Value, direction, Min, Max, Step));
    internal void BeginHold(int direction) {
        holdDirection = direction;
        nextHold = Time.unscaledTime + HoldDelay;
        StepBy(direction);
    }
    internal void EndHold() {
        if(holdDirection == 0) return;
        holdDirection = 0;
        Complete();
    }
    internal void BeginScrub() => scrubStart = Value;
    internal void Scrub(float pixels) {
        if(!float.IsNaN(scrubStart)) Set(StepperMath.Scrub(scrubStart, pixels, Min, Max, Step));
    }
    internal void EndScrub() {
        if(float.IsNaN(scrubStart)) return;
        scrubStart = float.NaN;
        Complete();
    }
    internal bool Scrubbing => !float.IsNaN(scrubStart);
    private void Commit(string raw) {
        if(IsDisposed) return;
        if(StepperMath.TryParse(raw, out float typed)) Set(typed);
        input.SetValue(Value.ToString(Format, CultureInfo.InvariantCulture));
        Complete();
    }
    public override void Tick() {
        if(IsDisposed) return;
        input.Tick();
        if(holdDirection != 0) {
            if(!Input.GetMouseButton(0) || !PointerOver()) EndHold();
            else if(Time.unscaledTime >= nextHold) {
                nextHold = Time.unscaledTime + HoldInterval;
                StepBy(holdDirection);
            }
        }
        float wheel = Input.mouseScrollDelta.y;
        if(Mathf.Abs(wheel) <= 0.0001f || EditField.isFocused || !PointerOver()) return;
        StepBy(wheel > 0f ? 1 : -1);
        Complete();
    }
    private bool PointerOver() {
        if(!RectTransformUtility.RectangleContainsScreenPoint(wheelZone, Input.mousePosition, null)) return false;
        Transform hit = UIPointer.TopHit();
        return hit != null && hit.IsChildOf(wheelZone);
    }
    public override void OnHidden() {
        EndHold();
        EndScrub();
        input.Hidden();
    }
    private void UpdateText() {
        if(input != null && !EditField.isFocused) input.SetValue(Value.ToString(Format ?? "0.##", CultureInfo.InvariantCulture));
    }
    private void UpdateDot() {
        Color c = ChangedImage.color;
        c.a = Mathf.Abs(DefaultValue - Value) > 0.0001f ? 1f : 0f;
        ChangedImage.color = c;
    }
    public override void Dispose() {
        if(IsDisposed) return;
        UIScrollController.RemoveInputCapture(wheelZone);
        input.Dispose();
        base.Dispose();
    }
}
