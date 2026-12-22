#nullable enable
using System.Text;
using Newtonsoft.Json;
using Quartz.Core;
namespace Quartz.Features.Tuf;
public sealed class TufChartInfo {
    private const long MaxScanBytes = 64L * 1024 * 1024;
    public string Song { get; }
    public string Artist { get; }
    public string Creator { get; }
    public bool IsEmpty => Song.Length == 0 && Artist.Length == 0 && Creator.Length == 0;
    private TufChartInfo(string song, string artist, string creator) {
        Song = song;
        Artist = artist;
        Creator = creator;
    }
    public static TufChartInfo? Read(string? chartPath) {
        if(string.IsNullOrWhiteSpace(chartPath)) return null;
        try {
            if(!File.Exists(chartPath)) return null;
            using FileStream file = new(chartPath!, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using StreamReader text = new(file, Encoding.UTF8, true);
            using JsonTextReader reader = new(text) {
                MaxDepth = 16,
                DateParseHandling = DateParseHandling.None
            };
            while(reader.Read()) {
                if(reader.TokenType != JsonToken.PropertyName) {
                    if(file.Position > MaxScanBytes) return null;
                    continue;
                }
                if(!string.Equals(reader.Value as string, "settings", StringComparison.Ordinal)) {
                    reader.Skip();
                    if(file.Position > MaxScanBytes) return null;
                    continue;
                }
                if(!reader.Read() || reader.TokenType != JsonToken.StartObject) return null;
                string? song = null;
                string? artist = null;
                string? author = null;
                int found = 0;
                while(reader.Read() && reader.TokenType != JsonToken.EndObject) {
                    if(reader.TokenType != JsonToken.PropertyName) continue;
                    string prop = (string)reader.Value!;
                    if(!reader.Read()) break;
                    if(prop == "song") {
                        song = ReadString(reader);
                        found |= 1;
                    } else if(prop == "artist") {
                        artist = ReadString(reader);
                        found |= 2;
                    } else if(prop == "author") {
                        author = ReadString(reader);
                        found |= 4;
                    } else {
                        reader.Skip();
                    }
                    if(found == 7) break;
                }
                TufChartInfo info = new(
                    TufInput.CapDisplay(song, ""),
                    TufInput.CapDisplay(artist, ""),
                    TufInput.CapDisplay(author, ""));
                return info.IsEmpty ? null : info;
            }
        } catch(Exception e) { Diag.Ignore(e); }
        return null;
    }
    private static string? ReadString(JsonTextReader reader) {
        switch(reader.TokenType) {
            case JsonToken.String: return (string?)reader.Value;
            case JsonToken.Integer:
            case JsonToken.Float:
            case JsonToken.Boolean: return Convert.ToString(reader.Value, System.Globalization.CultureInfo.InvariantCulture);
            case JsonToken.Null: return null;
            default:
                reader.Skip();
                return null;
        }
    }
}
