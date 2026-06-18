using NeoIceChat.Core.Settings;

namespace NeoIceChat;

internal sealed class PreferencesDialog : Form
{
    private readonly ComboBox _theme = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly CheckBox _updates = new() { Text = "Check GitHub for new releases", AutoSize = true };
    private readonly CheckBox _tray = new() { Text = "Minimize to notification area", AutoSize = true };
    private readonly CheckBox _joinPart = new() { Text = "Show join and part messages", AutoSize = true };
    private readonly TextBox _highlights = new() { PlaceholderText = "comma-separated words" };
    private readonly TextBox _ignores = new() { PlaceholderText = "comma-separated nicknames or masks" };
    private readonly CheckBox _ident = new() { Text = "Enable ident server", AutoSize = true };
    private readonly NumericUpDown _identPort = new() { Minimum = 1, Maximum = 65535, Value = 113 };
    private readonly TextBox _identUser = new();

    public PreferencesDialog(AppSettings settings)
    {
        Text = "NeoIceChat Preferences";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ClientSize = new Size(520, 390);
        AutoScaleMode = AutoScaleMode.Dpi;

        _theme.Items.AddRange(Enum.GetNames<ThemeMode>());
        _theme.SelectedItem = settings.Theme.ToString();
        _updates.Checked = settings.CheckForUpdates;
        _tray.Checked = settings.MinimizeToTray;
        _joinPart.Checked = settings.ShowJoinPartMessages;
        _highlights.Text = string.Join(", ", settings.HighlightTerms);
        _ignores.Text = string.Join(", ", settings.IgnoreMasks);
        _ident.Checked = settings.EnableIdentServer;
        _identPort.Value = Math.Clamp(settings.IdentPort, 1, 65535);
        _identUser.Text = settings.IdentUsername;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 2, RowCount = 10 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(layout, 0, "Theme", _theme);
        AddRow(layout, 1, string.Empty, _updates);
        AddRow(layout, 2, string.Empty, _tray);
        AddRow(layout, 3, string.Empty, _joinPart);
        AddRow(layout, 4, "Highlight terms", _highlights);
        AddRow(layout, 5, "Ignore masks", _ignores);
        AddRow(layout, 6, string.Empty, _ident);
        AddRow(layout, 7, "Ident port", _identPort);
        AddRow(layout, 8, "Ident username", _identUser);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.Add(new Button { Text = "Save", DialogResult = DialogResult.OK, AutoSize = true });
        buttons.Controls.Add(new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true });
        layout.Controls.Add(buttons, 0, 9);
        layout.SetColumnSpan(buttons, 2);
        Controls.Add(layout);
        AcceptButton = buttons.Controls.OfType<Button>().First(button => button.DialogResult == DialogResult.OK);
        CancelButton = buttons.Controls.OfType<Button>().First(button => button.DialogResult == DialogResult.Cancel);
    }

    public AppSettings ApplyTo(AppSettings settings) => settings with
    {
        Theme = Enum.TryParse<ThemeMode>(_theme.SelectedItem?.ToString(), out var theme) ? theme : ThemeMode.System,
        CheckForUpdates = _updates.Checked,
        MinimizeToTray = _tray.Checked,
        ShowJoinPartMessages = _joinPart.Checked,
        HighlightTerms = Split(_highlights.Text),
        IgnoreMasks = Split(_ignores.Text),
        EnableIdentServer = _ident.Checked,
        IdentPort = decimal.ToInt32(_identPort.Value),
        IdentUsername = string.IsNullOrWhiteSpace(_identUser.Text) ? "neoicechat" : _identUser.Text.Trim(),
    };

    private static void AddRow(TableLayoutPanel layout, int row, string text, Control control)
    {
        control.Dock = DockStyle.Fill;
        layout.Controls.Add(new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        layout.Controls.Add(control, 1, row);
    }

    private static IReadOnlyList<string> Split(string value) => value
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();
}
