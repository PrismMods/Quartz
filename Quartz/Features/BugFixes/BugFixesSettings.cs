using Newtonsoft.Json.Linq;
using Quartz.IO;
using Quartz.IO.Interface;
namespace Quartz.Features.BugFixes;
public sealed class BugFixesSettings : ISettingsFile {
    public bool WindowsPaths = true;
    public bool EditorPitch = true;
    public JToken Serialize() => new JObject {
        [nameof(WindowsPaths)] = WindowsPaths,
        [nameof(EditorPitch)] = EditorPitch,
    };
    public void Deserialize(JToken token) {
        WindowsPaths = IOUtils.Read(token, nameof(WindowsPaths), WindowsPaths);
        EditorPitch = IOUtils.Read(token, nameof(EditorPitch), EditorPitch);
    }
}
