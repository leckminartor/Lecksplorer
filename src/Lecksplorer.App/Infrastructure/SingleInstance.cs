using System.IO;
using System.IO.Pipes;
using System.Text;

namespace Lecksplorer.App.Infrastructure;

/// <summary>Named-pipe single instance. A second copy sends its paths and exits.</summary>
public sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\Lecksplorer.SingleInstance";
    private const string PipeName = "Lecksplorer.Args";
    private readonly Mutex _mutex;
    private CancellationTokenSource? _cts;

    public event Action<string[]>? ArgumentsReceived;

    public SingleInstance()
    {
        // Do not request ownership here: an existing mutex owned by the first copy
        // would block this constructor and the second copy would never send its paths.
        _mutex = new Mutex(initiallyOwned: false, MutexName, out var createdNew);
        IsFirst = createdNew;
    }

    public bool IsFirst { get; }

    public void StartListening()
    {
        _cts = new CancellationTokenSource();
        _ = Task.Run(() => ListenAsync(_cts.Token));
    }

    private async Task ListenAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(
                    PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                await server.WaitForConnectionAsync(ct);
                using var reader = new StreamReader(server, Encoding.UTF8);
                var payload = await reader.ReadToEndAsync(ct);
                var args = payload.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                if (args.Length > 0) ArgumentsReceived?.Invoke(args);
            }
            catch (OperationCanceledException) { break; }
            catch { await Task.Delay(250, ct); }
        }
    }

    /// <summary>Synchronous send: this runs before the WPF message loop starts, so it must not await.</summary>
    public bool Send(IEnumerable<string> args)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(700);
            using var writer = new StreamWriter(client, new UTF8Encoding(false));
            writer.Write(string.Join('\n', args));
            writer.Flush();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _mutex.Dispose();
    }
}
