namespace NeoIceChat.Core.Chat;

public enum ChatTargetKind
{
    Server,
    Channel,
    Query,
}

public sealed record ChatTarget(string Name, ChatTargetKind Kind)
{
    public int UnreadCount { get; set; }

    public bool HasHighlight { get; set; }
}

