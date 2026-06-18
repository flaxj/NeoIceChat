using Microsoft.Extensions.DependencyInjection;
using NeoIceChat.Core.Sessions;
using NeoIceChat.Core.Settings;
using NeoIceChat.Infrastructure;
using NeoIceChat.Infrastructure.Logging;
using NeoIceChat.Infrastructure.Persistence;
using NeoIceChat.Infrastructure.Updates;
using NeoIceChat.Infrastructure.Transfers;
using NeoIceChat.Infrastructure.Networking;

namespace NeoIceChat;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        var paths = AppPaths.FromCommandLine(args);
        paths.EnsureCreated();

        var services = new ServiceCollection();
        services.AddSingleton<IAppLogger, DebugAppLogger>();
        services.AddSingleton(paths);
        services.AddSingleton<ISettingsRepository, JsonSettingsRepository>();
        services.AddSingleton<ICredentialStore, ProtectedCredentialStore>();
        services.AddSingleton<IChatLog, FileChatLog>();
        services.AddSingleton<SessionManager>();
        services.AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(10) });
        services.AddSingleton<GitHubReleaseUpdateService>();
        services.AddSingleton<DccFileTransferService>();
        services.AddSingleton<IdentServerService>();
        services.AddSingleton<MainForm>();

        using var provider = services.BuildServiceProvider(validateScopes: true);
        Application.Run(provider.GetRequiredService<MainForm>());
    }
}
