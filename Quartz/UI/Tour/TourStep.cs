using UnityEngine;
namespace Quartz.UI.Tour;
public sealed class TourStep {
    public string Id;
    public string TitleKey;
    public string Title;
    public string BodyKey;
    public string Body;
    public Func<bool> When;
    public Action Enter;
    public Func<RectTransform> Target;
}
