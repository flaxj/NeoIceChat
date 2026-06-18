using NeoIceChat.Core.Chat;
using NeoIceChat.Core.Settings;
using NeoIceChat.Protocol.Irc;

namespace NeoIceChat.Core.Sessions;

public sealed class IrcSession : IAsyncDisposable
{
    private readonly IrcClient _client;
    private readonly ICredentialStore _credentialStore;
    private readonly IChatLog _chatLog;
    private readonly Dictionary<string, ChatTarget> _targets = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HashSet<string>> _channelNicks = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _reconnectCancellation;
    private int _reconnectAttempt;
    private bool _manualDisconnect;
    private bool _disposed;

    public IrcSession(ServerProfile profile, ICredentialStore credentialStore, IChatLog chatLog)
    {
        Profile = profile ?? throw new ArgumentNullException(nameof(profile));
        _credentialStore = credentialStore ?? throw new ArgumentNullException(nameof(credentialStore));
        _chatLog = chatLog ?? throw new ArgumentNullException(nameof(chatLog));
        _client = new IrcClient();
        _client.MessageReceived += ClientMessageReceived;
        _client.StateChanged += ClientStateChanged;
        _targets[profile.Name] = new ChatTarget(profile.Name, ChatTargetKind.Server);
    }

    public event EventHandler<ChatEventArgs>? ChatEventReceived;

    public event EventHandler<IrcConnectionStateChangedEventArgs>? StateChanged;

    public event EventHandler<NickListChangedEventArgs>? NickListChanged;

    public event EventHandler<DccFileOfferEventArgs>? DccFileOffered;

    public Guid Id { get; } = Guid.NewGuid();

    public ServerProfile Profile { get; }

    public IrcConnectionState State => _client.State;

    public string CurrentNickname => _client.Nickname ?? Profile.Nickname;

    public IReadOnlyCollection<ChatTarget> Targets => _targets.Values;

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _manualDisconnect = false;
        _reconnectCancellation?.Cancel();
        var credentials = await _credentialStore.GetAsync(Profile.Id, cancellationToken).ConfigureAwait(false);
        await _client.ConnectAsync(
            new IrcConnectionOptions
            {
                Host = Profile.Host,
                Port = Profile.Port,
                UseTls = Profile.UseTls,
                Nickname = Profile.Nickname,
                Username = Profile.Username,
                RealName = Profile.RealName,
                SaslUsername = Profile.SaslUsername,
                SaslPassword = credentials.SaslPassword,
                ServerPassword = credentials.ServerPassword,
            },
            cancellationToken).ConfigureAwait(false);

        await PublishAsync(Profile.Name, ChatEventKind.Status, $"Connecting to {Profile.Host}:{Profile.Port}…").ConfigureAwait(false);
    }

    public Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        _manualDisconnect = true;
        _reconnectCancellation?.Cancel();
        return _client.DisconnectAsync(cancellationToken: cancellationToken);
    }

    public ValueTask SendRawAsync(string command, CancellationToken cancellationToken = default) =>
        _client.SendRawAsync(command, cancellationToken);

    public async ValueTask SendMessageAsync(string target, string message, CancellationToken cancellationToken = default)
    {
        await _client.SendMessageAsync(target, message, cancellationToken).ConfigureAwait(false);
        await PublishAsync(target, ChatEventKind.Message, message, CurrentNickname, isOwnMessage: true).ConfigureAwait(false);
    }

    public async Task SendInputAsync(string target, string input, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(input);

        if (input.StartsWith("//", StringComparison.Ordinal))
        {
            await SendChatMessageAsync(target, input[1..], cancellationToken).ConfigureAwait(false);
            return;
        }

        if (!input.StartsWith('/', StringComparison.Ordinal))
        {
            await SendChatMessageAsync(target, input, cancellationToken).ConfigureAwait(false);
            return;
        }

        var separator = input.IndexOf(' ');
        var command = (separator < 0 ? input[1..] : input[1..separator]).ToUpperInvariant();
        var arguments = separator < 0 ? string.Empty : input[(separator + 1)..].Trim();

        switch (command)
        {
            case "JOIN":
            case "J":
                RequireArguments(command, arguments);
                await _client.SendRawAsync($"JOIN {arguments}", cancellationToken).ConfigureAwait(false);
                break;
            case "PART":
                var partTarget = string.IsNullOrWhiteSpace(arguments) ? target : arguments;
                await _client.SendRawAsync($"PART {partTarget}", cancellationToken).ConfigureAwait(false);
                break;
            case "MSG":
            case "QUERY":
                var messageSeparator = arguments.IndexOf(' ');
                if (messageSeparator <= 0)
                {
                    throw new ArgumentException($"/{command.ToLowerInvariant()} requires a target and message.", nameof(input));
                }

                await SendChatMessageAsync(arguments[..messageSeparator], arguments[(messageSeparator + 1)..], cancellationToken).ConfigureAwait(false);
                break;
            case "ME":
                RequireArguments(command, arguments);
                await _client.SendMessageAsync(target, new CtcpMessage("ACTION", arguments).ToString(), cancellationToken).ConfigureAwait(false);
                await PublishAsync(target, ChatEventKind.Action, arguments, CurrentNickname, isOwnMessage: true).ConfigureAwait(false);
                break;
            case "NICK":
                RequireArguments(command, arguments);
                await _client.SendRawAsync($"NICK {arguments}", cancellationToken).ConfigureAwait(false);
                break;
            case "WHOIS":
                RequireArguments(command, arguments);
                await _client.SendRawAsync($"WHOIS {arguments}", cancellationToken).ConfigureAwait(false);
                break;
            case "AWAY":
                await _client.SendRawAsync(string.IsNullOrWhiteSpace(arguments) ? "AWAY" : $"AWAY :{arguments}", cancellationToken).ConfigureAwait(false);
                break;
            case "QUIT":
                await _client.DisconnectAsync(string.IsNullOrWhiteSpace(arguments) ? "NeoIceChat closing" : arguments, cancellationToken).ConfigureAwait(false);
                break;
            case "RAW":
            case "QUOTE":
                RequireArguments(command, arguments);
                await _client.SendRawAsync(arguments, cancellationToken).ConfigureAwait(false);
                break;
            default:
                await _client.SendRawAsync(input[1..], cancellationToken).ConfigureAwait(false);
                break;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _manualDisconnect = true;
        _reconnectCancellation?.Cancel();
        _reconnectCancellation?.Dispose();
        _client.MessageReceived -= ClientMessageReceived;
        _client.StateChanged -= ClientStateChanged;
        await _client.DisposeAsync().ConfigureAwait(false);
    }

    private async Task SendChatMessageAsync(string target, string message, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        EnsureTarget(target, IsChannel(target) ? ChatTargetKind.Channel : ChatTargetKind.Query);
        await _client.SendMessageAsync(target, message, cancellationToken).ConfigureAwait(false);
        await PublishAsync(target, ChatEventKind.Message, message, CurrentNickname, isOwnMessage: true).ConfigureAwait(false);
    }

    private async void ClientMessageReceived(object? sender, IrcMessageEventArgs eventArgs)
    {
        try
        {
            await HandleMessageAsync(eventArgs.Message).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            await PublishAsync(Profile.Name, ChatEventKind.Error, error.Message).ConfigureAwait(false);
        }
    }

    private void ClientStateChanged(object? sender, IrcConnectionStateChangedEventArgs eventArgs)
    {
        StateChanged?.Invoke(this, eventArgs);
        if (eventArgs.Current == IrcConnectionState.Registered)
        {
            _reconnectAttempt = 0;
        }

        if (eventArgs.Error is not null)
        {
            _ = PublishAsync(Profile.Name, ChatEventKind.Error, eventArgs.Error.Message);
        }

        if (eventArgs.Current == IrcConnectionState.Faulted && Profile.AutoReconnect && !_manualDisconnect && !_disposed)
        {
            _ = ReconnectAsync();
        }
    }

    private async Task HandleMessageAsync(IrcMessage message)
    {
        var nick = message.Nick;
        var trailing = message.Trailing ?? string.Empty;
        switch (message.Command)
        {
            case "001":
                await PublishAsync(Profile.Name, ChatEventKind.Status, trailing).ConfigureAwait(false);
                foreach (var command in Profile.AutoPerformCommands)
                {
                    await _client.SendRawAsync(command.TrimStart('/')).ConfigureAwait(false);
                }

                foreach (var channel in Profile.AutoJoinChannels)
                {
                    await _client.SendRawAsync($"JOIN {channel}").ConfigureAwait(false);
                }

                break;
            case "PRIVMSG" when message.Parameters.Count >= 2:
                var destination = message.Parameters[0];
                var target = IsChannel(destination) ? destination : nick ?? destination;
                EnsureTarget(target, IsChannel(destination) ? ChatTargetKind.Channel : ChatTargetKind.Query);
                if (CtcpMessage.TryParse(trailing, out var ctcp) && ctcp.Command == "ACTION")
                {
                    await PublishAsync(target, ChatEventKind.Action, ctcp.Payload ?? string.Empty, nick).ConfigureAwait(false);
                }
                else if (CtcpMessage.TryParse(trailing, out ctcp) && DccFileOffer.TryParse(ctcp, out var offer))
                {
                    DccFileOffered?.Invoke(this, new DccFileOfferEventArgs(nick ?? "unknown", offer));
                    await PublishAsync(target, ChatEventKind.Status, $"{nick} offered file {offer.FileName} ({offer.Size:N0} bytes).", nick).ConfigureAwait(false);
                }
                else
                {
                    await PublishAsync(target, ChatEventKind.Message, trailing, nick).ConfigureAwait(false);
                }

                break;
            case "NOTICE" when message.Parameters.Count >= 2:
                await PublishAsync(message.Parameters[0], ChatEventKind.Notice, trailing, nick).ConfigureAwait(false);
                break;
            case "JOIN":
                EnsureTarget(trailing, ChatTargetKind.Channel);
                AddNick(trailing, nick);
                await PublishAsync(trailing, ChatEventKind.Join, $"{nick} joined {trailing}", nick).ConfigureAwait(false);
                break;
            case "PART" when message.Parameters.Count > 0:
                RemoveNick(message.Parameters[0], nick);
                await PublishAsync(message.Parameters[0], ChatEventKind.Part, $"{nick} left {message.Parameters[0]}{FormatReason(trailing)}", nick).ConfigureAwait(false);
                break;
            case "QUIT":
                foreach (var channel in _channelNicks.Keys.ToArray())
                {
                    RemoveNick(channel, nick);
                }

                await PublishAsync(Profile.Name, ChatEventKind.Quit, $"{nick} quit{FormatReason(trailing)}", nick).ConfigureAwait(false);
                break;
            case "NICK":
                foreach (var channel in _channelNicks.Keys.ToArray())
                {
                    if (RemoveNick(channel, nick, notify: false))
                    {
                        AddNick(channel, trailing);
                    }
                }

                await PublishAsync(Profile.Name, ChatEventKind.NickChange, $"{nick} is now known as {trailing}", nick).ConfigureAwait(false);
                break;
            case "KICK" when message.Parameters.Count >= 2:
                RemoveNick(message.Parameters[0], message.Parameters[1]);
                await PublishAsync(message.Parameters[0], ChatEventKind.Kick, $"{message.Parameters[1]} was kicked by {nick}{FormatReason(trailing)}", nick).ConfigureAwait(false);
                break;
            case "TOPIC" when message.Parameters.Count > 0:
            case "332" when message.Parameters.Count > 1:
                var topicTarget = message.Command == "TOPIC" ? message.Parameters[0] : message.Parameters[1];
                await PublishAsync(topicTarget, ChatEventKind.Topic, trailing, nick).ConfigureAwait(false);
                break;
            case "ERROR":
                await PublishAsync(Profile.Name, ChatEventKind.Error, trailing).ConfigureAwait(false);
                break;
            case "353" when message.Parameters.Count >= 3:
                var namesChannel = message.Parameters[^2];
                EnsureTarget(namesChannel, ChatTargetKind.Channel);
                if (!_channelNicks.TryGetValue(namesChannel, out var names))
                {
                    names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    _channelNicks.Add(namesChannel, names);
                }

                foreach (var name in trailing.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    names.Add(name.TrimStart('~', '&', '@', '%', '+'));
                }

                NotifyNickList(namesChannel);
                break;
            default:
                if (message.IsNumeric)
                {
                    await PublishAsync(Profile.Name, ChatEventKind.Status, trailing.Length > 0 ? trailing : IrcParser.Serialize(message)).ConfigureAwait(false);
                }

                break;
        }
    }

    private ChatTarget EnsureTarget(string name, ChatTargetKind kind)
    {
        if (!_targets.TryGetValue(name, out var target))
        {
            target = new ChatTarget(name, kind);
            _targets.Add(name, target);
        }

        return target;
    }

    private void AddNick(string channel, string? nick)
    {
        if (string.IsNullOrWhiteSpace(channel) || string.IsNullOrWhiteSpace(nick))
        {
            return;
        }

        if (!_channelNicks.TryGetValue(channel, out var nicks))
        {
            nicks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _channelNicks.Add(channel, nicks);
        }

        if (nicks.Add(nick))
        {
            NotifyNickList(channel);
        }
    }

    private bool RemoveNick(string channel, string? nick, bool notify = true)
    {
        if (string.IsNullOrWhiteSpace(nick) || !_channelNicks.TryGetValue(channel, out var nicks) || !nicks.Remove(nick))
        {
            return false;
        }

        if (notify)
        {
            NotifyNickList(channel);
        }

        return true;
    }

    private void NotifyNickList(string channel)
    {
        var names = _channelNicks.TryGetValue(channel, out var nicks)
            ? nicks.OrderBy(static nick => nick, StringComparer.OrdinalIgnoreCase).ToArray()
            : [];
        NickListChanged?.Invoke(this, new NickListChangedEventArgs(channel, names));
    }

    private async Task ReconnectAsync()
    {
        _reconnectCancellation?.Cancel();
        _reconnectCancellation?.Dispose();
        _reconnectCancellation = new CancellationTokenSource();
        var cancellationToken = _reconnectCancellation.Token;
        var delaySeconds = Math.Min(60, Math.Pow(2, Math.Min(_reconnectAttempt++, 6)));
        try
        {
            await PublishAsync(Profile.Name, ChatEventKind.Status, $"Reconnecting in {delaySeconds:0} seconds…").ConfigureAwait(false);
            await Task.Delay(TimeSpan.FromSeconds(delaySeconds), cancellationToken).ConfigureAwait(false);
            await ConnectAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception error)
        {
            await PublishAsync(Profile.Name, ChatEventKind.Error, $"Reconnect failed: {error.Message}").ConfigureAwait(false);
            if (!_manualDisconnect && !_disposed)
            {
                _ = ReconnectAsync();
            }
        }
    }

    private async Task PublishAsync(
        string target,
        ChatEventKind kind,
        string text,
        string? nick = null,
        bool isOwnMessage = false)
    {
        var chatEvent = new ChatEvent(Id, DateTimeOffset.Now, target, kind, text, nick, IsOwnMessage: isOwnMessage);
        await _chatLog.WriteAsync(chatEvent).ConfigureAwait(false);
        ChatEventReceived?.Invoke(this, new ChatEventArgs(chatEvent));
    }

    private static bool IsChannel(string target) => target.Length > 0 && "#&+!".Contains(target[0], StringComparison.Ordinal);

    private static string FormatReason(string reason) => string.IsNullOrWhiteSpace(reason) ? string.Empty : $" ({reason})";

    private static void RequireArguments(string command, string arguments)
    {
        if (string.IsNullOrWhiteSpace(arguments))
        {
            throw new ArgumentException($"/{command.ToLowerInvariant()} requires arguments.", nameof(arguments));
        }
    }
}

public sealed class NickListChangedEventArgs(string channel, IReadOnlyList<string> nicks) : EventArgs
{
    public string Channel { get; } = channel;

    public IReadOnlyList<string> Nicks { get; } = nicks;
}

public sealed class DccFileOfferEventArgs(string nick, DccFileOffer offer) : EventArgs
{
    public string Nick { get; } = nick;

    public DccFileOffer Offer { get; } = offer;
}
