using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Channels;

namespace NeoIceChat.Protocol.Irc;

/// <summary>An asynchronous IRC connection with TLS, CAP, SASL PLAIN, and a rate-limited send queue.</summary>
public sealed class IrcClient : IAsyncDisposable
{
    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);
    private readonly Channel<OutboundLine> _outbound = Channel.CreateUnbounded<OutboundLine>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
    private CancellationTokenSource? _connectionCancellation;
    private TcpClient? _tcpClient;
    private Stream? _stream;
    private Task? _readerTask;
    private Task? _writerTask;
    private IrcConnectionOptions? _options;
    private bool _capEnded;
    private bool _saslRequested;

    public event EventHandler<IrcMessageEventArgs>? MessageReceived;

    public event EventHandler<IrcRawLineEventArgs>? RawLineReceived;

    public event EventHandler<IrcRawLineEventArgs>? RawLineSent;

    public event EventHandler<IrcConnectionStateChangedEventArgs>? StateChanged;

    public IrcConnectionState State { get; private set; } = IrcConnectionState.Disconnected;

    public string? Nickname { get; private set; }

    public async Task ConnectAsync(IrcConnectionOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        await _lifecycleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (State is not IrcConnectionState.Disconnected and not IrcConnectionState.Faulted)
            {
                throw new InvalidOperationException("The IRC client is already connected or connecting.");
            }

            if (State == IrcConnectionState.Faulted)
            {
                await CloseTransportAsync().ConfigureAwait(false);
            }

            SetState(IrcConnectionState.Connecting);
            _options = options;
            Nickname = options.Nickname;
            _capEnded = false;
            _saslRequested = false;
            _connectionCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _tcpClient = new TcpClient { NoDelay = true };

            try
            {
                await _tcpClient.ConnectAsync(options.Host, options.Port, cancellationToken).ConfigureAwait(false);
                _stream = _tcpClient.GetStream();
                if (options.UseTls)
                {
                    var secureStream = new SslStream(_stream, leaveInnerStreamOpen: false);
                    await secureStream.AuthenticateAsClientAsync(
                        new SslClientAuthenticationOptions
                        {
                            TargetHost = options.Host,
                            EnabledSslProtocols = SslProtocols.None,
                            CertificateRevocationCheckMode = X509RevocationMode.Online,
                        },
                        cancellationToken).ConfigureAwait(false);
                    _stream = secureStream;
                }

                SetState(IrcConnectionState.Negotiating);
                _writerTask = RunWriterAsync(_stream, options, _connectionCancellation.Token);
                _readerTask = RunReaderAsync(_stream, _connectionCancellation.Token);

                if (!string.IsNullOrWhiteSpace(options.ServerPassword))
                {
                    await SendRawAsync($"PASS {options.ServerPassword}", cancellationToken).ConfigureAwait(false);
                }

                await SendRawAsync("CAP LS 302", cancellationToken).ConfigureAwait(false);
                await SendRawAsync($"NICK {options.Nickname}", cancellationToken).ConfigureAwait(false);
                await SendRawAsync($"USER {options.Username} 0 * :{options.RealName}", cancellationToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                SetState(IrcConnectionState.Faulted, error);
                await CloseTransportAsync().ConfigureAwait(false);
                throw;
            }
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public async ValueTask SendRawAsync(string line, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(line);
        if (line.ContainsAny('\r', '\n'))
        {
            throw new ArgumentException("IRC commands cannot contain line breaks.", nameof(line));
        }

        if (State is IrcConnectionState.Disconnected or IrcConnectionState.Disconnecting or IrcConnectionState.Faulted)
        {
            throw new InvalidOperationException("The IRC client is not connected.");
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await _outbound.Writer.WriteAsync(new OutboundLine(line, completion), cancellationToken).ConfigureAwait(false);
        await completion.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    public ValueTask SendAsync(IrcMessage message, CancellationToken cancellationToken = default) =>
        SendRawAsync(IrcParser.Serialize(message), cancellationToken);

    public ValueTask SendMessageAsync(string target, string text, CancellationToken cancellationToken = default) =>
        SendAsync(new IrcMessage(null, null, "PRIVMSG", [target, text]), cancellationToken);

    public async Task DisconnectAsync(string reason = "NeoIceChat closing", CancellationToken cancellationToken = default)
    {
        await _lifecycleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (State == IrcConnectionState.Disconnected)
            {
                return;
            }

            SetState(IrcConnectionState.Disconnecting);
            if (_stream is not null)
            {
                try
                {
                    await SendRawWithoutStateCheckAsync($"QUIT :{reason}", cancellationToken).ConfigureAwait(false);
                }
                catch (Exception error) when (error is IOException or SocketException or OperationCanceledException)
                {
                    // Transport shutdown still proceeds.
                }
            }

            await CloseTransportAsync().ConfigureAwait(false);
            SetState(IrcConnectionState.Disconnected);
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await DisconnectAsync().ConfigureAwait(false);
        }
        finally
        {
            _lifecycleLock.Dispose();
            _connectionCancellation?.Dispose();
        }
    }

    private async Task RunReaderAsync(Stream stream, CancellationToken cancellationToken)
    {
        try
        {
            using var reader = new StreamReader(
                stream,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false),
                detectEncodingFromByteOrderMarks: false,
                bufferSize: 4096,
                leaveOpen: true);

            while (!cancellationToken.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                if (line is null)
                {
                    break;
                }

                RawLineReceived?.Invoke(this, new IrcRawLineEventArgs(line));
                if (!IrcParser.TryParse(line, out var message, out _))
                {
                    continue;
                }

                await HandleProtocolMessageAsync(message, cancellationToken).ConfigureAwait(false);
                MessageReceived?.Invoke(this, new IrcMessageEventArgs(message, line));
            }

            if (!cancellationToken.IsCancellationRequested && State != IrcConnectionState.Disconnecting)
            {
                SetState(IrcConnectionState.Faulted, new IOException("The IRC server closed the connection."));
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception error) when (error is IOException or SocketException or AuthenticationException)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                SetState(IrcConnectionState.Faulted, error);
            }
        }
    }

    private async Task RunWriterAsync(Stream stream, IrcConnectionOptions options, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var outbound in _outbound.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                try
                {
                    var bytes = Encoding.UTF8.GetBytes(outbound.Line + "\r\n");
                    await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
                    await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                    RawLineSent?.Invoke(this, new IrcRawLineEventArgs(RedactSensitiveLine(outbound.Line)));
                    outbound.Completion.TrySetResult();
                    if (options.SendInterval > TimeSpan.Zero)
                    {
                        await Task.Delay(options.SendInterval, cancellationToken).ConfigureAwait(false);
                    }
                }
                catch (Exception error)
                {
                    outbound.Completion.TrySetException(error);
                    throw;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception error) when (error is IOException or SocketException)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                SetState(IrcConnectionState.Faulted, error);
            }
        }
    }

    private async Task HandleProtocolMessageAsync(IrcMessage message, CancellationToken cancellationToken)
    {
        if (message.Command == "PING")
        {
            await SendRawAsync($"PONG :{message.Trailing}", cancellationToken).ConfigureAwait(false);
            return;
        }

        if (message.Command == "CAP" && message.Parameters.Count >= 2)
        {
            await HandleCapabilitiesAsync(message, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (message.Command == "AUTHENTICATE" && message.Trailing == "+" && _saslRequested)
        {
            await SendSaslPlainCredentialsAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        if (message.Numeric is 903)
        {
            await EndCapabilitiesAsync(cancellationToken).ConfigureAwait(false);
        }
        else if (message.Numeric is 904 or 905 or 906 or 907)
        {
            await EndCapabilitiesAsync(cancellationToken).ConfigureAwait(false);
        }
        else if (message.Numeric is 1)
        {
            if (message.Parameters.Count > 0)
            {
                Nickname = message.Parameters[0];
            }

            await EndCapabilitiesAsync(cancellationToken).ConfigureAwait(false);
            SetState(IrcConnectionState.Registered);
        }
        else if (message.Command == "NICK" && string.Equals(message.Nick, Nickname, StringComparison.OrdinalIgnoreCase))
        {
            Nickname = message.Trailing;
        }
    }

    private async Task HandleCapabilitiesAsync(IrcMessage message, CancellationToken cancellationToken)
    {
        var subcommand = message.Parameters.Count >= 2 ? message.Parameters[^2].ToUpperInvariant() : string.Empty;
        var capabilities = message.Trailing?.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? [];
        if (subcommand == "LS")
        {
            var available = new HashSet<string>(
                capabilities.Select(static capability => capability.Split('=', 2)[0]),
                StringComparer.OrdinalIgnoreCase);
            var requested = (_options?.RequestedCapabilities ?? [])
                .Where(available.Contains)
                .ToList();

            if (!string.IsNullOrWhiteSpace(_options?.SaslUsername) &&
                !string.IsNullOrWhiteSpace(_options.SaslPassword) &&
                available.Contains("sasl"))
            {
                requested.Add("sasl");
                _saslRequested = true;
            }

            if (requested.Count == 0)
            {
                await EndCapabilitiesAsync(cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await SendRawAsync($"CAP REQ :{string.Join(' ', requested)}", cancellationToken).ConfigureAwait(false);
            }
        }
        else if (subcommand == "ACK")
        {
            if (_saslRequested && capabilities.Any(static capability => capability.TrimStart('-').Equals("sasl", StringComparison.OrdinalIgnoreCase)))
            {
                await SendRawAsync("AUTHENTICATE PLAIN", cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await EndCapabilitiesAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        else if (subcommand == "NAK")
        {
            await EndCapabilitiesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task SendSaslPlainCredentialsAsync(CancellationToken cancellationToken)
    {
        var username = _options?.SaslUsername ?? string.Empty;
        var password = _options?.SaslPassword ?? string.Empty;
        var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}\0{username}\0{password}"));
        foreach (var chunk in payload.Chunk(400))
        {
            await SendRawAsync($"AUTHENTICATE {new string(chunk)}", cancellationToken).ConfigureAwait(false);
        }

        if (payload.Length % 400 == 0)
        {
            await SendRawAsync("AUTHENTICATE +", cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task EndCapabilitiesAsync(CancellationToken cancellationToken)
    {
        if (_capEnded)
        {
            return;
        }

        _capEnded = true;
        await SendRawAsync("CAP END", cancellationToken).ConfigureAwait(false);
    }

    private ValueTask SendRawWithoutStateCheckAsync(string line, CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        return EnqueueAndWaitAsync(new OutboundLine(line, completion), cancellationToken);
    }

    private async ValueTask EnqueueAndWaitAsync(OutboundLine outbound, CancellationToken cancellationToken)
    {
        await _outbound.Writer.WriteAsync(outbound, cancellationToken).ConfigureAwait(false);
        await outbound.Completion.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task CloseTransportAsync()
    {
        _connectionCancellation?.Cancel();
        _tcpClient?.Close();

        var tasks = new[] { _readerTask, _writerTask }.Where(static task => task is not null).Cast<Task>();
        try
        {
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        catch (Exception error) when (error is OperationCanceledException or IOException or SocketException)
        {
        }

        if (_stream is not null)
        {
            await _stream.DisposeAsync().ConfigureAwait(false);
        }

        _stream = null;
        _tcpClient?.Dispose();
        _tcpClient = null;
        _readerTask = null;
        _writerTask = null;
    }

    private void SetState(IrcConnectionState state, Exception? error = null)
    {
        if (State == state && error is null)
        {
            return;
        }

        var previous = State;
        State = state;
        StateChanged?.Invoke(this, new IrcConnectionStateChangedEventArgs(previous, state, error));
    }

    private static string RedactSensitiveLine(string line) =>
        line.StartsWith("PASS ", StringComparison.OrdinalIgnoreCase) ||
        line.StartsWith("AUTHENTICATE ", StringComparison.OrdinalIgnoreCase)
            ? line.Split(' ', 2)[0] + " <redacted>"
            : line;

    private sealed record OutboundLine(string Line, TaskCompletionSource Completion);
}
