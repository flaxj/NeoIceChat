namespace NeoIceChat.Plugin.Abstractions;

public sealed record PluginConnectedEvent(Guid SessionId, string Network, string Nickname);

public sealed record PluginDisconnectedEvent(Guid SessionId, string Network, string? Reason);

public sealed record PluginChatMessageEvent(
    Guid SessionId,
    string Target,
    string Nick,
    string Message,
    bool IsAction,
    bool IsOwnMessage);

public sealed record PluginRawMessageEvent(Guid SessionId, string RawLine);

