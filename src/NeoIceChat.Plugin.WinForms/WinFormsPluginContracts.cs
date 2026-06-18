using NeoIceChat.Plugin.Abstractions;

namespace NeoIceChat.Plugin.WinForms;

public interface IWinFormsPluginHost
{
    IDisposable RegisterMenuItem(MenuContribution contribution);

    IDisposable RegisterSettingsPage(SettingsPageContribution contribution);

    IDisposable RegisterPanel(PanelContribution contribution);
}

public sealed record MenuContribution(
    string Id,
    string Text,
    Func<CancellationToken, ValueTask> ExecuteAsync,
    string Parent = "Plugins",
    int Order = 0);

public sealed record SettingsPageContribution(string Id, string Title, Func<Control> CreateControl, int Order = 0);

public sealed record PanelContribution(string Id, string Title, Func<Control> CreateControl, DockStyle PreferredDock = DockStyle.Right);

