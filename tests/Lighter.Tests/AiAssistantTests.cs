using System.Net;
using System.Net.Http;
using System.Text;
using Lighter.Models;
using Lighter.Services;

namespace Lighter.Tests;

public sealed class AiAssistantTests
{
    [Fact]
    public void OfflineTemplateBuildsExampleProposal()
    {
        var result = OfflineRuleAssistant.Propose(
            "When I start coding after 8 PM, make my main monitor warmer and reduce brightness to 35%.",
            Array.Empty<string>(),
            primaryMonitorKey: "MAIN");

        Assert.True(result.Success, result.Error);
        var proposal = result.Proposal!;
        Assert.NotNull(proposal.Profile);
        Assert.NotNull(proposal.Rule);
        Assert.Contains("Coding", proposal.Profile!.Name);
        Assert.True(proposal.Profile.Targets.ContainsKey("MAIN"));
        Assert.Equal(35, proposal.Profile.Targets["MAIN"].Brightness);
        Assert.Equal(35, proposal.Profile.Targets["MAIN"].Warmth);
        Assert.Equal("Code", proposal.Rule!.Conditions.ProcessName);
        Assert.Equal("20:00", proposal.Rule.Conditions.StartTime);
        Assert.Equal("23:59", proposal.Rule.Conditions.EndTime);
        Assert.Equal(RulePriority.Schedule, proposal.Rule.Priority);
        Assert.Empty(AiProposalValidator.Validate(proposal));
    }

    [Fact]
    public void OfflineTemplateRejectsUnknownRequest()
    {
        var result = OfflineRuleAssistant.Propose("hello", Array.Empty<string>());

        Assert.False(result.Success);
        Assert.Null(result.Proposal);
    }

    [Fact]
    public void ValidatorRejectsInvalidGeneratedRules()
    {
        var proposal = new AiRuleProposal
        {
            Profile = new AdaptiveProfile
            {
                Name = "Coding",
                Targets = new Dictionary<string, DisplayTarget>
                {
                    ["*"] = new DisplayTarget { Brightness = 150, Warmth = -5 }
                }
            },
            Rule = new AdaptiveRule
            {
                Id = "ai-1",
                Priority = 400,
                ProfileName = "Missing",
                Conditions = new RuleConditions { StartTime = "25:00", EndTime = "07:00" }
            }
        };

        var errors = AiProposalValidator.Validate(proposal, new[] { "Coding" }, new[] { "ai-1" });

        Assert.Contains(errors, error => error.Contains("already exists", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, error => error.Contains("brightness", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, error => error.Contains("warmth", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, error => error.Contains("unknown profile", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, error => error.Contains("HH:mm", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task DisabledProviderUsesOfflineWithoutSending()
    {
        var handler = new ThrowingHandler();
        var service = new AiAssistantService(new HttpClient(handler));
        var result = await service.ProposeAsync(
            "dim to 40% at night",
            new AiProviderConfig(false, "https://example.invalid/v1/chat/completions", "model", "key"),
            Array.Empty<string>());

        Assert.True(result.Success, result.Error);
        Assert.NotNull(result.Proposal);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task ProviderInvalidProposalIsRejected()
    {
        var handler = new JsonResponseHandler(
            "{\"choices\":[{\"message\":{\"content\":\"{\\\"Explanation\\\":\\\"bad\\\",\\\"Profile\\\":{\\\"Name\\\":\\\"Bad\\\",\\\"Targets\\\":{\\\"*\\\":{\\\"Brightness\\\":500}}},\\\"Rule\\\":{\\\"Id\\\":\\\"r1\\\",\\\"Priority\\\":400,\\\"ProfileName\\\":\\\"Bad\\\"}}\"}}]}");
        var service = new AiAssistantService(new HttpClient(handler));
        var result = await service.ProposeAsync(
            "dim to 40% at night",
            new AiProviderConfig(true, "https://example.invalid/v1/chat/completions", "model", "key"),
            Array.Empty<string>());

        Assert.False(result.Success);
        Assert.Null(result.Proposal);
        Assert.Equal(1, handler.Calls);
    }

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            throw new InvalidOperationException("provider should not be called");
        }
    }

    private sealed class JsonResponseHandler : HttpMessageHandler
    {
        private readonly string _json;

        public JsonResponseHandler(string json) => _json = json;

        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_json, Encoding.UTF8, "application/json")
            });
        }
    }
}
