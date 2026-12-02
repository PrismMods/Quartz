#nullable enable
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Quartz.Plugins;
using static Asserts;
// Guards the bundled-library loader. A Key Viewer once refused to start because another mod had loaded a different
// Jint, Quartz reused it by name, and the real Jint then had to come through another mod's failing resolver.
static class AssemblyIdentityTests {
    private static readonly byte[] JintToken = [0x2e, 0x92, 0xba, 0x9c, 0x8d, 0x81, 0x15, 0x7f];
    private static AssemblyName Name(string name, string version, byte[] token) {
        AssemblyName result = new(name) { Version = new Version(version) };
        result.SetPublicKeyToken(token);
        return result;
    }
    public static void TestOnlyTheExactBuildIsReused() {
        AssemblyName want = Name("Jint", "4.16.0.0", JintToken);
        Assert(AssemblyIdentity.Same(Name("Jint", "4.16.0.0", JintToken), want), "the exact build is reused");
        Assert(!AssemblyIdentity.Same(Name("Jint", "3.1.6.0", JintToken), want), "an older build of the same library is not");
        Assert(!AssemblyIdentity.Same(Name("Jint", "4.17.0.0", JintToken), want), "nor a newer one");
        Assert(!AssemblyIdentity.Same(Name("Jint", "4.16.0.0", []), want), "nor an unsigned rebuild of the same version");
        Assert(!AssemblyIdentity.Same(Name("Jint", "4.16.0.0", [1, 2, 3, 4, 5, 6, 7, 8]), want), "nor one signed by someone else");
        Assert(AssemblyIdentity.Same(Name("Jint", "1.0.0.0", []), null), "with nothing to compare against, the name decides");
    }
    public static void TestAnotherModsCopyIsPassedOver() {
        AssemblyName want = Name("Jint", "4.16.0.0", JintToken);
        List<AssemblyName> loaded = [
            Name("Esprima", "3.0.5.0", JintToken),
            Name("Jint", "3.1.6.0", JintToken),
            Name("Jint", "4.16.0.0", []),
        ];
        Assert(AssemblyIdentity.Pick(loaded, "Jint", want, out int other) == -1, "other mods' copies mean Quartz loads its own");
        Assert(other == 1, "the first copy passed over is reported, so the log can name it");
        loaded.Add(Name("Jint", "4.16.0.0", JintToken));
        Assert(AssemblyIdentity.Pick(loaded, "Jint", want, out _) == 3, "an exact copy already loaded is reused");
        Assert(AssemblyIdentity.Pick(loaded, "Acornima", Name("Acornima", "1.7.0.0", []), out int none) == -1 && none == -1,
            "a library nobody loaded yet is loaded from the bundle");
    }
    public static void TestExpectationsComeFromTheReferences() {
        Dictionary<string, AssemblyName> wanted = [];
        string[] names = ["Jint", "Acornima"];
        AssemblyIdentity.Expect([Name("netstandard", "2.1.0.0", []), Name("Jint", "4.16.0.0", JintToken)], names, wanted);
        AssemblyIdentity.Expect([Name("Jint", "9.9.9.9", JintToken), Name("Acornima", "1.7.0.0", [])], names, wanted);
        Assert(wanted.Count == 2 && !wanted.ContainsKey("netstandard"), "only bundled libraries get an expectation");
        Assert(wanted["Jint"].Version == new Version(4, 16, 0, 0), "the first reference wins: Quartz's own, read before Jint's");
    }
    public static void TestLoadFailuresAreToldApartFromPluginErrors() {
        Assert(AssemblyIdentity.IsLoadFailure(new TypeInitializationException("KvJsRuntime", new TypeLoadException())),
            "a runtime type that could not initialise");
        Assert(AssemblyIdentity.IsLoadFailure(new TypeLoadException()), "a type that could not load");
        Assert(AssemblyIdentity.IsLoadFailure(new FileLoadException("x", "Jint, Version=4.16.0.0")), "an assembly that would not load");
        Assert(AssemblyIdentity.IsLoadFailure(new FileNotFoundException("x", "Jint, Version=4.16.0.0, Culture=neutral")),
            "an assembly that could not be found");
        Assert(!AssemblyIdentity.IsLoadFailure(new FileNotFoundException("x", "C:/plugins/clock.js")),
            "a missing plugin file is the plugin's problem, not the engine's");
        Assert(!AssemblyIdentity.IsLoadFailure(new InvalidOperationException()) && !AssemblyIdentity.IsLoadFailure(new IOException()),
            "ordinary errors are not mistaken for a broken engine");
    }
    // Every library in the bundle must reference the others at exactly the identity the bundle carries; otherwise the
    // loader skips one copy and resolution falls through to other mods' handlers again.
    public static void TestTheBundleIsSelfConsistent() {
        string libs = Path.Combine(RepoRoot(), "Quartz", "Features", "KeyViewer", "libs");
        Dictionary<string, AssemblyName> bundle = [];
        foreach(string file in Directory.GetFiles(libs, "*.dll")) {
            AssemblyName name = AssemblyName.GetAssemblyName(file);
            bundle[name.Name!] = name;
        }
        bundle["SixLabors.ImageSharp"] = typeof(SixLabors.ImageSharp.Image).Assembly.GetName();
        foreach(string file in Directory.GetFiles(libs, "*.dll"))
            foreach(AssemblyName reference in References(file))
                if(bundle.TryGetValue(reference.Name!, out AssemblyName? carried))
                    Assert(AssemblyIdentity.Same(carried, reference),
                        $"{Path.GetFileName(file)} needs {reference.FullName}, but the bundle carries {carried.FullName}");
    }
    // Every library the csproj bundles has to be in the loader's list, or nothing loads it before its first use.
    public static void TestEveryBundledLibraryIsLoaded() {
        string root = RepoRoot();
        string csproj = File.ReadAllText(Path.Combine(root, "Quartz", "Quartz.csproj"));
        string loader = File.ReadAllText(Path.Combine(root, "Quartz", "Features", "KeyViewer", "Js", "KvJsAssemblies.cs"));
        HashSet<string> embedded = [.. Regex.Matches(csproj, @"LogicalName=""Quartz\.KeyViewer\.Js\.(.+?)\.dll""").Select(m => m.Groups[1].Value)];
        Match list = Regex.Match(loader, @"Names = \[(.*?)\];", RegexOptions.Singleline);
        HashSet<string> loaded = [.. Regex.Matches(list.Groups[1].Value, @"""([^""]+)""").Select(m => m.Groups[1].Value)];
        Assert(embedded.Count > 0 && embedded.SetEquals(loaded),
            $"bundled [{string.Join(", ", embedded)}] and loaded [{string.Join(", ", loaded)}] must match");
        string imageSharp = Regex.Match(csproj, @"Include=""SixLabors\.ImageSharp"" Version=""([^""]+)""").Groups[1].Value;
        string tests = File.ReadAllText(Path.Combine(root, "Quartz.Tests", "Quartz.Tests.csproj"));
        Assert(imageSharp.Length > 0 && tests.Contains($@"Include=""SixLabors.ImageSharp"" Version=""{imageSharp}"""),
            "the tests check the ImageSharp build the mod bundles");
    }
    private static IEnumerable<AssemblyName> References(string file) {
        using PEReader pe = new(File.OpenRead(file));
        MetadataReader md = pe.GetMetadataReader();
        List<AssemblyName> found = [];
        foreach(AssemblyReferenceHandle handle in md.AssemblyReferences) found.Add(md.GetAssemblyReference(handle).GetAssemblyName());
        return found;
    }
    private static string RepoRoot([CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));
}
