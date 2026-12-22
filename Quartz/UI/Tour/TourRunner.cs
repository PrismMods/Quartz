using Quartz.Core;
using Quartz.UI.Objects;
using UnityEngine;
namespace Quartz.UI.Tour;
public static class TourRunner {
    private const float TargetWait = 0.8f;
    private static List<TourStep> steps;
    private static TourSequence sequence;
    private static TourView view;
    private static string doneId;
    private static bool resolved;
    private static float enteredAt;
    private static RectTransform target;
    public static bool Active => sequence != null;
    public static event Action Ended;
    public static void StartMain() => TourCatalog.Start(TourCatalog.Basics);
    public static void StartKeyViewer() => TourCatalog.Start(TourCatalog.KeyViewerPage);
    public static void StartKeyViewerEditor() => Start(TourScripts.KeyViewer(), null);
    public static void StartReorganize() => TourCatalog.Start(TourCatalog.Arrange);
    public static void Start(IReadOnlyList<TourStep> script, string markDone) {
        End(false);
        if(script == null || !UICore.IsOpen || UICore.CanvasObj == null) return;
        steps = [.. script];
        sequence = new TourSequence(steps.Count, i => steps[i].When == null || steps[i].When());
        doneId = markDone;
        if(!sequence.Start()) {
            End(false);
            return;
        }
        EnterCurrent();
    }
    internal static void Tick() {
        if(!Active) return;
        if(!UICore.IsOpen || UICore.CanvasObj == null) {
            End(true);
            return;
        }
        if(view == null || !view.Alive) {
            view = new TourView(UICore.CanvasObj.transform, Back, Next, Skip);
            resolved = false;
            enteredAt = Time.unscaledTime;
        }
        if(!UIInputBlocker.IsEditing && !Keybind.Capturing) {
            if(Input.GetKeyDown(KeyCode.Escape)) {
                UICore.ConsumeEscape();
                Skip();
                return;
            }
            if(Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.RightArrow)) {
                Next();
                if(!Active) return;
            } else if(Input.GetKeyDown(KeyCode.LeftArrow)) {
                Back();
            }
        }
        if(!resolved) Resolve();
        if(Active) view?.Track(target);
    }
    internal static void Detach() {
        view?.Destroy();
        view = null;
        target = null;
        resolved = false;
    }
    private static void Next() {
        if(!Active) return;
        if(sequence.Next()) EnterCurrent();
        else End(true);
    }
    private static void Back() {
        if(Active && sequence.Back()) EnterCurrent();
    }
    private static void Skip() => End(true);
    private static void EnterCurrent() {
        TourStep step = steps[sequence.Index];
        target = null;
        resolved = false;
        enteredAt = Time.unscaledTime;
        view?.Wait();
        try {
            step.Enter?.Invoke();
        } catch(Exception e) {
            Diag.Warn(e, "Tour/Enter " + step.Id);
        }
    }
    private static void Resolve() {
        TourStep step = steps[sequence.Index];
        RectTransform found = null;
        if(step.Target != null) {
            try {
                found = step.Target();
            } catch(Exception e) {
                Diag.Warn(e, "Tour/Target " + step.Id);
            }
            if(found == null || !found.gameObject.activeInHierarchy) {
                if(Time.unscaledTime - enteredAt < TargetWait) return;
                if(sequence.MarkMissing()) EnterCurrent();
                else End(true);
                return;
            }
            TourTargets.Reveal(found);
        }
        target = found;
        resolved = true;
        view?.Show(
            MainCore.Tr.Get(step.TitleKey, step.Title),
            Format(MainCore.Tr.Get(step.BodyKey, step.Body)),
            sequence.Position, sequence.Total, sequence.IsFirst, sequence.IsLast
        );
    }
    private static string Format(string text) {
        if(text == null || !text.Contains("{0}")) return text;
        try {
            return string.Format(text, UICore.MenuKeyLabel);
        } catch(FormatException e) {
            Diag.Ignore(e);
            return text;
        }
    }
    private static void End(bool finished) {
        bool wasActive = Active;
        string persist = finished && wasActive ? doneId : null;
        Detach();
        steps = null;
        sequence = null;
        doneId = null;
        if(persist != null) TourCatalog.MarkDone(persist);
        if(!wasActive) return;
        try {
            Ended?.Invoke();
        } catch(Exception e) {
            Diag.Warn(e, "Tour/Ended");
        }
    }
}
