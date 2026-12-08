using System.Reflection;
using Quartz.Core;
using Quartz.Plugins;
namespace Quartz.Features.KeyViewer.Js;
internal static class KvJsAssemblies {
    private static bool loaded;
    internal static bool Loaded => loaded;
    private static bool failed;
    // Jint first: the expected Acornima and Unsafe come from the Jint actually in use.
    private static readonly string[] Names = [
        "Jint",
        "SixLabors.ImageSharp",
        "Acornima",
        "System.Runtime.CompilerServices.Unsafe",
    ];
    public static bool EnsureLoaded() {
        if(loaded) return true;
        if(failed) return false;
        try {
            Assembly self = typeof(KvJsAssemblies).Assembly;
            Dictionary<string, AssemblyName> wanted = new(StringComparer.Ordinal);
            Expect(self, wanted);
            SnapshotLoaded(out List<Assembly> loadedAssemblies, out List<AssemblyName> loadedNames);
            foreach(string name in Names) {
                wanted.TryGetValue(name, out AssemblyName want);
                Assembly chosen = FindLoaded(loadedAssemblies, loadedNames, name, want, out Assembly other);
                if(chosen == null) {
                    chosen = LoadEmbedded(self, name);
                    if(chosen == null) {
                        MainCore.Log.Msg("[KeyViewerJS] Missing embedded assembly: " + name);
                        failed = true;
                        return false;
                    }
                    if(other != null)
                        MainCore.Log.Msg($"[KeyViewerJS] another mod loaded {name} {other.GetName().Version}; using Quartz's own {chosen.GetName().Version}");
                }
                PluginIdentityResolver.Publish(chosen);
                Expect(chosen, wanted);
            }
            loaded = true;
            return true;
        } catch(Exception ex) {
            failed = true;
            MainCore.Log.Msg("[KeyViewer] Failed to load embedded assemblies: " + ex.Message);
            return false;
        }
    }
    private static void Expect(Assembly assembly, Dictionary<string, AssemblyName> wanted) =>
        AssemblyIdentity.Expect(assembly.GetReferencedAssemblies(), Names, wanted);
    private static void SnapshotLoaded(out List<Assembly> assemblies, out List<AssemblyName> names) {
        assemblies = [];
        names = [];
        foreach(Assembly assembly in AppDomain.CurrentDomain.GetAssemblies()) {
            try {
                names.Add(assembly.GetName());
                assemblies.Add(assembly);
            } catch(Exception e) { Diag.Ignore(e); }
        }
    }
    private static Assembly FindLoaded(List<Assembly> assemblies, List<AssemblyName> names,
        string name, AssemblyName want, out Assembly other) {
        int pick = AssemblyIdentity.Pick(names, name, want, out int passed);
        other = passed >= 0 ? assemblies[passed] : null;
        return pick >= 0 ? assemblies[pick] : null;
    }
    private static Assembly LoadEmbedded(Assembly self, string name) {
        using Stream stream = self.GetManifestResourceStream("Quartz.KeyViewer.Js." + name + ".dll");
        if(stream == null) return null;
        byte[] bytes = new byte[stream.Length];
        int read = 0;
        while(read < bytes.Length) {
            int n = stream.Read(bytes, read, bytes.Length - read);
            if(n <= 0) break;
            read += n;
        }
        return Assembly.Load(bytes);
    }
}
