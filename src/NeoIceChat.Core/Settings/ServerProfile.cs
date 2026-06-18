namespace NeoIceChat.Core.Settings;

public sealed record ServerProfile
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public required string Name { get; init; }

    public required string Host { get; init; }

    public int Port { get; init; } = 6697;

    public bool UseTls { get; init; } = true;

    public required string Nickname { get; init; }

    public string Username { get; init; } = "neoicechat";

    public string RealName { get; init; } = "NeoIceChat user";

    public string? SaslUsername { get; init; }

    public bool AutoReconnect { get; init; } = true;

    public IReadOnlyList<string> AutoJoinChannels { get; init; } = [];

    public IReadOnlyList<string> AutoPerformCommands { get; init; } = [];
}

public sealed record ConnectionCredentials(string? ServerPassword, string? SaslPassword);

