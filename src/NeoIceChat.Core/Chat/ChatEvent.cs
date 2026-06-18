namespace NeoIceChat.Core.Chat;

public enum ChatEventKind
{
    Status,
    Message,
    Action,
    Notice,
    Join,
    Part,
    Quit,
    NickChange,
    Kick,
    Topic,
    Error,
    Raw,
}

public sealed record ChatEvent(
    Guid SessionId,
    DateTimeOffset Timestamp,
    string Target,
    ChatEventKind Kind,
    string Text,
    string? Nick = null,
    string? Host = null,
    bool IsOwnMessage = false);

public sealed class ChatEventArgs(ChatEvent chatEvent) : EventArgs
{
    public ChatEvent ChatEvent { get; } = chatEvent;
}

