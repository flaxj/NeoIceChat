namespace NeoIceChat.Core.Settings;

public enum ThemeMode
{
    System,
    Light,
    Dark,
}

public sealed record AppSettings
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    public ThemeMode Theme { get; init; } = ThemeMode.System;

    public bool CheckForUpdates { get; init; } = true;

    public bool MinimizeToTray { get; init; } = true;

    public bool ShowJoinPartMessages { get; init; } = true;

    public bool EnableIdentServer { get; init; }

    public int IdentPort { get; init; } = 113;

    public string IdentUsername { get; init; } = "neoicechat";

    public string TimestampFormat { get; init; } = "HH:mm:ss";

    public IReadOnlyList<ServerProfile> Servers { get; init; } = [];

    public IReadOnlyDictionary<string, string> Aliases { get; init; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<string> IgnoreMasks { get; init; } = [];

    public IReadOnlyList<string> HighlightTerms { get; init; } = [];
}
