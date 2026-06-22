using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;

namespace Fastpad;

public enum AppLanguage { Portuguese, English, Spanish }

public static class LocalizationManager
{
    public static AppLanguage CurrentLanguage { get; private set; } = AppLanguage.Portuguese;

    private static readonly Dictionary<AppLanguage, Dictionary<string, string>> Strings = new();

    private static readonly Dictionary<AppLanguage, string> ResourceNames = new()
    {
        [AppLanguage.Portuguese] = "Fastpad.Lang.pt.json",
        [AppLanguage.English]    = "Fastpad.Lang.en.json",
        [AppLanguage.Spanish]    = "Fastpad.Lang.es.json",
    };

    static LocalizationManager()
    {
        var asm = Assembly.GetExecutingAssembly();
        foreach (var (lang, resName) in ResourceNames)
        {
            using var stream = asm.GetManifestResourceStream(resName);
            if (stream is null) continue;
            using var reader = new StreamReader(stream);
            var json = reader.ReadToEnd();
            var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            if (dict is not null)
                Strings[lang] = dict;
        }
    }

    public static string Get(string key)
    {
        if (Strings.TryGetValue(CurrentLanguage, out var dict) && dict.TryGetValue(key, out var val))
            return val;
        // fallback to English
        if (Strings.TryGetValue(AppLanguage.English, out var en) && en.TryGetValue(key, out var enVal))
            return enVal;
        return key;
    }

    public static void SetLanguage(AppLanguage lang)
    {
        CurrentLanguage = lang;
    }
}
