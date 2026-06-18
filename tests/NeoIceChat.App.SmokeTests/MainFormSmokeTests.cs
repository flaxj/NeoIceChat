using NeoIceChat.Core.Sessions;
using NeoIceChat.Infrastructure;
using NeoIceChat.Infrastructure.Logging;
using NeoIceChat.Infrastructure.Persistence;
using NeoIceChat.Infrastructure.Updates;
using NeoIceChat.Infrastructure.Transfers;
using NeoIceChat.Infrastructure.Networking;

namespace NeoIceChat.App.SmokeTests;

public sealed class MainFormSmokeTests
{
    [Fact(Timeout = 10_000)]
    public async Task MainForm_CreatesOnStaThreadWithExpectedAccessibleShell()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            var directory = Path.Combine(Path.GetTempPath(), "NeoIceChat.UiTests", Guid.NewGuid().ToString("N"));
            try
            {
                var paths = new AppPaths(directory, portable: true);
                paths.EnsureCreated();
                var credentials = new ProtectedCredentialStore(paths);
                var sessions = new SessionManager(credentials, new FileChatLog(paths));
                using var http = new HttpClient(new NoNetworkHandler());
                using var form = new MainForm(
                    sessions,
                    new JsonSettingsRepository(paths),
                    credentials,
                    paths,
                    new GitHubReleaseUpdateService(http),
                    new DccFileTransferService(),
                    new IdentServerService(),
                    new DebugAppLogger());

                form.CreateControl();
                Assert.Equal("NeoIceChat 0.1", form.Text);
                Assert.True(form.MinimumSize.Width >= 900);
                Assert.NotNull(form.MainMenuStrip);
                completion.TrySetResult();
            }
            catch (Exception error)
            {
                completion.TrySetException(error);
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, recursive: true);
                }
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        await completion.Task;
    }

    private sealed class NoNetworkHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
    }
}
