using Lighter.Services;

namespace Lighter.Tests;

public sealed class DisplayWriteQueueTests
{
    [Fact]
    public void CoalescesWritesWhileOneIsInFlight()
    {
        using var firstStarted = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var writes = new List<int>();
        var gate = new object();

        bool Write(string key, int value)
        {
            lock (gate)
            {
                writes.Add(value);
                if (writes.Count == 1)
                {
                    firstStarted.Set();
                    release.Wait(10000);
                }
            }

            return true;
        }

        using var queue = new DisplayWriteQueue<string>(Write);
        queue.Enqueue("display", 10);
        Assert.True(firstStarted.Wait(5000));

        queue.Enqueue("display", 20);
        queue.Enqueue("display", 30);
        release.Set();

        var deadline = DateTime.UtcNow.AddSeconds(2);
        while (DateTime.UtcNow < deadline)
        {
            lock (gate)
            {
                if (writes.Count >= 2)
                {
                    break;
                }
            }

            Thread.Sleep(10);
        }

        lock (gate)
        {
            Assert.Equal(new[] { 10, 30 }, writes);
        }
    }

    [Fact]
    public void SkipsRedundantValues()
    {
        var writes = new List<int>();
        var gate = new object();

        bool Write(string key, int value)
        {
            lock (gate)
            {
                writes.Add(value);
            }

            return true;
        }

        using var queue = new DisplayWriteQueue<string>(Write);
        queue.Enqueue("display", 42);

        var deadline = DateTime.UtcNow.AddSeconds(2);
        while (DateTime.UtcNow < deadline)
        {
            lock (gate)
            {
                if (writes.Count > 0)
                {
                    break;
                }
            }

            Thread.Sleep(10);
        }

        queue.Enqueue("display", 42);
        Thread.Sleep(200);

        lock (gate)
        {
            Assert.Single(writes);
        }
    }
}
