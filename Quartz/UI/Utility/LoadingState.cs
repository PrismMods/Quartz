using Quartz.Addons;
using Quartz.Core;
using Quartz.Features.Tuf;
using Quartz.Net;
using Quartz.Update;
namespace Quartz.UI.Utility;
// Whether anything the menu waits on is loading: what lights the window's border, in both menus.
internal static class LoadingState {
    internal static bool Busy {
        get {
            if(UpdateService.Status is UpdateStatus.Checking or UpdateStatus.Installing) return true;
            if(MainCore.Tr.IsLoading || AddonUpdateCheck.Busy || NetworkCheck.Busy) return true;
            TufService tuf = TufService.Instance;
            if(tuf != null && (tuf.State == TufListState.Loading || tuf.LoadingMore || tuf.IsBusy
                || tuf.CheckingUpdates || tuf.MoveState == TufMoveState.Moving)) return true;
            TufPackService packs = TufPackService.Instance;
            return packs != null && (packs.ListState == TufPackListState.Loading
                || packs.DetailState == TufPackListState.Loading || packs.LoadingMore || packs.IsBusy);
        }
    }
}
