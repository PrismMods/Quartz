#nullable enable
using System.Text;
namespace Quartz.Features.Tuf;
public enum TufSort { Recent, Difficulty, Clears, Likes }
public enum TufListState { Idle, Loading, Ready, Empty, Error }
public enum TufItemState { Download, Downloading, Extracting, Loading, Load, Retry, Unavailable, ChooseChart, Queued }
public enum TufUpdateState { Unknown, Checking, UpToDate, Available, Updating }
public sealed class TufDifficultyFilter : IEquatable<TufDifficultyFilter> {
    public static readonly IReadOnlyList<string> RankedNames = BuildRankedNames();
    private static readonly Dictionary<string, int> RankIndex = BuildRankIndex();
    public static int RankOf(string? name) =>
        name != null && RankIndex.TryGetValue(name, out int rank) ? rank : -1;
    public static readonly IReadOnlyList<string> SpecialNames = Array.AsReadOnly(new[] { "Unranked", "Censored", "Impossible" });
    public static readonly IReadOnlyList<string> QuantumNames = Array.AsReadOnly(new[] {
        "Qq", "GQ0 (G1~G4)", "GQ1 (G5~G8)", "GQ2 (G9~G12)", "GQ3 (G13~G16)",
        "GQ4 (G17~G20)", "UQ0 (U1~U4)", "UQ1 (U5~U8)", "UQ2 (U9~U12)",
        "UQ3 (U13~U16)", "UQ4 (U17~U20)"
    });
    private static readonly HashSet<string> SpecialSet = new(SpecialNames, StringComparer.Ordinal);
    private static readonly HashSet<string> QuantumSet = new(QuantumNames, StringComparer.Ordinal);
    public static TufDifficultyFilter AllRanked { get; } = new(0, RankedNames.Count - 1, Array.Empty<string>());
    public int MinIndex { get; }
    public int MaxIndex { get; }
    public string MinName => RankedNames[MinIndex];
    public string MaxName => RankedNames[MaxIndex];
    public IReadOnlyList<string> SelectedDifficulties { get; }
    private readonly HashSet<string> selectedSet;
    public TufDifficultyFilter(int minIndex, int maxIndex, IEnumerable<string>? selected = null) {
        int last = RankedNames.Count - 1;
        minIndex = Math.Clamp(minIndex, 0, last);
        maxIndex = Math.Clamp(maxIndex, 0, last);
        if(minIndex > maxIndex) (minIndex, maxIndex) = (maxIndex, minIndex);
        MinIndex = minIndex;
        MaxIndex = maxIndex;
        if(selected == null) {
            SelectedDifficulties = Array.Empty<string>();
            selectedSet = new(StringComparer.Ordinal);
            return;
        }
        HashSet<string> requested = new(selected, StringComparer.Ordinal);
        if(requested.Count == 0) {
            SelectedDifficulties = Array.Empty<string>();
            selectedSet = requested;
            return;
        }
        List<string> ordered = new(requested.Count);
        for(int i = 0; i < SpecialNames.Count; i++)
            if(requested.Contains(SpecialNames[i])) ordered.Add(SpecialNames[i]);
        for(int i = 0; i < QuantumNames.Count; i++)
            if(requested.Contains(QuantumNames[i])) ordered.Add(QuantumNames[i]);
        SelectedDifficulties = ordered.Count == 0 ? Array.Empty<string>() : ordered.AsReadOnly();
        selectedSet = ordered.Count == requested.Count ? requested : new(ordered, StringComparer.Ordinal);
    }
    public TufDifficultyFilter WithRange(int minIndex, int maxIndex) =>
        new(minIndex, maxIndex, SelectedDifficulties);
    public TufDifficultyFilter Toggle(string name) {
        if(!SpecialSet.Contains(name) && !QuantumSet.Contains(name)) return this;
        HashSet<string> selected = new(SelectedDifficulties, StringComparer.Ordinal);
        if(!selected.Add(name)) selected.Remove(name);
        return new(MinIndex, MaxIndex, selected);
    }
    public bool IsSelected(string name) => selectedSet.Contains(name);
    public static bool IsSpecialName(string? name) =>
        name != null && (SpecialSet.Contains(name) || QuantumSet.Contains(name));
    public static bool IsQuantum(string name) => QuantumSet.Contains(name);
    public bool HasQuantum {
        get {
            for(int i = 0; i < SelectedDifficulties.Count; i++)
                if(QuantumSet.Contains(SelectedDifficulties[i])) return true;
            return false;
        }
    }
    public int QuantumMinIndex {
        get {
            for(int i = 0; i < QuantumNames.Count; i++)
                if(selectedSet.Contains(QuantumNames[i])) return i;
            return 0;
        }
    }
    public int QuantumMaxIndex {
        get {
            for(int i = QuantumNames.Count - 1; i >= 0; i--)
                if(selectedSet.Contains(QuantumNames[i])) return i;
            return QuantumNames.Count - 1;
        }
    }
    public TufDifficultyFilter WithQuantumRange(int minIndex, int maxIndex) {
        int last = QuantumNames.Count - 1;
        minIndex = Math.Clamp(minIndex, 0, last);
        maxIndex = Math.Clamp(maxIndex, 0, last);
        if(minIndex > maxIndex) (minIndex, maxIndex) = (maxIndex, minIndex);
        List<string> selected = new(SpecialNames.Count + (maxIndex - minIndex + 1));
        for(int i = 0; i < SelectedDifficulties.Count; i++)
            if(SpecialSet.Contains(SelectedDifficulties[i])) selected.Add(SelectedDifficulties[i]);
        for(int i = minIndex; i <= maxIndex; i++) selected.Add(QuantumNames[i]);
        return new(MinIndex, MaxIndex, selected);
    }
    public TufDifficultyFilter WithoutQuantum() {
        List<string> selected = new(SpecialNames.Count);
        for(int i = 0; i < SelectedDifficulties.Count; i++)
            if(SpecialSet.Contains(SelectedDifficulties[i])) selected.Add(SelectedDifficulties[i]);
        return new(MinIndex, MaxIndex, selected);
    }
    public bool Equals(TufDifficultyFilter? other) => other != null && MinIndex == other.MinIndex
        && MaxIndex == other.MaxIndex && SelectedDifficulties.SequenceEqual(other.SelectedDifficulties);
    public override bool Equals(object? obj) => Equals(obj as TufDifficultyFilter);
    public override int GetHashCode() {
        int hash = HashCode.Combine(MinIndex, MaxIndex);
        foreach(string name in SelectedDifficulties) hash = HashCode.Combine(hash, name);
        return hash;
    }
    private static IReadOnlyList<string> BuildRankedNames() {
        List<string> values = new(60);
        foreach(string band in new[] { "P", "G", "U" })
            for(int i = 1; i <= 20; i++) values.Add(band + i);
        return values.AsReadOnly();
    }
    private static Dictionary<string, int> BuildRankIndex() {
        Dictionary<string, int> index = new(RankedNames.Count, StringComparer.Ordinal);
        for(int i = 0; i < RankedNames.Count; i++) index[RankedNames[i]] = i;
        return index;
    }
}
public sealed class TufLevel {
    public int Id { get; }
    public string Song { get; }
    public string Artist { get; }
    public string Creator { get; }
    public string Difficulty { get; }
    public string DifficultyColor { get; }
    public int Clears { get; }
    public int Likes { get; }
    public Uri? DownloadUri { get; private set; }
    public string FileId { get; set; } = "";
    public long UpdatedAtUtc { get; set; }
    public long SizeBytes { get; set; }
    public TufUpdateState UpdateState { get; set; }
    public string VideoLink { get; set; } = "";
    public string Suffix { get; set; } = "";
    public string MainLevelCode { get; set; } = "";
    public bool MainLevelResolved { get; set; }
    public int DifficultyRank { get; set; }
    public TufItemState State { get; set; }
    public float Progress { get; set; }
    public string Error { get; set; } = "";
    public IReadOnlyList<string>? Charts { get; set; }
    public string? ChartsRoot { get; set; }
    public string? InstallFolder { get; set; }
    public long InstalledAtUtc { get; set; }
    public TufLevel(int id, string song, string artist, string creator, string difficulty,
        string difficultyColor, int clears, int likes, Uri? downloadUri) {
        Id = id;
        Song = song;
        Artist = artist;
        Creator = creator;
        Difficulty = difficulty;
        DifficultyColor = difficultyColor;
        Clears = clears;
        Likes = likes;
        DownloadUri = downloadUri;
        State = downloadUri == null ? TufItemState.Unavailable : TufItemState.Download;
    }
    internal void SetSource(Uri? downloadUri, string fileId) {
        if(downloadUri != null) DownloadUri = downloadUri;
        if(!string.IsNullOrEmpty(fileId)) FileId = fileId;
    }
}
public sealed class TufPage {
    public IReadOnlyList<TufLevel> Results { get; }
    public bool HasMore { get; }
    public int ConsumedCount { get; }
    public TufPage(IReadOnlyList<TufLevel> results, bool hasMore, int consumedCount = -1) {
        Results = results ?? Array.Empty<TufLevel>();
        HasMore = hasMore;
        ConsumedCount = consumedCount < 0 ? Results.Count : Math.Max(0, consumedCount);
    }
}
public static class TufInput {
    public static string NormalizeQuery(string? value) {
        if(string.IsNullOrEmpty(value)) return "";
        bool ascii = true;
        for(int i = 0; i < value.Length; i++) {
            if(value[i] > 0x7F) {
                ascii = false;
                break;
            }
        }
        string normalized = ascii ? value : value.Normalize(NormalizationForm.FormKC);
        return CollapseAndCap(normalized, "", 128);
    }
    public static string CapDisplay(string? value, string fallback, int max = 120) {
        if(string.IsNullOrEmpty(value)) return fallback;
        return CollapseAndCap(value, fallback, max);
    }
    private static string CollapseAndCap(string value, string fallback, int max) {
        int len = value.Length;
        int start = 0;
        while(start < len && char.IsWhiteSpace(value[start])) start++;
        if(start == len) return fallback;
        int end = len - 1;
        while(end > start && char.IsWhiteSpace(value[end])) end--;
        if(max <= 0) return "";
        int spanLen = end - start + 1;
        int checkEnd = start + Math.Min(spanLen, max);
        bool clean = true;
        bool prevSpace = false;
        for(int i = start; i < checkEnd; i++) {
            char c = value[i];
            if(c == ' ') {
                if(prevSpace) {
                    clean = false;
                    break;
                }
                prevSpace = true;
            } else if(char.IsWhiteSpace(c)) {
                clean = false;
                break;
            } else {
                prevSpace = false;
            }
        }
        if(clean) {
            if(start == 0 && spanLen == len && spanLen <= max) return value;
            return value.Substring(start, Math.Min(spanLen, max));
        }
        Span<char> dst = max <= 512 ? stackalloc char[max] : new char[max];
        int written = 0;
        bool inSpace = false;
        for(int i = start; i <= end && written < max; i++) {
            char c = value[i];
            if(char.IsWhiteSpace(c)) {
                if(!inSpace) {
                    dst[written++] = ' ';
                    inSpace = true;
                }
            } else {
                dst[written++] = c;
                inSpace = false;
            }
        }
        return new string(dst.Slice(0, written));
    }
    public static string NormalizeColor(string? value) {
        if(value == null || value.Length != 7 || value[0] != '#') return "#FFFFFF";
        bool hasLower = false;
        for(int i = 1; i < 7; i++) {
            char c = value[i];
            if(c is >= '0' and <= '9' or >= 'A' and <= 'F') continue;
            if(c is >= 'a' and <= 'f') {
                hasLower = true;
                continue;
            }
            return "#FFFFFF";
        }
        return hasLower ? value.ToUpperInvariant() : value;
    }
}
