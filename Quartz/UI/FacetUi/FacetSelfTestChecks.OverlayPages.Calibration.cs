#if DEBUG
using System.Collections;
using System.Text.RegularExpressions;
using Facet;
using Quartz.Features.Calibration;
using Quartz.Overlay;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UIElements;
using Cal = Quartz.Features.Calibration.Calibration;
namespace Quartz.UI.FacetUi;
/// <summary>
/// Overlay ▸ Calibration in the new menu: its rows against the classic page's, that it has no preview, the popup switch seen by
/// the classic page, Use Minimum Offset hiding and clearing the minimum, the timing history, and that the popup makes no
/// EventSystem of its own.
/// </summary>
internal static partial class FacetSelfTestChecks {
    private const string CalibrationPage = "overlay.calibration";
    private static CalibrationSettings CalConf => Cal.Conf;

    // Every settings row of the classic page, from Show Popup on Death to Reset Popup Position.
    private static readonly string[] CalibrationRows = [
        "CALIBRATION_POPUP_ON_DEATH", "CALIBRATION_DETAILED_DISPLAY", "CALIBRATION_FLOAT_OFFSET", "CALIBRATION_SONG_PITCH", "CALIBRATION_SONG_REPEAT",
        "CALIBRATION_SONG_USE_MINIMUM", "CALIBRATION_SONG_MINIMUM", "CALIBRATION_RESETPOS",
    ];

    private static IEnumerator OverlayCalibrationPage(Action<string, bool, string> check, Action<string> info) {
        Cal.EnsureConf();
        (bool use, int min, bool dec) = (CalConf.SongUseMinimum, CalConf.SongMinimum, CalConf.FloatOffsetEnabled);
        yield return OnPage("calibration", CalibrationPage, () => CalConf.SongUseMinimum = true,   // the minimum's row shows for the parity check
            () => {
                (CalConf.SongUseMinimum, CalConf.SongMinimum, CalConf.FloatOffsetEnabled) = (use, min, dec);
                Cal.Save();
            }, () => CalibrationChecks(check, info));
    }

    private static IEnumerator CalibrationChecks(Action<string, bool, string> check, Action<string> info) {
        CalibrationSource(check, info);   // first frame: the page's lists are still the logger's
        yield return Parity(check, CalibrationPage, CalibrationRows);
        check($"{CalibrationPage}: the page has no preview, and still opens the layout editor",
            WholeBody.Q(name: "preview-band") == null && !OverlayPreview.Is(CalibrationPopupUI.PreviewId)
            && Body.Q(name: "calibration-edit-layout") != null, $"leased={OverlayPreview.Is(CalibrationPopupUI.PreviewId)}");
        yield return Flips(check, CalibrationPage, "CALIBRATION_POPUP_ON_DEATH", Bind.To(() => CalConf.ShowPopupOnDeath, v => {
            CalConf.ShowPopupOnDeath = v;
            Cal.Save();
        }));
        yield return CalibrationMinimum(check);
        CalibrationHistory(check);
        CalibrationInset(check);
        NoEventSystem(check);
    }

    // The popup makes its own EventSystem only while none is current, and the game's is: the scene's are switched off for one
    // lease taken and given back, then on again in the same frame, the same one current.
    private static void NoEventSystem(Action<string, bool, string> check) {
        EventSystem was = EventSystem.current;
        GameObject selected = was?.currentSelectedGameObject;
        List<EventSystem> on = [.. UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Where(e => e.isActiveAndEnabled)];
        int before = EventSystems(), after = -1;
        bool none = false, taken = false;
        try {
            foreach(EventSystem e in on) e.enabled = false;
            none = EventSystem.current == null;
            OverlayPreview.Lease lease = OverlayPreview.Take(CalibrationPopupUI.PreviewId);
            taken = lease != null;
            lease?.Release();
            after = EventSystems();
        } finally {
            foreach(EventSystem e in on) if(e != null) e.enabled = true;
            if(was != null) {
                EventSystem.current = was;
                was.SetSelectedGameObject(selected);
            }
        }
        check($"{CalibrationPage}: a preview begun and ended while no EventSystem is current makes none",
            none && taken && after == before && GameObject.Find("QuartzCalibrationEventSystem") == null,
            $"switchedOff={on.Count} current={!none} taken={taken} before={before} after={after}");
    }

    private static int EventSystems() => UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

    // Use Minimum Offset switched off through its row hides the minimum's row within 3 frames and clears the minimum, as the
    // classic switch does; undone, the minimum and its row come back. Both are put back.
    private static IEnumerator CalibrationMinimum(Action<string, bool, string> check) {
        (bool use, int min) = (CalConf.SongUseMinimum, CalConf.SongMinimum);
        VisualElement track = Body.Q(name: "CALIBRATION_SONG_USE_MINIMUM-input"), row = Body.Q(name: "CALIBRATION_SONG_MINIMUM");
        bool shown = row != null && Displayed(row);
        int frames = 0;
        try {
            CalConf.SongMinimum = 100;   // something to clear
            if(track != null && CalConf.SongUseMinimum) Click(track);
            for(; frames < 3 && row != null && Displayed(row); frames++) yield return null;
            check($"{CalibrationPage}: Use Minimum Offset switched off through its row hides the minimum's row within 3 frames and sets the minimum to 0",
                track != null && shown && !Displayed(row) && !CalConf.SongUseMinimum && CalConf.SongMinimum == 0,
                $"row={row != null} track={track != null} shownBefore={shown} frames={frames} on={CalConf.SongUseMinimum} minimum={CalConf.SongMinimum}");
            string undid = History.NextUndo;
            bool undone = History.Undo();
            for(frames = 0; frames < 3 && row != null && !Displayed(row); frames++) yield return null;
            check($"{CalibrationPage}: undoing that switch-off brings back the minimum it cleared, and the minimum's row within 3 frames",
                undone && CalConf.SongUseMinimum && CalConf.SongMinimum == 100 && row != null && Displayed(row),
                $"undid='{undid}' undone={undone} on={CalConf.SongUseMinimum} minimum={CalConf.SongMinimum} shown={row != null && Displayed(row)} frames={frames}");
        } finally {
            (CalConf.SongUseMinimum, CalConf.SongMinimum) = (use, min);
            Cal.Save();
        }
        yield return Frames(2);
    }

    // The page lists the logger's lists, not some other: its snapshot against fresh reads. A run that ended since the page was
    // built changes the counts, and that is not the page's fault.
    private static void CalibrationSource(Action<string, bool, string> check, Action<string> info) {
        (IReadOnlyList<float> map, IReadOnlyList<float> all) = OverlayPages.Calibration.Listed;
        IReadOnlyList<float> freshMap = CalibrationTimingLogger.RecentForCurrentMap(), freshAll = CalibrationTimingLogger.RecentAll();
        string counts = $"map={map.Count}/{freshMap.Count} all={all.Count}/{freshAll.Count}";
        if(map.Count != freshMap.Count || all.Count != freshAll.Count) {
            info($"{CalibrationPage}: the logger's counts changed since the page was built, so its source is not compared ({counts})");
            return;
        }
        check($"{CalibrationPage}: the page lists the timing logger's current-map and all-maps lists", map.SequenceEqual(freshMap) && all.SequenceEqual(freshAll), counts);
    }

    private static readonly Regex TimingRow = new("^CALIBRATION_TIMING_APPLY-[0-9]+$");

    // The timing history as the classic page lists it: each timing of the current map, then of all maps, newest first, under
    // its caption with Apply; a note where a list is empty. Nothing is applied: Apply writes the game's input offset.
    // Against what the page read as it was built: a run may have ended since.
    // The history's captions and its empty note start their text where the rows' labels do (±1), and the note ends a Pad in.
    private static void CalibrationInset(Action<string, bool, string> check) {
        string[] texts = [QuartzHost.Translate("CALIBRATION_TIMING_CURRENT_MAP"), QuartzHost.Translate("CALIBRATION_TIMING_ALL_MAPS"),
            QuartzHost.Translate("CALIBRATION_TIMING_NONE")];
        List<Label> parts = Body.Query<Label>().Where(l => texts.Contains(l.text) && Displayed(l)).ToList();
        Label row = Body.Q(name: "CALIBRATION_SONG_PITCH")?.Q<Label>();
        float want = row?.worldBound.xMin ?? float.NaN;
        var off = parts.Select(l => l.LocalToWorld(l.contentRect).xMin).Where(x => !(Mathf.Abs(x - want) <= 1f)).ToList();
        check($"{CalibrationPage}: the timing history's captions and its note start where the row labels do (±1)",
            row != null && parts.Count >= 2 && off.Count == 0,
            $"row={want:0.0} parts={string.Join(",", parts.Select(l => $"{l.text}@{l.LocalToWorld(l.contentRect).xMin:0.0}"))}");
    }

    private static void CalibrationHistory(Action<string, bool, string> check) {
        (IReadOnlyList<float> map, IReadOnlyList<float> all) = OverlayPages.Calibration.Listed;
        List<string> want = [.. map.Reverse().Concat(all.Reverse()).Select(v => Cal.FormatMs(v) + "ms")];
        List<VisualElement> rows = Body.Query<VisualElement>().Where(e => e.name != null && TimingRow.IsMatch(e.name)).ToList();
        List<string> got = [.. rows.Select(r => r.Q<Label>()?.text)], ids = [.. rows.Select(r => r.name)];
        bool numbered = ids.SequenceEqual(Enumerable.Range(0, rows.Count).Select(i => "CALIBRATION_TIMING_APPLY-" + i));
        bool buttons = rows.All(r => r.Q<Button>(r.name + "-input") != null);
        string none = QuartzHost.Translate("CALIBRATION_TIMING_NONE");
        int notes = Body.Query<Label>().Where(l => l.text == none).ToList().Count, wantNotes = (map.Count == 0 ? 1 : 0) + (all.Count == 0 ? 1 : 0);
        check($"{CalibrationPage}: the timing history lists each timing newest first with Apply, numbered in its Id, and a note under an empty list",
            got.SequenceEqual(want) && numbered && buttons && notes == wantNotes,
            $"got={string.Join(",", got)} want={string.Join(",", want)} numbered={numbered} buttons={buttons} notes={notes}/{wantNotes}");
    }
}
#endif
