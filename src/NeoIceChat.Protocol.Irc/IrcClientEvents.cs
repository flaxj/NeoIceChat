namespace NeoIceChat.Protocol.Irc;

public enum IrcConnectionState
{
    Disconnected,
    Connecting,
    Negotiating,
    Registered,
    Disconnecting,
    Faulted,
}

public sealed class IrcMessageEventArgs(IrcMessage message, string rawLine) : EventArgs
{
    public IrcMessage Message { get; } = message;

    public string RawLine { get; } = rawLine;
}

public sealed class IrcRawLineEventArgs(string line) : EventArgs
{
    public string Line { get; } = line;
}

public sealed class IrcConnectionStateChangedEventArgs(
    IrcConnectionState previous,
    IrcConnectionState current,
    Exception? error = null) : EventArgs
{
    public IrcConnectionState Previous { get; } = previous;

    public IrcConnectionState Current { get; } = current;

    public Exception? Error { get; } = error;
}

