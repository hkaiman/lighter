namespace Lighter.Services;

public sealed class DisplayWriteQueue<TKey> : IDisposable where TKey : notnull
{
    private readonly object _gate = new();
    private readonly Func<TKey, int, bool> _write;
    private readonly Action<TKey>? _onFailure;
    private readonly Dictionary<TKey, PendingWrite> _pending = new();
    private bool _disposed;

    public DisplayWriteQueue(Func<TKey, int, bool> write, Action<TKey>? onFailure = null)
    {
        _write = write;
        _onFailure = onFailure;
    }

    public void Enqueue(TKey key, int percent)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            if (!_pending.TryGetValue(key, out var pending))
            {
                pending = new PendingWrite();
                _pending[key] = pending;
            }

            pending.Value = Math.Clamp(percent, 0, 100);
            pending.HasValue = true;

            if (pending.Running)
            {
                return;
            }

            pending.Running = true;
            _ = Task.Run(() => DrainAsync(key));
        }
    }

    private void DrainAsync(TKey key)
    {
        while (true)
        {
            int value;
            PendingWrite pending;

            lock (_gate)
            {
                if (_disposed || !_pending.TryGetValue(key, out var found))
                {
                    return;
                }

                pending = found;

                if (!pending.HasValue)
                {
                    pending.Running = false;
                    return;
                }

                if (pending.HasLastWritten && pending.LastWritten == pending.Value)
                {
                    pending.HasValue = false;
                    pending.Running = false;
                    return;
                }

                value = pending.Value;
                pending.HasValue = false;
            }

            var ok = _write(key, value);

            lock (_gate)
            {
                if (ok)
                {
                    pending.LastWritten = value;
                    pending.HasLastWritten = true;
                }
            }

            if (!ok)
            {
                _onFailure?.Invoke(key);
            }
        }
    }

    public void Reset()
    {
        lock (_gate)
        {
            _pending.Clear();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _pending.Clear();
        }
    }

    private sealed class PendingWrite
    {
        public int Value;
        public bool HasValue;
        public bool Running;
        public int LastWritten;
        public bool HasLastWritten;
    }
}
