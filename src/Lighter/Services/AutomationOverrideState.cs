namespace Lighter.Services;

public sealed class AutomationOverrideState
{
    private DateTime? _expiresAt;
    private string? _contextKey;

    public DateTime? ExpiresAt => _expiresAt;

    public string? ContextKey => _contextKey;

    public bool IsActive(DateTime nowUtc) => _expiresAt.HasValue && nowUtc < _expiresAt.Value;

    public void Begin(DateTime nowUtc, TimeSpan duration, string? contextKey)
    {
        _expiresAt = nowUtc + duration;
        _contextKey = contextKey;
    }

    public bool ClearIfContextChanged(string? contextKey)
    {
        if (!_expiresAt.HasValue || string.Equals(_contextKey, contextKey, StringComparison.Ordinal))
        {
            return false;
        }

        Clear();
        return true;
    }

    public bool Expire(DateTime nowUtc)
    {
        if (!_expiresAt.HasValue || nowUtc < _expiresAt.Value)
        {
            return false;
        }

        Clear();
        return true;
    }

    public void Clear()
    {
        _expiresAt = null;
        _contextKey = null;
    }
}
