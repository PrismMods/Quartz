using System.Buffers;
using System.Globalization;
using System.Net;
using System.Text;
using Newtonsoft.Json;
using Quartz.Core;
namespace Quartz.Features.Tuf;
public sealed class TufApiClient : IDisposable {
    private const int MaxJsonBytes = 2 * 1024 * 1024;
    private static readonly Uri ApiOrigin = new("https://api.tuforums.com/");
    private readonly HttpClient http;
    private CancellationTokenSource staleRequest;
    public TufApiClient() {
#pragma warning disable SYSLIB0014
        try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch(Exception e) { Diag.Ignore(e); }
#pragma warning restore SYSLIB0014
        http = Quartz.Net.QuartzHttp.CreateClient(autoRedirect: false);
        http.BaseAddress = ApiOrigin;
        http.Timeout = TimeSpan.FromSeconds(20);
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Quartz-TUF/1.0");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    }
    public async Task<TufPage> FetchAsync(string query, TufSort sort, bool ascending, int offset,
        TufDifficultyFilter filter, CancellationToken token) {
#if DEBUG
        SelfTestDoor.Guard();
#endif
        staleRequest?.Cancel();
        staleRequest?.Dispose();
        staleRequest = CancellationTokenSource.CreateLinkedTokenSource(token);
        CancellationToken requestToken = staleRequest.Token;
        string path = BuildPath(query, sort, ascending, offset, filter);
        using HttpResponseMessage response = await http.GetAsync(path, HttpCompletionOption.ResponseHeadersRead, requestToken)
            .ConfigureAwait(false);
        if((int)response.StatusCode is >= 300 and < 400) throw new HttpRequestException("Unexpected API redirect.");
        TufNetworkPolicy.EnsureSuccess(response);
        if(response.Content.Headers.ContentLength > MaxJsonBytes) throw new InvalidDataException("TUF response is too large.");
        using Stream stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        using MemoryStream ms = await ReadBoundedStreamAsync(stream, MaxJsonBytes, requestToken).ConfigureAwait(false);
        requestToken.ThrowIfCancellationRequested();
        return Parse(ms);
    }
    public async Task<TufLevel> FetchLevelAsync(int id, CancellationToken token) {
#if DEBUG
        SelfTestDoor.Guard();
#endif
        if(id <= 0) return null;
        using HttpResponseMessage response = await http.GetAsync("v2/database/levels/" + id,
            HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        if((int)response.StatusCode is >= 300 and < 400) throw new HttpRequestException("Unexpected API redirect.");
        TufNetworkPolicy.EnsureSuccess(response);
        if(response.Content.Headers.ContentLength > MaxJsonBytes) throw new InvalidDataException("TUF response is too large.");
        using Stream stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        using MemoryStream ms = await ReadBoundedStreamAsync(stream, MaxJsonBytes, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        return ParseLevel(ms);
    }
    internal static TufLevel ParseLevel(byte[] bytes) {
        using MemoryStream ms = new(bytes, false);
        return ParseLevel(ms);
    }
    private static TufLevel ParseLevel(Stream stream) {
        try {
            using StreamReader sr = new(stream, Encoding.UTF8, true, 4096, true);
            using JsonTextReader reader = new(sr) { MaxDepth = 32, DateParseHandling = DateParseHandling.None };
            if(!reader.Read() || reader.TokenType != JsonToken.StartObject)
                throw new InvalidDataException("TUF returned malformed data.");
            bool sawWrapper = false;
            TufLevel wrapped = null;
            RawLevel flat = default;
            while(reader.Read() && reader.TokenType != JsonToken.EndObject) {
                if(reader.TokenType != JsonToken.PropertyName) continue;
                string prop = (string)reader.Value;
                if(!reader.Read()) break;
                if(prop == "level") {
                    sawWrapper = true;
                    wrapped = reader.TokenType == JsonToken.StartObject ? ReadLevelObject(reader) : SkipAndNull(reader);
                } else {
                    ReadLevelProperty(reader, prop, ref flat);
                }
            }
            return sawWrapper ? wrapped : BuildLevel(ref flat);
        } catch(Exception e) when(e is JsonException or InvalidOperationException) {
            throw new InvalidDataException("TUF returned malformed data.", e);
        }
    }
    internal static string BuildPath(string query, TufSort sort, bool ascending, int offset,
        TufDifficultyFilter filter) => TufApiQuery.BuildPath(query, sort, ascending, offset, filter);
    internal static TufPage Parse(byte[] bytes) {
        using MemoryStream ms = new(bytes, false);
        return Parse(ms);
    }
    private static TufPage Parse(Stream stream) {
        try {
            using StreamReader sr = new(stream, Encoding.UTF8, true, 4096, true);
            using JsonTextReader reader = new(sr) { MaxDepth = 32, DateParseHandling = DateParseHandling.None };
            if(!reader.Read() || reader.TokenType != JsonToken.StartObject)
                throw new InvalidDataException("TUF returned malformed data.");
            List<TufLevel> levels = null;
            int consumed = 0;
            bool hasResults = false;
            bool hasMore = false;
            while(reader.Read() && reader.TokenType != JsonToken.EndObject) {
                if(reader.TokenType != JsonToken.PropertyName) continue;
                string prop = (string)reader.Value;
                if(!reader.Read()) break;
                if(prop == "results") {
                    if(reader.TokenType != JsonToken.StartArray) {
                        reader.Skip();
                        continue;
                    }
                    hasResults = true;
                    levels = new(50);
                    while(reader.Read() && reader.TokenType != JsonToken.EndArray) {
                        consumed++;
                        if(consumed > 50) throw new InvalidDataException("TUF returned an invalid result count.");
                        if(reader.TokenType != JsonToken.StartObject) {
                            reader.Skip();
                            continue;
                        }
                        TufLevel level = ReadLevelObject(reader);
                        if(level != null) levels.Add(level);
                    }
                } else if(prop == "hasMore") {
                    hasMore = ReadBool(reader);
                } else {
                    reader.Skip();
                }
            }
            if(!hasResults || levels == null)
                throw new InvalidDataException("TUF returned an invalid result count.");
            return new TufPage(levels, hasMore, consumed);
        } catch(Exception e) when(e is JsonException or InvalidOperationException) {
            throw new InvalidDataException("TUF returned malformed data.", e);
        }
    }
    private struct RawLevel {
        public int Id;
        public string Song;
        public string Artist;
        public string Creator;
        public string Charter;
        public string Credits;
        public string DiffName;
        public string DiffColor;
        public int Clears;
        public int Likes;
        public string DlLink;
        public string VideoLink;
        public string Suffix;
        public string FileId;
        public string UpdatedAt;
    }
    private static TufLevel ReadLevelObject(JsonTextReader reader) {
        RawLevel raw = default;
        while(reader.Read() && reader.TokenType != JsonToken.EndObject) {
            if(reader.TokenType != JsonToken.PropertyName) continue;
            string prop = (string)reader.Value;
            if(!reader.Read()) break;
            ReadLevelProperty(reader, prop, ref raw);
        }
        return BuildLevel(ref raw);
    }
    private static void ReadLevelProperty(JsonTextReader reader, string prop, ref RawLevel raw) {
        switch(prop) {
            case "id": raw.Id = ReadInt(reader); break;
            case "song": raw.Song = ReadString(reader); break;
            case "artist": raw.Artist = ReadString(reader); break;
            case "creator": raw.Creator = ReadString(reader); break;
            case "charter": raw.Charter = ReadString(reader); break;
            case "levelCredits": raw.Credits = TufCredits.ReadLevelCredits(reader); break;
            case "difficulty": ReadDifficulty(reader, ref raw.DiffName, ref raw.DiffColor); break;
            case "clears": raw.Clears = ReadInt(reader); break;
            case "likes": raw.Likes = ReadInt(reader); break;
            case "dlLink": raw.DlLink = ReadString(reader); break;
            case "videoLink": raw.VideoLink = ReadString(reader); break;
            case "suffix": raw.Suffix = ReadString(reader); break;
            case "fileId": raw.FileId = ReadString(reader); break;
            case "updatedAt": raw.UpdatedAt = ReadString(reader); break;
            default: reader.Skip(); break;
        }
    }
    private static void ReadDifficulty(JsonTextReader reader, ref string name, ref string color) {
        if(reader.TokenType != JsonToken.StartObject) {
            reader.Skip();
            return;
        }
        while(reader.Read() && reader.TokenType != JsonToken.EndObject) {
            if(reader.TokenType != JsonToken.PropertyName) continue;
            string prop = (string)reader.Value;
            if(!reader.Read()) break;
            if(prop == "name") name = ReadString(reader);
            else if(prop == "color") color = ReadString(reader);
            else reader.Skip();
        }
    }
    private static TufLevel BuildLevel(ref RawLevel raw) {
        if(raw.Id <= 0) return null;
        Uri download = null;
        if(!string.IsNullOrEmpty(raw.DlLink)
            && Uri.TryCreate(raw.DlLink, UriKind.Absolute, out Uri parsed)
            && TufNetworkPolicy.IsAllowedDownloadUri(parsed)) {
            download = parsed;
        }
        string flat = raw.Creator ?? raw.Charter;
        string creator = !string.IsNullOrWhiteSpace(flat) ? flat : raw.Credits;
        return new TufLevel(
            raw.Id,
            TufInput.CapDisplay(raw.Song, "Unknown song"),
            TufInput.CapDisplay(raw.Artist, "Unknown artist"),
            TufInput.CapDisplay(creator, "Unknown creator"),
            TufInput.CapDisplay(raw.DiffName, "Unranked", 40),
            TufInput.NormalizeColor(raw.DiffColor),
            Math.Max(0, raw.Clears),
            Math.Max(0, raw.Likes),
            download
        ) {
            VideoLink = TufInput.CapDisplay(raw.VideoLink, "", 300),
            Suffix = TufInput.CapDisplay(raw.Suffix, "", 40),
            FileId = TufInput.CapDisplay(raw.FileId, "", 64),
            UpdatedAtUtc = TufUpdateCheck.ParseStamp(raw.UpdatedAt),
        };
    }
    private static TufLevel SkipAndNull(JsonTextReader reader) {
        reader.Skip();
        return null;
    }
    private static string ReadString(JsonTextReader reader) {
        switch(reader.TokenType) {
            case JsonToken.String: return (string)reader.Value;
            case JsonToken.Integer:
            case JsonToken.Float:
            case JsonToken.Boolean: return Convert.ToString(reader.Value, CultureInfo.InvariantCulture);
            case JsonToken.Null: return null;
            default:
                reader.Skip();
                return null;
        }
    }
    private static int ReadInt(JsonTextReader reader) {
        switch(reader.TokenType) {
            case JsonToken.Integer:
            case JsonToken.Float:
                try { return Convert.ToInt32(reader.Value, CultureInfo.InvariantCulture); }
                catch(Exception e) { Diag.Ignore(e); return 0; }
            case JsonToken.String:
                return int.TryParse((string)reader.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;
            case JsonToken.Null: return 0;
            default:
                reader.Skip();
                return 0;
        }
    }
    private static bool ReadBool(JsonTextReader reader) {
        switch(reader.TokenType) {
            case JsonToken.Boolean: return reader.Value is true;
            case JsonToken.Integer: return Convert.ToInt64(reader.Value, CultureInfo.InvariantCulture) != 0;
            case JsonToken.String: return bool.TryParse((string)reader.Value, out bool parsed) && parsed;
            case JsonToken.Null: return false;
            default:
                reader.Skip();
                return false;
        }
    }
    private static async Task<MemoryStream> ReadBoundedStreamAsync(Stream stream, int max, CancellationToken token) {
        MemoryStream output = new();
        byte[] buffer = ArrayPool<byte>.Shared.Rent(32768);
        try {
            while(true) {
                int read = await stream.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false);
                if(read == 0) {
                    output.Position = 0;
                    return output;
                }
                if(output.Length + read > max) {
                    output.Dispose();
                    throw new InvalidDataException("TUF response is too large.");
                }
                output.Write(buffer, 0, read);
            }
        } catch {
            output.Dispose();
            throw;
        } finally {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
    public void Dispose() {
        staleRequest?.Cancel();
        staleRequest?.Dispose();
        http.Dispose();
    }
}
