using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;

namespace Lighter.Services;

public static class LocalizationService
{
    private const string ResourceKey = "localization";
    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> _catalog = new Dictionary<string, IReadOnlyDictionary<string, string>>();
    private static string _currentLanguage = "en";

    public static event EventHandler? LanguageChanged;

    public static string CurrentLanguage => _currentLanguage;

    public static void Initialize(string preference) => Apply(preference, notify: false);

    public static void Apply(string preference, bool notify = true)
    {
        var catalog = LoadCatalog();
        _catalog = catalog;
        var language = ResolveLanguage(preference, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, catalog.Keys);
        _currentLanguage = language;

        try
        {
            var culture = language == "ms" ? new CultureInfo("ms-MY") : new CultureInfo("en-US");
            CultureInfo.CurrentUICulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;

            if (Application.Current is not null)
            {
                var dictionary = new ResourceDictionary();
                if (catalog.TryGetValue(language, out var translations))
                {
                    foreach (var pair in translations)
                    {
                        dictionary["L_" + pair.Key.Replace('.', '_')] = pair.Value;
                    }
                }

                if (catalog.TryGetValue("en", out var english))
                {
                    foreach (var pair in english)
                    {
                        var key = "L_" + pair.Key.Replace('.', '_');
                        if (!dictionary.Contains(key))
                        {
                            dictionary[key] = pair.Value;
                        }
                    }
                }

                var existing = Application.Current.Resources.MergedDictionaries
                    .FirstOrDefault(item => item.Contains("L_app_title"));
                if (existing is not null)
                {
                    Application.Current.Resources.MergedDictionaries.Remove(existing);
                }

                Application.Current.Resources.MergedDictionaries.Add(dictionary);
            }
        }
        catch
        {
            // localization is best-effort; fallback strings remain available through T()
        }

        if (notify)
        {
            LanguageChanged?.Invoke(null, EventArgs.Empty);
        }
    }

    public static string T(string key)
    {
        if (_catalog.Count == 0)
        {
            _catalog = LoadCatalog();
        }

        return Translate(_catalog, _currentLanguage, key);
    }

    public static string Translate(
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> catalog,
        string language,
        string key)
    {
        if (catalog.TryGetValue(language, out var translations)
            && translations.TryGetValue(key, out var value)
            && !string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        if (catalog.TryGetValue("en", out var english)
            && english.TryGetValue(key, out var fallback)
            && !string.IsNullOrWhiteSpace(fallback))
        {
            return fallback;
        }

        return key;
    }

    public static string ResolveLanguage(
        string? preference,
        string systemLanguage,
        IEnumerable<string> availableLanguages)
    {
        var available = availableLanguages.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var requested = string.IsNullOrWhiteSpace(preference) || preference.Equals("system", StringComparison.OrdinalIgnoreCase)
            ? systemLanguage
            : preference;
        return available.Contains(requested) ? requested.ToLowerInvariant() : available.Contains("en") ? "en" : available.FirstOrDefault() ?? "en";
    }

    public static string SectionTitle(string section)
        => T("nav." + section.ToLowerInvariant());

    public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> LoadCatalog()
    {
        try
        {
            var assembly = Assembly.GetExecutingAssembly();
            var resourceName = assembly.GetManifestResourceNames()
                .FirstOrDefault(name => name.EndsWith("localization.json", StringComparison.OrdinalIgnoreCase));
            if (resourceName is not null)
            {
                using var stream = assembly.GetManifestResourceStream(resourceName);
                if (stream is not null)
                {
                    using var reader = new StreamReader(stream);
                    return Parse(reader.ReadToEnd());
                }
            }
        }
        catch
        {
            // fall through to empty catalog
        }

        return new Dictionary<string, IReadOnlyDictionary<string, string>>();
    }

    public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var result = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var language in document.RootElement.EnumerateObject())
            {
                var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in language.Value.EnumerateObject())
                {
                    values[entry.Name] = entry.Value.GetString() ?? string.Empty;
                }

                result[language.Name] = values;
            }

            return result;
        }
        catch
        {
            return new Dictionary<string, IReadOnlyDictionary<string, string>>();
        }
    }

    public static List<string> ValidateCompleteness(
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> catalog)
    {
        var errors = new List<string>();
        if (!catalog.TryGetValue("en", out var english) || english.Count == 0)
        {
            errors.Add("English catalog is missing or empty.");
            return errors;
        }

        foreach (var language in catalog)
        {
            foreach (var key in english.Keys)
            {
                if (!language.Value.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
                {
                    errors.Add($"{language.Key}: missing translation for {key}");
                }
            }

            foreach (var key in language.Value.Keys.Where(key => !english.ContainsKey(key)))
            {
                errors.Add($"{language.Key}: unknown key {key}");
            }
        }

        return errors;
    }
}
