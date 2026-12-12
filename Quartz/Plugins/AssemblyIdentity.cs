#nullable enable
using System.IO;
using System.Reflection;
namespace Quartz.Plugins;
// Rules for libraries Quartz carries inside itself and loads at runtime (Jint, ImageSharp, ...). Unity-free so the
// tests pin them: a copy another mod already loaded is reused only when it is exactly the build Quartz was
// compiled against. Anything looser hands resolution to the AssemblyResolve chain, where another mod's handler can
// answer first and fail the load, which is how a Key Viewer once refused to start at all.
internal static class AssemblyIdentity {
    public static bool Same(AssemblyName loaded, AssemblyName? want) =>
        want == null || (loaded.Version == want.Version && Token(loaded) == Token(want));
    public static string Token(AssemblyName name) {
        byte[]? token = name.GetPublicKeyToken();
        return token == null ? "" : BitConverter.ToString(token);
    }
    // Index of the loaded assembly to reuse, or -1 to load our own; other is a same-named copy we passed over.
    public static int Pick(IReadOnlyList<AssemblyName> loaded, string name, AssemblyName? want, out int other) {
        other = -1;
        for(int i = 0; i < loaded.Count; i++) {
            if(!string.Equals(loaded[i].Name, name, StringComparison.Ordinal)) continue;
            if(Same(loaded[i], want)) return i;
            if(other < 0) other = i;
        }
        return -1;
    }
    // The identity each bundled library must have, read from what actually references it.
    public static void Expect(IEnumerable<AssemblyName> references, IReadOnlyCollection<string> names,
        IDictionary<string, AssemblyName> wanted) {
        foreach(AssemblyName reference in references)
            if(reference.Name != null && names.Contains(reference.Name) && !wanted.ContainsKey(reference.Name))
                wanted[reference.Name] = reference;
    }
    // A failure to load or initialise code that needs a missing library, as opposed to the code's own errors.
    public static bool IsLoadFailure(Exception e) =>
        e is TypeInitializationException or TypeLoadException or FileLoadException or BadImageFormatException
        || (e is FileNotFoundException missing && missing.FileName?.Contains("Version=") == true);
}
