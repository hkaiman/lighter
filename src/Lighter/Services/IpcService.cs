using System.IO;
using System.IO.Pipes;
using System.Text;

namespace Lighter.Services;

public sealed class IpcServer : IDisposable
{
    public const string PipeName = "Lighter.IPC";

    private readonly Func<string, string> _handler;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly Task _loop;
    private NamedPipeServerStream? _current;
    private bool _disposed;

    public IpcServer(Func<string, string> handler)
    {
        _handler = handler;
        _loop = Task.Run(AcceptLoopAsync);
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cancellation.IsCancellationRequested)
        {
            try
            {
                var server = new NamedPipeServerStream(
                    PipeName,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                lock (_cancellation)
                {
                    _current = server;
                }

                await server.WaitForConnectionAsync(_cancellation.Token);

                using var reader = new StreamReader(server, Encoding.UTF8, false, 1024, leaveOpen: true);
                using var writer = new StreamWriter(server, new UTF8Encoding(false), 1024, leaveOpen: true)
                {
                    AutoFlush = true
                };

                var line = await reader.ReadLineAsync();
                var response = string.IsNullOrWhiteSpace(line)
                    ? "ERR empty command"
                    : _handler(line.Trim());

                await writer.WriteLineAsync(response);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                await Task.Delay(150);
            }
            finally
            {
                lock (_cancellation)
                {
                    _current?.Dispose();
                    _current = null;
                }
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cancellation.Cancel();

        lock (_cancellation)
        {
            _current?.Dispose();
            _current = null;
        }

        try
        {
            _loop.Wait(TimeSpan.FromSeconds(1));
        }
        catch
        {
            // server shutdown is best-effort
        }

        _cancellation.Dispose();
    }
}

public static class IpcClient
{
    public static bool TrySend(string command, int timeoutMs, out string response)
    {
        response = string.Empty;

        try
        {
            using var client = new NamedPipeClientStream(".", IpcServer.PipeName, PipeDirection.InOut, PipeOptions.None);
            client.Connect(timeoutMs);

            using var writer = new StreamWriter(client, new UTF8Encoding(false), 1024, leaveOpen: true)
            {
                AutoFlush = true
            };
            using var reader = new StreamReader(client, Encoding.UTF8, false, 1024, leaveOpen: true);

            writer.WriteLine(command);
            response = reader.ReadLine() ?? string.Empty;
            return true;
        }
        catch
        {
            return false;
        }
    }
}
