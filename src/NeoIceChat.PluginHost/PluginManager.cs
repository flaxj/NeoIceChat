using System.Reflection;
using System.Text.Json;
using NeoIceChat.Plugin.Abstractions;

namespace NeoIceChat.PluginHost;

public enum PluginStatus
{
    Discovered,
    Running,
    Failed,
    Unloaded,
    RestartRequired,
}

public sealed class PluginHandle
{
    internal PluginHandle(PluginManifest manifest, string directory)
    {
        Manifest = manifest;
        Directory = directory;
    }

    public PluginManifest Manifest { get; }

    public string Directory { get; }

    public PluginStatus Status { get; internal set; } = PluginStatus.Discovered;

    public string? Error { get; internal set; }

    internal PluginLoadContext? LoadContext { get; set; }

    internal INeoIceChatPlugin? Instance { get; set; }

    internal IPluginContext? Context { get; set; }
}

public sealed class PluginManager(
    string pluginRoot,
    Version hostVersion,
    Func<PluginManifest, IPluginContext> contextFactory)
{
    public static Version SupportedApiVersion { get; } = new(1, 0);

    private readonly List<PluginHandle> _plugins = [];

    public IReadOnlyList<PluginHandle> Plugins => _plugins;

    public async Task DiscoverAsync(CancellationToken cancellationToken = default)
    {
        _plugins.Clear();
        if (!System.IO.Directory.Exists(pluginRoot))
        {
            return;
        }

        foreach (var manifestPath in System.IO.Directory.EnumerateFiles(pluginRoot, "plugin.json", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await using var stream = File.OpenRead(manifestPath);
                var manifest = await JsonSerializer.DeserializeAsync<PluginManifest>(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
                if (manifest is null || PluginManifestValidator.Validate(manifest).Count > 0)
                {
                    continue;
                }

                if (_plugins.Any(plugin => plugin.Manifest.Id.Equals(manifest.Id, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                _plugins.Add(new PluginHandle(manifest, Path.GetDirectoryName(manifestPath)!));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
            {
                // Invalid manifests are ignored during discovery and surfaced by package installation.
            }
        }
    }

    public async Task LoadAsync(PluginHandle handle, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(handle);
        if (handle.Status == PluginStatus.Running)
        {
            return;
        }

        try
        {
            ValidateCompatibility(handle.Manifest);
            var entryPath = Path.GetFullPath(Path.Combine(handle.Directory, handle.Manifest.EntryAssembly));
            var directoryRoot = Path.GetFullPath(handle.Directory) + Path.DirectorySeparatorChar;
            if (!entryPath.StartsWith(directoryRoot, StringComparison.OrdinalIgnoreCase) || !File.Exists(entryPath))
            {
                throw new InvalidDataException("Plugin entry assembly is missing or unsafe.");
            }

            var loadContext = new PluginLoadContext(entryPath);
            var assembly = loadContext.LoadFromAssemblyPath(entryPath);
            var type = assembly.GetType(handle.Manifest.EntryType, throwOnError: true, ignoreCase: false)
                ?? throw new TypeLoadException(handle.Manifest.EntryType);
            if (!typeof(INeoIceChatPlugin).IsAssignableFrom(type) || type.IsAbstract)
            {
                throw new InvalidDataException("Plugin entry type does not implement INeoIceChatPlugin.");
            }

            var instance = (INeoIceChatPlugin?)Activator.CreateInstance(type)
                ?? throw new InvalidOperationException("Plugin entry type could not be constructed.");
            var context = contextFactory(handle.Manifest);
            handle.LoadContext = loadContext;
            handle.Instance = instance;
            handle.Context = context;
            await instance.InitializeAsync(context, cancellationToken).ConfigureAwait(false);
            handle.Status = PluginStatus.Running;
            handle.Error = null;
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            handle.Status = PluginStatus.Failed;
            handle.Error = error.ToString();
        }
    }

    public async Task UnloadAsync(PluginHandle handle, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(handle);
        if (handle.Instance is null || handle.LoadContext is null)
        {
            handle.Status = PluginStatus.Unloaded;
            return;
        }

        try
        {
            await handle.Instance.StopAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            handle.Error = error.ToString();
        }

        if (handle.Context is IAsyncDisposable asyncDisposable)
        {
            await asyncDisposable.DisposeAsync().ConfigureAwait(false);
        }
        else if (handle.Context is IDisposable disposable)
        {
            disposable.Dispose();
        }

        var weakReference = new WeakReference(handle.LoadContext, trackResurrection: false);
        handle.Instance = null;
        handle.Context = null;
        handle.LoadContext.Unload();
        handle.LoadContext = null;

        for (var attempt = 0; weakReference.IsAlive && attempt < 3; attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        handle.Status = weakReference.IsAlive ? PluginStatus.RestartRequired : PluginStatus.Unloaded;
    }

    private void ValidateCompatibility(PluginManifest manifest)
    {
        var apiVersion = Version.Parse(manifest.ApiVersion);
        if (apiVersion.Major != SupportedApiVersion.Major)
        {
            throw new InvalidDataException($"Plugin API {apiVersion} is incompatible with host API {SupportedApiVersion}.");
        }

        if (Version.Parse(manifest.MinimumHostVersion.Split('-', 2)[0]) > hostVersion)
        {
            throw new InvalidDataException($"Plugin requires NeoIceChat {manifest.MinimumHostVersion} or newer.");
        }
    }
}
