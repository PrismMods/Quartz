#nullable enable
using System.IO.Compression;
using System.Text;
using Quartz.Core;
namespace Quartz.Features.Tuf;
public static class TufArchive {
    public const int MaxEntries = 10_000;
    private static readonly int[] LegacyCodePages = { 949, 932, 936, 950, 1252 };
    public static long DeclaredSize(string archivePath) {
        using ZipArchive archive = ZipFile.OpenRead(archivePath);
        return DeclaredSize(archive);
    }
    private static long DeclaredSize(ZipArchive archive) {
        if(archive.Entries.Count > MaxEntries) throw new InvalidDataException("Archive contains too many entries.");
        long total = 0;
        foreach(ZipArchiveEntry entry in archive.Entries) {
            long size = entry.Length;
            if(size < 0) throw new InvalidDataException("Archive declares a negative entry size.");
            total = long.MaxValue - size < total ? long.MaxValue : total + size;
        }
        return total;
    }
    public static int Extract(string archivePath, string destination) => Extract(archivePath, destination, null);
    public static int Extract(string archivePath, string destination, Action<long>? checkDeclaredSize) {
        using ZipArchive archive = ZipFile.OpenRead(archivePath);
        if(archive.Entries.Count > MaxEntries) throw new InvalidDataException("Archive contains too many entries.");
        if(checkDeclaredSize != null) checkDeclaredSize(DeclaredSize(archive));
        string root = Path.GetFullPath(destination);
        Directory.CreateDirectory(root);
        string prefix = root.EndsWith(Path.DirectorySeparatorChar.ToString())
            ? root : root + Path.DirectorySeparatorChar;
        StringComparer dirComparer = TufInstallPaths.PathComparison == StringComparison.OrdinalIgnoreCase
            ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        HashSet<string> createdDirs = new(dirComparer) { root };
        byte[] buffer = new byte[65536];
        int skipped = 0;
        foreach(ZipArchiveEntry entry in archive.Entries) {
            if(IsSymlink(entry)) throw new InvalidDataException("Archive contains a symbolic link.");
            string original = RecoverEntryName(entry.FullName);
            string relative = NormalizeEntry(original);
            if(string.IsNullOrEmpty(relative)) continue;
            string target;
            try { target = Path.GetFullPath(Path.Combine(root, relative)); }
            catch(Exception e) when(IsSkippableEntryError(e)) { skipped++; continue; }
            if(!target.StartsWith(prefix, TufInstallPaths.PathComparison)) throw new InvalidDataException("Archive path escapes level folder.");
            if(original.EndsWith('/') || original.EndsWith('\\') || string.IsNullOrEmpty(entry.Name)) {
                if(createdDirs.Add(target)) Directory.CreateDirectory(target);
                continue;
            }
            long size = entry.Length;
            if(size < 0) throw new InvalidDataException("Archive declares a negative entry size.");
            bool created = false;
            try {
                string parent = Path.GetDirectoryName(target)!;
                if(createdDirs.Add(parent)) Directory.CreateDirectory(parent);
                using Stream input = entry.Open();
                using FileStream output = new(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                created = true;
                CopyBounded(input, output, size, buffer);
            } catch(Exception e) when(IsSkippableEntryError(e)) {
                skipped++;
                // a duplicate entry fails CreateNew; deleting then would remove the first copy
                if(created) TryDelete(target);
            }
        }
        return skipped;
    }
    public static void FlattenSingleRoot(string destination) {
        string root = Path.GetFullPath(destination);
        for(int depth = 0; depth < 4; depth++) {
            if(!Directory.Exists(root)) return;
            string[] dirs = Directory.GetDirectories(root)
                .Where(d => !string.Equals(Path.GetFileName(d), "__MACOSX", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            bool anyRealFile = Directory.GetFiles(root).Any(f =>
                Path.GetFileName(f) is not (".DS_Store" or "Thumbs.db" or "desktop.ini"));
            if(dirs.Length != 1 || anyRealFile) return;
            string wrapper = dirs[0];
            if((File.GetAttributes(wrapper) & FileAttributes.ReparsePoint) != 0) return;
            string staging = Path.Combine(root, ".flatten-" + Guid.NewGuid().ToString("N"));
            Directory.Move(wrapper, staging);
            foreach(string child in Directory.GetFileSystemEntries(staging)) {
                string target = Path.Combine(root, Path.GetFileName(child));
                if(Directory.Exists(child)) Directory.Move(child, target);
                else File.Move(child, target);
            }
            Directory.Delete(staging);
        }
    }
    public static IReadOnlyList<string> ListCharts(string? root, string? archiveStem = null) {
        if(string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return Array.Empty<string>();
        string rootFull = Path.GetFullPath(root);
        if((File.GetAttributes(rootFull) & FileAttributes.ReparsePoint) != 0) return Array.Empty<string>();
        List<FileInfo> candidates = EnumerateFilesSafely(rootFull).ToList();
        if(candidates.Count == 0) return Array.Empty<string>();
        string? wanted = string.IsNullOrWhiteSpace(archiveStem) ? null : SafeStem(archiveStem) + ".adofai";
        return candidates
            .OrderByDescending(f => string.Equals(f.Name, "main.adofai", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(f => wanted != null && string.Equals(f.Name, wanted, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(f => f.Length)
            .ThenBy(f => f.FullName, StringComparer.OrdinalIgnoreCase)
            .Select(f => f.FullName)
            .ToList();
    }
    public static string? SelectChart(string? root, string? archiveStem = null) =>
        ListCharts(root, archiveStem).FirstOrDefault();
    public static bool IsChartUnderRoot(string? path, string? root) {
        if(string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(root)
            || !string.Equals(Path.GetExtension(path), ".adofai", StringComparison.OrdinalIgnoreCase)) return false;
        string rootFull = Path.GetFullPath(root);
        string prefix = rootFull.EndsWith(Path.DirectorySeparatorChar.ToString())
            ? rootFull : rootFull + Path.DirectorySeparatorChar;
        string full = Path.GetFullPath(path);
        if(!full.StartsWith(prefix, TufInstallPaths.PathComparison) || !File.Exists(full)) return false;
        string? current = full;
        while(current != null && !string.Equals(current, rootFull, TufInstallPaths.PathComparison)) {
            if((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return false;
            current = Path.GetDirectoryName(current);
        }
        if(current == null) return false;
        return (File.GetAttributes(rootFull) & FileAttributes.ReparsePoint) == 0;
    }
    private static string NormalizeEntry(string name) {
        if(string.IsNullOrEmpty(name)) return "";
        string value = name.Replace('\\', '/');
        if(value.StartsWith('/') || (value.Length >= 2 && char.IsLetter(value[0]) && value[1] == ':'))
            throw new InvalidDataException("Archive contains an absolute path.");
        string[] parts = value.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if(parts.Any(p => p is "." or "..")) throw new InvalidDataException("Archive contains path traversal.");
        return Path.Combine(parts);
    }
    private static string RecoverEntryName(string name) {
        if(string.IsNullOrEmpty(name)) return name;
        bool hasHigh = false;
        foreach(char c in name) {
            if(c > 0xFF) return name;
            if(c > 0x7F) hasHigh = true;
        }
        if(!hasHigh) return name;
        byte[] raw = new byte[name.Length];
        for(int i = 0; i < name.Length; i++) raw[i] = (byte)name[i];
        try { return new UTF8Encoding(false, true).GetString(raw); } catch(Exception e) { Diag.Ignore(e); }
        foreach(int codePage in LegacyCodePages) {
            try {
                string decoded = Encoding.GetEncoding(codePage).GetString(raw);
                if(decoded.IndexOf('\uFFFD') < 0) return decoded;
            } catch(Exception e) { Diag.Ignore(e); }
        }
        return name;
    }
    private static bool IsSkippableEntryError(Exception e) =>
        e is NotSupportedException or IOException or UnauthorizedAccessException
          or InvalidDataException or ArgumentException or System.Security.SecurityException;
    private static void TryDelete(string path) {
        try { if(File.Exists(path)) File.Delete(path); } catch(Exception e) { Diag.Ignore(e); }
    }
    private static bool IsSymlink(ZipArchiveEntry entry) {
        int unixMode = (entry.ExternalAttributes >> 16) & 0xF000;
        return unixMode == 0xA000;
    }
    private static void CopyBounded(Stream input, Stream output, long expected, byte[] buffer) {
        long written = 0;
        while(true) {
            int read = input.Read(buffer, 0, buffer.Length);
            if(read == 0) break;
            written += read;
            if(written > expected) throw new InvalidDataException("Archive entry exceeded declared size.");
            output.Write(buffer, 0, read);
        }
        if(written != expected) throw new InvalidDataException("Archive entry size did not match its header.");
    }
    private static string SafeStem(string? value) {
        string stem = Path.GetFileNameWithoutExtension(value ?? "");
        foreach(char c in Path.GetInvalidFileNameChars()) stem = stem.Replace(c.ToString(), "");
        return stem;
    }
    private static IEnumerable<FileInfo> EnumerateFilesSafely(string root) {
        Stack<string> pending = new();
        pending.Push(root);
        int seen = 0;
        while(pending.Count > 0) {
            string directory = pending.Pop();
            foreach(string file in Directory.EnumerateFiles(directory)) {
                if(++seen > MaxEntries) throw new InvalidDataException("Cached level contains too many files.");
                if(!file.EndsWith(".adofai", StringComparison.OrdinalIgnoreCase)) continue;
                string name = Path.GetFileName(file);
                if(name.IndexOf("backup", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if((File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0) yield return new FileInfo(file);
            }
            foreach(string child in Directory.EnumerateDirectories(directory)) {
                if(++seen > MaxEntries) throw new InvalidDataException("Cached level contains too many files.");
                if((File.GetAttributes(child) & FileAttributes.ReparsePoint) == 0) pending.Push(child);
            }
        }
    }
}
