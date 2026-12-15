using System.Globalization;

namespace Lighter.Services;

public static class CommandParser
{
    public static string? Parse(string[] args)
    {
        if (args.Length == 0)
        {
            return null;
        }

        var uri = args.FirstOrDefault(a => a.StartsWith("lighter:", StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(uri))
        {
            return ParseUri(uri);
        }

        var command = Normalize(args[0]);

        switch (command)
        {
            case "show":
                return "show";
            case "quick":
                return "quick";
            case "smoke-test":
                return "smoke-test";
            case "lab-report":
                return args.Length > 1 ? "lab-report:" + string.Join(" ", args.Skip(1)).Trim() : null;
            case "preset":
                return args.Length > 1
                    ? "preset:" + string.Join(" ", args.Skip(1)).Trim()
                    : null;
            case "brightness":
            case "master":
                return args.Length > 1 && TryPercent(args[1], out var level)
                    ? $"set-all:{level}"
                    : null;
            case "set":
                return ParseSet(args);
            case "display":
                return args.Length >= 4
                       && int.TryParse(args[1], out var display)
                       && Normalize(args[2]) is "brightness" or "value" or "level"
                       && TryPercent(args[3], out var displayLevel)
                    ? $"set-display:{display}:{displayLevel}"
                    : null;
            case "register-uri":
                return "register-uri";
            case "unregister-uri":
                return "unregister-uri";
            default:
                return null;
        }
    }

    public static string? ParseUri(string text)
    {
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || !uri.Scheme.Equals("lighter", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var query = ParseQuery(uri.Query);
        var action = uri.Host.ToLowerInvariant();

        switch (action)
        {
            case "show":
                return "show";
            case "quick":
                return "quick";
            case "smoke-test":
                return "smoke-test";
            case "set":
            case "master":
                var value = query.GetValueOrDefault("value")
                    ?? query.GetValueOrDefault("brightness")
                    ?? query.GetValueOrDefault("level");

                if (!TryPercent(value, out var level))
                {
                    return null;
                }

                var display = query.GetValueOrDefault("display");
                if (string.IsNullOrWhiteSpace(display) || display.Equals("all", StringComparison.OrdinalIgnoreCase))
                {
                    return $"set-all:{level}";
                }

                return int.TryParse(display, out var number) ? $"set-display:{number}:{level}" : null;
            case "preset":
                var name = query.GetValueOrDefault("name");
                if (string.IsNullOrWhiteSpace(name))
                {
                    name = uri.AbsolutePath.Trim('/');
                }

                return string.IsNullOrWhiteSpace(name) ? null : $"preset:{Uri.UnescapeDataString(name)}";
            default:
                return null;
        }
    }

    private static string? ParseSet(string[] args)
    {
        if (args.Length == 2 && args[1].Contains(':'))
        {
            var parts = args[1].Split(':', 2);
            if (TryPercent(parts[1], out var singleLevel))
            {
                if (parts[0].Equals("all", StringComparison.OrdinalIgnoreCase))
                {
                    return $"set-all:{singleLevel}";
                }

                if (int.TryParse(parts[0], out var singleDisplay))
                {
                    return $"set-display:{singleDisplay}:{singleLevel}";
                }
            }

            return null;
        }

        if (args.Length < 3 || !TryPercent(args[2], out var level))
        {
            return null;
        }

        if (args[1].Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            return $"set-all:{level}";
        }

        return int.TryParse(args[1], out var display) ? $"set-display:{display}:{level}" : null;
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pieces = part.Split('=', 2);
            if (pieces.Length == 0)
            {
                continue;
            }

            var key = Uri.UnescapeDataString(pieces[0].Replace("+", " "));
            var value = pieces.Length > 1
                ? Uri.UnescapeDataString(pieces[1].Replace("+", " "))
                : string.Empty;
            result[key] = value;
        }

        return result;
    }

    private static bool TryPercent(string? text, out int percent)
    {
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            percent = Math.Clamp(parsed, 0, 100);
            return true;
        }

        percent = 0;
        return false;
    }

    private static string Normalize(string value) => value.TrimStart('-', '/').ToLowerInvariant();
}


