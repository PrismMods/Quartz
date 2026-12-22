using Quartz.Core;
using Quartz.UI.Tour;
using UnityEngine;
namespace Quartz.UI;
public static partial class UICore {
    private const float TourStartDelay = 0.6f;
    private static bool tourPending;
    private static float tourOpenedAt = -1f;
    private static int pageTourState = int.MinValue;
    private static bool pageTourHub;
    private static bool pageTourArmed;
    private static float pageTourSince;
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
        TickPageTour();
        TourRunner.Tick();
    }
    private static void TickPageTour() {
        if(!isOpen || canvasObj == null || !canvasObj.activeSelf) {
            pageTourState = int.MinValue;
            pageTourArmed = false;
            return;
        }
        bool hub = IsReorganizing && !panelOverHub;
        if(CurrentMenuState != pageTourState || hub != pageTourHub) {
            pageTourState = CurrentMenuState;
            pageTourHub = hub;
            pageTourArmed = !TourRunner.Active && !tourPending;
            pageTourSince = Time.unscaledTime;
        }
        if(TourRunner.Active || tourPending) pageTourArmed = false;
        if(!pageTourArmed || Time.unscaledTime - pageTourSince < TourStartDelay) return;
        pageTourArmed = false;
        TourCatalog.AutoStart(hub ? TourCatalog.Arrange : Nav.NavRegistry.KeyFor(CurrentMenuState), tourPending);
    }
}
