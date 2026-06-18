# NeoIceChat plugin SDK

Plugins implement `INeoIceChatPlugin` from `NeoIceChat.Plugin.Abstractions`:

```csharp
public sealed class MyPlugin : INeoIceChatPlugin
{
    public Task InitializeAsync(IPluginContext context, CancellationToken cancellationToken)
    {
        context.Commands.Register("hello", "Say hello", async (command, token) =>
            await context.Irc.SendMessageAsync(command.SessionId, command.Target, "Hello!", token));
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
```

The context provides typed events, ordered message middleware, command registration, IRC sending, namespaced settings, logging, UI dispatch, and optional WinForms contributions. Registrations made through the context are removed automatically during unload.

## Package format

A `.neoplugin` file is a ZIP archive containing `plugin.json`, the entry assembly, dependencies, and assets. Packaged payload files must be listed with SHA-256 hashes. Required manifest fields are:

- schema version, stable lowercase ID, display name, and semantic version;
- plugin API version and minimum NeoIceChat host version;
- entry assembly and fully-qualified entry type;
- authors, requested host features, and payload hashes.

Use `scripts/Pack-Plugin.ps1` to build and hash a plugin package. The manager validates size limits, path traversal, duplicate identities, API compatibility, exact payload membership, and hashes before installing atomically.

## Trust and licensing

Plugins are trusted code with the user's permissions. Requested features organize host-service exposure but cannot form a security sandbox for in-process .NET assemblies. Bundled plugins are GPL-2.0-or-later. External plugin authors are responsible for ensuring their distribution is compatible with NeoIceChat's GPL license; the runtime does not enforce license metadata.

