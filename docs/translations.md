# Translating Lighter

UI strings live in `src/Lighter/Assets/localization.json` as `{ "language": { "key": "value" } }`.
English (`en`) is the fallback; currently Bahasa Melayu (`ms`) is included.

## Add or improve a translation

1. Edit the target language object in `localization.json`.
2. Keep keys identical to English; do not translate key names.
3. Run `dotnet test Lighter.sln -c Release` — `LocalizationTests` fails if any language is
   missing a key, has an empty value or contains an unknown key.
4. Open a PR with the language name and translation notes.

Runtime switching uses keys prefixed with `L_` and dots replaced by underscores
(`nav.displays` → `L_nav_displays`). The shell, sidebar, quick panel, tray menu, onboarding and
settings page headings are already wired to `{DynamicResource ...}` keys.

Some settings body text, validation/diagnostic strings and installer/docs translations are still
English-only and are tracked under the v2.0 localization polish. Do not add a new language until
its key set is complete; partial catalogs will fail CI.
