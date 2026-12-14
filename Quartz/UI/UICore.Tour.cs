using Quartz.Core;
using Quartz.UI.Tour;
using UnityEngine;
namespace Quartz.UI;
public static partial class UICore {
    private const float TourStartDelay = 0.6f;
    private static bool tourPending;
    private static float tourOpenedAt = -1f;
    internal static string MenuKeyLabel => MenuKeyText();
    internal static RectTransform TourHub =>
        reorganizeHub != null && reorganizeHub.activeInHierarchy && !panelOverHub ? reorganizeHub.transform as RectTransform : null;
    internal static RectTransform TourPageArea => Page != null && Page.gameObject.activeInHierarchy ? Page : null;
    internal static void TourShowPanel() {
        if(!isOpen) return;
        if(IsReorganizing) ExitReorganize();
    }
    internal static void TourShowHub() {
        if(!isOpen) return;
        if(!IsReorganizing) EnterReorganize();
        else if(panelOverHub) HidePanelToHub();
    }
    private static void QueueFirstRunTour() =>
        tourPending = TourProgress.ShouldAutoStart(MainCore.Conf.IsFirstRun, MainCore.Conf.TourDone);
    private static void TickTour() {
        if(tourPending && !TourRunner.Active) {
            if(!isOpen || canvasObj == null || !canvasObj.activeSelf) {
                tourOpenedAt = -1f;
            } else if(tourOpenedAt < 0f) {
                tourOpenedAt = Time.unscaledTime;
            } else if(Time.unscaledTime - tourOpenedAt >= TourStartDelay) {
                tourPending = false;
                tourOpenedAt = -1f;
                TourRunner.StartMain();
            }
        }
        TourRunner.Tick();
    }
}
