using System.Collections.Concurrent;
using System.Text.Json;
using NeoIceChat.Plugin.Abstractions;

namespace NeoIceChat.PluginHost;

public sealed class PluginEventBus : IPluginEventBus
{
    private readonly object _gate = new();
    private readonly Dictionary<Type, List<Delegate>> _handlers = [];
    private readonly List<MiddlewareRegistration> _middleware = [];

    public IDisposable Subscribe<TEvent>(Func<TEvent, CancellationToken, ValueTask> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        lock (_gate)
        {
            if (!_handlers.TryGetValue(typeof(TEvent), out var handlers))
            {
                handlers = [];
                _handlers.Add(typeof(TEvent), handlers);
            }

            handlers.Add(handler);
        }

        return new Registration(() =>
        {
            lock (_gate)
            {
                if (_handlers.TryGetValue(typeof(TEvent), out var handlers))
                {
                    handlers.Remove(handler);
                }
            }
        });
    }

    public IDisposable RegisterMiddleware(IPluginMessageMiddleware middleware, int order = 0)
    {
        ArgumentNullException.ThrowIfNull(middleware);
        var registration = new MiddlewareRegistration(middleware, order);
        lock (_gate)
        {
            _middleware.Add(registration);
            _middleware.Sort(static (left, right) => left.Order.CompareTo(right.Order));
        }

        return new Registration(() =>
        {
            lock (_gate)
            {
                _middleware.Remove(registration);
            }
        });
    }

    public async ValueTask PublishAsync<TEvent>(TEvent pluginEvent, CancellationToken cancellationToken = default)
    {
        Delegate[] handlers;
        lock (_gate)
        {
            handlers = _handlers.TryGetValue(typeof(TEvent), out var registered) ? [.. registered] : [];
        }

        foreach (var handler in handlers.Cast<Func<TEvent, CancellationToken, ValueTask>>())
        {
            try
            {
                await handler(pluginEvent, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                // One plugin event handler must not prevent remaining observers.
            }
        }
    }

    public async ValueTask<PluginMessageResult> ProcessAsync(
        PluginMessageContext context,
        CancellationToken cancellationToken = default)
    {
        MiddlewareRegistration[] middleware;
        lock (_gate)
        {
            middleware = [.. _middleware];
        }

        var current = PluginMessageResult.Pass(context.Message);
        foreach (var registration in middleware)
        {
            try
            {
                current = await registration.Middleware.ProcessAsync(
                    context with { Message = current.Message },
                    cancellationToken).ConfigureAwait(false);
                if (!current.Continue)
                {
                    break;
                }
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                // Middleware failures are contained; the unmodified message continues.
            }
        }

        return current;
    }

    private sealed record MiddlewareRegistration(IPluginMessageMiddleware Middleware, int Order);
}

public sealed class PluginCommandRegistry : IPluginCommandRegistry
{
    private readonly ConcurrentDictionary<string, CommandRegistration> _commands = new(StringComparer.OrdinalIgnoreCase);

    public IDisposable Register(
        string command,
        string description,
        Func<PluginCommandContext, CancellationToken, ValueTask> handler)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(command);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentNullException.ThrowIfNull(handler);
        var normalized = command.Trim().TrimStart('/');
        var registration = new CommandRegistration(description, handler);
        if (!_commands.TryAdd(normalized, registration))
        {
            throw new InvalidOperationException($"Plugin command '/{normalized}' is already registered.");
        }

        return new Registration(() => _commands.TryRemove(new KeyValuePair<string, CommandRegistration>(normalized, registration)));
    }

    public async ValueTask<bool> TryExecuteAsync(
        string command,
        PluginCommandContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(command);
        if (!_commands.TryGetValue(command.TrimStart('/'), out var registration))
        {
            return false;
        }

        await registration.Handler(context, cancellationToken).ConfigureAwait(false);
        return true;
    }

    public IReadOnlyDictionary<string, string> GetCommands() =>
        _commands.ToDictionary(static pair => pair.Key, static pair => pair.Value.Description, StringComparer.OrdinalIgnoreCase);

    private sealed record CommandRegistration(
        string Description,
        Func<PluginCommandContext, CancellationToken, ValueTask> Handler);
}

public sealed class PluginContext : IPluginContext, IDisposable
{
    private readonly List<IDisposable> _registrations = [];
    private readonly IReadOnlyDictionary<Type, object> _services;

    public PluginContext(
        string pluginId,
        PluginEventBus eventBus,
        PluginCommandRegistry commandRegistry,
        IIrcGateway irc,
        IPluginSettingsStore settings,
        IPluginLogger logger,
        IUiDispatcher uiDispatcher,
        IReadOnlyDictionary<Type, object>? services = null)
    {
        PluginId = pluginId;
        Events = new TrackedEventBus(eventBus, Track);
        Commands = new TrackedCommandRegistry(commandRegistry, Track);
        Irc = irc;
        Settings = settings;
        Logger = logger;
        UiDispatcher = uiDispatcher;
        _services = services ?? new Dictionary<Type, object>();
    }

    public string PluginId { get; }

    public IPluginEventBus Events { get; }

    public IPluginCommandRegistry Commands { get; }

    public IIrcGateway Irc { get; }

    public IPluginSettingsStore Settings { get; }

    public IPluginLogger Logger { get; }

    public IUiDispatcher UiDispatcher { get; }

    public T? GetService<T>() where T : class => _services.TryGetValue(typeof(T), out var service) ? (T)service : null;

    public void Dispose()
    {
        for (var index = _registrations.Count - 1; index >= 0; index--)
        {
            _registrations[index].Dispose();
        }

        _registrations.Clear();
    }

    private IDisposable Track(IDisposable registration)
    {
        _registrations.Add(registration);
        return registration;
    }

    private sealed class TrackedEventBus(PluginEventBus inner, Func<IDisposable, IDisposable> track) : IPluginEventBus
    {
        public IDisposable Subscribe<TEvent>(Func<TEvent, CancellationToken, ValueTask> handler) => track(inner.Subscribe(handler));

        public IDisposable RegisterMiddleware(IPluginMessageMiddleware middleware, int order = 0) =>
            track(inner.RegisterMiddleware(middleware, order));
    }

    private sealed class TrackedCommandRegistry(PluginCommandRegistry inner, Func<IDisposable, IDisposable> track) : IPluginCommandRegistry
    {
        public IDisposable Register(
            string command,
            string description,
            Func<PluginCommandContext, CancellationToken, ValueTask> handler) =>
            track(inner.Register(command, description, handler));
    }
}

public sealed class JsonPluginSettingsStore(string pluginId, string settingsDirectory) : IPluginSettingsStore
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _path = Path.Combine(settingsDirectory, Sanitize(pluginId) + ".json");

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var values = await LoadAsync(cancellationToken).ConfigureAwait(false);
            return values.TryGetValue(key, out var value) ? value.Deserialize<T>() : default;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SetAsync<T>(string key, T value, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var values = await LoadAsync(cancellationToken).ConfigureAwait(false);
            values[key] = JsonSerializer.SerializeToElement(value);
            await SaveAsync(values, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var values = await LoadAsync(cancellationToken).ConfigureAwait(false);
            if (values.Remove(key))
            {
                await SaveAsync(values, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<Dictionary<string, JsonElement>> LoadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_path))
        {
            return new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        }

        await using var stream = File.OpenRead(_path);
        return await JsonSerializer.DeserializeAsync<Dictionary<string, JsonElement>>(stream, cancellationToken: cancellationToken).ConfigureAwait(false)
            ?? new Dictionary<string, JsonElement>(StringComparer.Ordinal);
    }

    private async Task SaveAsync(Dictionary<string, JsonElement> values, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(settingsDirectory);
        var temporary = _path + ".tmp";
        await File.WriteAllTextAsync(
            temporary,
            JsonSerializer.Serialize(values, new JsonSerializerOptions { WriteIndented = true }),
            cancellationToken).ConfigureAwait(false);
        File.Move(temporary, _path, overwrite: true);
    }

    private static string Sanitize(string value) =>
        string.Concat(value.Select(static character => char.IsAsciiLetterOrDigit(character) || character is '.' or '-' ? character : '_'));
}

public sealed class DelegateIrcGateway(
    Func<Guid, string, CancellationToken, ValueTask> sendRaw,
    Func<Guid, string, string, CancellationToken, ValueTask> sendMessage) : IIrcGateway
{
    public ValueTask SendRawAsync(Guid sessionId, string command, CancellationToken cancellationToken = default) =>
        sendRaw(sessionId, command, cancellationToken);

    public ValueTask SendMessageAsync(Guid sessionId, string target, string message, CancellationToken cancellationToken = default) =>
        sendMessage(sessionId, target, message, cancellationToken);
}

public sealed class DelegatePluginLogger(Action<PluginLogLevel, string, Exception?> write) : IPluginLogger
{
    public void Log(PluginLogLevel level, string message, Exception? error = null) => write(level, message, error);
}

public sealed class SynchronizationContextUiDispatcher(SynchronizationContext context) : IUiDispatcher
{
    public bool CheckAccess() => SynchronizationContext.Current == context;

    public async ValueTask InvokeAsync(Action action, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (CheckAccess())
        {
            action();
            return;
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        context.Post(
            state =>
            {
                var (callback, source, token) = ((Action, TaskCompletionSource, CancellationToken))state!;
                if (token.IsCancellationRequested)
                {
                    source.TrySetCanceled(token);
                    return;
                }

                try
                {
                    callback();
                    source.TrySetResult();
                }
                catch (Exception error)
                {
                    source.TrySetException(error);
                }
            },
            (action, completion, cancellationToken));
        await completion.Task.ConfigureAwait(false);
    }
}

internal sealed class Registration(Action dispose) : IDisposable
{
    private Action? _dispose = dispose;

    public void Dispose() => Interlocked.Exchange(ref _dispose, null)?.Invoke();
}
