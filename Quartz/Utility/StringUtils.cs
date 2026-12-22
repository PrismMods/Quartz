namespace Quartz.Utility;
public static class StringUtils {
    public static List<string> Search(string query, IEnumerable<string> source) {
        if(string.IsNullOrWhiteSpace(query)) return [.. source];
        string q = Normalize(query);
        if(string.IsNullOrEmpty(q)) return [];
        return [..
            source
                .Select(original => new {
                    Original = original,
                    Normalized = Normalize(original)
                })
                .Select(x => new {
                    x.Original,
                    Score = ScoreMatch(x.Normalized, q)
                })
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .Select(x => x.Original)
        ];
    }
    private static int ScoreMatch(string normalizedValue, string normalizedQuery) {
        if(normalizedValue == normalizedQuery) return 100;
        if(normalizedValue.StartsWith(normalizedQuery)) return 80;
        return normalizedValue.Contains(normalizedQuery) ? 50 : 0;
    }
    public static string Normalize(string input) {
        if(string.IsNullOrEmpty(input)) return string.Empty;
        Span<char> buffer = input.Length <= 256 ? stackalloc char[input.Length] : new char[input.Length];
        int count = 0;
        bool changed = false;
        for(int i = 0; i < input.Length; i++) {
            char c = input[i];
            if(char.IsLetterOrDigit(c)) {
                char lower = char.ToLowerInvariant(c);
                if(lower != c) changed = true;
                buffer[count++] = lower;
            } else {
                changed = true;
            }
        }
        if(count == 0) return string.Empty;
        return changed ? new string(buffer[..count]) : input;
    }
    /// <summary>Normalize, and in Korean the initial consonants, so a query typed in either form matches.</summary>
    public static string ForQuery(string text, string language) {
        string normalized = Normalize(text);
        return language == "ko-KR" && normalized.Length > 0 ? NormalizeToHangulChosung(normalized) : normalized;
    }
    private const string ChosungTable = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
    public static string NormalizeToHangulChosung(string input) {
        if(string.IsNullOrEmpty(input)) return input;
        Span<char> buffer = input.Length <= 256 ? stackalloc char[input.Length] : new char[input.Length];
        bool changed = false;
        for(int i = 0; i < input.Length; i++) {
            char c = input[i];
            if(c >= 0xAC00 && c <= 0xD7A3) {
                buffer[i] = ChosungTable[(c - 0xAC00) / 588];
                changed = true;
            } else {
                buffer[i] = c;
            }
        }
        return changed ? new string(buffer) : input;
    }
}
