namespace NeoIceChat.Plugin.Abstractions;

public interface INeoIceChatPlugin
{
    Task InitializeAsync(IPluginContext context, CancellationToken cancellationToken);

    Task StopAsync(CancellationToken cancellationToken);
}

public interface IPluginContext
{
    string PluginId { get; }

    IPluginEventBus Events { get; }

    IPluginCommandRegistry Commands { get; }

    IIrcGateway Irc { get; }

    IPluginSettingsStore Settings { get; }

    IPluginLogger Logger { get; }

    IUiDispatcher UiDispatcher { get; }

    T? GetService<T>() where T : class;
}

public interface IPluginEventBus
{
    IDisposable Subscribe<TEvent>(Func<TEvent, CancellationToken, ValueTask> handler);

    IDisposable RegisterMiddleware(IPluginMessageMiddleware middleware, int order = 0);
}

public interface IPluginMessageMiddleware
{
    ValueTask<PluginMessageResult> ProcessAsync(PluginMessageContext context, CancellationToken cancellationToken);
}

public sealed record PluginMessageContext(
    Guid SessionId,
    PluginMessageDirection Direction,
    string Target,
    string Message,
    string? Nick = null);

public sealed record PluginMessageResult(bool Continue, string Message)
{
    public static PluginMessageResult Pass(string message) => new(true, message);

    public static PluginMessageResult Suppress(string message) => new(false, message);
}

public enum PluginMessageDirection
{
    Incoming,
    Outgoing,
}

public interface IPluginCommandRegistry
{
    IDisposable Register(
        string command,
        string description,
        Func<PluginCommandContext, CancellationToken, ValueTask> handler);
}

public sealed record PluginCommandContext(Guid SessionId, string Target, string Arguments);

public interface IIrcGateway
{
    ValueTask SendRawAsync(Guid sessionId, string command, CancellationToken cancellationToken = default);

    ValueTask SendMessageAsync(Guid sessionId, string target, string message, CancellationToken cancellationToken = default);
}

public interface IPluginSettingsStore
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);

    Task SetAsync<T>(string key, T value, CancellationToken cancellationToken = default);

    Task RemoveAsync(string key, CancellationToken cancellationToken = default);
}

public interface IPluginLogger
{
    void Log(PluginLogLevel level, string message, Exception? error = null);
}

public enum PluginLogLevel
{
    Trace,
    Information,
    Warning,
    Error,
}

public interface IUiDispatcher
{
    bool CheckAccess();

    ValueTask InvokeAsync(Action action, CancellationToken cancellationToken = default);
}

public static class PluginFeatures
{
    public const string IrcEvents = "irc.events";
    public const string IrcSend = "irc.send";
    public const string Commands = "commands";
    public const string Settings = "settings";
    public const string UiMenu = "ui.menu";
    public const string UiPanel = "ui.panel";
    public const string UiSettings = "ui.settings";
}

