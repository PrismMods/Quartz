using Quartz.Async;
using Quartz.Compat.Interface;
using Quartz.Core;
using Quartz.IO;
namespace Quartz.Features.Tuf;
public sealed partial class TufService : IRuntimeService {
    private async void Fetch(bool append) {
        listRequest?.Cancel();
        listRequest?.Dispose();
        listRequest = new CancellationTokenSource();
        CancellationToken token = listRequest.Token;
        int generation = ++listGeneration;
        string query = Query;
        TufSort sort = Sort;
        bool ascending = Ascending;
        TufDifficultyFilter filter = DifficultyFilter;
        if(append) {
            LoadingMore = true;
            appendFailed = false;
        }
        else {
            appendFailed = false;
            State = TufListState.Loading;
            Error = "";
        }
        OfflineError = false;
        Notify();
        try {
            TufPage page;
#if DEBUG
            if(SelfTestDoor.Fetch is { } door) {
                SelfTestDoor.Fetches++;
                page = await door(query, sort, ascending, append ? nextOffset : 0, filter, token);
            } else
#endif
            page = await api.FetchAsync(query, sort, ascending, append ? nextOffset : 0, filter, token);
            MainThread.Enqueue(() => ApplyPage(page, append, token, generation, query, sort, ascending, filter));
        } catch(OperationCanceledException e) when(token.IsCancellationRequested) { Diag.Ignore(e); }
        catch(Exception e) {
            bool offline = e is OperationCanceledException || TufNetworkPolicy.IsOfflineError(e);
            string message = TufErrors.Describe(e);
            MainThread.Enqueue(() => {
                if(!RequestIsCurrent(token, generation, query, sort, ascending, filter)) return;
                LoadingMore = false;
                appendFailed = append;
                State = TufListState.Error;
                Error = message;
                OfflineError = offline;
                Notify();
            });
        }
    }
    private void ApplyPage(TufPage page, bool append, CancellationToken token, int generation,
        string query, TufSort sort, bool ascending, TufDifficultyFilter filter) {
        if(!RequestIsCurrent(token, generation, query, sort, ascending, filter)) return;
        if(!append) {
            levels.Clear();
            nextOffset = 0;
        }
        nextOffset += page.ConsumedCount;
        HashSet<int> existing = levels.Select(x => x.Id).ToHashSet();
        List<TufLevel> added = [];
        foreach(TufLevel level in page.Results) {
            if(existing.Add(level.Id)) {
                added.Add(level);
                levels.Add(level);
            }
        }
        MarkIfInstalledBatch(added, Notify);
        foreach(TufLevel level in added) actions?.SyncState(level);
        HasMore = page.HasMore && page.ConsumedCount > 0;
        LoadingMore = false;
        appendFailed = false;
        State = levels.Count == 0 ? TufListState.Empty : TufListState.Ready;
        Notify();
    }
    internal void MarkIfInstalled(TufLevel level) {
        if(level != null) MarkIfInstalledBatch([level], Notify);
    }
    internal void MarkIfInstalledBatch(IReadOnlyList<TufLevel> batch, Action onChanged = null) {
        if(disposed || index == null || downloads == null || batch == null || batch.Count == 0) return;
        List<(TufLevel Level, string Folder, bool NeedsSong)> verifyIndexed = [];
        List<TufLevel> checkUnindexed = [];
        for(int i = 0; i < batch.Count; i++) {
            TufLevel level = batch[i];
            if(level == null) continue;
            TufInstallEntry entry = index.Data.Find(level.Id);
            if(entry != null) {
                level.State = TufItemState.Load;
                level.InstallFolder = entry.Folder;
                level.InstalledAtUtc = entry.InstalledAtUtc;
                level.SizeBytes = entry.SizeBytes;
                NoteUpdateState(entry, level);
                verifyIndexed.Add((level, entry.Folder, string.IsNullOrEmpty(entry.Song)));
            } else {
                checkUnindexed.Add(level);
            }
        }
        if(verifyIndexed.Count == 0 && checkUnindexed.Count == 0) return;
        TufInstallRoot activeRoot = downloads.ActiveRoot();
        TufDownloadService dl = downloads;
        _ = Task.Run(() => {
            Dictionary<int, string> rootFolders = ScanRootLevelFolders(activeRoot.Path);
            List<TufLevel> missing = null;
            List<(TufLevel Level, string Folder)> backfillSong = null;
            List<(TufLevel Level, string Folder)> discovered = null;
            for(int i = 0; i < verifyIndexed.Count; i++) {
                (TufLevel level, string folder, bool needsSong) = verifyIndexed[i];
                if(dl.TryGetCachedChart(level.Id, folder, out _)) {
                    if(needsSong) (backfillSong ??= []).Add((level, folder));
                } else if(rootFolders.TryGetValue(level.Id, out string fallback)
                    && !string.Equals(fallback, folder, TufInstallPaths.PathComparison)
                    && dl.TryGetCachedChart(level.Id, fallback, out _)) {
                    (discovered ??= []).Add((level, fallback));
                } else {
                    (missing ??= []).Add(level);
                }
            }
            if(rootFolders.Count > 0) {
                for(int i = 0; i < checkUnindexed.Count; i++) {
                    TufLevel level = checkUnindexed[i];
                    if(rootFolders.TryGetValue(level.Id, out string folder)
                        && dl.TryGetCachedChart(level.Id, folder, out _)) {
                        (discovered ??= []).Add((level, folder));
                    }
                }
            }
            if(missing == null && backfillSong == null && discovered == null) return;
            MainThread.Enqueue(() => ApplyInstallProbes(missing, backfillSong, discovered, onChanged));
        });
    }
    private static Dictionary<int, string> ScanRootLevelFolders(string rootPath) {
        Dictionary<int, string> map = [];
        try {
            if(!Directory.Exists(rootPath)) return map;
            foreach(string dir in Directory.EnumerateDirectories(rootPath)) {
                if(TufInstallPaths.IsLevelFolderName(Path.GetFileName(dir), out int id))
                    map.TryAdd(id, dir);
            }
        } catch(Exception e) { Diag.Ignore(e); }
        return map;
    }
    private void ApplyInstallProbes(List<TufLevel> missing, List<(TufLevel Level, string Folder)> backfillSong,
        List<(TufLevel Level, string Folder)> discovered, Action onChanged) {
        if(disposed || index == null) return;
        bool uiChanged = false;
        if(missing != null) {
            for(int i = 0; i < missing.Count; i++) {
                TufLevel level = missing[i];
                if(index.Data.Remove(level.Id)) {
                    RemoveUpdateState(level.Id);
                    index.RequestSave();
                }
                if(level.State == TufItemState.Load) {
                    level.InstallFolder = null;
                    level.State = level.DownloadUri == null ? TufItemState.Unavailable : TufItemState.Download;
                    uiChanged = true;
                }
            }
        }
        if(backfillSong != null) {
            for(int i = 0; i < backfillSong.Count; i++) {
                (TufLevel level, string folder) = backfillSong[i];
                TufInstallEntry entry = index.Data.Find(level.Id);
                if(entry != null && string.IsNullOrEmpty(entry.Song)) {
                    index.Data.Record(level, folder, false);
                    index.RequestSave();
                }
            }
        }
        if(discovered != null) {
            for(int i = 0; i < discovered.Count; i++) {
                (TufLevel level, string folder) = discovered[i];
                if(level.State is TufItemState.Download or TufItemState.Unavailable or TufItemState.Load) {
                    level.State = TufItemState.Load;
                    level.InstallFolder = folder;
                    RecordInstalledLevel(level);
                    uiChanged = true;
                }
            }
        }
        if(uiChanged) onChanged?.Invoke();
    }
    private bool RequestIsCurrent(CancellationToken token, int generation, string query,
        TufSort sort, bool ascending, TufDifficultyFilter filter) =>
        !token.IsCancellationRequested && !disposed && generation == listGeneration
        && query == Query && sort == Sort && ascending == Ascending && filter.Equals(DifficultyFilter);
    private void InvalidateListRequest() {
        listRequest?.Cancel();
        listGeneration++;
    }
    private void CancelDebounce() {
        debounce?.Cancel();
        debounce?.Dispose();
        debounce = null;
    }
}
