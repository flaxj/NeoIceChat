using NeoIceChat.PluginHost;

namespace NeoIceChat;

internal sealed class PluginManagerDialog : Form
{
    private readonly PluginManager _manager;
    private readonly PluginPackageInstaller _installer;
    private readonly ListView _plugins = new()
    {
        Dock = DockStyle.Fill,
        FullRowSelect = true,
        MultiSelect = false,
        View = View.Details,
    };

    public PluginManagerDialog(PluginManager manager, PluginPackageInstaller installer)
    {
        _manager = manager;
        _installer = installer;
        Text = "NeoIceChat Plugins — trusted code";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(720, 420);
        AutoScaleMode = AutoScaleMode.Dpi;

        _plugins.Columns.Add("Plugin", 220);
        _plugins.Columns.Add("Version", 90);
        _plugins.Columns.Add("Status", 120);
        _plugins.Columns.Add("Author", 180);

        var warning = new Label
        {
            Dock = DockStyle.Top,
            Height = 48,
            Padding = new Padding(10),
            Text = "Plugins run as trusted in-process code with your user permissions. Install only packages you trust.",
            ForeColor = Color.DarkOrange,
        };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, Padding = new Padding(8) };
        var install = new Button { Text = "Install package…", AutoSize = true };
        var load = new Button { Text = "Enable", AutoSize = true };
        var unload = new Button { Text = "Disable", AutoSize = true };
        var details = new Button { Text = "Details", AutoSize = true };
        buttons.Controls.AddRange([install, load, unload, details]);
        Controls.Add(_plugins);
        Controls.Add(warning);
        Controls.Add(buttons);

        install.Click += InstallClicked;
        load.Click += LoadClicked;
        unload.Click += UnloadClicked;
        details.Click += DetailsClicked;
        RefreshList();
    }

    private PluginHandle? Selected => _plugins.SelectedItems.Count == 0 ? null : _plugins.SelectedItems[0].Tag as PluginHandle;

    private async void InstallClicked(object? sender, EventArgs eventArgs)
    {
        using var picker = new OpenFileDialog
        {
            Filter = "NeoIceChat plugin (*.neoplugin)|*.neoplugin",
            CheckFileExists = true,
            Title = "Install trusted plugin package",
        };
        if (picker.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        if (MessageBox.Show(
            this,
            "This plugin will run with your user permissions. Continue?",
            "Trust plugin",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning) != DialogResult.Yes)
        {
            return;
        }

        try
        {
            var result = await _installer.InstallAsync(picker.FileName);
            await _manager.DiscoverAsync();
            RefreshList();
            MessageBox.Show(this, $"Installed {result.Manifest.Name}.\nSHA-256: {result.PackageSha256}", "Plugin installed");
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, "Plugin installation failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void LoadClicked(object? sender, EventArgs eventArgs)
    {
        if (Selected is not { } plugin)
        {
            return;
        }

        await _manager.LoadAsync(plugin);
        RefreshList();
    }

    private async void UnloadClicked(object? sender, EventArgs eventArgs)
    {
        if (Selected is not { } plugin)
        {
            return;
        }

        await _manager.UnloadAsync(plugin);
        RefreshList();
    }

    private void DetailsClicked(object? sender, EventArgs eventArgs)
    {
        if (Selected is not { } plugin)
        {
            return;
        }

        var features = plugin.Manifest.RequestedFeatures.Count == 0
            ? "None declared"
            : string.Join(", ", plugin.Manifest.RequestedFeatures);
        MessageBox.Show(
            this,
            $"{plugin.Manifest.Name} {plugin.Manifest.Version}\nID: {plugin.Manifest.Id}\nAPI: {plugin.Manifest.ApiVersion}\nFeatures: {features}\n\n{plugin.Error}",
            "Plugin details",
            MessageBoxButtons.OK,
            plugin.Status == PluginStatus.Failed ? MessageBoxIcon.Error : MessageBoxIcon.Information);
    }

    private void RefreshList()
    {
        _plugins.BeginUpdate();
        _plugins.Items.Clear();
        foreach (var plugin in _manager.Plugins.OrderBy(static plugin => plugin.Manifest.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var item = new ListViewItem(plugin.Manifest.Name) { Tag = plugin };
            item.SubItems.Add(plugin.Manifest.Version);
            item.SubItems.Add(plugin.Status.ToString());
            item.SubItems.Add(string.Join(", ", plugin.Manifest.Authors));
            _plugins.Items.Add(item);
        }

        _plugins.EndUpdate();
    }
}

