using NeoIceChat.Core.Settings;

namespace NeoIceChat;

internal sealed class ConnectionDialog : Form
{
    private readonly TextBox _name = new() { PlaceholderText = "Network name" };
    private readonly TextBox _host = new() { PlaceholderText = "irc.example.net" };
    private readonly NumericUpDown _port = new() { Minimum = 1, Maximum = 65535, Value = 6697 };
    private readonly CheckBox _tls = new() { Text = "Use TLS", Checked = true, AutoSize = true };
    private readonly TextBox _nickname = new() { PlaceholderText = "Nickname" };
    private readonly TextBox _username = new() { Text = "neoicechat" };
    private readonly TextBox _realName = new() { Text = "NeoIceChat user" };
    private readonly TextBox _saslUsername = new() { PlaceholderText = "Optional" };
    private readonly TextBox _saslPassword = new() { UseSystemPasswordChar = true, PlaceholderText = "Optional" };
    private readonly TextBox _serverPassword = new() { UseSystemPasswordChar = true, PlaceholderText = "Optional" };
    private readonly TextBox _autoJoin = new() { PlaceholderText = "#channel, #other" };

    public ConnectionDialog(ServerProfile? profile = null)
    {
        Text = profile is null ? "Add IRC Network" : "Edit IRC Network";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(470, 460);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14),
            ColumnCount = 2,
            RowCount = 12,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(layout, "Network name", _name);
        AddRow(layout, "Server", _host);
        AddRow(layout, "Port", _port);
        AddRow(layout, string.Empty, _tls);
        AddRow(layout, "Nickname", _nickname);
        AddRow(layout, "Username", _username);
        AddRow(layout, "Real name", _realName);
        AddRow(layout, "SASL account", _saslUsername);
        AddRow(layout, "SASL password", _saslPassword);
        AddRow(layout, "Server password", _serverPassword);
        AddRow(layout, "Auto-join", _autoJoin);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };
        var save = new Button { Text = "Save", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);
        layout.Controls.Add(buttons, 0, 11);
        layout.SetColumnSpan(buttons, 2);
        Controls.Add(layout);
        AcceptButton = save;
        CancelButton = cancel;

        save.Click += SaveClicked;
        _tls.CheckedChanged += (_, _) =>
        {
            if (_port.Value is 6667 or 6697)
            {
                _port.Value = _tls.Checked ? 6697 : 6667;
            }
        };

        if (profile is not null)
        {
            _name.Text = profile.Name;
            _host.Text = profile.Host;
            _port.Value = profile.Port;
            _tls.Checked = profile.UseTls;
            _nickname.Text = profile.Nickname;
            _username.Text = profile.Username;
            _realName.Text = profile.RealName;
            _saslUsername.Text = profile.SaslUsername;
            _autoJoin.Text = string.Join(", ", profile.AutoJoinChannels);
            OriginalId = profile.Id;
        }
    }

    public Guid OriginalId { get; private set; } = Guid.NewGuid();

    public ServerProfile? Profile { get; private set; }

    public ConnectionCredentials Credentials => new(
        EmptyToNull(_serverPassword.Text),
        EmptyToNull(_saslPassword.Text));

    private void SaveClicked(object? sender, EventArgs eventArgs)
    {
        if (string.IsNullOrWhiteSpace(_name.Text) || string.IsNullOrWhiteSpace(_host.Text) || string.IsNullOrWhiteSpace(_nickname.Text))
        {
            MessageBox.Show(this, "Network name, server, and nickname are required.", "NeoIceChat", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        Profile = new ServerProfile
        {
            Id = OriginalId,
            Name = _name.Text.Trim(),
            Host = _host.Text.Trim(),
            Port = decimal.ToInt32(_port.Value),
            UseTls = _tls.Checked,
            Nickname = _nickname.Text.Trim(),
            Username = string.IsNullOrWhiteSpace(_username.Text) ? _nickname.Text.Trim() : _username.Text.Trim(),
            RealName = string.IsNullOrWhiteSpace(_realName.Text) ? _nickname.Text.Trim() : _realName.Text.Trim(),
            SaslUsername = EmptyToNull(_saslUsername.Text),
            AutoJoinChannels = _autoJoin.Text.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
        };
    }

    private static void AddRow(TableLayoutPanel layout, string label, Control control)
    {
        var row = layout.RowCount == 12 ? layout.Controls.Count / 2 : layout.RowCount++;
        control.Dock = DockStyle.Fill;
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        layout.Controls.Add(control, 1, row);
    }

    private static string? EmptyToNull(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
