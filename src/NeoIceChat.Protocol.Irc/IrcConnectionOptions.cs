namespace NeoIceChat.Protocol.Irc;

public sealed record IrcConnectionOptions
{
    public required string Host { get; init; }

    public int Port { get; init; } = 6697;

    public bool UseTls { get; init; } = true;

    public required string Nickname { get; init; }

    public string Username { get; init; } = "neoicechat";

    public string RealName { get; init; } = "NeoIceChat user";

    public string? ServerPassword { get; init; }

    public string? SaslUsername { get; init; }

    public string? SaslPassword { get; init; }

    public TimeSpan SendInterval { get; init; } = TimeSpan.FromMilliseconds(350);

    public IReadOnlyList<string> RequestedCapabilities { get; init; } =
    [
        "account-notify",
        "away-notify",
        "batch",
        "cap-notify",
        "echo-message",
        "extended-join",
        "message-tags",
        "multi-prefix",
        "server-time",
    ];

    internal void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Host);
        ArgumentException.ThrowIfNullOrWhiteSpace(Nickname);
        ArgumentOutOfRangeException.ThrowIfLessThan(Port, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Port, 65535);
        if (SendInterval < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(SendInterval));
        }
    }
}

