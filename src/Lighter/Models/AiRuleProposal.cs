using System.Text.Json;

namespace Lighter.Models;

public sealed class AiRuleProposal
{
    public string Explanation { get; set; } = string.Empty;
    public AdaptiveProfile? Profile { get; set; }
    public AdaptiveRule? Rule { get; set; }

    public string ToJson() => JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
}

public sealed class AiProposalResult
{
    public bool Success { get; init; }
    public string Error { get; init; } = string.Empty;
    public AiRuleProposal? Proposal { get; init; }

    public static AiProposalResult Ok(AiRuleProposal proposal) => new() { Success = true, Proposal = proposal };

    public static AiProposalResult Fail(string error) => new() { Success = false, Error = error };
}

public sealed record AiProviderConfig(
    bool Enabled,
    string Endpoint,
    string Model,
    string ApiKey);
