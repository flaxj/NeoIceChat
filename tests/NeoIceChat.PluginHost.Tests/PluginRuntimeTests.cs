using NeoIceChat.Plugin.Abstractions;
using NeoIceChat.PluginHost;

namespace NeoIceChat.PluginHost.Tests;

public sealed class PluginRuntimeTests
{
    [Fact]
    public async Task EventBus_OrdersMiddlewareAndAllowsRewrite()
    {
        var bus = new PluginEventBus();
        bus.RegisterMiddleware(new RewriteMiddleware(" one"), order: 20);
        bus.RegisterMiddleware(new RewriteMiddleware(" zero"), order: 10);

        var result = await bus.ProcessAsync(new PluginMessageContext(Guid.NewGuid(), PluginMessageDirection.Outgoing, "#neo", "start"));

        Assert.True(result.Continue);
        Assert.Equal("start zero one", result.Message);
    }

    [Fact]
    public async Task CommandRegistration_IsRemovedWhenDisposed()
    {
        var registry = new PluginCommandRegistry();
        var invoked = false;
        var registration = registry.Register("test", "test command", (_, _) =>
        {
            invoked = true;
            return ValueTask.CompletedTask;
        });

        Assert.True(await registry.TryExecuteAsync("test", new PluginCommandContext(Guid.Empty, "server", string.Empty)));
        Assert.True(invoked);
        registration.Dispose();
        Assert.False(await registry.TryExecuteAsync("test", new PluginCommandContext(Guid.Empty, "server", string.Empty)));
    }

    [Fact]
    public void ManifestValidator_RejectsUnsafePathsAndInvalidApi()
    {
        var manifest = new PluginManifest
        {
            Id = "Bad ID",
            Name = "Bad",
            Version = "not-version",
            ApiVersion = "nope",
            EntryAssembly = "../escape.dll",
            EntryType = string.Empty,
        };

        var errors = PluginManifestValidator.Validate(manifest);

        Assert.True(errors.Count >= 4);
    }

    private sealed class RewriteMiddleware(string suffix) : IPluginMessageMiddleware
    {
        public ValueTask<PluginMessageResult> ProcessAsync(PluginMessageContext context, CancellationToken cancellationToken) =>
            ValueTask.FromResult(PluginMessageResult.Pass(context.Message + suffix));
    }
}

