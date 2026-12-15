using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Lighter.Models;

namespace Lighter.Services;

public static class OfflineRuleAssistant
{
    public static AiProposalResult Propose(
        string prompt,
        IEnumerable<string> existingProfileNames,
        string? primaryMonitorKey = null)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            return AiProposalResult.Fail("Describe the display setup you want.");
        }

        var text = prompt.ToLowerInvariant();
        var (intent, process) = DetectIntent(text);
        var (start, end) = ParseTime(text);
        var hasBrightness = TryParseBrightness(text, out var brightness);
        var hasWarmth = TryParseWarmth(text, out var warmth);
        var mentionsMonitor = text.Contains("main monitor", StringComparison.Ordinal)
            || text.Contains("main display", StringComparison.Ordinal)
            || text.Contains("primary monitor", StringComparison.Ordinal)
            || text.Contains("primary display", StringComparison.Ordinal);

        if (intent is null && start is null && !hasBrightness && !hasWarmth)
        {
            return AiProposalResult.Fail(
                "Could not understand that request. Try: \"Make my main monitor warmer and brightness 35% after 8 PM.\"");
        }

        intent ??= "Custom";
        var targetKey = mentionsMonitor && !string.IsNullOrWhiteSpace(primaryMonitorKey) ? primaryMonitorKey : "*";
        var profileName = MakeUniqueName($"AI {intent}", existingProfileNames);

        var profile = new AdaptiveProfile
        {
            Name = profileName,
            Targets = new Dictionary<string, DisplayTarget>(StringComparer.OrdinalIgnoreCase)
            {
                [targetKey] = new DisplayTarget
                {
                    Brightness = hasBrightness ? brightness : DefaultBrightness(intent),
                    Warmth = hasWarmth ? warmth : DefaultWarmth(intent)
                }
            }
        };

        var rule = new AdaptiveRule
        {
            Id = "ai-" + Guid.NewGuid().ToString("N")[..8],
            Enabled = true,
            Priority = RulePriority.Schedule,
            ProfileName = profileName,
            Conditions = new RuleConditions
            {
                ProcessName = process,
                StartTime = start,
                EndTime = end
            }
        };

        var explanation = $"Creates profile \"{profileName}\" with brightness " +
            $"{profile.Targets[targetKey].Brightness}% and warmth {profile.Targets[targetKey].Warmth}%";
        if (targetKey == "*")
        {
            explanation += " for all displays";
        }
        else
        {
            explanation += " for the primary display";
        }

        explanation += process is not null ? $" and applies it when {process} is active" : string.Empty;
        if (start is not null && end is not null)
        {
            explanation += $" between {start} and {end}";
        }

        explanation += ".";

        var proposal = new AiRuleProposal { Explanation = explanation, Profile = profile, Rule = rule };
        var errors = AiProposalValidator.Validate(proposal, existingProfileNames);
        return errors.Count == 0
            ? AiProposalResult.Ok(proposal)
            : AiProposalResult.Fail("Generated rule is invalid: " + string.Join("; ", errors));
    }

    private static (string? Intent, string? Process) DetectIntent(string text)
    {
        if (ContainsAny(text, "coding", "code", "programming", "developer"))
        {
            return ("Coding", "Code");
        }

        if (ContainsAny(text, "movie", "film", "watching", "watch video"))
        {
            return ("Movie", "vlc");
        }

        if (ContainsAny(text, "gaming", "game"))
        {
            return ("Gaming", "steam");
        }

        if (ContainsAny(text, "browsing", "browse", "web"))
        {
            return ("Browsing", "chrome");
        }

        if (ContainsAny(text, "reading", "read"))
        {
            return ("Reading", null);
        }

        return (null, null);
    }

    private static bool ContainsAny(string text, params string[] words)
        => words.Any(word => text.Contains(word, StringComparison.Ordinal));

    private static bool TryParseBrightness(string text, out int value)
    {
        value = 0;
        var match = Regex.Match(text, @"(\d{1,3})\s*(?:%|percent)|brightness\s+(?:to\s+)?(\d{1,3})");
        if (!match.Success)
        {
            return false;
        }

        var raw = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
        if (!int.TryParse(raw, out var parsed))
        {
            return false;
        }

        value = Math.Clamp(parsed, 0, 100);
        return true;
    }

    private static bool TryParseWarmth(string text, out int value)
    {
        value = 0;
        var explicitMatch = Regex.Match(text, @"warmth\s+(?:to\s+)?(\d{1,3})");
        if (explicitMatch.Success && int.TryParse(explicitMatch.Groups[1].Value, out var explicitValue))
        {
            value = Math.Clamp(explicitValue, 0, 100);
            return true;
        }

        if (ContainsAny(text, "warmer", "warm"))
        {
            value = 35;
            return true;
        }

        if (ContainsAny(text, "cooler", "cool"))
        {
            value = 10;
            return true;
        }

        return false;
    }

    private static (string? Start, string? End) ParseTime(string text)
    {
        var between = Regex.Match(
            text,
            @"between\s+(\d{1,2})(?::(\d{2}))?\s*(am|pm)?\s+and\s+(\d{1,2})(?::(\d{2}))?\s*(am|pm)?");
        if (between.Success)
        {
            var start = FormatTime(between.Groups[1].Value, between.Groups[2].Value, between.Groups[3].Value);
            var end = FormatTime(between.Groups[4].Value, between.Groups[5].Value, between.Groups[6].Value);
            if (start is not null && end is not null)
            {
                return (start, end);
            }
        }

        var after = Regex.Match(text, @"after\s+(\d{1,2})(?::(\d{2}))?\s*(am|pm)?");
        if (after.Success)
        {
            var start = FormatTime(after.Groups[1].Value, after.Groups[2].Value, after.Groups[3].Value);
            if (start is not null)
            {
                return (start, "23:59");
            }
        }

        if (text.Contains("at night", StringComparison.Ordinal))
        {
            return ("21:00", "06:00");
        }

        if (text.Contains("evening", StringComparison.Ordinal))
        {
            return ("18:00", "23:00");
        }

        if (text.Contains("morning", StringComparison.Ordinal))
        {
            return ("06:00", "12:00");
        }

        return (null, null);
    }

    private static string? FormatTime(string hourText, string minuteText, string meridiem)
    {
        if (!int.TryParse(hourText, out var hour)
            || (!string.IsNullOrEmpty(minuteText) && !int.TryParse(minuteText, out _)))
        {
            return null;
        }

        var minute = string.IsNullOrEmpty(minuteText) ? 0 : int.Parse(minuteText);
        if (!string.IsNullOrEmpty(meridiem))
        {
            hour %= 12;
            if (meridiem == "pm")
            {
                hour += 12;
            }
        }

        if (hour < 0 || hour > 23 || minute < 0 || minute > 59)
        {
            return null;
        }

        return $"{hour:00}:{minute:00}";
    }

    private static int DefaultBrightness(string intent) => intent switch
    {
        "Movie" => 55,
        "Gaming" => 85,
        "Reading" => 70,
        "Coding" => 75,
        "Browsing" => 75,
        _ => 70
    };

    private static int DefaultWarmth(string intent) => intent switch
    {
        "Movie" => 20,
        "Gaming" => 0,
        "Reading" => 30,
        "Coding" => 25,
        "Browsing" => 20,
        _ => 15
    };

    private static string MakeUniqueName(string baseName, IEnumerable<string> existing)
    {
        var names = existing.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!names.Contains(baseName))
        {
            return baseName;
        }

        for (var i = 2; i < 1000; i++)
        {
            var candidate = $"{baseName} {i}";
            if (!names.Contains(candidate))
            {
                return candidate;
            }
        }

        return $"{baseName} {Guid.NewGuid():N}"[..24];
    }
}

public static class AiProposalValidator
{
    public static List<string> Validate(
        AiRuleProposal proposal,
        IEnumerable<string>? existingProfileNames = null,
        IEnumerable<string>? existingRuleIds = null)
    {
        var errors = new List<string>();
        if (proposal.Profile is null)
        {
            errors.Add("Proposal is missing a profile.");
        }

        if (proposal.Rule is null)
        {
            errors.Add("Proposal is missing a rule.");
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        var profile = proposal.Profile!;
        var rule = proposal.Rule!;
        var name = profile.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            errors.Add("Profile name is required.");
        }
        else if (existingProfileNames?.Any(existing =>
                     string.Equals(existing, name, StringComparison.OrdinalIgnoreCase)) == true)
        {
            errors.Add($"Profile \"{name}\" already exists.");
        }

        if (profile.Targets.Count == 0)
        {
            errors.Add("Profile has no display targets.");
        }

        foreach (var pair in profile.Targets)
        {
            if (string.IsNullOrWhiteSpace(pair.Key))
            {
                errors.Add("Profile target key is required.");
            }

            var target = pair.Value;
            if (!target.Brightness.HasValue
                && !target.Warmth.HasValue
                && !target.GammaDimming.HasValue
                && !target.Contrast.HasValue)
            {
                errors.Add($"Profile target \"{pair.Key}\" has no values.");
            }

            if (target.Brightness is < 0 or > 100)
            {
                errors.Add($"Profile target \"{pair.Key}\" brightness must be 0-100.");
            }

            if (target.Warmth is < 0 or > 100)
            {
                errors.Add($"Profile target \"{pair.Key}\" warmth must be 0-100.");
            }

            if (target.Contrast is < 0 or > 100)
            {
                errors.Add($"Profile target \"{pair.Key}\" contrast must be 0-100.");
            }
        }

        var ruleId = rule.Id?.Trim() ?? string.Empty;
        if (ruleId.Length == 0)
        {
            errors.Add("Rule id is required.");
        }
        else if (existingRuleIds?.Contains(ruleId, StringComparer.OrdinalIgnoreCase) == true)
        {
            errors.Add($"Rule id \"{ruleId}\" already exists.");
        }

        if (string.IsNullOrWhiteSpace(rule.ProfileName))
        {
            errors.Add("Rule must reference a profile.");
        }
        else if (!string.Equals(rule.ProfileName, name, StringComparison.OrdinalIgnoreCase)
                 && existingProfileNames?.Any(existing =>
                     string.Equals(existing, rule.ProfileName, StringComparison.OrdinalIgnoreCase)) != true)
        {
            errors.Add($"Rule references unknown profile \"{rule.ProfileName}\".");
        }

        if (rule.Priority is < 0 or > 1000)
        {
            errors.Add("Rule priority must be between 0 and 1000.");
        }

        if (rule.CooldownMs < 0)
        {
            errors.Add("Rule cooldown cannot be negative.");
        }

        var hasStart = !string.IsNullOrWhiteSpace(rule.Conditions.StartTime);
        var hasEnd = !string.IsNullOrWhiteSpace(rule.Conditions.EndTime);
        if (hasStart != hasEnd)
        {
            errors.Add("Rule time window needs both start and end times.");
        }

        if (hasStart
            && (!ScheduleTime.TryParse(rule.Conditions.StartTime, out _)
                || !ScheduleTime.TryParse(rule.Conditions.EndTime, out _)))
        {
            errors.Add("Rule time window must use 24-hour HH:mm.");
        }

        return errors;
    }
}

public sealed class AiAssistantService
{
    private readonly HttpClient _httpClient;

    public AiAssistantService(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
    }

    public async Task<AiProposalResult> ProposeAsync(
        string prompt,
        AiProviderConfig provider,
        IEnumerable<string> existingProfileNames,
        IEnumerable<string>? existingRuleIds = null,
        string? primaryMonitorKey = null,
        CancellationToken cancellationToken = default)
    {
        var names = existingProfileNames.ToList();
        if (!provider.Enabled
            || string.IsNullOrWhiteSpace(provider.Endpoint)
            || string.IsNullOrWhiteSpace(provider.Model))
        {
            return OfflineRuleAssistant.Propose(prompt, names, primaryMonitorKey);
        }

        try
        {
            var requestBody = new
            {
                model = provider.Model,
                temperature = 0,
                messages = new[]
                {
                    new
                    {
                        role = "system",
                        content = "Return JSON only with keys Explanation, Profile, Rule. Profile uses Name and Targets (key '*'). Rule uses Id, Enabled, Priority, ProfileName and Conditions with ProcessName, StartTime, EndTime. Use 24-hour HH:mm."
                    },
                    new { role = "user", content = prompt }
                }
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, provider.Endpoint);
            if (!string.IsNullOrWhiteSpace(provider.ApiKey))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", provider.ApiKey);
            }

            request.Content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json");
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return OfflineRuleAssistant.Propose(prompt, names, primaryMonitorKey);
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var content = ExtractAssistantContent(json);
            var proposal = ParseProposal(content);
            if (proposal is null)
            {
                return AiProposalResult.Fail("The AI provider did not return a valid proposal. Nothing was applied.");
            }

            var errors = AiProposalValidator.Validate(proposal, names, existingRuleIds);
            return errors.Count == 0
                ? AiProposalResult.Ok(proposal)
                : AiProposalResult.Fail("The AI provider returned an invalid rule: " + string.Join("; ", errors));
        }
        catch
        {
            return OfflineRuleAssistant.Propose(prompt, names, primaryMonitorKey);
        }
    }

    private static string ExtractAssistantContent(string responseJson)
    {
        using var document = JsonDocument.Parse(responseJson);
        var root = document.RootElement;
        if (root.TryGetProperty("choices", out var choices)
            && choices.ValueKind == JsonValueKind.Array
            && choices.GetArrayLength() > 0
            && choices[0].TryGetProperty("message", out var message)
            && message.TryGetProperty("content", out var content)
            && content.ValueKind == JsonValueKind.String)
        {
            return content.GetString() ?? string.Empty;
        }

        return responseJson;
    }

    private static AiRuleProposal? ParseProposal(string content)
    {
        var cleaned = content.Trim();
        if (cleaned.StartsWith("```", StringComparison.Ordinal))
        {
            var start = cleaned.IndexOf('\n');
            var end = cleaned.LastIndexOf("```", StringComparison.Ordinal);
            if (start >= 0 && end > start)
            {
                cleaned = cleaned[(start + 1)..end].Trim();
            }
        }

        try
        {
            return JsonSerializer.Deserialize<AiRuleProposal>(cleaned, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
        }
        catch
        {
            return null;
        }
    }
}
