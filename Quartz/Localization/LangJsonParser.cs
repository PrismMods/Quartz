using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
namespace Quartz.Localization;
public sealed class ParsedLangBlock {
    public readonly string Language;
    public readonly Dictionary<string, string> Strings;
    public readonly Dictionary<string, string[]> Arrays;
    public ParsedLangBlock(string language, Dictionary<string, string> strings, Dictionary<string, string[]> arrays) {
        Language = language;
        Strings = strings;
        Arrays = arrays;
    }
}
public static class LangJsonParser {
    public static List<ParsedLangBlock> Parse(
        TextReader textReader,
        string ktlKey,
        string expectedKtlValue,
        Action<string> onNonObjectBlock = null,
        Action<string> onInvalidKtl = null
    ) {
        List<ParsedLangBlock> blocks = [];
        using JsonTextReader reader = new(textReader) { DateParseHandling = DateParseHandling.None };
        if(!ReadNext(reader) || reader.TokenType != JsonToken.StartObject)
            throw new FormatException("Expected JSON object root.");
        while(ReadNext(reader)) {
            if(reader.TokenType == JsonToken.EndObject) break;
            if(reader.TokenType != JsonToken.PropertyName)
                throw new FormatException("Expected language block property name.");
            string language = (string)reader.Value;
            if(!ReadNext(reader)) throw new FormatException("Unexpected end of JSON.");
            if(reader.TokenType != JsonToken.StartObject) {
                onNonObjectBlock?.Invoke(language);
                reader.Skip();
                continue;
            }
            ParsedLangBlock block = ParseBlock(reader, language, ktlKey, expectedKtlValue);
            if(block == null) {
                onInvalidKtl?.Invoke(language);
                continue;
            }
            blocks.Add(block);
        }
        while(reader.Read()) {
            if(reader.TokenType != JsonToken.Comment)
                throw new FormatException("Unexpected trailing JSON content.");
        }
        return blocks;
    }
    private static ParsedLangBlock ParseBlock(JsonTextReader reader, string language, string ktlKey, string expectedKtlValue) {
        bool ktlMatched = false;
        Dictionary<string, string> strings = new(StringComparer.Ordinal);
        Dictionary<string, string[]> arrays = null;
        List<string> arrayScratch = null;
        while(ReadNext(reader)) {
            if(reader.TokenType == JsonToken.EndObject) break;
            if(reader.TokenType != JsonToken.PropertyName)
                throw new FormatException("Expected translation key property name.");
            string key = (string)reader.Value ?? "";
            if(!ReadNext(reader)) throw new FormatException("Unexpected end of JSON.");
            if(key == ktlKey) {
                if(ReadValueAsString(reader) == expectedKtlValue) ktlMatched = true;
                continue;
            }
            if(reader.TokenType == JsonToken.StartArray) {
                arrayScratch ??= [];
                arrayScratch.Clear();
                while(ReadNext(reader)) {
                    if(reader.TokenType == JsonToken.EndArray) break;
                    arrayScratch.Add(ReadValueAsString(reader));
                }
                arrays ??= new(StringComparer.Ordinal);
                arrays[key] = [.. arrayScratch];
            } else {
                strings[key] = ReadValueAsString(reader);
            }
        }
        return ktlMatched ? new ParsedLangBlock(language, strings, arrays) : null;
    }
    private static bool ReadNext(JsonTextReader reader) {
        while(reader.Read()) {
            if(reader.TokenType != JsonToken.Comment) return true;
        }
        return false;
    }
    private static string ReadValueAsString(JsonTextReader reader) => reader.TokenType switch {
        JsonToken.String => (string)reader.Value ?? "",
        JsonToken.Null or JsonToken.Undefined => "",
        JsonToken.Boolean => reader.Value is true ? "True" : "False",
        JsonToken.StartObject or JsonToken.StartArray => JToken.ReadFrom(reader).ToString(),
        _ => reader.Value?.ToString() ?? "",
    };
}
