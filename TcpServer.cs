using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Spirit;

public sealed class TcpServer : IDisposable
{
    public const int Port = 6824; // arbitrary, unregistered range

    private readonly TcpListener _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptLoop;

    public event Action<bool>? ConnectionChanged; // true = connected, false = disconnected

    public TcpServer()
    {
        _listener = new TcpListener(IPAddress.Any, Port);
    }

    public void Start()
    {
        _cts = new CancellationTokenSource();
        _listener.Start();
        _acceptLoop = AcceptLoopAsync(_cts.Token);
    }

    public void Stop()
    {
        _cts?.Cancel();
        _listener.Stop();
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            // Single client at a time is fine for this use case — handle synchronously
            // before accepting the next connection.
            await HandleClientAsync(client, ct);
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        ConnectionChanged?.Invoke(true);
        using (client)
        {
            client.NoDelay = true; // disable Nagle — these are tiny latency-sensitive frames
            using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII);

            try
            {
                while (!ct.IsCancellationRequested)
                {
                    var line = await reader.ReadLineAsync(ct);
                    if (line is null) break; // client closed connection

                    Dispatch(InputEvent.Parse(line));
                }
            }
            catch (IOException)
            {
                // connection dropped (e.g. phone walked out of WiFi range) — not fatal,
                // just go back to accepting the next connection.
            }
        }
        ConnectionChanged?.Invoke(false);
    }

    private static void Dispatch(InputEvent ev)
    {
        switch (ev.Op)
        {
            case OpCode.Move:
                InputSender.Move((int)ev.Arg1, (int)ev.Arg2);
                break;
            case OpCode.ClickLeft:
                InputSender.ClickLeft();
                break;
            case OpCode.ClickRight:
                InputSender.ClickRight();
                break;
            case OpCode.DragStart:
                InputSender.LeftDown();
                break;
            case OpCode.DragMove:
                InputSender.Move((int)ev.Arg1, (int)ev.Arg2);
                break;
            case OpCode.DragEnd:
                InputSender.LeftUp();
                break;
            case OpCode.Scroll:
                InputSender.Scroll((int)ev.Arg1);
                break;
            case OpCode.HScroll:
                InputSender.HScroll((int)ev.Arg1);
                break;
            case OpCode.Zoom:
                InputSender.Zoom((int)ev.Arg1);
                break;
            case OpCode.Ping:
            case OpCode.Unknown:
            default:
                break; // no-op
        }
    }

    public void Dispose()
    {
        Stop();
        _cts?.Dispose();
    }
}
