#nullable enable
using System.Buffers;
using System.Globalization;
using System.Net;
using System.Text;
using Newtonsoft.Json;
using Quartz.Core;
namespace Quartz.Features.Tuf;
public sealed class TufPackApiClient : IDisposable {
    private const int MaxListJsonBytes = 2 * 1024 * 1024;
    private const int MaxTreeJsonBytes = 12 * 1024 * 1024;
    private const int MaxDifficultiesJsonBytes = 2 * 1024 * 1024;
    private const int MaxPackLevels = 5000;
    private static readonly Uri ApiOrigin = new("https://api.tuforums.com/");
    private readonly HttpClient http;
    public TufPackApiClient() {
#pragma warning disable SYSLIB0014
        try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch(Exception e) { Diag.Ignore(e); }
#pragma warning restore SYSLIB0014
        http = Quartz.Net.QuartzHttp.CreateClient(autoRedirect: false);
        http.BaseAddress = ApiOrigin;
        http.Timeout = TimeSpan.FromSeconds(20);
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Quartz-TUF/1.0");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    }
    public async Task<TufPacksPage> FetchPacksAsync(string query, TufPackSort sort, bool ascending, int offset,
        int limit, CancellationToken token) {
        string order = sort switch { TufPackSort.Name => "NAME", TufPackSort.Levels => "LEVELS", _ => "RECENT" };
        string path = "v2/database/levels/packs?limit=" + Math.Clamp(limit, 1, 50)
            + "&offset=" + Math.Max(0, offset)
            + "&sort=" + order
            + "&order=" + (ascending ? "ASC" : "DESC")
            + "&query=" + Uri.EscapeDataString(TufInput.NormalizeQuery(query));
        using MemoryStream ms = await GetStreamAsync(path, MaxListJsonBytes, token).ConfigureAwait(false);
        return ParsePacks(ms);
    }
    public async Task<TufDifficultyDictionary> FetchDifficultiesAsync(CancellationToken token) {
        using MemoryStream ms = await GetStreamAsync("v2/database/difficulties", MaxDifficultiesJsonBytes, token).ConfigureAwait(false);
        return ParseDifficulties(ms);
    }
    public async Task<IReadOnlyList<TufPackItem>> FetchPackItemsAsync(string packId, TufDifficultyDictionary difficulties,
        CancellationToken token) {
        if(!IsValidPackId(packId)) throw new InvalidDataException("Invalid pack id.");
        using MemoryStream ms = await GetStreamAsync("v2/database/levels/packs/" + Uri.EscapeDataString(packId) + "?tree=true",
            MaxTreeJsonBytes, token).ConfigureAwait(false);
        return ParsePackItems(ms, difficulties);
    }
    internal static bool IsValidPackId(string? id) {
        if(string.IsNullOrEmpty(id) || id.Length > 64) return false;
        for(int i = 0; i < id.Length; i++) {
            char c = id[i];
            if(!char.IsLetterOrDigit(c) && c is not ('-' or '_')) return false;
        }
        return true;
    }
    private async Task<MemoryStream> GetStreamAsync(string path, int maxBytes, CancellationToken token) {
#if DEBUG
        SelfTestDoor.Guard();
#endif
        using HttpResponseMessage response = await http.GetAsync(path, HttpCompletionOption.ResponseHeadersRead, token)
            .ConfigureAwait(false);
        if((int)response.StatusCode is >= 300 and < 400) throw new HttpRequestException("Unexpected API redirect.");
        TufNetworkPolicy.EnsureSuccess(response);
        if(response.Content.Headers.ContentLength > maxBytes) throw new InvalidDataException("TUF response is too large.");
        using Stream stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        MemoryStream ms = await ReadBoundedStreamAsync(stream, maxBytes, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        return ms;
    }
    internal static TufPacksPage ParsePacks(byte[] bytes) {
        using MemoryStream ms = new(bytes, false);
        return ParsePacks(ms);
    }
    private static TufPacksPage ParsePacks(Stream stream) {
        try {
            using StreamReader sr = new(stream, Encoding.UTF8, true, 4096, true);
            using JsonTextReader reader = new(sr) { MaxDepth = 64, DateParseHandling = DateParseHandling.None };
            if(!reader.Read() || reader.TokenType != JsonToken.StartObject)
                throw new InvalidDataException("TUF returned malformed pack data.");
            List<TufPack>? result = null;
            int total = 0;
            while(reader.Read() && reader.TokenType != JsonToken.EndObject) {
                if(reader.TokenType != JsonToken.PropertyName) continue;
                string prop = (string)reader.Value!;
                if(!reader.Read()) break;
                if(prop == "packs") {
                    if(reader.TokenType != JsonToken.StartArray) {
                        reader.Skip();
                        continue;
                    }
                    result = new(32);
                    int count = 0;
                    while(reader.Read() && reader.TokenType != JsonToken.EndArray) {
                        count++;
                        if(count > 100) throw new InvalidDataException("TUF returned an invalid pack count.");
                        if(reader.TokenType != JsonToken.StartObject) {
                            reader.Skip();
                            continue;
                        }
                        TufPack? pack = ReadPackObject(reader);
                        if(pack != null) result.Add(pack);
                    }
                } else if(prop == "total") {
                    total = ReadInt(reader);
                } else {
                    reader.Skip();
                }
            }
            if(result == null) throw new InvalidDataException("TUF returned an invalid pack count.");
            return new TufPacksPage(result, Math.Max(total, result.Count));
        } catch(Exception e) when(e is JsonException or InvalidOperationException) {
            throw new InvalidDataException("TUF returned malformed data.", e);
        }
    }
    private static TufPack? ReadPackObject(JsonTextReader reader) {
        string? id = null;
        string? name = null;
        string? ownerNick = null;
        string? ownerUser = null;
        int levelCount = 0;
        int totalLevelCount = 0;
        int favorites = 0;
        string? iconUrl = null;
        int firstLevelId = 0;
        List<string>? preview = null;
        while(reader.Read() && reader.TokenType != JsonToken.EndObject) {
            if(reader.TokenType != JsonToken.PropertyName) continue;
            string prop = (string)reader.Value!;
            if(!reader.Read()) break;
            switch(prop) {
                case "id": id = ReadString(reader); break;
                case "name": name = ReadString(reader); break;
                case "levelCount": levelCount = ReadInt(reader); break;
                case "totalLevelCount": totalLevelCount = ReadInt(reader); break;
                case "favoritesCount": favorites = ReadInt(reader); break;
                case "iconUrl": iconUrl = ReadString(reader); break;
                case "packOwner": ReadPackOwner(reader, out ownerNick, out ownerUser); break;
                case "packItems": ReadPackPreviewItems(reader, ref firstLevelId, ref preview); break;
                default: reader.Skip(); break;
            }
        }
        if(!IsValidPackId(id)) return null;
        int count = levelCount > 0 ? levelCount : totalLevelCount;
        return new TufPack(
            id!,
            TufInput.CapDisplay(name, "Untitled pack", 80),
            TufInput.CapDisplay(ownerNick ?? ownerUser, "Unknown", 60),
            Math.Max(0, count),
            Math.Max(0, favorites),
            preview == null ? Array.Empty<string>() : preview.AsReadOnly()) {
                IconUrl = TufInput.CapDisplay(iconUrl, "", 300),
                FirstLevelId = firstLevelId
            };
    }
    private static void ReadPackOwner(JsonTextReader reader, out string? nickname, out string? username) {
        nickname = null;
        username = null;
        if(reader.TokenType != JsonToken.StartObject) {
            reader.Skip();
            return;
        }
        while(reader.Read() && reader.TokenType != JsonToken.EndObject) {
            if(reader.TokenType != JsonToken.PropertyName) continue;
            string prop = (string)reader.Value!;
            if(!reader.Read()) break;
            if(prop == "nickname") nickname = ReadString(reader);
            else if(prop == "username") username = ReadString(reader);
            else reader.Skip();
        }
    }
    private static void ReadPackPreviewItems(JsonTextReader reader, ref int firstLevelId, ref List<string>? preview) {
        if(reader.TokenType != JsonToken.StartArray) {
            reader.Skip();
            return;
        }
        while(reader.Read() && reader.TokenType != JsonToken.EndArray) {
            if(reader.TokenType != JsonToken.StartObject || (preview != null && preview.Count >= 3)) {
                reader.Skip();
                continue;
            }
            while(reader.Read() && reader.TokenType != JsonToken.EndObject) {
                if(reader.TokenType != JsonToken.PropertyName) continue;
                string prop = (string)reader.Value!;
                if(!reader.Read()) break;
                if(prop == "referencedLevel" && reader.TokenType == JsonToken.StartObject) {
                    int refId = 0;
                    string? song = null;
                    while(reader.Read() && reader.TokenType != JsonToken.EndObject) {
                        if(reader.TokenType != JsonToken.PropertyName) continue;
                        string rProp = (string)reader.Value!;
                        if(!reader.Read()) break;
                        if(rProp == "id") refId = ReadInt(reader);
                        else if(rProp == "song") song = ReadString(reader);
                        else reader.Skip();
                    }
                    if(firstLevelId <= 0 && refId > 0) firstLevelId = refId;
                    if(!string.IsNullOrWhiteSpace(song)) (preview ??= new(3)).Add(TufInput.CapDisplay(song, "", 60));
                } else {
                    reader.Skip();
                }
            }
        }
    }
    internal static TufDifficultyDictionary ParseDifficulties(byte[] bytes) {
        using MemoryStream ms = new(bytes, false);
        return ParseDifficulties(ms);
    }
    private static TufDifficultyDictionary ParseDifficulties(Stream stream) {
        try {
            using StreamReader sr = new(stream, Encoding.UTF8, true, 4096, true);
            using JsonTextReader reader = new(sr) { MaxDepth = 64, DateParseHandling = DateParseHandling.None };
            if(!reader.Read() || reader.TokenType != JsonToken.StartArray) return TufDifficultyDictionary.Empty;
            Dictionary<int, (string, string, int)> map = new();
            while(reader.Read() && reader.TokenType != JsonToken.EndArray) {
                if(reader.TokenType != JsonToken.StartObject) {
                    reader.Skip();
                    continue;
                }
                int id = 0;
                string? name = null;
                string? color = null;
                int sortOrder = 0;
                while(reader.Read() && reader.TokenType != JsonToken.EndObject) {
                    if(reader.TokenType != JsonToken.PropertyName) continue;
                    string prop = (string)reader.Value!;
                    if(!reader.Read()) break;
                    switch(prop) {
                        case "id": id = ReadInt(reader); break;
                        case "name": name = ReadString(reader); break;
                        case "color": color = ReadString(reader); break;
                        case "sortOrder": sortOrder = ReadInt(reader); break;
                        default: reader.Skip(); break;
                    }
                }
                if(id <= 0) continue;
                map[id] = (TufInput.CapDisplay(name, "Unranked", 40), TufInput.NormalizeColor(color), sortOrder);
            }
            return new TufDifficultyDictionary(map);
        } catch(Exception e) when(e is JsonException or InvalidOperationException) {
            throw new InvalidDataException("TUF returned malformed data.", e);
        }
    }
    internal static IReadOnlyList<TufPackItem> ParsePackItems(byte[] bytes, TufDifficultyDictionary difficulties) {
        using MemoryStream ms = new(bytes, false);
        return ParsePackItems(ms, difficulties);
    }
    private static IReadOnlyList<TufPackItem> ParsePackItems(Stream stream, TufDifficultyDictionary difficulties) {
        try {
            using StreamReader sr = new(stream, Encoding.UTF8, true, 4096, true);
            using JsonTextReader reader = new(sr) { MaxDepth = 64, DateParseHandling = DateParseHandling.None };
            if(!reader.Read() || reader.TokenType != JsonToken.StartObject)
                throw new InvalidDataException("TUF returned malformed pack data.");
            bool sawRootItems = false;
            List<RawPackNode>? rootItems = null;
            List<RawPackNode>? packItems = null;
            while(reader.Read() && reader.TokenType != JsonToken.EndObject) {
                if(reader.TokenType != JsonToken.PropertyName) continue;
                string prop = (string)reader.Value!;
                if(!reader.Read()) break;
                if(prop == "items") {
                    sawRootItems = true;
                    rootItems = reader.TokenType == JsonToken.StartArray ? ReadRawNodes(reader) : SkipNodes(reader);
                } else if(prop == "pack") {
                    if(reader.TokenType != JsonToken.StartObject) {
                        reader.Skip();
                        continue;
                    }
                    while(reader.Read() && reader.TokenType != JsonToken.EndObject) {
                        if(reader.TokenType != JsonToken.PropertyName) continue;
                        string sub = (string)reader.Value!;
                        if(!reader.Read()) break;
                        if(sub == "items")
                            packItems = reader.TokenType == JsonToken.StartArray ? ReadRawNodes(reader) : SkipNodes(reader);
                        else reader.Skip();
                    }
                } else {
                    reader.Skip();
                }
            }
            List<RawPackNode>? chosen = sawRootItems ? rootItems : packItems;
            if(chosen == null || chosen.Count == 0) return Array.Empty<TufPackItem>();
            HashSet<int> seen = [];
            int total = 0;
            long syntheticKey = -1;
            return MaterializeNodes(chosen, difficulties, seen, ref total, ref syntheticKey);
        } catch(Exception e) when(e is JsonException or InvalidOperationException) {
            throw new InvalidDataException("TUF returned malformed data.", e);
        }
    }
    internal static IReadOnlyList<TufLevel> ParsePackLevels(byte[] bytes, TufDifficultyDictionary difficulties) {
        List<TufLevel> levels = [];
        FlattenLevels(ParsePackItems(bytes, difficulties), levels);
        return levels;
    }
    internal static void FlattenLevels(IReadOnlyList<TufPackItem> items, List<TufLevel> output) {
        for(int i = 0; i < items.Count; i++) {
            TufPackItem item = items[i];
            if(item.Level != null) output.Add(item.Level);
            if(item.Children.Count > 0) FlattenLevels(item.Children, output);
        }
    }
    private sealed class RawPackNode {
        public int SortOrder;
        public int Index;
        public long? Key;
        public bool IsFolder;
        public string? FolderName;
        public List<RawPackNode>? Children;
        public int ItemLevelId;
        public bool HasReferencedLevel;
        public int LevelId;
        public string? Song;
        public string? Artist;
        public string? Creator;
        public string? Charter;
        public string? Credits;
        public int DiffId;
        public int Clears;
        public int Likes;
        public string? DlLink;
        public string? DlFallback;
        public string? VideoLink;
    }
    private static List<RawPackNode>? SkipNodes(JsonTextReader reader) {
        reader.Skip();
        return null;
    }
    private static List<RawPackNode> ReadRawNodes(JsonTextReader reader) {
        List<RawPackNode> nodes = [];
        int index = 0;
        while(reader.Read() && reader.TokenType != JsonToken.EndArray) {
            if(reader.TokenType != JsonToken.StartObject) {
                reader.Skip();
                continue;
            }
            RawPackNode node = new() { Index = index++ };
            while(reader.Read() && reader.TokenType != JsonToken.EndObject) {
                if(reader.TokenType != JsonToken.PropertyName) continue;
                string prop = (string)reader.Value!;
                if(!reader.Read()) break;
                switch(prop) {
                    case "sortOrder": node.SortOrder = ReadInt(reader); break;
                    case "id": node.Key = ReadLongNullable(reader); break;
                    case "type": node.IsFolder = string.Equals(ReadString(reader), "folder", StringComparison.Ordinal); break;
                    case "name": node.FolderName = ReadString(reader); break;
                    case "levelId": node.ItemLevelId = ReadInt(reader); break;
                    case "children":
                        node.Children = reader.TokenType == JsonToken.StartArray ? ReadRawNodes(reader) : SkipNodes(reader);
                        break;
                    case "referencedLevel":
                        ReadReferencedLevel(reader, node);
                        break;
                    default: reader.Skip(); break;
                }
            }
            nodes.Add(node);
        }
        return nodes;
    }
    private static void ReadReferencedLevel(JsonTextReader reader, RawPackNode node) {
        if(reader.TokenType != JsonToken.StartObject) {
            reader.Skip();
            return;
        }
        node.HasReferencedLevel = true;
        while(reader.Read() && reader.TokenType != JsonToken.EndObject) {
            if(reader.TokenType != JsonToken.PropertyName) continue;
            string prop = (string)reader.Value!;
            if(!reader.Read()) break;
            switch(prop) {
                case "id": node.LevelId = ReadInt(reader); break;
                case "song": node.Song = ReadString(reader); break;
                case "artist": node.Artist = ReadString(reader); break;
                case "creator": node.Creator = ReadString(reader); break;
                case "charter": node.Charter = ReadString(reader); break;
                case "levelCredits": node.Credits = TufCredits.ReadLevelCredits(reader); break;
                case "diffId": node.DiffId = ReadInt(reader); break;
                case "clears": node.Clears = ReadInt(reader); break;
                case "likes": node.Likes = ReadInt(reader); break;
                case "dlLink": node.DlLink = ReadString(reader); break;
                case "dl": node.DlFallback = ReadString(reader); break;
                case "videoLink": node.VideoLink = ReadString(reader); break;
                default: reader.Skip(); break;
            }
        }
    }
    private static IReadOnlyList<TufPackItem> MaterializeNodes(List<RawPackNode> nodes,
        TufDifficultyDictionary difficulties, HashSet<int> seen, ref int total, ref long syntheticKey) {
        nodes.Sort(static (a, b) => {
            int cmp = a.SortOrder.CompareTo(b.SortOrder);
            return cmp != 0 ? cmp : a.Index.CompareTo(b.Index);
        });
        List<TufPackItem> result = new(nodes.Count);
        for(int i = 0; i < nodes.Count; i++) {
            if(total >= MaxPackLevels) break;
            RawPackNode node = nodes[i];
            long key = node.Key ?? syntheticKey--;
            if(node.IsFolder) {
                IReadOnlyList<TufPackItem> children = node.Children is { Count: > 0 }
                    ? MaterializeNodes(node.Children, difficulties, seen, ref total, ref syntheticKey)
                    : Array.Empty<TufPackItem>();
                result.Add(new TufPackItem(key, TufInput.CapDisplay(node.FolderName, "Folder", 60), children));
                continue;
            }
            if(!node.HasReferencedLevel) continue;
            int id = node.LevelId > 0 ? node.LevelId : node.ItemLevelId;
            if(id <= 0 || !seen.Add(id)) continue;
            string? link = node.DlLink ?? node.DlFallback;
            Uri? download = null;
            if(!string.IsNullOrEmpty(link)
                && Uri.TryCreate(link, UriKind.Absolute, out Uri? parsed)
                && TufNetworkPolicy.IsAllowedDownloadUri(parsed)) {
                download = parsed;
            }
            (string diffName, string diffColor) = difficulties.Resolve(node.DiffId);
            string? flat = node.Creator ?? node.Charter;
            string? creator = !string.IsNullOrWhiteSpace(flat) ? flat : node.Credits;
            total++;
            result.Add(new TufPackItem(key, new TufLevel(
                id,
                TufInput.CapDisplay(node.Song, "Unknown song"),
                TufInput.CapDisplay(node.Artist, "Unknown artist"),
                TufInput.CapDisplay(creator, "Unknown creator"),
                diffName,
                diffColor,
                Math.Max(0, node.Clears),
                Math.Max(0, node.Likes),
                download) {
                    DifficultyRank = difficulties.RankOf(node.DiffId),
                    VideoLink = TufInput.CapDisplay(node.VideoLink, "", 300)
                }));
        }
        return result;
    }
    private static string? ReadString(JsonTextReader reader) {
        switch(reader.TokenType) {
            case JsonToken.String: return (string?)reader.Value;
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
                return int.TryParse((string?)reader.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;
            case JsonToken.Null: return 0;
            default:
                reader.Skip();
                return 0;
        }
    }
    private static long? ReadLongNullable(JsonTextReader reader) {
        switch(reader.TokenType) {
            case JsonToken.Integer:
            case JsonToken.Float:
                try { return Convert.ToInt64(reader.Value, CultureInfo.InvariantCulture); }
                catch(Exception e) { Diag.Ignore(e); return null; }
            case JsonToken.String:
                return long.TryParse((string?)reader.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) ? v : null;
            case JsonToken.Null: return null;
            default:
                reader.Skip();
                return null;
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
    public void Dispose() => http.Dispose();
}
