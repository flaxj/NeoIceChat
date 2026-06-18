using System.Diagnostics;
using NeoIceChat.Core.Chat;
using NeoIceChat.Core.Sessions;
using NeoIceChat.Core.Settings;
using NeoIceChat.Infrastructure;
using NeoIceChat.Infrastructure.Migration;
using NeoIceChat.Infrastructure.Updates;
using NeoIceChat.Infrastructure.Transfers;
using NeoIceChat.Infrastructure.Networking;
using NeoIceChat.Plugin.Abstractions;
using NeoIceChat.Plugin.WinForms;
using NeoIceChat.PluginHost;
using NeoIceChat.Protocol.Irc;

namespace NeoIceChat;

public sealed class MainForm : Form
{
    private readonly SessionManager _sessionManager;
    private readonly ISettingsRepository _settingsRepository;
    private readonly ICredentialStore _credentialStore;
    private readonly AppPaths _paths;
    private readonly GitHubReleaseUpdateService _updates;
    private readonly IAppLogger _logger;
    private readonly DccFileTransferService _dccTransfers;
    private readonly IdentServerService _identServer;
    private readonly TreeView _navigation = new() { Dock = DockStyle.Fill, HideSelection = false };
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly ListBox _nickList = new() { Dock = DockStyle.Fill };
    private readonly TextBox _input = new() { Dock = DockStyle.Bottom, PlaceholderText = "Type a message or /command…" };
    private readonly ToolStripStatusLabel _status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Dictionary<string, TabPage> _chatTabs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Guid, IrcSession> _sessions = [];
    private readonly PluginEventBus _pluginEventBus = new();
    private readonly PluginCommandRegistry _pluginCommands = new();
    private readonly NotifyIcon _trayIcon = new() { Icon = SystemIcons.Application, Text = "NeoIceChat", Visible = false };
    private readonly ToolStripMenuItem _pluginsMenu = new("Plugins");
    private AppSettings _settings = new();
    private PluginManager? _pluginManager;
    private PluginPackageInstaller? _pluginInstaller;
    private WinFormsContributionHost? _winFormsPluginHost;
    private bool _shutdownStarted;

    public MainForm(
        SessionManager sessionManager,
        ISettingsRepository settingsRepository,
        ICredentialStore credentialStore,
        AppPaths paths,
        GitHubReleaseUpdateService updates,
        DccFileTransferService dccTransfers,
        IdentServerService identServer,
        IAppLogger logger)
    {
        _sessionManager = sessionManager;
        _settingsRepository = settingsRepository;
        _credentialStore = credentialStore;
        _paths = paths;
        _updates = updates;
        _dccTransfers = dccTransfers;
        _identServer = identServer;
        _logger = logger;

        Text = "NeoIceChat 0.1";
        MinimumSize = new Size(900, 600);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        Size = new Size(1250, 760);
        BuildInterface();

        Shown += MainFormShown;
        FormClosing += MainFormClosing;
        Resize += MainFormResize;
        _navigation.NodeMouseDoubleClick += NavigationNodeDoubleClick;
        _navigation.AfterSelect += NavigationAfterSelect;
        _input.KeyDown += InputKeyDown;
        _trayIcon.DoubleClick += (_, _) => RestoreFromTray();
    }

    private void BuildInterface()
    {
        var menu = new MenuStrip();
        var fileMenu = new ToolStripMenuItem("File");
        var addServer = new ToolStripMenuItem("Add network…", null, AddServerClicked) { ShortcutKeys = Keys.Control | Keys.N };
        var connect = new ToolStripMenuItem("Connect", null, ConnectSelectedClicked) { ShortcutKeys = Keys.Control | Keys.Enter };
        var disconnect = new ToolStripMenuItem("Disconnect", null, DisconnectSelectedClicked);
        var import = new ToolStripMenuItem("Import IceChat 9 settings…", null, ImportLegacyClicked);
        var exit = new ToolStripMenuItem("Exit", null, (_, _) => Close());
        fileMenu.DropDownItems.AddRange([addServer, connect, disconnect, new ToolStripSeparator(), import, new ToolStripSeparator(), exit]);

        var viewMenu = new ToolStripMenuItem("View");
        var preferences = new ToolStripMenuItem("Preferences…", null, PreferencesClicked) { ShortcutKeys = Keys.Control | Keys.Oemcomma };
        var themeSystem = new ToolStripMenuItem("System theme", null, (_, _) => SetTheme(ThemeMode.System));
        var themeLight = new ToolStripMenuItem("Light theme", null, (_, _) => SetTheme(ThemeMode.Light));
        var themeDark = new ToolStripMenuItem("Dark theme", null, (_, _) => SetTheme(ThemeMode.Dark));
        viewMenu.DropDownItems.AddRange([preferences, new ToolStripSeparator(), themeSystem, themeLight, themeDark]);

        var managePlugins = new ToolStripMenuItem("Manage plugins…", null, ManagePluginsClicked);
        _pluginsMenu.DropDownItems.Add(managePlugins);

        var helpMenu = new ToolStripMenuItem("Help");
        var projectPage = new ToolStripMenuItem("NeoIceChat on GitHub", null, (_, _) => OpenUrl("https://github.com/flaxj/NeoIceChat"));
        var about = new ToolStripMenuItem("About", null, (_, _) => MessageBox.Show(
            this,
            "NeoIceChat 0.1\nModern IRC for Windows\n\nLicensed GPL-2.0-or-later.\nBased on the ideas and behavior of IceChat.",
            "About NeoIceChat",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information));
        helpMenu.DropDownItems.AddRange([projectPage, about]);
        menu.Items.AddRange([fileMenu, viewMenu, _pluginsMenu, helpMenu]);

        var toolBar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };
        toolBar.Items.Add(new ToolStripButton("Add", null, AddServerClicked) { ToolTipText = "Add network" });
        toolBar.Items.Add(new ToolStripButton("Connect", null, ConnectSelectedClicked));
        toolBar.Items.Add(new ToolStripButton("Disconnect", null, DisconnectSelectedClicked));

        var statusBar = new StatusStrip();
        statusBar.Items.Add(_status);
        statusBar.Items.Add(new ToolStripStatusLabel("GPL-2.0-or-later"));

        var outerSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            FixedPanel = FixedPanel.Panel1,
            Size = new Size(1100, 650),
            SplitterDistance = 230,
            Panel1MinSize = 170,
        };
        var contentSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            FixedPanel = FixedPanel.Panel2,
            Size = new Size(850, 650),
            SplitterDistance = 650,
            Panel2MinSize = 160,
        };
        outerSplit.Panel1.Controls.Add(_navigation);
        outerSplit.Panel2.Controls.Add(contentSplit);
        contentSplit.Panel1.Controls.Add(_tabs);
        contentSplit.Panel1.Controls.Add(_input);
        contentSplit.Panel2.Controls.Add(_nickList);

        Controls.Add(outerSplit);
        Controls.Add(toolBar);
        Controls.Add(menu);
        Controls.Add(statusBar);
        MainMenuStrip = menu;
        menu.Dock = DockStyle.Top;
        toolBar.Dock = DockStyle.Top;
        toolBar.BringToFront();
        _status.Text = "Ready";
    }

    private async void MainFormShown(object? sender, EventArgs eventArgs)
    {
        try
        {
            _settings = await _settingsRepository.LoadAsync();
            UiTheme.Apply(this, _settings.Theme);
            PopulateServers();
            await ApplyIdentSettingsAsync();
            InitializePlugins();
            await _pluginManager!.DiscoverAsync();
            foreach (var plugin in _pluginManager.Plugins)
            {
                await _pluginManager.LoadAsync(plugin);
            }

            if (_settings.Servers.Count == 0)
            {
                AddServerClicked(this, EventArgs.Empty);
            }

            if (_settings.CheckForUpdates)
            {
                _ = CheckForUpdatesAsync();
            }
        }
        catch (Exception error)
        {
            _logger.Write(PluginLogLevel.Error, "NeoIceChat initialization failed.", error);
            MessageBox.Show(this, error.Message, "NeoIceChat could not start", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void InitializePlugins()
    {
        var synchronizationContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        var dispatcher = new SynchronizationContextUiDispatcher(synchronizationContext);
        _winFormsPluginHost = new WinFormsContributionHost(_pluginsMenu);
        var gateway = new DelegateIrcGateway(SendPluginRawAsync, SendPluginMessageAsync);
        var services = new Dictionary<Type, object> { [typeof(IWinFormsPluginHost)] = _winFormsPluginHost };
        _pluginManager = new PluginManager(
            _paths.PluginsDirectory,
            typeof(MainForm).Assembly.GetName().Version ?? new Version(0, 1),
            manifest => new PluginContext(
                manifest.Id,
                _pluginEventBus,
                _pluginCommands,
                gateway,
                new JsonPluginSettingsStore(manifest.Id, Path.Combine(_paths.DataDirectory, "PluginSettings")),
                new DelegatePluginLogger((level, message, error) => _logger.Write(level, $"Plugin {manifest.Id}: {message}", error)),
                dispatcher,
                services));
        _pluginInstaller = new PluginPackageInstaller(_paths.PluginsDirectory);
    }

    private void PopulateServers()
    {
        _navigation.BeginUpdate();
        _navigation.Nodes.Clear();
        foreach (var server in _settings.Servers)
        {
            _navigation.Nodes.Add(new TreeNode(server.Name) { Tag = new ServerNode(server) });
        }

        _navigation.EndUpdate();
    }

    private async void AddServerClicked(object? sender, EventArgs eventArgs)
    {
        using var dialog = new ConnectionDialog();
        UiTheme.Apply(dialog, _settings.Theme);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Profile is null)
        {
            return;
        }

        _settings = _settings with { Servers = [.. _settings.Servers, dialog.Profile] };
        await _credentialStore.SetAsync(dialog.Profile.Id, dialog.Credentials);
        await _settingsRepository.SaveAsync(_settings);
        PopulateServers();
    }

    private async void ConnectSelectedClicked(object? sender, EventArgs eventArgs)
    {
        var profile = GetSelectedProfile();
        if (profile is null)
        {
            _status.Text = "Select a network first.";
            return;
        }

        if (_sessions.Values.FirstOrDefault(session => session.Profile.Id == profile.Id) is { } existing)
        {
            if (existing.State is IrcConnectionState.Disconnected or IrcConnectionState.Faulted)
            {
                await ConnectSessionAsync(existing);
            }

            SelectChat(existing.Id, profile.Name);
            return;
        }

        var session = _sessionManager.Create(profile);
        _sessions.Add(session.Id, session);
        session.ChatEventReceived += SessionChatEventReceived;
        session.StateChanged += SessionStateChanged;
        session.NickListChanged += SessionNickListChanged;
        session.DccFileOffered += SessionDccFileOffered;
        EnsureChatTab(session, profile.Name);
        AttachSessionToTree(session);
        await ConnectSessionAsync(session);
    }

    private async Task ConnectSessionAsync(IrcSession session)
    {
        try
        {
            _status.Text = $"Connecting to {session.Profile.Name}…";
            await session.ConnectAsync();
        }
        catch (Exception error)
        {
            _status.Text = $"Connection failed: {error.Message}";
            MessageBox.Show(this, error.Message, "Connection failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void DisconnectSelectedClicked(object? sender, EventArgs eventArgs)
    {
        if (GetSelectedSession() is not { } session)
        {
            return;
        }

        await session.DisconnectAsync();
    }

    private async void InputKeyDown(object? sender, KeyEventArgs eventArgs)
    {
        if (eventArgs.KeyCode != Keys.Enter || eventArgs.Shift)
        {
            return;
        }

        eventArgs.SuppressKeyPress = true;
        var input = _input.Text.TrimEnd();
        if (input.Length == 0 || _tabs.SelectedTab?.Tag is not ChatTabTag tab || !_sessions.TryGetValue(tab.SessionId, out var session))
        {
            return;
        }

        _input.Clear();
        try
        {
            input = ExpandAlias(input);
            if (input.StartsWith('/', StringComparison.Ordinal))
            {
                var separator = input.IndexOf(' ');
                var command = separator < 0 ? input[1..] : input[1..separator];
                var arguments = separator < 0 ? string.Empty : input[(separator + 1)..];
                if (await _pluginCommands.TryExecuteAsync(command, new PluginCommandContext(session.Id, tab.Target, arguments)))
                {
                    return;
                }
            }

            var filtered = await _pluginEventBus.ProcessAsync(
                new PluginMessageContext(session.Id, PluginMessageDirection.Outgoing, tab.Target, input));
            if (filtered.Continue)
            {
                await session.SendInputAsync(tab.Target, filtered.Message);
            }
        }
        catch (Exception error)
        {
            _status.Text = error.Message;
        }
    }

    private void SessionChatEventReceived(object? sender, ChatEventArgs eventArgs)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => SessionChatEventReceived(sender, eventArgs));
            return;
        }

        if (sender is not IrcSession session)
        {
            return;
        }

        var page = EnsureChatTab(session, eventArgs.ChatEvent.Target);
        if (IsIgnored(eventArgs.ChatEvent))
        {
            return;
        }
        if (page.Controls.OfType<RichTextBox>().FirstOrDefault() is { } transcript)
        {
            AppendChatEvent(transcript, eventArgs.ChatEvent);
        }

        EnsureTargetNode(session, eventArgs.ChatEvent.Target);
        if (_tabs.SelectedTab != page)
        {
            var highlight = IsHighlight(session, eventArgs.ChatEvent);
            page.Text = (highlight ? "! " : "• ") + eventArgs.ChatEvent.Target;
            if (highlight)
            {
                _trayIcon.Visible = true;
                _trayIcon.ShowBalloonTip(3000, eventArgs.ChatEvent.Target, eventArgs.ChatEvent.Text, ToolTipIcon.Info);
            }
        }

        _ = _pluginEventBus.PublishAsync(new PluginChatMessageEvent(
            session.Id,
            eventArgs.ChatEvent.Target,
            eventArgs.ChatEvent.Nick ?? string.Empty,
            eventArgs.ChatEvent.Text,
            eventArgs.ChatEvent.Kind == ChatEventKind.Action,
            eventArgs.ChatEvent.IsOwnMessage));
    }

    private void SessionStateChanged(object? sender, IrcConnectionStateChangedEventArgs eventArgs)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => SessionStateChanged(sender, eventArgs));
            return;
        }

        if (sender is not IrcSession session)
        {
            return;
        }

        _status.Text = $"{session.Profile.Name}: {eventArgs.Current}";
        if (eventArgs.Current == IrcConnectionState.Registered)
        {
            _ = _pluginEventBus.PublishAsync(new PluginConnectedEvent(session.Id, session.Profile.Name, session.CurrentNickname));
        }
        else if (eventArgs.Current is IrcConnectionState.Disconnected or IrcConnectionState.Faulted)
        {
            _ = _pluginEventBus.PublishAsync(new PluginDisconnectedEvent(session.Id, session.Profile.Name, eventArgs.Error?.Message));
        }
    }

    private void SessionNickListChanged(object? sender, NickListChangedEventArgs eventArgs)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => SessionNickListChanged(sender, eventArgs));
            return;
        }

        if (sender is not IrcSession session || _tabs.SelectedTab?.Tag is not ChatTabTag tab ||
            tab.SessionId != session.Id || !tab.Target.Equals(eventArgs.Channel, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _nickList.BeginUpdate();
        _nickList.Items.Clear();
        _nickList.Items.AddRange(eventArgs.Nicks.Cast<object>().ToArray());
        _nickList.EndUpdate();
    }

    private async void SessionDccFileOffered(object? sender, DccFileOfferEventArgs eventArgs)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => SessionDccFileOffered(sender, eventArgs));
            return;
        }

        if (MessageBox.Show(
            this,
            $"{eventArgs.Nick} is offering {eventArgs.Offer.FileName} ({eventArgs.Offer.Size:N0} bytes).\n\nAccept this direct connection?",
            "DCC file offer",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning) != DialogResult.Yes)
        {
            return;
        }

        using var picker = new SaveFileDialog
        {
            FileName = eventArgs.Offer.FileName,
            Title = "Save DCC file",
            OverwritePrompt = true,
        };
        if (picker.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            var progress = new Progress<DccTransferProgress>(value =>
                _status.Text = $"Receiving {eventArgs.Offer.FileName}: {value.Percentage:N1}%");
            await _dccTransfers.ReceiveAsync(eventArgs.Offer, picker.FileName, progress);
            _status.Text = $"Received {eventArgs.Offer.FileName}.";
        }
        catch (Exception error)
        {
            _status.Text = $"DCC transfer failed: {error.Message}";
            MessageBox.Show(this, error.Message, "DCC transfer failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private TabPage EnsureChatTab(IrcSession session, string target)
    {
        var key = TabKey(session.Id, target);
        if (_chatTabs.TryGetValue(key, out var page))
        {
            return page;
        }

        var transcript = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            DetectUrls = true,
            Font = new Font("Cascadia Mono", 10F),
            BackColor = UiTheme.IsDark(_settings.Theme) ? Color.FromArgb(30, 32, 36) : SystemColors.Window,
            ForeColor = UiTheme.IsDark(_settings.Theme) ? Color.Gainsboro : SystemColors.WindowText,
        };
        transcript.LinkClicked += (_, eventArgs) => OpenUrl(eventArgs.LinkText ?? string.Empty);
        page = new TabPage(target) { Tag = new ChatTabTag(session.Id, target) };
        page.Controls.Add(transcript);
        _tabs.TabPages.Add(page);
        _chatTabs.Add(key, page);
        return page;
    }

    private static void AppendChatEvent(RichTextBox transcript, ChatEvent chatEvent)
    {
        var prefix = chatEvent.Kind switch
        {
            ChatEventKind.Message => $"<{chatEvent.Nick}> ",
            ChatEventKind.Action => $"* {chatEvent.Nick} ",
            ChatEventKind.Notice => $"-{chatEvent.Nick}- ",
            _ => "• ",
        };
        var color = chatEvent.Kind switch
        {
            ChatEventKind.Error => Color.IndianRed,
            ChatEventKind.Join => Color.SeaGreen,
            ChatEventKind.Part or ChatEventKind.Quit or ChatEventKind.Kick => Color.DarkOrange,
            ChatEventKind.Notice => Color.MediumPurple,
            _ => transcript.ForeColor,
        };

        transcript.SelectionStart = transcript.TextLength;
        transcript.SelectionColor = Color.Gray;
        transcript.AppendText($"[{chatEvent.Timestamp:HH:mm:ss}] ");
        transcript.SelectionColor = color;
        transcript.AppendText(prefix + chatEvent.Text + Environment.NewLine);
        transcript.SelectionColor = transcript.ForeColor;
        transcript.ScrollToCaret();
    }

    private void AttachSessionToTree(IrcSession session)
    {
        var root = _navigation.Nodes.Cast<TreeNode>().FirstOrDefault(node => node.Tag is ServerNode server && server.Profile.Id == session.Profile.Id);
        if (root is null)
        {
            return;
        }

        root.Tag = new SessionNode(session);
        root.Nodes.Clear();
        root.Nodes.Add(new TreeNode(session.Profile.Name) { Tag = new TargetNode(session.Id, session.Profile.Name) });
        root.Expand();
    }

    private void EnsureTargetNode(IrcSession session, string target)
    {
        var root = _navigation.Nodes.Cast<TreeNode>().FirstOrDefault(node => node.Tag is SessionNode value && value.Session.Id == session.Id);
        if (root is null || root.Nodes.Cast<TreeNode>().Any(node => node.Tag is TargetNode value && value.Target.Equals(target, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        root.Nodes.Add(new TreeNode(target) { Tag = new TargetNode(session.Id, target) });
        root.Expand();
    }

    private void NavigationNodeDoubleClick(object? sender, TreeNodeMouseClickEventArgs eventArgs)
    {
        if (eventArgs.Node?.Tag is ServerNode)
        {
            ConnectSelectedClicked(sender, EventArgs.Empty);
        }
    }

    private void NavigationAfterSelect(object? sender, TreeViewEventArgs eventArgs)
    {
        if (eventArgs.Node?.Tag is TargetNode target)
        {
            SelectChat(target.SessionId, target.Target);
        }
        else if (eventArgs.Node?.Tag is SessionNode session)
        {
            SelectChat(session.Session.Id, session.Session.Profile.Name);
        }
    }

    private void SelectChat(Guid sessionId, string target)
    {
        if (_chatTabs.TryGetValue(TabKey(sessionId, target), out var page))
        {
            page.Text = target;
            _tabs.SelectedTab = page;
            _input.Focus();
        }
    }

    private ServerProfile? GetSelectedProfile() => _navigation.SelectedNode?.Tag switch
    {
        ServerNode server => server.Profile,
        SessionNode session => session.Session.Profile,
        TargetNode target when _sessions.TryGetValue(target.SessionId, out var session) => session.Profile,
        _ => null,
    };

    private IrcSession? GetSelectedSession() => _navigation.SelectedNode?.Tag switch
    {
        SessionNode session => session.Session,
        TargetNode target when _sessions.TryGetValue(target.SessionId, out var session) => session,
        _ => GetSelectedProfile() is { } profile
            ? _sessions.Values.FirstOrDefault(session => session.Profile.Id == profile.Id)
            : null,
    };

    private string ExpandAlias(string input)
    {
        if (!input.StartsWith('/', StringComparison.Ordinal))
        {
            return input;
        }

        var separator = input.IndexOf(' ');
        var command = separator < 0 ? input[1..] : input[1..separator];
        if (!_settings.Aliases.TryGetValue(command, out var replacement))
        {
            return input;
        }

        var arguments = separator < 0 ? string.Empty : input[(separator + 1)..];
        return replacement.Replace("$1-", arguments, StringComparison.Ordinal).Replace("$*", arguments, StringComparison.Ordinal);
    }

    private async void ImportLegacyClicked(object? sender, EventArgs eventArgs)
    {
        using var picker = new FolderBrowserDialog
        {
            Description = "Select the IceChat 9 folder containing its Settings directory or XML files.",
            UseDescriptionForTitle = true,
        };
        if (picker.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            var result = new IceChatLegacyImporter().Import(picker.SelectedPath, _settings);
            _settings = result.Settings;
            await _settingsRepository.SaveAsync(_settings);
            foreach (var credential in result.Credentials)
            {
                await _credentialStore.SetAsync(credential.Key, credential.Value);
            }

            PopulateServers();
            MessageBox.Show(
                this,
                $"Imported: {string.Join(", ", result.ImportedItems)}\n\n{string.Join(Environment.NewLine, result.Warnings)}",
                "IceChat import complete",
                MessageBoxButtons.OK,
                result.Warnings.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, "Import failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ManagePluginsClicked(object? sender, EventArgs eventArgs)
    {
        if (_pluginManager is null || _pluginInstaller is null)
        {
            return;
        }

        using var dialog = new PluginManagerDialog(_pluginManager, _pluginInstaller);
        UiTheme.Apply(dialog, _settings.Theme);
        dialog.ShowDialog(this);
    }

    private async void SetTheme(ThemeMode mode)
    {
        _settings = _settings with { Theme = mode };
        UiTheme.Apply(this, mode);
        await _settingsRepository.SaveAsync(_settings);
    }

    private async void PreferencesClicked(object? sender, EventArgs eventArgs)
    {
        using var dialog = new PreferencesDialog(_settings);
        UiTheme.Apply(dialog, _settings.Theme);
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        _settings = dialog.ApplyTo(_settings);
        UiTheme.Apply(this, _settings.Theme);
        await _settingsRepository.SaveAsync(_settings);
        await ApplyIdentSettingsAsync();
    }

    private async Task ApplyIdentSettingsAsync()
    {
        await _identServer.StopAsync();
        if (!_settings.EnableIdentServer)
        {
            return;
        }

        try
        {
            await _identServer.StartAsync(_settings.IdentPort, _settings.IdentUsername);
            _status.Text = $"Ident server listening on port {_settings.IdentPort}.";
        }
        catch (Exception error)
        {
            _status.Text = $"Ident server could not start: {error.Message}";
        }
    }

    private bool IsHighlight(IrcSession session, ChatEvent chatEvent)
    {
        if (chatEvent.IsOwnMessage || chatEvent.Kind is not (ChatEventKind.Message or ChatEventKind.Action))
        {
            return false;
        }

        return chatEvent.Text.Contains(session.CurrentNickname, StringComparison.OrdinalIgnoreCase) ||
            _settings.HighlightTerms.Any(term => chatEvent.Text.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    private bool IsIgnored(ChatEvent chatEvent) => chatEvent.Nick is { } nick &&
        _settings.IgnoreMasks.Any(mask => WildcardMatch(nick, mask));

    private static bool WildcardMatch(string value, string pattern)
    {
        var parts = pattern.Split('*');
        var position = 0;
        foreach (var part in parts)
        {
            if (part.Length == 0)
            {
                continue;
            }

            var found = value.IndexOf(part, position, StringComparison.OrdinalIgnoreCase);
            if (found < 0)
            {
                return false;
            }

            position = found + part.Length;
        }

        return (pattern.StartsWith('*') || value.StartsWith(parts[0], StringComparison.OrdinalIgnoreCase)) &&
            (pattern.EndsWith('*') || value.EndsWith(parts[^1], StringComparison.OrdinalIgnoreCase));
    }

    private async Task CheckForUpdatesAsync()
    {
        try
        {
            var version = typeof(MainForm).Assembly.GetName().Version ?? new Version(0, 1);
            var release = await _updates.CheckAsync(version);
            if (release is not null && !IsDisposed)
            {
                BeginInvoke(() =>
                {
                    if (MessageBox.Show(this, $"{release.Name} is available. Open the release page?", "NeoIceChat update", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                    {
                        OpenUrl(release.Page.ToString());
                    }
                });
            }
        }
        catch (Exception error)
        {
            _logger.Write(PluginLogLevel.Trace, "Update check failed.", error);
        }
    }

    private ValueTask SendPluginRawAsync(Guid sessionId, string command, CancellationToken cancellationToken) =>
        _sessions.TryGetValue(sessionId, out var session)
            ? session.SendRawAsync(command, cancellationToken)
            : ValueTask.FromException(new KeyNotFoundException("IRC session was not found."));

    private ValueTask SendPluginMessageAsync(Guid sessionId, string target, string message, CancellationToken cancellationToken) =>
        _sessions.TryGetValue(sessionId, out var session)
            ? session.SendMessageAsync(target, message, cancellationToken)
            : ValueTask.FromException(new KeyNotFoundException("IRC session was not found."));

    private void MainFormResize(object? sender, EventArgs eventArgs)
    {
        if (WindowState == FormWindowState.Minimized && _settings.MinimizeToTray)
        {
            Hide();
            _trayIcon.Visible = true;
        }
    }

    private void RestoreFromTray()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
        _trayIcon.Visible = false;
    }

    private async void MainFormClosing(object? sender, FormClosingEventArgs eventArgs)
    {
        if (_shutdownStarted)
        {
            return;
        }

        eventArgs.Cancel = true;
        _shutdownStarted = true;
        _status.Text = "Closing connections and plugins…";
        if (_pluginManager is not null)
        {
            foreach (var plugin in _pluginManager.Plugins.Where(static plugin => plugin.Status == PluginStatus.Running))
            {
                await _pluginManager.UnloadAsync(plugin);
            }
        }

        await _sessionManager.DisposeAsync();
        await _identServer.StopAsync();
        _winFormsPluginHost?.Dispose();
        _trayIcon.Dispose();
        Close();
    }

    private static string TabKey(Guid sessionId, string target) => $"{sessionId:N}|{target}";

    private static void OpenUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            return;
        }

        Process.Start(new ProcessStartInfo(uri.ToString()) { UseShellExecute = true });
    }

    private sealed record ServerNode(ServerProfile Profile);

    private sealed record SessionNode(IrcSession Session);

    private sealed record TargetNode(Guid SessionId, string Target);

    private sealed record ChatTabTag(Guid SessionId, string Target);
}
