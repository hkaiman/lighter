using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace Lighter.Services;

public sealed record ApiCommandResult(int StatusCode, string Body);

public sealed class LocalApiBackend
{
    public required Func<string> GetStatusJson { get; init; }
    public required Func<string> GetDisplaysJson { get; init; }
    public required Func<string?, int, ApiCommandResult> SetBrightness { get; init; }
    public required Func<string, ApiCommandResult> ApplyProfile { get; init; }
    public required Func<bool, ApiCommandResult> SetBlackout { get; init; }
    public Action<string>? Audit { get; init; }

    public event EventHandler? StateChanged;

    public void NotifyStateChanged() => StateChanged?.Invoke(this, EventArgs.Empty);
}

public sealed class LocalApiService : IDisposable
{
    public const int DefaultPort = 47820;

    private readonly LocalApiBackend _backend;
    private readonly string _token;
    private readonly LanAccessService? _lanAccess;
    private readonly X509Certificate2? _serverCertificate;
    private readonly int _requestedPort;
    private readonly ConcurrentDictionary<StreamWriter, byte> _eventStreams = new();
    private TcpListener? _listener;
    private CancellationTokenSource? _cancellation;
    private bool _disposed;

    public LocalApiService(int port, string token, LocalApiBackend backend)
        : this(port, token, backend, null, null)
    {
    }

    public static LocalApiService CreateLan(
        int port,
        LanAccessService lanAccess,
        LocalApiBackend backend,
        X509Certificate2 certificate)
        => new(port, string.Empty, backend, lanAccess, certificate);

    private LocalApiService(
        int port,
        string token,
        LocalApiBackend backend,
        LanAccessService? lanAccess,
        X509Certificate2? serverCertificate)
    {
        _requestedPort = port;
        _token = token;
        _backend = backend;
        _lanAccess = lanAccess;
        _serverCertificate = serverCertificate;
    }

    public int Port { get; private set; }

    public IPAddress? BoundAddress { get; private set; }

    public bool IsRunning => _listener is not null;

    public bool Start()
    {
        if (_disposed || _listener is not null)
        {
            return _listener is not null;
        }

        try
        {
            var bindAddress = _lanAccess is null ? IPAddress.Loopback : IPAddress.Any;
            var listener = new TcpListener(bindAddress, _requestedPort);
            listener.Start();
            _listener = listener;
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            BoundAddress = bindAddress;
            _cancellation = new CancellationTokenSource();
            _backend.StateChanged += OnStateChanged;
            _ = AcceptLoopAsync(listener, _cancellation.Token);
            return true;
        }
        catch
        {
            _listener = null;
            BoundAddress = null;
            return false;
        }
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(cancellationToken);
            }
            catch
            {
                break;
            }

            _ = Task.Run(() => HandleClientAsync(client, cancellationToken), cancellationToken);
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
    {
        using (client)
        {
            try
            {
                client.NoDelay = true;
                var remote = (client.Client.RemoteEndPoint as IPEndPoint)?.Address;
                var network = client.GetStream();
                Stream stream = network;
                if (_serverCertificate is not null)
                {
                    var ssl = new SslStream(network, false);
                    await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
                    {
                        ServerCertificate = _serverCertificate,
                        ClientCertificateRequired = false,
                        EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13
                    }, cancellationToken);
                    stream = ssl;
                }

                using var streamScope = stream;
                using var reader = new StreamReader(stream, Encoding.UTF8, false, 1024, leaveOpen: true);
                using var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, leaveOpen: true)
                {
                    NewLine = "\r\n",
                    AutoFlush = true
                };

                var requestLine = await reader.ReadLineAsync(cancellationToken);
                if (string.IsNullOrWhiteSpace(requestLine))
                {
                    return;
                }

                var parts = requestLine.Split(' ');
                if (parts.Length < 2)
                {
                    await WriteJsonAsync(writer, 400, "{\"error\":\"bad request\"}", cancellationToken);
                    return;
                }

                var method = parts[0].ToUpperInvariant();
                var target = parts[1];
                var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                while (true)
                {
                    var line = await reader.ReadLineAsync(cancellationToken);
                    if (string.IsNullOrEmpty(line))
                    {
                        break;
                    }

                    var colon = line.IndexOf(':');
                    if (colon > 0)
                    {
                        headers[line[..colon].Trim()] = line[(colon + 1)..].Trim();
                    }
                }

                var path = target;
                var query = string.Empty;
                var question = target.IndexOf('?');
                if (question >= 0)
                {
                    path = target[..question];
                    query = target[(question + 1)..];
                }

                if (_lanAccess is not null && _lanAccess.IsRateLimited(remote, out _))
                {
                    await WriteJsonAsync(writer, 429, "{\"error\":\"rate limited\"}", cancellationToken);
                    return;
                }

                var body = string.Empty;
                if (headers.TryGetValue("Content-Length", out var lengthText)
                    && int.TryParse(lengthText, out var length)
                    && length > 0
                    && length <= 65536)
                {
                    var buffer = new char[length];
                    var offset = 0;
                    while (offset < length)
                    {
                        var read = await reader.ReadAsync(buffer.AsMemory(offset, length - offset), cancellationToken);
                        if (read == 0)
                        {
                            break;
                        }

                        offset += read;
                    }

                    body = new string(buffer, 0, offset);
                }

                if (path.Equals("/", StringComparison.OrdinalIgnoreCase) && method == "GET" && _lanAccess is not null)
                {
                    await WriteHtmlAsync(writer, LanWebApp.Html, cancellationToken);
                    return;
                }

                if (path.Equals("/v1/pair", StringComparison.OrdinalIgnoreCase) && method == "POST")
                {
                    await HandlePairAsync(writer, body, remote, cancellationToken);
                    return;
                }

                string? deviceName = null;
                if (_lanAccess is null)
                {
                    if (!IsAuthorized(headers, query))
                    {
                        await WriteJsonAsync(writer, 401, "{\"error\":\"unauthorized\"}", cancellationToken);
                        return;
                    }
                }
                else
                {
                    var supplied = ExtractSuppliedToken(headers, query);
                    if (!_lanAccess.ValidateToken(supplied, out deviceName))
                    {
                        _lanAccess.RecordFailure(remote);
                        await WriteJsonAsync(writer, 401, "{\"error\":\"unauthorized\"}", cancellationToken);
                        return;
                    }

                    _lanAccess.RecordSuccess(remote);
                }

                _backend.Audit?.Invoke($"{method} {path} from {remote} ({deviceName ?? "opportunistic"})");

                if (path.Equals("/v1/events", StringComparison.OrdinalIgnoreCase) && method == "GET")
                {
                    await HandleEventsAsync(writer, cancellationToken);
                    return;
                }

                if (path.Equals("/v1/status", StringComparison.OrdinalIgnoreCase) && method == "GET")
                {
                    await WriteJsonAsync(writer, 200, SafeJson(_backend.GetStatusJson()), cancellationToken);
                    return;
                }

                if (path.Equals("/v1/displays", StringComparison.OrdinalIgnoreCase) && method == "GET")
                {
                    await WriteJsonAsync(writer, 200, SafeJson(_backend.GetDisplaysJson()), cancellationToken);
                    return;
                }

                if (path.Equals("/v1/set", StringComparison.OrdinalIgnoreCase) && method == "POST")
                {
                    await HandleSetAsync(writer, body, cancellationToken);
                    return;
                }

                if (path.Equals("/v1/profile", StringComparison.OrdinalIgnoreCase) && method == "POST")
                {
                    await HandleProfileAsync(writer, body, cancellationToken);
                    return;
                }

                if (path.Equals("/v1/blackout", StringComparison.OrdinalIgnoreCase) && method == "POST")
                {
                    await HandleBlackoutAsync(writer, body, cancellationToken);
                    return;
                }

                await WriteJsonAsync(writer, 404, "{\"error\":\"not found\"}", cancellationToken);
            }
            catch
            {
                // malformed or disconnected clients are isolated from the app
            }
        }
    }

    private async Task HandlePairAsync(StreamWriter writer, string body, IPAddress? remote, CancellationToken cancellationToken)
    {
        if (_lanAccess is null)
        {
            await WriteJsonAsync(writer, 404, "{\"error\":\"pairing is only available on the opt-in LAN listener\"}", cancellationToken);
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("code", out var codeElement)
                || codeElement.ValueKind != JsonValueKind.String)
            {
                await WriteJsonAsync(writer, 400, "{\"error\":\"code is required\"}", cancellationToken);
                return;
            }

            var deviceName = root.TryGetProperty("deviceName", out var nameElement) && nameElement.ValueKind == JsonValueKind.String
                ? nameElement.GetString()
                : "Phone";
            var result = _lanAccess.TryPair(codeElement.GetString(), deviceName);
            if (!result.Success)
            {
                _lanAccess.RecordFailure(remote);
                _backend.Audit?.Invoke($"PAIR from {remote} failed");
                await WriteJsonAsync(writer, 401, "{\"error\":\"invalid or expired pairing code\"}", cancellationToken);
                return;
            }

            _lanAccess.RecordSuccess(remote);
            _backend.Audit?.Invoke($"PAIR from {remote} device={deviceName}");
            await WriteJsonAsync(
                writer,
                200,
                JsonSerializer.Serialize(new { deviceId = result.DeviceId, token = result.Token }),
                cancellationToken);
        }
        catch (JsonException)
        {
            await WriteJsonAsync(writer, 400, "{\"error\":\"invalid json\"}", cancellationToken);
        }
    }

    private async Task HandleSetAsync(StreamWriter writer, string body, CancellationToken cancellationToken)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("value", out var valueElement)
                || valueElement.ValueKind != JsonValueKind.Number
                || !valueElement.TryGetInt32(out var value)
                || value < 0
                || value > 100)
            {
                await WriteJsonAsync(writer, 400, "{\"error\":\"value must be 0-100\"}", cancellationToken);
                return;
            }

            string? display = null;
            if (root.TryGetProperty("display", out var displayElement))
            {
                display = displayElement.ValueKind switch
                {
                    JsonValueKind.Number => displayElement.GetInt32().ToString(System.Globalization.CultureInfo.InvariantCulture),
                    JsonValueKind.String => displayElement.GetString(),
                    JsonValueKind.Null => null,
                    _ => "invalid"
                };
            }

            if (display == "invalid")
            {
                await WriteJsonAsync(writer, 400, "{\"error\":\"display must be a number or all\"}", cancellationToken);
                return;
            }

            var result = _backend.SetBrightness(display, value);
            await WriteJsonAsync(writer, result.StatusCode, result.Body, cancellationToken);
        }
        catch (JsonException)
        {
            await WriteJsonAsync(writer, 400, "{\"error\":\"invalid json\"}", cancellationToken);
        }
    }

    private async Task HandleProfileAsync(StreamWriter writer, string body, CancellationToken cancellationToken)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("name", out var nameElement)
                || nameElement.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(nameElement.GetString()))
            {
                await WriteJsonAsync(writer, 400, "{\"error\":\"profile name is required\"}", cancellationToken);
                return;
            }

            var result = _backend.ApplyProfile(nameElement.GetString()!.Trim());
            await WriteJsonAsync(writer, result.StatusCode, result.Body, cancellationToken);
        }
        catch (JsonException)
        {
            await WriteJsonAsync(writer, 400, "{\"error\":\"invalid json\"}", cancellationToken);
        }
    }

    private async Task HandleBlackoutAsync(StreamWriter writer, string body, CancellationToken cancellationToken)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("enabled", out var enabledElement)
                || (enabledElement.ValueKind != JsonValueKind.True && enabledElement.ValueKind != JsonValueKind.False))
            {
                await WriteJsonAsync(writer, 400, "{\"error\":\"enabled must be a boolean\"}", cancellationToken);
                return;
            }

            var result = _backend.SetBlackout(enabledElement.GetBoolean());
            await WriteJsonAsync(writer, result.StatusCode, result.Body, cancellationToken);
        }
        catch (JsonException)
        {
            await WriteJsonAsync(writer, 400, "{\"error\":\"invalid json\"}", cancellationToken);
        }
    }

    private async Task HandleEventsAsync(StreamWriter writer, CancellationToken cancellationToken)
    {
        writer.Write("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nCache-Control: no-cache\r\nConnection: keep-alive\r\n\r\n");
        await writer.FlushAsync(cancellationToken);
        _eventStreams[writer] = 0;

        try
        {
            await writer.WriteAsync($"event: status\ndata: {SafeJson(_backend.GetStatusJson())}\n\n");
            await writer.FlushAsync(cancellationToken);

            while (!cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(15000, cancellationToken);
                await writer.WriteAsync(": keepalive\n\n");
                await writer.FlushAsync(cancellationToken);
            }
        }
        catch
        {
            // client disconnected
        }
        finally
        {
            _eventStreams.TryRemove(writer, out _);
        }
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (_eventStreams.IsEmpty)
        {
            return;
        }

        var data = SafeJson(_backend.GetStatusJson());
        var message = $"event: status\ndata: {data}\n\n";
        foreach (var writer in _eventStreams.Keys.ToList())
        {
            try
            {
                writer.Write(message);
                writer.Flush();
            }
            catch
            {
                _eventStreams.TryRemove(writer, out _);
            }
        }
    }

    private bool IsAuthorized(Dictionary<string, string> headers, string query)
    {
        var supplied = ExtractSuppliedToken(headers, query);
        return !string.IsNullOrWhiteSpace(_token)
            && !string.IsNullOrWhiteSpace(supplied)
            && string.Equals(supplied, _token, StringComparison.Ordinal);
    }

    private static string? ExtractSuppliedToken(Dictionary<string, string> headers, string query)
    {
        string? supplied = null;
        if (headers.TryGetValue("Authorization", out var authorization)
            && authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            supplied = authorization["Bearer ".Length..].Trim();
        }
        else if (headers.TryGetValue("X-Lighter-Token", out var headerToken))
        {
            supplied = headerToken.Trim();
        }
        else if (!string.IsNullOrEmpty(query))
        {
            foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var equal = pair.IndexOf('=');
                if (equal > 0 && pair[..equal].Equals("token", StringComparison.OrdinalIgnoreCase))
                {
                    supplied = Uri.UnescapeDataString(pair[(equal + 1)..]);
                    break;
                }
            }
        }

        return supplied;
    }

    private static async Task WriteHtmlAsync(StreamWriter writer, string html, CancellationToken cancellationToken)
    {
        var bytes = Encoding.UTF8.GetBytes(html);
        writer.Write($"HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n");
        await writer.FlushAsync(cancellationToken);
        var raw = writer.BaseStream;
        await raw.WriteAsync(bytes, cancellationToken);
        await raw.FlushAsync(cancellationToken);
    }

    private static string SafeJson(string json)
        => string.IsNullOrWhiteSpace(json) ? "{}" : json;

    private static async Task WriteJsonAsync(StreamWriter writer, int statusCode, string body, CancellationToken cancellationToken)
    {
        var reason = statusCode switch
        {
            200 => "OK",
            400 => "Bad Request",
            401 => "Unauthorized",
            404 => "Not Found",
            429 => "Too Many Requests",
            _ => "Error"
        };

        var bytes = Encoding.UTF8.GetBytes(SafeJson(body));
        writer.Write($"HTTP/1.1 {statusCode} {reason}\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n");
        await writer.FlushAsync(cancellationToken);
        var raw = writer.BaseStream;
        await raw.WriteAsync(bytes, cancellationToken);
        await raw.FlushAsync(cancellationToken);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _backend.StateChanged -= OnStateChanged;
        _cancellation?.Cancel();
        _listener?.Stop();
        _listener = null;
        _cancellation?.Dispose();
        _cancellation = null;
        _serverCertificate?.Dispose();
        _eventStreams.Clear();
    }
}
