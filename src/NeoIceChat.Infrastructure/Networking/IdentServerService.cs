using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace NeoIceChat.Infrastructure.Networking;

public sealed partial class IdentServerService : IAsyncDisposable
{
    private TcpListener? _listener;
    private CancellationTokenSource? _cancellation;
    private Task? _listenerTask;

    public bool IsRunning => _listener is not null;

    public Task StartAsync(int port, string username, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(port, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(port, 65535);
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        if (IsRunning)
        {
            throw new InvalidOperationException("Ident server is already running.");
        }

        var safeUsername = new string(username.Where(static character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_').Take(32).ToArray());
        if (safeUsername.Length == 0)
        {
            throw new ArgumentException("Ident username must contain letters or digits.", nameof(username));
        }

        _cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _listener = new TcpListener(IPAddress.Any, port);
        _listener.Start(backlog: 5);
        _listenerTask = AcceptConnectionsAsync(_listener, safeUsername, _cancellation.Token);
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        _cancellation?.Cancel();
        _listener?.Stop();
        if (_listenerTask is not null)
        {
            try
            {
                await _listenerTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            catch (SocketException)
            {
            }
        }

        _listener = null;
        _listenerTask = null;
        _cancellation?.Dispose();
        _cancellation = null;
    }

    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);

    private static async Task AcceptConnectionsAsync(TcpListener listener, string username, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            _ = HandleClientAsync(client, username, cancellationToken);
        }
    }

    private static async Task HandleClientAsync(TcpClient client, string username, CancellationToken cancellationToken)
    {
        using (client)
        {
            client.ReceiveTimeout = 5000;
            client.SendTimeout = 5000;
            await using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, false, 128, leaveOpen: true);
            await using var writer = new StreamWriter(stream, Encoding.ASCII, 128, leaveOpen: true) { NewLine = "\r\n", AutoFlush = true };
            var query = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (query is null || query.Length > 64 || !PortQueryPattern().IsMatch(query))
            {
                await writer.WriteLineAsync("0 , 0 : ERROR : INVALID-PORT").ConfigureAwait(false);
                return;
            }

            await writer.WriteLineAsync($"{query.Trim()} : USERID : OTHER : {username}").ConfigureAwait(false);
        }
    }

    [GeneratedRegex(@"^\s*\d{1,5}\s*,\s*\d{1,5}\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex PortQueryPattern();
}

