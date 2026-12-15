using Lighter.Services;

namespace Lighter.Tests;

public sealed class LocalizationTests
{
    [Fact]
    public void EmbeddedCatalogIsCompleteForAllLanguages()
    {
        var catalog = LocalizationService.LoadCatalog();

        Assert.Contains("en", catalog.Keys);
        Assert.Contains("ms", catalog.Keys);
        Assert.Empty(LocalizationService.ValidateCompleteness(catalog));
    }

    [Fact]
    public void TranslatesAndFallsBackToEnglishThenKey()
    {
        var catalog = LocalizationService.Parse("""
            {
              "en": { "app.title": "Lighter", "only.en": "English text" },
              "ms": { "app.title": "Lighter" }
            }
            """);

        Assert.Equal("Lighter", LocalizationService.Translate(catalog, "ms", "app.title"));
        Assert.Equal("English text", LocalizationService.Translate(catalog, "ms", "only.en"));
        Assert.Equal("missing.key", LocalizationService.Translate(catalog, "ms", "missing.key"));
        Assert.NotEmpty(LocalizationService.ValidateCompleteness(catalog));
    }

    [Fact]
    public void ResolvesSystemLanguageAndUnsupportedFallback()
    {
        var available = new[] { "en", "ms" };

        Assert.Equal("ms", LocalizationService.ResolveLanguage("system", "ms", available));
        Assert.Equal("en", LocalizationService.ResolveLanguage("system", "fr", available));
        Assert.Equal("ms", LocalizationService.ResolveLanguage("MS", "en", available));
        Assert.Equal("en", LocalizationService.ResolveLanguage("de", "ms", available));
        Assert.Equal("en", LocalizationService.ResolveLanguage("system", "en", available));
    }

    [Fact]
    public void InvalidJsonReturnsEmptyCatalog()
    {
        Assert.Empty(LocalizationService.Parse("not json"));
        Assert.Contains("English", LocalizationService.ValidateCompleteness(
            new Dictionary<string, IReadOnlyDictionary<string, string>>())[0]);
    }
}
