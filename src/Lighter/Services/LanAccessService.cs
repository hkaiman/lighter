using System.Net;
using System.Security.Cryptography;
using System.Text;
using Lighter.Models;

namespace Lighter.Services;

public sealed record PairResult(bool Success, string Error, string? DeviceId, string? Token);

public sealed class LanAccessService
{
    private readonly object _gate = new();
    private readonly List<LanPairedDevice> _devices;
    private readonly Action<IReadOnlyList<LanPairedDevice>>? _onDevicesChanged;
    private readonly Func<DateTime> _nowUtc;
    private readonly int _maxFailures;
    private readonly TimeSpan _lockout;
    private readonly Dictionary<string, FailureState> _failures = new();
    private string _pairingCode = string.Empty;
    private DateTime? _pairingExpiresUtc;

    public LanAccessService(
        IEnumerable<LanPairedDevice>? devices = null,
        Action<IReadOnlyList<LanPairedDevice>>? onDevicesChanged = null,
        Func<DateTime>? nowUtc = null,
        int maxFailures = 5,
        TimeSpan? lockout = null)
    {
        _devices = (devices ?? Array.Empty<LanPairedDevice>()).Select(device => device.Clone()).ToList();
        _onDevicesChanged = onDevicesChanged;
        _nowUtc = nowUtc ?? (() => DateTime.UtcNow);
        _maxFailures = Math.Max(1, maxFailures);
        _lockout = lockout ?? TimeSpan.FromMinutes(5);
    }

    public IReadOnlyList<LanPairedDevice> Devices
    {
        get
        {
            lock (_gate)
            {
                return _devices.Select(device => device.Clone()).ToList();
            }
        }
    }

    public string PairingCode { get; private set; } = string.Empty;

    public DateTime? PairingExpiresUtc { get; private set; }

    public string GeneratePairingCode(TimeSpan? ttl = null, string? fixedCode = null)
    {
        lock (_gate)
        {
            _pairingCode = string.IsNullOrWhiteSpace(fixedCode)
                ? RandomNumberGenerator.GetInt32(0, 1000000).ToString("000000")
                : fixedCode.Trim();
            _pairingExpiresUtc = _nowUtc() + (ttl ?? TimeSpan.FromMinutes(5));
            PairingCode = _pairingCode;
            PairingExpiresUtc = _pairingExpiresUtc;
            return _pairingCode;
        }
    }

    public void ClearPairingCode()
    {
        lock (_gate)
        {
            _pairingCode = string.Empty;
            _pairingExpiresUtc = null;
            PairingCode = string.Empty;
            PairingExpiresUtc = null;
        }
    }

    public PairResult TryPair(string? code, string? deviceName)
    {
        lock (_gate)
        {
            var now = _nowUtc();
            if (string.IsNullOrWhiteSpace(_pairingCode)
                || !_pairingExpiresUtc.HasValue
                || now > _pairingExpiresUtc.Value
                || !string.Equals(code?.Trim(), _pairingCode, StringComparison.OrdinalIgnoreCase))
            {
                return new PairResult(false, "Invalid or expired pairing code.", null, null);
            }

            var name = string.IsNullOrWhiteSpace(deviceName) ? "Phone" : deviceName.Trim();
            if (name.Length > 60)
            {
                name = name[..60];
            }

            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
            var device = new LanPairedDevice
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = name,
                TokenHash = HashToken(token),
                CreatedUtc = now
            };

            _devices.Add(device);
            _pairingCode = string.Empty;
            _pairingExpiresUtc = null;
            PairingCode = string.Empty;
            PairingExpiresUtc = null;
            NotifyChanged();
            return new PairResult(true, string.Empty, device.Id, token);
        }
    }

    public bool ValidateToken(string? token, out string? deviceName)
    {
        deviceName = null;
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        var hash = HashToken(token.Trim());
        lock (_gate)
        {
            var device = _devices.FirstOrDefault(existing =>
                string.Equals(existing.TokenHash, hash, StringComparison.OrdinalIgnoreCase));
            if (device is null)
            {
                return false;
            }

            deviceName = device.Name;
            return true;
        }
    }

    public bool Revoke(string deviceId)
    {
        lock (_gate)
        {
            var removed = _devices.RemoveAll(device =>
                string.Equals(device.Id, deviceId, StringComparison.OrdinalIgnoreCase)) > 0;
            if (removed)
            {
                NotifyChanged();
            }

            return removed;
        }
    }

    public int RevokeAll()
    {
        lock (_gate)
        {
            var count = _devices.Count;
            if (count > 0)
            {
                _devices.Clear();
                NotifyChanged();
            }

            return count;
        }
    }

    public bool IsRateLimited(IPAddress? address, out TimeSpan retryAfter)
    {
        retryAfter = TimeSpan.Zero;
        var key = address?.ToString() ?? "unknown";
        lock (_gate)
        {
            if (!_failures.TryGetValue(key, out var state))
            {
                return false;
            }

            var now = _nowUtc();
            if (state.LockedUntilUtc.HasValue && now < state.LockedUntilUtc.Value)
            {
                retryAfter = state.LockedUntilUtc.Value - now;
                return true;
            }

            if (state.LockedUntilUtc.HasValue && now >= state.LockedUntilUtc.Value)
            {
                _failures.Remove(key);
            }

            return false;
        }
    }

    public void RecordFailure(IPAddress? address)
    {
        var key = address?.ToString() ?? "unknown";
        lock (_gate)
        {
            if (!_failures.TryGetValue(key, out var state))
            {
                state = new FailureState();
                _failures[key] = state;
            }

            state.Failures++;
            if (state.Failures >= _maxFailures)
            {
                state.LockedUntilUtc = _nowUtc() + _lockout;
                state.Failures = 0;
            }
        }
    }

    public void RecordSuccess(IPAddress? address)
    {
        var key = address?.ToString() ?? "unknown";
        lock (_gate)
        {
            _failures.Remove(key);
        }
    }

    private static string HashToken(string token)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private void NotifyChanged()
        => _onDevicesChanged?.Invoke(_devices.Select(device => device.Clone()).ToList());

    private sealed class FailureState
    {
        public int Failures { get; set; }
        public DateTime? LockedUntilUtc { get; set; }
    }
}
