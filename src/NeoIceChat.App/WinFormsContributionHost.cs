using NeoIceChat.Plugin.WinForms;

namespace NeoIceChat;

internal sealed class WinFormsContributionHost(ToolStripMenuItem pluginsMenu) : IWinFormsPluginHost, IDisposable
{
    private readonly List<ToolStripItem> _menuItems = [];

    public IDisposable RegisterMenuItem(MenuContribution contribution)
    {
        ArgumentNullException.ThrowIfNull(contribution);
        var item = new ToolStripMenuItem(contribution.Text) { Name = contribution.Id, Tag = contribution };
        item.Click += async (_, _) =>
        {
            try
            {
                await contribution.ExecuteAsync(CancellationToken.None);
            }
            catch (Exception error)
            {
                MessageBox.Show(error.Message, "Plugin error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };
        pluginsMenu.DropDownItems.Add(item);
        _menuItems.Add(item);
        return new UiRegistration(() =>
        {
            pluginsMenu.DropDownItems.Remove(item);
            _menuItems.Remove(item);
            item.Dispose();
        });
    }

    public IDisposable RegisterSettingsPage(SettingsPageContribution contribution) =>
        new UiRegistration(() => { });

    public IDisposable RegisterPanel(PanelContribution contribution) =>
        new UiRegistration(() => { });

    public void Dispose()
    {
        foreach (var item in _menuItems.ToArray())
        {
            pluginsMenu.DropDownItems.Remove(item);
            item.Dispose();
        }

        _menuItems.Clear();
    }

    private sealed class UiRegistration(Action unregister) : IDisposable
    {
        private Action? _unregister = unregister;

        public void Dispose() => Interlocked.Exchange(ref _unregister, null)?.Invoke();
    }
}

