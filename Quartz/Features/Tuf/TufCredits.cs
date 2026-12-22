#nullable enable
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
namespace Quartz.Features.Tuf;
public static class TufCredits {
    public static string? Extract(JToken? level) {
        if(level == null) return null;
        string? flat = level.Value<string>("creator") ?? level.Value<string>("charter");
        if(!string.IsNullOrWhiteSpace(flat)) return flat;
        if(level["levelCredits"] is not JArray credits) return null;
        List<string>? charters = null;
        List<string>? others = null;
        for(int i = 0; i < credits.Count; i++) {
            if(credits[i] is not JObject credit) continue;
            string? name = (credit["creator"] as JObject)?.Value<string>("name");
            if(string.IsNullOrWhiteSpace(name)) continue;
            string role = credit.Value<string>("role") ?? "";
            if(role.Contains("charter", StringComparison.OrdinalIgnoreCase)) (charters ??= []).Add(name!);
            else (others ??= []).Add(name!);
        }
        return Format(charters, others);
    }
    internal static string? ReadLevelCredits(JsonTextReader reader) {
        if(reader.TokenType != JsonToken.StartArray) {
            reader.Skip();
            return null;
        }
        List<string>? charters = null;
        List<string>? others = null;
        while(reader.Read() && reader.TokenType != JsonToken.EndArray) {
            if(reader.TokenType != JsonToken.StartObject) {
                reader.Skip();
                continue;
            }
            string? role = null;
            string? name = null;
            while(reader.Read() && reader.TokenType != JsonToken.EndObject) {
                if(reader.TokenType != JsonToken.PropertyName) continue;
                string prop = (string)reader.Value!;
                if(!reader.Read()) break;
                if(prop == "role") {
                    role = ReadScalarString(reader);
                } else if(prop == "creator") {
                    name = ReadCreatorName(reader);
                } else {
                    reader.Skip();
                }
            }
            if(string.IsNullOrWhiteSpace(name)) continue;
            if(role != null && role.Contains("charter", StringComparison.OrdinalIgnoreCase))
                (charters ??= []).Add(name!);
            else
                (others ??= []).Add(name!);
        }
        return Format(charters, others);
    }
    private static string? ReadCreatorName(JsonTextReader reader) {
        if(reader.TokenType != JsonToken.StartObject) {
            reader.Skip();
            return null;
        }
        string? name = null;
        while(reader.Read() && reader.TokenType != JsonToken.EndObject) {
            if(reader.TokenType != JsonToken.PropertyName) continue;
            string prop = (string)reader.Value!;
            if(!reader.Read()) break;
            if(prop == "name") name = ReadScalarString(reader);
            else reader.Skip();
        }
        return name;
    }
    private static string? ReadScalarString(JsonTextReader reader) {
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
    private static string? Format(List<string>? charters, List<string>? others) {
        List<string>? chosen = charters is { Count: > 0 } ? charters : others;
        if(chosen == null || chosen.Count == 0) return null;
        if(chosen.Count == 1) return chosen[0];
        if(chosen.Count == 2) return chosen[0] + " & " + chosen[1];
        if(chosen.Count == 3) return chosen[0] + " & " + chosen[1] + " & " + chosen[2];
        return chosen[0] + " & " + chosen[1] + " & " + chosen[2] + " …";
    }
}
