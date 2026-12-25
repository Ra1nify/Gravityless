using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows;

namespace Gravityless.App.Services;

public class LanguageProfile
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public bool IsNative => string.Equals(Id, "en-US", StringComparison.OrdinalIgnoreCase);

    public override string ToString() => DisplayName;
}

public static class LocalizationService
{
    private static readonly string ConfigDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
    private static readonly string LangFile = Path.Combine(ConfigDir, "language.txt");
    private static FileSystemWatcher? _localesWatcher;
    private static System.Timers.Timer? _debounceTimer;

    public static string CurrentLanguage { get; private set; } = "zh-CN";
    public static LanguageProfile? CurrentProfile { get; private set; }
    public static ObservableCollection<LanguageProfile> AvailableLanguages { get; } = [];

    public static event Action<string>? LanguageChanged;
    public static event Action? AvailableLanguagesChanged;

    public static string GetLocalesDir()
    {
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        var dir1 = Path.Combine(baseDir, "locales");
        var dir2 = Path.Combine(baseDir, "data", "locales");

        if (Directory.Exists(dir2) && !Directory.Exists(dir1)) return dir2;
        if (!Directory.Exists(dir1)) Directory.CreateDirectory(dir1);
        return dir1;
    }

    public static void Initialize()
    {
        RefreshLanguages();
        SetupLocalesWatcher();

        try
        {
            if (File.Exists(LangFile))
            {
                var saved = File.ReadAllText(LangFile).Trim();
                if (!string.IsNullOrEmpty(saved) && AvailableLanguages.Any(l => string.Equals(l.Id, saved, StringComparison.OrdinalIgnoreCase)))
                {
                    CurrentLanguage = saved;
                }
            }
        }
        catch { }

        CurrentProfile = AvailableLanguages.FirstOrDefault(l => string.Equals(l.Id, CurrentLanguage, StringComparison.OrdinalIgnoreCase))
            ?? AvailableLanguages.FirstOrDefault()
            ?? new LanguageProfile { Id = "zh-CN", DisplayName = "简体中文" };

        ApplyDictionary(CurrentLanguage);
    }

    /// <summary>Built-in Gravityless UI languages (Resources/Languages/*.xaml).</summary>
    private static readonly (string Id, string DisplayName)[] BuiltInLanguages =
    [
        ("zh-CN", "简体中文"),
        ("en-US", "English (US)"),
        ("zh-TW", "繁體中文（台灣）"),
        ("zh-HK", "繁體中文（香港）"),
        ("ja-JP", "日本語"),
        ("ko-KR", "한국어"),
        ("fr-FR", "Français"),
        ("de-DE", "Deutsch"),
        ("es-ES", "Español"),
    ];

    public static void RefreshLanguages()
    {
        try
        {
            var dir = GetLocalesDir();
            var list = BuiltInLanguages
                .Select(l => new LanguageProfile { Id = l.Id, DisplayName = l.DisplayName })
                .ToList();

            // Optional user-supplied packs beside the exe still list (and may rename) entries.
            if (Directory.Exists(dir))
            {
                foreach (var file in Directory.GetFiles(dir, "*.json"))
                {
                    try
                    {
                        var id = Path.GetFileNameWithoutExtension(file);
                        var displayName = id;
                        var content = File.ReadAllText(file, Encoding.UTF8);
                        var node = JsonNode.Parse(content);
                        if (node != null)
                        {
                            var meta = node["_meta"] as JsonObject;
                            var name = meta?["name"]?.ToString() ?? node["name"]?.ToString();
                            if (!string.IsNullOrWhiteSpace(name))
                            {
                                displayName = name;
                            }
                        }

                        var existing = list.FirstOrDefault(l => string.Equals(l.Id, id, StringComparison.OrdinalIgnoreCase));
                        if (existing != null)
                        {
                            existing.DisplayName = displayName;
                            existing.FilePath = file;
                        }
                        else
                        {
                            list.Add(new LanguageProfile
                            {
                                Id = id,
                                DisplayName = displayName,
                                FilePath = file
                            });
                        }
                    }
                    catch { }
                }
            }

            // Order: zh-CN, en-US, then the rest by display name.
            var sorted = list.OrderBy(l =>
            {
                if (string.Equals(l.Id, "zh-CN", StringComparison.OrdinalIgnoreCase)) return 0;
                if (string.Equals(l.Id, "en-US", StringComparison.OrdinalIgnoreCase)) return 1;
                return 2;
            }).ThenBy(l => l.DisplayName).ToList();

            var action = new Action(() =>
            {
                AvailableLanguages.Clear();
                foreach (var item in sorted)
                {
                    AvailableLanguages.Add(item);
                }
                CurrentProfile = AvailableLanguages.FirstOrDefault(l => string.Equals(l.Id, CurrentLanguage, StringComparison.OrdinalIgnoreCase));
                AvailableLanguagesChanged?.Invoke();
            });

            if (Application.Current?.Dispatcher != null && !Application.Current.Dispatcher.CheckAccess())
            {
                Application.Current.Dispatcher.Invoke(action);
            }
            else
            {
                action();
            }
        }
        catch { }
    }

    // Coalesces watcher bursts into one refresh via a 300 ms non-resetting timer.
    private static void SetupLocalesWatcher()
    {
        try
        {
            var dir = GetLocalesDir();
            _localesWatcher?.Dispose();
            _localesWatcher = new FileSystemWatcher(dir, "*.json")
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.CreationTime,
                EnableRaisingEvents = true
            };

            _debounceTimer = new System.Timers.Timer(300) { AutoReset = false };
            _debounceTimer.Elapsed += (_, _) => RefreshLanguages();

            void OnChanged(object sender, FileSystemEventArgs e)
            {
                _debounceTimer?.Stop();
                _debounceTimer?.Start();
            }

            _localesWatcher.Created += OnChanged;
            _localesWatcher.Deleted += OnChanged;
            _localesWatcher.Renamed += (s, e) => OnChanged(s, e);
            _localesWatcher.Changed += OnChanged;
        }
        catch { }
    }

    public static void SetLanguage(string lang)
    {
        CurrentLanguage = lang;
        CurrentProfile = AvailableLanguages.FirstOrDefault(l => string.Equals(l.Id, lang, StringComparison.OrdinalIgnoreCase))
            ?? new LanguageProfile { Id = lang, DisplayName = lang };

        ApplyDictionary(lang);

        try
        {
            Directory.CreateDirectory(ConfigDir);
            File.WriteAllText(LangFile, lang);
        }
        catch { }

        LanguageChanged?.Invoke(lang);
    }

    private static readonly HashSet<string> SupportedXamlLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        "en-US", "zh-CN", "zh-TW", "zh-HK", "ja-JP", "ko-KR", "fr-FR", "de-DE", "es-ES"
    };

    private static string ResolveXamlLanguage(string lang)
    {
        if (string.IsNullOrWhiteSpace(lang)) return "en-US";
        var normalized = lang.Trim();
        if (SupportedXamlLanguages.Contains(normalized)) return normalized;
        if (normalized.Equals("zh-SG", StringComparison.OrdinalIgnoreCase)) return "zh-CN";
        if (normalized.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase)) return "zh-TW";
        if (normalized.StartsWith("zh-HK", StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith("zh-MO", StringComparison.OrdinalIgnoreCase)) return "zh-HK";
        if (normalized.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) return "zh-CN";
        if (normalized.StartsWith("ja", StringComparison.OrdinalIgnoreCase)) return "ja-JP";
        if (normalized.StartsWith("ko", StringComparison.OrdinalIgnoreCase)) return "ko-KR";
        if (normalized.StartsWith("fr", StringComparison.OrdinalIgnoreCase)) return "fr-FR";
        if (normalized.StartsWith("de", StringComparison.OrdinalIgnoreCase)) return "de-DE";
        if (normalized.StartsWith("es", StringComparison.OrdinalIgnoreCase)) return "es-ES";
        return "en-US";
    }

    // Merges the XAML dictionary first, then JSON entries as per-key overrides.
    private static void ApplyDictionary(string lang)
    {
        var app = Application.Current;
        if (app == null) return;

        string xamlLang = ResolveXamlLanguage(lang);
        try
        {
            var uri = new Uri($"pack://application:,,,/Resources/Languages/{xamlLang}.xaml", UriKind.Absolute);
            var newDict = new ResourceDictionary { Source = uri };

            var oldDict = app.Resources.MergedDictionaries.FirstOrDefault(d => 
                d.Source != null && d.Source.OriginalString.Contains("/Languages/"));

            if (oldDict != null)
            {
                int index = app.Resources.MergedDictionaries.IndexOf(oldDict);
                app.Resources.MergedDictionaries[index] = newDict;
            }
            else
            {
                app.Resources.MergedDictionaries.Add(newDict);
            }
        }
        catch { }
    }

    // Lookup order: merged resource dictionaries, then fallback, then the key itself.
    public static string GetString(string key, string fallback = "")
    {
        var app = Application.Current;
        if (app == null) return fallback;
        if (app.TryFindResource(key) is string str)
        {
            return str;
        }
        return string.IsNullOrEmpty(fallback) ? key : fallback;
    }
}
