using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Our.Umbraco.MailQueue.Testing;

/// <summary>One email the server accepted.</summary>
public sealed record ReceivedEmail(string From, IReadOnlyList<string> To, string Data);

/// <summary>
///     Just enough of a mail server to accept, refuse or be down. Used by the tests, and by hand through
///     <c>fake-smtp.cs</c>. A reply hook returns the refusal to send, or null to accept.
/// </summary>
public sealed class FakeSmtpServer : IDisposable
{
    private readonly ConcurrentQueue<ReceivedEmail> _received = new();
    private CancellationTokenSource? _running;
    private TcpListener? _listener;

    /// <param name="port">Zero picks a free port, which is then kept for every later start.</param>
    public FakeSmtpServer(int port = 0)
    {
        if (port == 0)
        {
            using var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            port = ((IPEndPoint)probe.LocalEndpoint).Port;
        }

        Port = port;
    }

    public int Port { get; }

    public Func<string, string?>? OnSender { get; set; }

    public Func<string, string?>? OnRecipient { get; set; }

    public Func<string, string?>? OnData { get; set; }

    /// <summary>How long the server thinks before accepting a message.</summary>
    public TimeSpan Delay { get; set; }

    public IReadOnlyCollection<ReceivedEmail> Received => _received;

    /// <summary>How many times a client connected, successfully or not.</summary>
    public int Connections => _connections;

    private int _connections;

    public void Start()
    {
        if (_listener is not null)
        {
            return;
        }

        _running = new CancellationTokenSource();
        _listener = new TcpListener(IPAddress.Loopback, Port);
        _listener.Start();
        _ = AcceptAsync(_listener, _running.Token);
    }

    /// <summary>From now on every connection is refused, as with a server that is down.</summary>
    public void Stop()
    {
        _running?.Cancel();
        _listener?.Stop();
        _listener = null;
    }

    public void Reset()
    {
        _received.Clear();
        OnSender = OnRecipient = OnData = null;
        Delay = TimeSpan.Zero;
        Interlocked.Exchange(ref _connections, 0);
    }

    public void Dispose() => Stop();

    private async Task AcceptAsync(TcpListener listener, CancellationToken cancellationToken)
    {
        while (cancellationToken.IsCancellationRequested is false)
        {
            try
            {
                TcpClient client = await listener.AcceptTcpClientAsync(cancellationToken);
                Interlocked.Increment(ref _connections);
                _ = ServeAsync(client, cancellationToken);
            }
            catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException)
            {
                return;
            }
        }
    }

    private async Task ServeAsync(TcpClient client, CancellationToken cancellationToken)
    {
        using TcpClient connection = client;
        try
        {
            await using NetworkStream stream = connection.GetStream();
            using var reader = new StreamReader(stream, Encoding.UTF8);
            await using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = "\r\n", AutoFlush = true };

            string from = string.Empty;
            var to = new List<string>();

            await writer.WriteLineAsync("220 fake ESMTP");
            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                string verb = line.Split(' ', ':')[0].ToUpperInvariant();
                switch (verb)
                {
                    case "EHLO":
                    case "HELO":
                    case "NOOP":
                        await writer.WriteLineAsync("250 OK");
                        break;
                    case "RSET":
                        from = string.Empty;
                        to.Clear();
                        await writer.WriteLineAsync("250 OK");
                        break;
                    case "MAIL":
                        from = Address(line);
                        await writer.WriteLineAsync(OnSender?.Invoke(from) ?? "250 OK");
                        break;
                    case "RCPT":
                        string recipient = Address(line);
                        string? refusal = OnRecipient?.Invoke(recipient);
                        if (refusal is null)
                        {
                            to.Add(recipient);
                        }

                        await writer.WriteLineAsync(refusal ?? "250 OK");
                        break;
                    case "DATA":
                        await writer.WriteLineAsync("354 Go ahead");
                        string data = await ReadDataAsync(reader, cancellationToken);
                        await Task.Delay(Delay, cancellationToken);
                        string? rejection = OnData?.Invoke(data);
                        if (rejection is null)
                        {
                            _received.Enqueue(new ReceivedEmail(from, [.. to], data));
                        }

                        await writer.WriteLineAsync(rejection ?? "250 Accepted");
                        break;
                    case "QUIT":
                        await writer.WriteLineAsync("221 Bye");
                        return;
                    default:
                        await writer.WriteLineAsync("502 Not implemented");
                        break;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException or ObjectDisposedException)
        {
            // The client left, or the server was stopped.
        }
    }

    private static async Task<string> ReadDataAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        var data = new StringBuilder();
        while (await reader.ReadLineAsync(cancellationToken) is { } line && line != ".")
        {
            data.AppendLine(line.StartsWith("..", StringComparison.Ordinal) ? line[1..] : line);
        }

        return data.ToString();
    }

    private static string Address(string line)
    {
        int start = line.IndexOf('<') + 1;
        return line[start..line.IndexOf('>', start)];
    }
}
