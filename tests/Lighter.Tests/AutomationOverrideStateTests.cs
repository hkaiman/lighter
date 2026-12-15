using Lighter.Models;
using Lighter.Services;

namespace Lighter.Tests;

public sealed class AutomationOverrideStateTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ActiveUntilExpiry()
    {
        var state = new AutomationOverrideState();
        state.Begin(Now, TimeSpan.FromSeconds(60), "code|False|A");

        Assert.True(state.IsActive(Now.AddSeconds(30)));
        Assert.False(state.Expire(Now.AddSeconds(30)));
        Assert.True(state.IsActive(Now.AddSeconds(30)));
        Assert.True(state.Expire(Now.AddSeconds(60)));
        Assert.False(state.IsActive(Now.AddSeconds(60)));
    }

    [Fact]
    public void ClearsWhenContextChanges()
    {
        var state = new AutomationOverrideState();
        state.Begin(Now, TimeSpan.FromSeconds(60), "code|False|A");

        Assert.False(state.ClearIfContextChanged("code|False|A"));
        Assert.True(state.IsActive(Now.AddSeconds(1)));
        Assert.True(state.ClearIfContextChanged("chrome|False|A"));
        Assert.False(state.IsActive(Now.AddSeconds(1)));
    }
}
