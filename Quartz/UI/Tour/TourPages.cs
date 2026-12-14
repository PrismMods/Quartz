using Quartz.Core;
using Quartz.UI.Nav;
using UnityEngine;
namespace Quartz.UI.Tour;
public static class TourPages {
    internal const float VisitDelay = 0.4f;
    private sealed class Entry(Func<IReadOnlyList<TourStep>> steps, Func<bool> done, Action markDone) {
        internal readonly Func<IReadOnlyList<TourStep>> Steps = steps;
        internal readonly Func<bool> Done = done;
        internal readonly Action MarkDone = markDone;
    }
    private static readonly Dictionary<string, Entry> pages = new(StringComparer.Ordinal);
    public static void Register(string pageKey, Func<IReadOnlyList<TourStep>> steps, Func<bool> done, Action markDone) {
        if(string.IsNullOrEmpty(pageKey) || steps == null) return;
        pages[pageKey] = new Entry(steps, done, markDone);
    }
    public static void Unregister(string pageKey) {
        if(pageKey != null) pages.Remove(pageKey);
    }
    public static void Start(string pageKey) {
        if(pageKey != null && pages.TryGetValue(pageKey, out Entry entry)) TourRunner.Start(entry.Steps(), false);
    }
    internal static bool ShouldAutoRun(bool registered, bool tourActive, bool mainTourPending, bool done) =>
        registered && !tourActive && !mainTourPending && !done;
    internal static void Visited(string pageKey) {
        if(pageKey == null || !pages.TryGetValue(pageKey, out Entry entry)) return;
        bool mainPending = MainCore.Conf == null || TourProgress.ShouldAutoStart(MainCore.Conf.IsFirstRun, MainCore.Conf.TourDone);
        bool done;
        try {
            done = entry.Done?.Invoke() ?? true;
        } catch(Exception e) {
            Diag.Warn(e, "Tour/PageDone " + pageKey);
            return;
        }
        if(!ShouldAutoRun(true, TourRunner.Active, mainPending, done)) return;
        try {
            entry.MarkDone?.Invoke();
        } catch(Exception e) {
            Diag.Warn(e, "Tour/PageMarkDone " + pageKey);
        }
        TourRunner.Start(entry.Steps(), false);
    }
}
public sealed class TourPageVisit : MonoBehaviour {
    public string Key;
    private float due = -1f;
    private void OnEnable() => due = Time.unscaledTime + TourPages.VisitDelay;
    private void Update() {
        if(due < 0f || Time.unscaledTime < due) return;
        if(!UICore.IsOpen || UICore.IsReorganizing || NavRegistry.StateFor(Key) != UICore.CurrentMenuState) return;
        due = -1f;
        TourPages.Visited(Key);
    }
}
