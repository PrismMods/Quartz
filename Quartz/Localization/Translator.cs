using System.Text;
namespace Quartz.Localization;
public enum TranslationFailState {
    Success,
    UnknownCause,
    SomeFailure,
    ErrorReadingDirectory,
    FileDoesNotExist,
    NoValidTranslationFound,
}
public class Translator {
    private readonly string KTLKey;
    private readonly string ExpectedKTLValue;
    private volatile Dictionary<string, Dictionary<string, string>> translations = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<ParsedLangBlock>> mergedSources = new(StringComparer.Ordinal);
    private readonly object mergedLock = new();
    private volatile Dictionary<string, Dictionary<string, string[]>> translationsArr = new(StringComparer.Ordinal);
    public const string FALLBACK_LANGUAGE = "DEFAULT";
    public string Language {
        get;
        set {
            if(field == value) return;
            field = value;
            string lang = field;
            Post(() => OnLanguageChanged.Invoke(lang));
        }
    } = FALLBACK_LANGUAGE;
    private volatile TranslationFailState failState = TranslationFailState.Success;
    public TranslationFailState FailState {
        get => failState;
        private set => failState = value;
    }
    private Action<string> logAction;
    public void SetLog(Action<string> action) => logAction = action;
    private Action<Action> dispatcher;
    public void SetDispatcher(Action<Action> action) => dispatcher = action;
    private void Post(Action action) {
        Action<Action> d = dispatcher;
        if(d == null) action();
        else d(action);
    }
    private void Log(string message) => logAction?.Invoke(message);
    public const string LOG_PREFIX = "[Translator] ";
    public const string LOG_PREFIX_WARNING = "[Translator Warning] ";
    public const string LOG_PREFIX_ERROR = "[Translator Error] ";
    public const string LOG_PREFIX_EXCEPTION = "[Translator Exception] ";
    private volatile bool isLoading;
    public bool IsLoading {
        get => isLoading;
        private set => isLoading = value;
    }
    public bool IsFail => FailState != TranslationFailState.Success;
    public bool IsSomeFail => FailState == TranslationFailState.SomeFailure;
    public bool IsDefault => (IsFail && FailState != TranslationFailState.SomeFailure) || IsLoading || Language == FALLBACK_LANGUAGE;
    public event Action OnLoadStart = delegate { };
    public event Action<TranslationFailState> OnLoadEnd = delegate { };
    public event Action<string> OnLanguageChanged = delegate { };
    public const string DEFAULT_KTL_KEY = "0KTL";
    public const string DEFAULT_EXPECTED_KTL_VALUE = "DO_NOT_TRANSLATE_THIS_KEY!";
    public Translator(string ktlKey = DEFAULT_KTL_KEY, string expectedKtlValue = DEFAULT_EXPECTED_KTL_VALUE) {
        KTLKey = ktlKey;
        ExpectedKTLValue = expectedKtlValue;
    }
    public Task Load(string baseLangFolderPath) {
        if(isLoading) return Task.CompletedTask;
        OnLoadStart.Invoke();
        isLoading = true;
        return Task.Run(() => LoadCore(baseLangFolderPath));
    }
    private void LoadCore(string baseLangFolderPath) {
        Dictionary<string, Dictionary<string, string>> newTranslations = new(StringComparer.Ordinal);
        Dictionary<string, Dictionary<string, string[]>> newTranslationsArr = new(StringComparer.Ordinal);
        TranslationFailState state = TranslationFailState.Success;
        try {
            Log($"{LOG_PREFIX}Starting to load translations from: {baseLangFolderPath}");
            string[] files;
            try {
                files = Directory.GetFiles(baseLangFolderPath, "*.json");
            } catch(Exception e) {
                state = TranslationFailState.ErrorReadingDirectory;
                Log($"{LOG_PREFIX_ERROR}Error reading directory: {baseLangFolderPath}");
                Log($"[Translator Exception] {e.GetType().Name}: {e.Message}");
                Publish(newTranslations, newTranslationsArr, state);
                return;
            }
            Log($"{LOG_PREFIX}Found {files.Length} translation files.");
            if(files.Length == 0) {
                state = TranslationFailState.FileDoesNotExist;
                Log($"{LOG_PREFIX_WARNING}No translation files found");
                Publish(newTranslations, newTranslationsArr, state);
                return;
            }
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach(string file in files) {
                try {
                    using StreamReader sr = new(file, Encoding.UTF8, true);
                    List<ParsedLangBlock> blocks = LangJsonParser.Parse(
                        sr,
                        KTLKey,
                        ExpectedKTLValue,
                        blockName => {
                            state = TranslationFailState.SomeFailure;
                            Log($"{LOG_PREFIX_ERROR}Block is not an object in file: {file}, block: {blockName}");
                        },
                        blockName => Log($"{LOG_PREFIX}Invalid or missing {KTLKey} in file: {file}, block: {blockName}, passing")
                    );
                    ApplyBlocks(newTranslations, newTranslationsArr, blocks);
                } catch(Exception e) {
                    state = TranslationFailState.SomeFailure;
                    Log($"{LOG_PREFIX_ERROR}Error processing file: {file}");
                    Log($"{LOG_PREFIX_EXCEPTION}{e.GetType().Name}: {e.Message}");
                }
            }
            if(newTranslations.Count == 0 && newTranslationsArr.Count == 0) {
                state = TranslationFailState.NoValidTranslationFound;
                Log($"{LOG_PREFIX_WARNING}No valid translations were found in any files.");
            }
            Publish(newTranslations, newTranslationsArr, state);
        } finally {
            Finish();
        }
    }
    private void Publish(
        Dictionary<string, Dictionary<string, string>> newTranslations,
        Dictionary<string, Dictionary<string, string[]>> newTranslationsArr,
        TranslationFailState state
    ) {
        lock(mergedLock) {
            foreach(List<ParsedLangBlock> blocks in mergedSources.Values)
                ApplyBlocks(newTranslations, newTranslationsArr, blocks);
            FailState = state;
            translations = newTranslations;
            translationsArr = newTranslationsArr;
        }
    }
    public bool Merge(string json, string source) {
        if(string.IsNullOrWhiteSpace(json)) return false;
        using StringReader reader = new(json);
        return MergeReader(reader, source);
    }
    public bool Merge(Stream stream, string source) {
        if(stream == null) return false;
        using StreamReader reader = new(stream, Encoding.UTF8, true, 1024, true);
        return MergeReader(reader, source);
    }
    private bool MergeReader(TextReader reader, string source) {
        List<ParsedLangBlock> blocks;
        try {
            blocks = LangJsonParser.Parse(
                reader,
                KTLKey,
                ExpectedKTLValue,
                null,
                blockName => Log($"{LOG_PREFIX_WARNING}Invalid or missing {KTLKey} in {source}, block: {blockName}, passing")
            );
        } catch(Exception e) {
            Log($"{LOG_PREFIX_ERROR}Could not merge translations from {source}");
            Log($"{LOG_PREFIX_EXCEPTION}{e.GetType().Name}: {e.Message}");
            return false;
        }
        if(blocks.Count == 0) return false;
        lock(mergedLock) {
            ApplyBlocks(translations, translationsArr, blocks);
            mergedSources[source] = blocks;
        }
        Log($"{LOG_PREFIX}Merged {blocks.Count} language block(s) from {source}.");
        return true;
    }
    private static void ApplyBlocks(
        Dictionary<string, Dictionary<string, string>> target,
        Dictionary<string, Dictionary<string, string[]>> targetArr,
        List<ParsedLangBlock> blocks
    ) {
        for(int i = 0; i < blocks.Count; i++) {
            ParsedLangBlock block = blocks[i];
            if(block.Strings.Count > 0) {
                if(!target.TryGetValue(block.Language, out Dictionary<string, string> strings))
                    target[block.Language] = strings = new Dictionary<string, string>(block.Strings.Count, StringComparer.Ordinal);
                foreach(KeyValuePair<string, string> kv in block.Strings) strings[kv.Key] = kv.Value;
            }
            if(block.Arrays is { Count: > 0 }) {
                if(!targetArr.TryGetValue(block.Language, out Dictionary<string, string[]> arrays))
                    targetArr[block.Language] = arrays = new Dictionary<string, string[]>(block.Arrays.Count, StringComparer.Ordinal);
                foreach(KeyValuePair<string, string[]> kv in block.Arrays) arrays[kv.Key] = kv.Value;
            }
        }
    }
    private void Finish() {
        Log($"{LOG_PREFIX}Finished loading translations.");
        TranslationFailState state = FailState;
        isLoading = false;
        Post(() => {
            try {
                OnLoadEnd.Invoke(state);
            } catch(Exception e) {
                Log($"{LOG_PREFIX_EXCEPTION}Exception during OnLoadEnd event: {e.GetType().Name}: {e.Message}");
            }
        });
    }
    public bool HasKey(string key) {
        if(IsDefault || string.IsNullOrEmpty(key)) return false;
        return (translations.TryGetValue(Language, out var langDict) && langDict.ContainsKey(key))
            || (translationsArr.TryGetValue(Language, out var langArr) && langArr.ContainsKey(key));
    }
    public bool HasKeyForLanguage(string key, string language) {
        if(string.IsNullOrEmpty(language) || language == FALLBACK_LANGUAGE || string.IsNullOrEmpty(key)) return false;
        return (translations.TryGetValue(language, out var langDict) && langDict.ContainsKey(key))
            || (translationsArr.TryGetValue(language, out var langArr) && langArr.ContainsKey(key));
    }
    private volatile Dictionary<string, Dictionary<string, string>> aprilOverrides = [];
    public void SetAprilOverrides(Dictionary<string, Dictionary<string, string>> overrides) =>
        aprilOverrides = overrides ?? [];
    private string AprilGet(string key) {
        if(string.IsNullOrEmpty(key) || !Quartz.Core.AprilFools.Active) return null;
        var overrides = aprilOverrides;
        if(overrides.Count == 0) return null;
        string lang = IsDefault ? "en-US" : Language;
        if(overrides.TryGetValue(lang, out var block) && block.TryGetValue(key, out string val)) return val;
        if(lang != "en-US" && overrides.TryGetValue("en-US", out var english) && english.TryGetValue(key, out val))
            return val;
        return null;
    }
    public string Get(string key, string defaultValue) {
        string april = AprilGet(key);
        if(april != null) return Quartz.Core.AprilFools.Rebrand(april);
        if(IsDefault) return Quartz.Core.AprilFools.Rebrand(defaultValue);
        if(translations.TryGetValue(Language, out var langDict) && langDict.TryGetValue(key, out var val))
            return Quartz.Core.AprilFools.Rebrand(val);
        return Quartz.Core.AprilFools.Rebrand(defaultValue);
    }
    public string GetForLanguage(string key, string language, string defaultValue) {
        if(string.IsNullOrEmpty(language) || language == FALLBACK_LANGUAGE) return defaultValue;
        if(translations.TryGetValue(language, out var langDict) && langDict.TryGetValue(key, out var val)) return val;
        return defaultValue;
    }
    public string[] GetLanguages() {
        List<string> languages = [];
        if(IsFail) languages.Add(FALLBACK_LANGUAGE);
        languages.AddRange(translations.Keys);
        return [.. languages];
    }
    public string[] GetLanguageNativeNames() {
        List<string> names = [];
        if(IsFail) names.Add(FALLBACK_LANGUAGE);
        names.AddRange(translations.Keys
            .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
            .Select(lang => GetForLanguage("0NATIVELANG", lang, lang)));
        return [.. names];
    }
    public string GetArr(string key, int index, string defaultValue) {
        if(IsDefault) return defaultValue;
        if(translationsArr.TryGetValue(Language, out var lang)
            && lang.TryGetValue(key, out var values)
            && index >= 0 && index < values.Length) {
            return Quartz.Core.AprilFools.Rebrand(values[index]);
        }
        return Quartz.Core.AprilFools.Rebrand(defaultValue);
    }
    public int GetArrCount(string key) {
        if(IsDefault) return 0;
        if(translationsArr.TryGetValue(Language, out var lang) && lang.TryGetValue(key, out var values)) return values.Length;
        return 0;
    }
    // A feature registers one block per language, each under its own source prefix.
    public void Forget(string sourcePrefix) {
        if(string.IsNullOrEmpty(sourcePrefix)) return;
        lock(mergedLock) {
            foreach(string key in mergedSources.Keys.Where(k => k.StartsWith(sourcePrefix, StringComparison.Ordinal)).ToList())
                mergedSources.Remove(key);
        }
    }
    public void Release() {
        lock(mergedLock) mergedSources.Clear();
        translations = [];
        translationsArr = [];
        logAction = null;
        OnLoadEnd = delegate { };
    }
}
