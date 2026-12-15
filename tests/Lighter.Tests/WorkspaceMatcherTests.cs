using Lighter.Models;
using Lighter.Services;

namespace Lighter.Tests;

public sealed class WorkspaceMatcherTests
{
    [Fact]
    public void SignatureIsStableRegardlessOfEnumerationOrder()
    {
        var primary = new TopologyMonitor("AAA", 0, 0, 1920, 1080, true);
        var secondary = new TopologyMonitor("BBB", 1920, 0, 2560, 1440, false);

        var forward = WorkspaceMatcher.BuildSignature(new[] { primary, secondary });
        var reverse = WorkspaceMatcher.BuildSignature(new[] { secondary, primary });

        Assert.Equal(forward, reverse);
        Assert.Equal("*AAA@0,0,1920x1080|BBB@1920,0,2560x1440", forward);
    }

    [Fact]
    public void SignatureChangesWithTopologyDetails()
    {
        var baseline = WorkspaceMatcher.BuildSignature(new[]
        {
            new TopologyMonitor("AAA", 0, 0, 1920, 1080, true),
            new TopologyMonitor("BBB", 1920, 0, 2560, 1440, false)
        });

        var moved = WorkspaceMatcher.BuildSignature(new[]
        {
            new TopologyMonitor("AAA", 0, 0, 1920, 1080, true),
            new TopologyMonitor("BBB", 1920, 200, 2560, 1440, false)
        });
        var differentPrimary = WorkspaceMatcher.BuildSignature(new[]
        {
            new TopologyMonitor("AAA", 0, 0, 1920, 1080, false),
            new TopologyMonitor("BBB", 1920, 0, 2560, 1440, true)
        });

        Assert.NotEqual(baseline, moved);
        Assert.NotEqual(baseline, differentPrimary);
        Assert.Equal("none", WorkspaceMatcher.BuildSignature(Array.Empty<TopologyMonitor>()));
    }

    [Fact]
    public void DockStormRapidTopologyFlappingSettlesToStableSignature()
    {
        var docked = new[]
        {
            new TopologyMonitor("LAPTOP", 0, 0, 1920, 1080, true),
            new TopologyMonitor("DOCK", 1920, 0, 2560, 1440, false)
        };
        var undocked = new[] { new TopologyMonitor("LAPTOP", 0, 0, 1920, 1080, true) };
        var dockedWorkspaces = new[]
        {
            new Workspace { Name = "Office", TopologySignature = WorkspaceMatcher.BuildSignature(docked) },
            new Workspace { Name = "Laptop", TopologySignature = WorkspaceMatcher.BuildSignature(undocked) }
        };

        for (var i = 0; i < 20; i++)
        {
            var expected = i % 2 == 0 ? "Office" : "Laptop";
            var topology = i % 2 == 0 ? docked : undocked;
            var signature = WorkspaceMatcher.BuildSignature(topology);
            Assert.Equal(expected, WorkspaceMatcher.Match(dockedWorkspaces, signature)!.Name);
        }

        var settled = WorkspaceMatcher.BuildSignature(docked);
        Assert.Equal("Office", WorkspaceMatcher.Match(dockedWorkspaces, settled)!.Name);
    }

    [Fact]
    public void UnknownTopologyDoesNotMatch()
    {
        var workspaces = new[]
        {
            new Workspace
            {
                Name = "Office",
                TopologySignature = "*AAA@0,0,1920x1080|BBB@1920,0,2560x1440"
            }
        };

        Assert.NotNull(WorkspaceMatcher.Match(workspaces, "*aaa@0,0,1920x1080|bbb@1920,0,2560x1440"));
        Assert.Null(WorkspaceMatcher.Match(workspaces, "*AAA@0,0,1920x1080|CCC@1920,0,2560x1440"));
        Assert.Null(WorkspaceMatcher.Match(workspaces, "none"));
        Assert.Null(WorkspaceMatcher.Match(Array.Empty<Workspace>(), "anything"));
    }
}
