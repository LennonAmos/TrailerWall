using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TrailerWall;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

public sealed class MainForm : Form
{
    private readonly TrailerWallController _controller = new();
    private readonly AppSettings _settings = AppSettings.Load();
    private readonly Dictionary<string, int> _monitorRows = [];
    private readonly System.Windows.Forms.Timer _statusTimer = new();

    private Label _stateValue = null!;
    private Label _folderValue = null!;
    private Label _vlcValue = null!;
    private Label _videoCountValue = null!;
    private Label _monitorCountValue = null!;
    private Label _hotkeyValue = null!;
    private TextBox _folderBox = null!;
    private TextBox _vlcBox = null!;
    private TextBox _offlineTextBox = null!;
    private TextBox _startingTextBox = null!;
    private CheckBox _randomBox = null!;
    private CheckBox _loopBox = null!;
    private CheckBox _skipPrimaryBox = null!;
    private CheckBox _startOfflineBox = null!;
    private CheckBox _offlineAfterStopBox = null!;
    private CheckBox _noAudioBox = null!;
    private CheckBox _keepOnTopBox = null!;
    private CheckBox _hideTitleBox = null!;
    private NumericUpDown _startupDelayBox = null!;
    private NumericUpDown _fullscreenDelayBox = null!;
    private NumericUpDown _windowTimeoutBox = null!;
    private NumericUpDown _fontSizeBox = null!;
    private DataGridView _monitorGrid = null!;
    private Button _toggleButton = null!;
    private Button _stopButton = null!;
    private TextBox _logBox = null!;

    private bool _running;
    private bool _loading;
    private bool _hotkeyRegistered;

    public MainForm()
    {
        Text = "TrailerWall Control Panel";
        Width = 1160;
        Height = 760;
        MinimumSize = new Size(980, 680);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);

        BuildUi();
        ApplyTheme(this);
        LoadSettingsIntoUi();
        RefreshMonitors();
        WireController();

        _hotkeyRegistered = RegisterHotKey(Handle, 1, 0, Keys.F8);
        FormClosing += OnClosing;

        _statusTimer.Interval = 2000;
        _statusTimer.Tick += (_, _) => RefreshHealth();
        _statusTimer.Start();

        Log(_hotkeyRegistered ? "F8 hotkey ready." : "F8 hotkey could not be registered. The Start button still works.");

        var detectedVlc = AppSettings.FindVlc();
        if (!File.Exists(_settings.VlcPath) && detectedVlc is not null)
        {
            _settings.VlcPath = detectedVlc;
            _vlcBox.Text = detectedVlc;
            Log("Found VLC automatically.");
        }

        RefreshHealth();

        if (_settings.ShowOfflineOnLaunch)
        {
            ApplySettingsFromUi(save: true);
            _controller.ShowOfflineScreens(_settings);
            SetState("OFFLINE", "Offline screens are showing.");
        }
        else
        {
            SetState("READY", "Ready.");
        }
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_HOTKEY = 0x0312;

        if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == 1)
        {
            ToggleWall();
            return;
        }

        base.WndProc(ref m);
    }

    private void BuildUi()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(16),
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
        Controls.Add(root);

        root.Controls.Add(BuildHeader(), 0, 0);
        root.Controls.Add(BuildHealthBar(), 0, 1);

        var body = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterDistance = 485,
            Margin = new Padding(0, 14, 0, 10),
        };
        root.Controls.Add(body, 0, 2);

        body.Panel1.Controls.Add(BuildControlsPanel());
        body.Panel2.Controls.Add(BuildMonitorPanel());

        root.Controls.Add(BuildLogPanel(), 0, 3);
    }

    private Control BuildHeader()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 3,
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 178));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 178));

        var titleBlock = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 1,
        };
        titleBlock.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        titleBlock.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        titleBlock.Controls.Add(new Label
        {
            Text = "TrailerWall",
            AutoSize = true,
            Font = new Font("Segoe UI", 28, FontStyle.Bold),
            ForeColor = Color.White,
        });

        titleBlock.Controls.Add(new Label
        {
            Text = "Multi-monitor trailer playback and status screens",
            AutoSize = true,
            ForeColor = Color.FromArgb(168, 176, 190),
            Margin = new Padding(2, 0, 0, 0),
        });

        _toggleButton = AccentButton("Start Wall  (F8)");
        _toggleButton.Height = 58;
        _toggleButton.Click += (_, _) => ToggleWall();

        _stopButton = SecondaryButton("Emergency Stop");
        _stopButton.Height = 58;
        _stopButton.Click += (_, _) => EmergencyStop();

        panel.Controls.Add(titleBlock, 0, 0);
        panel.Controls.Add(_toggleButton, 1, 0);
        panel.Controls.Add(_stopButton, 2, 0);

        return panel;
    }

    private Control BuildHealthBar()
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 6,
            Height = 82,
            Margin = new Padding(0, 12, 0, 0),
        };

        for (var i = 0; i < 6; i++)
        {
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16.66f));
        }

        _stateValue = AddHealthCard(grid, 0, "State");
        _folderValue = AddHealthCard(grid, 1, "Folder");
        _vlcValue = AddHealthCard(grid, 2, "VLC");
        _videoCountValue = AddHealthCard(grid, 3, "Videos");
        _monitorCountValue = AddHealthCard(grid, 4, "Targets");
        _hotkeyValue = AddHealthCard(grid, 5, "Hotkey");

        return grid;
    }

    private Label AddHealthCard(TableLayoutPanel parent, int column, string title)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(30, 37, 50),
            Margin = new Padding(column == 0 ? 0 : 6, 0, column == 5 ? 0 : 6, 0),
            Padding = new Padding(12),
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 2,
            ColumnCount = 1,
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.Controls.Add(new Label
        {
            Text = title,
            Dock = DockStyle.Top,
            ForeColor = Color.FromArgb(156, 166, 182),
            Font = new Font("Segoe UI Semibold", 8.5f),
        });

        var value = new Label
        {
            Text = "-",
            Dock = DockStyle.Fill,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 14, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
        };
        layout.Controls.Add(value);

        card.Controls.Add(layout);
        parent.Controls.Add(card, column, 0);

        return value;
    }

    private Control BuildControlsPanel()
    {
        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
        };

        var setupPage = new TabPage("Setup");
        var playbackPage = new TabPage("Playback");
        var screensPage = new TabPage("Status Screens");

        ApplyTheme(setupPage);
        ApplyTheme(playbackPage);
        ApplyTheme(screensPage);

        setupPage.Controls.Add(BuildSetupPage());
        playbackPage.Controls.Add(BuildPlaybackPage());
        screensPage.Controls.Add(BuildScreensPage());

        tabs.TabPages.Add(setupPage);
        tabs.TabPages.Add(playbackPage);
        tabs.TabPages.Add(screensPage);

        return tabs;
    }

    private Control BuildSetupPage()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 7,
            Padding = new Padding(14),
        };
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        panel.Controls.Add(new Label
        {
            Text = "Trailer folder",
            AutoSize = true,
            ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 10),
        });

        var folderRow = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 3, Height = 38 };
        folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        _folderBox = new TextBox { Dock = DockStyle.Fill };
        _folderBox.TextChanged += (_, _) => RefreshHealth();
        var browseFolder = SecondaryButton("Browse");
        browseFolder.Click += BrowseFolder;
        var openFolder = SecondaryButton("Open");
        openFolder.Click += (_, _) => OpenFolder(_folderBox.Text);
        folderRow.Controls.Add(_folderBox, 0, 0);
        folderRow.Controls.Add(browseFolder, 1, 0);
        folderRow.Controls.Add(openFolder, 2, 0);
        panel.Controls.Add(folderRow);

        panel.Controls.Add(new Label
        {
            Text = "VLC executable",
            AutoSize = true,
            ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 10),
            Margin = new Padding(0, 14, 0, 0),
        });

        var vlcRow = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 4, Height = 38 };
        vlcRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        vlcRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        vlcRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        vlcRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        _vlcBox = new TextBox { Dock = DockStyle.Fill };
        _vlcBox.TextChanged += (_, _) => RefreshHealth();
        var browseVlc = SecondaryButton("Browse");
        browseVlc.Click += BrowseVlc;
        var findVlc = SecondaryButton("Find VLC");
        findVlc.Click += (_, _) => AutoFindVlc();
        var testButton = SecondaryButton("Check");
        testButton.Click += (_, _) => RunHealthCheck(showMessage: true);
        vlcRow.Controls.Add(_vlcBox, 0, 0);
        vlcRow.Controls.Add(browseVlc, 1, 0);
        vlcRow.Controls.Add(findVlc, 2, 0);
        vlcRow.Controls.Add(testButton, 3, 0);
        panel.Controls.Add(vlcRow);

        var options = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Margin = new Padding(0, 18, 0, 0),
        };

        _skipPrimaryBox = DarkCheckBox("Skip primary monitor");
        _startOfflineBox = DarkCheckBox("Show offline when app opens");
        _offlineAfterStopBox = DarkCheckBox("Show offline after stop");

        options.Controls.Add(_skipPrimaryBox);
        options.Controls.Add(_startOfflineBox);
        options.Controls.Add(_offlineAfterStopBox);
        panel.Controls.Add(options);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Margin = new Padding(0, 14, 0, 0),
        };

        var saveButton = SecondaryButton("Save Settings");
        saveButton.Click += (_, _) =>
        {
            ApplySettingsFromUi(save: true);
            Log("Settings saved.");
            RefreshHealth();
        };

        var settingsButton = SecondaryButton("Settings Folder");
        settingsButton.Click += (_, _) => OpenFolder(AppSettings.SettingsDirectory);

        var appFolderButton = SecondaryButton("App Folder");
        appFolderButton.Click += (_, _) => OpenFolder(AppContext.BaseDirectory);

        buttons.Controls.Add(saveButton);
        buttons.Controls.Add(settingsButton);
        buttons.Controls.Add(appFolderButton);
        panel.Controls.Add(buttons);

        return panel;
    }

    private Control BuildPlaybackPage()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 7,
            Padding = new Padding(14),
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        _randomBox = DarkCheckBox("Random order");
        _loopBox = DarkCheckBox("Loop forever");
        _noAudioBox = DarkCheckBox("Mute audio");
        _keepOnTopBox = DarkCheckBox("Keep VLC on top");
        _hideTitleBox = DarkCheckBox("Hide VLC video title");

        panel.Controls.Add(_randomBox, 0, 0);
        panel.Controls.Add(_loopBox, 1, 0);
        panel.Controls.Add(_noAudioBox, 0, 1);
        panel.Controls.Add(_keepOnTopBox, 1, 1);
        panel.Controls.Add(_hideTitleBox, 0, 2);

        _startupDelayBox = NumberBox(0, 10000, 100);
        _fullscreenDelayBox = NumberBox(0, 10000, 100);
        _windowTimeoutBox = NumberBox(1, 60, 1);

        panel.Controls.Add(Field("Startup delay per screen (ms)", _startupDelayBox), 0, 3);
        panel.Controls.Add(Field("Fullscreen delay (ms)", _fullscreenDelayBox), 1, 3);
        panel.Controls.Add(Field("VLC window timeout (sec)", _windowTimeoutBox), 0, 4);

        var applyButton = SecondaryButton("Save Playback Settings");
        applyButton.Margin = new Padding(0, 18, 0, 0);
        applyButton.Click += (_, _) =>
        {
            ApplySettingsFromUi(save: true);
            Log("Playback settings saved.");
        };
        panel.Controls.Add(applyButton, 0, 5);

        return panel;
    }

    private Control BuildScreensPage()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 8,
            Padding = new Padding(14),
        };
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        panel.Controls.Add(Label("Offline message"));
        _offlineTextBox = new TextBox { Dock = DockStyle.Top };
        panel.Controls.Add(_offlineTextBox);

        panel.Controls.Add(Label("Starting message", top: 14));
        _startingTextBox = new TextBox { Dock = DockStyle.Top };
        panel.Controls.Add(_startingTextBox);

        _fontSizeBox = NumberBox(16, 120, 1);
        panel.Controls.Add(Field("Status text size", _fontSizeBox));

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Margin = new Padding(0, 18, 0, 0),
        };

        var offlineButton = SecondaryButton("Show Offline");
        offlineButton.Click += (_, _) =>
        {
            ApplySettingsFromUi(save: true);
            _controller.ShowOfflineScreens(_settings);
            SetState("OFFLINE", "Offline screens are showing.");
            Log("Offline screens shown.");
        };

        var startingButton = SecondaryButton("Show Starting");
        startingButton.Click += (_, _) =>
        {
            ApplySettingsFromUi(save: true);
            _controller.ShowStartingScreens(_settings);
            SetState("STARTING", "Starting screens are showing.");
            Log("Starting screens shown.");
        };

        var closeButton = SecondaryButton("Close Screens");
        closeButton.Click += (_, _) =>
        {
            _controller.CloseStatusScreens();
            SetState(_running ? "RUNNING" : "READY", "Status screens closed.");
            Log("Status screens closed.");
        };

        buttons.Controls.Add(offlineButton);
        buttons.Controls.Add(startingButton);
        buttons.Controls.Add(closeButton);
        panel.Controls.Add(buttons);

        return panel;
    }

    private Control BuildMonitorPanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(0),
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _monitorGrid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Color.FromArgb(18, 23, 32),
            BorderStyle = BorderStyle.None,
            GridColor = Color.FromArgb(45, 54, 70),
            ColumnHeadersHeight = 34,
            RowTemplate = { Height = 32 },
        };

        _monitorGrid.Columns.Add(new DataGridViewCheckBoxColumn
        {
            Name = "Use",
            HeaderText = "Use",
            FillWeight = 42,
        });
        _monitorGrid.Columns.Add("Number", "#");
        _monitorGrid.Columns["Number"]!.FillWeight = 36;
        _monitorGrid.Columns.Add("Role", "Role");
        _monitorGrid.Columns["Role"]!.FillWeight = 80;
        _monitorGrid.Columns.Add("Bounds", "Bounds");
        _monitorGrid.Columns["Bounds"]!.FillWeight = 135;
        _monitorGrid.Columns.Add("Status", "Status");
        _monitorGrid.Columns["Status"]!.FillWeight = 165;
        _monitorGrid.Columns.Add("Device", "Device");
        _monitorGrid.Columns["Device"]!.Visible = false;

        _monitorGrid.CellValueChanged += (_, _) =>
        {
            if (!_loading)
            {
                ApplySettingsFromUi(save: true);
                RefreshHealth();
            }
        };
        _monitorGrid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (_monitorGrid.IsCurrentCellDirty)
            {
                _monitorGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            }
        };

        panel.Controls.Add(_monitorGrid, 0, 0);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Margin = new Padding(0, 10, 0, 0),
        };

        var refresh = SecondaryButton("Refresh Monitors");
        refresh.Click += (_, _) => RefreshMonitors();

        var selectSecondaries = SecondaryButton("Use Secondaries");
        selectSecondaries.Click += (_, _) => SelectSecondaryMonitors();

        var selectAll = SecondaryButton("Use All");
        selectAll.Click += (_, _) => SetAllMonitors(true);

        var selectNone = SecondaryButton("Use None");
        selectNone.Click += (_, _) => SetAllMonitors(false);

        buttons.Controls.Add(refresh);
        buttons.Controls.Add(selectSecondaries);
        buttons.Controls.Add(selectAll);
        buttons.Controls.Add(selectNone);

        panel.Controls.Add(buttons, 0, 1);

        return panel;
    }

    private Control BuildLogPanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
        };
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        panel.Controls.Add(new Label
        {
            Text = "Status log",
            AutoSize = true,
            ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 10),
            Margin = new Padding(0, 0, 0, 6),
        });

        _logBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(11, 15, 22),
            ForeColor = Color.FromArgb(220, 228, 240),
            BorderStyle = BorderStyle.FixedSingle,
        };
        panel.Controls.Add(_logBox);

        return panel;
    }

    private void WireController()
    {
        _controller.StateChanged += (_, text) =>
        {
            SetState(_running ? "RUNNING" : "READY", text);
            Log(text);
        };

        _controller.MonitorStatusChanged += (_, status) =>
        {
            SetMonitorStatus(status.DeviceName, status.Text);
            Log($"{status.Name}: {status.Text}");
        };
    }

    private void LoadSettingsIntoUi()
    {
        _loading = true;

        _folderBox.Text = _settings.TrailerFolder;
        _vlcBox.Text = _settings.VlcPath;
        _offlineTextBox.Text = _settings.OfflineMessage;
        _startingTextBox.Text = _settings.StartingMessage;
        _randomBox.Checked = _settings.Random;
        _loopBox.Checked = _settings.Loop;
        _skipPrimaryBox.Checked = _settings.SkipPrimaryMonitor;
        _startOfflineBox.Checked = _settings.ShowOfflineOnLaunch;
        _offlineAfterStopBox.Checked = _settings.ShowOfflineAfterStop;
        _noAudioBox.Checked = _settings.NoAudio;
        _keepOnTopBox.Checked = _settings.KeepVideoOnTop;
        _hideTitleBox.Checked = _settings.HideVideoTitle;
        _startupDelayBox.Value = Clamp(_settings.StartupDelayMs, _startupDelayBox);
        _fullscreenDelayBox.Value = Clamp(_settings.FullscreenDelayMs, _fullscreenDelayBox);
        _windowTimeoutBox.Value = Clamp(_settings.WindowTimeoutSeconds, _windowTimeoutBox);
        _fontSizeBox.Value = Clamp(_settings.StatusFontSize, _fontSizeBox);

        _loading = false;
    }

    private void ApplySettingsFromUi(bool save)
    {
        _settings.TrailerFolder = _folderBox.Text.Trim();
        _settings.VlcPath = _vlcBox.Text.Trim();
        _settings.OfflineMessage = string.IsNullOrWhiteSpace(_offlineTextBox.Text)
            ? "TrailerSystem: Offline"
            : _offlineTextBox.Text.Trim();
        _settings.StartingMessage = string.IsNullOrWhiteSpace(_startingTextBox.Text)
            ? "TrailerSystem: Starting..."
            : _startingTextBox.Text.Trim();
        _settings.Random = _randomBox.Checked;
        _settings.Loop = _loopBox.Checked;
        _settings.SkipPrimaryMonitor = _skipPrimaryBox.Checked;
        _settings.ShowOfflineOnLaunch = _startOfflineBox.Checked;
        _settings.ShowOfflineAfterStop = _offlineAfterStopBox.Checked;
        _settings.NoAudio = _noAudioBox.Checked;
        _settings.KeepVideoOnTop = _keepOnTopBox.Checked;
        _settings.HideVideoTitle = _hideTitleBox.Checked;
        _settings.StartupDelayMs = (int)_startupDelayBox.Value;
        _settings.FullscreenDelayMs = (int)_fullscreenDelayBox.Value;
        _settings.WindowTimeoutSeconds = (int)_windowTimeoutBox.Value;
        _settings.StatusFontSize = (int)_fontSizeBox.Value;

        _settings.SelectedMonitorDeviceNames.Clear();

        foreach (DataGridViewRow row in _monitorGrid.Rows)
        {
            var use = row.Cells["Use"].Value is true;
            var device = row.Cells["Device"].Value?.ToString();

            if (use && !string.IsNullOrWhiteSpace(device))
            {
                _settings.SelectedMonitorDeviceNames.Add(device);
            }
        }

        if (save)
        {
            _settings.Save();
        }
    }

    private void RefreshMonitors()
    {
        _loading = true;
        _monitorRows.Clear();
        _monitorGrid.Rows.Clear();

        var screens = Screen.AllScreens;

        for (var i = 0; i < screens.Length; i++)
        {
            var screen = screens[i];
            var bounds = screen.Bounds;
            var use = _settings.SelectedMonitorDeviceNames.Count == 0
                ? !screen.Primary
                : _settings.SelectedMonitorDeviceNames.Contains(screen.DeviceName);

            if (_settings.SkipPrimaryMonitor && screen.Primary)
            {
                use = false;
            }

            var rowIndex = _monitorGrid.Rows.Add(
                use,
                i + 1,
                screen.Primary ? "Primary" : "Secondary",
                $"{bounds.Width}x{bounds.Height} at {bounds.Left},{bounds.Top}",
                use ? "Ready" : "Ignored",
                screen.DeviceName);

            _monitorRows[screen.DeviceName] = rowIndex;
        }

        _loading = false;
        ApplySettingsFromUi(save: true);
        RefreshHealth();
        Log($"Found {screens.Length} monitor(s).");
    }

    private void SelectSecondaryMonitors()
    {
        _loading = true;

        foreach (DataGridViewRow row in _monitorGrid.Rows)
        {
            row.Cells["Use"].Value = row.Cells["Role"].Value?.ToString() == "Secondary";
            row.Cells["Status"].Value = row.Cells["Use"].Value is true ? "Ready" : "Ignored";
        }

        _loading = false;
        ApplySettingsFromUi(save: true);
        RefreshHealth();
        Log("Secondary monitors selected.");
    }

    private void SetAllMonitors(bool use)
    {
        _loading = true;

        foreach (DataGridViewRow row in _monitorGrid.Rows)
        {
            var isPrimary = row.Cells["Role"].Value?.ToString() == "Primary";
            var enabled = use && !(_skipPrimaryBox.Checked && isPrimary);
            row.Cells["Use"].Value = enabled;
            row.Cells["Status"].Value = enabled ? "Ready" : "Ignored";
        }

        _loading = false;
        ApplySettingsFromUi(save: true);
        RefreshHealth();
        Log(use ? "All allowed monitors selected." : "No monitors selected.");
    }

    private async void ToggleWall()
    {
        if (_running)
        {
            StopWall();
            return;
        }

        ApplySettingsFromUi(save: true);

        var check = RunHealthCheck(showMessage: false);
        if (!check.Ok)
        {
            MessageBox.Show(this, check.Message, "TrailerWall needs attention", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            Log("Start blocked: " + check.Message.Replace(Environment.NewLine, " "));
            return;
        }

        try
        {
            _running = true;
            _toggleButton.Text = "Stop Wall  (F8)";
            SetState("STARTING", "Starting VLC windows...");
            SetSelectedMonitorStatuses("Queued");

            await _controller.StartAsync(_settings);

            SetState("RUNNING", "Trailer wall is running.");
            SetSelectedMonitorStatuses("Running");
        }
        catch (Exception ex)
        {
            _running = false;
            _toggleButton.Text = "Start Wall  (F8)";
            SetState("ERROR", ex.Message);
            Log("Error: " + ex);
            MessageBox.Show(this, ex.Message, "TrailerWall error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            RefreshHealth();
        }
    }

    private void StopWall()
    {
        ApplySettingsFromUi(save: true);
        _controller.Stop(_settings);
        _running = false;
        _toggleButton.Text = "Start Wall  (F8)";
        SetState(_settings.ShowOfflineAfterStop ? "OFFLINE" : "READY", _settings.ShowOfflineAfterStop ? "Stopped. Offline screens are showing." : "Stopped.");
        SetSelectedMonitorStatuses(_settings.ShowOfflineAfterStop ? "Offline" : "Stopped");
        RefreshHealth();
    }

    private void EmergencyStop()
    {
        _controller.EmergencyStop();
        _running = false;
        _toggleButton.Text = "Start Wall  (F8)";
        SetState("STOPPED", "VLC and status screens closed.");
        SetSelectedMonitorStatuses("Stopped");
        Log("Emergency stop complete.");
        RefreshHealth();
    }

    private HealthCheckResult RunHealthCheck(bool showMessage)
    {
        ApplySettingsFromUi(save: false);

        var problems = new List<string>();

        if (!Directory.Exists(_settings.TrailerFolder))
        {
            problems.Add("Trailer folder does not exist.");
        }
        else if (CountVideos(_settings.TrailerFolder) == 0)
        {
            problems.Add("Trailer folder has no video files.");
        }

        if (!File.Exists(_settings.VlcPath))
        {
            problems.Add("VLC path is wrong. Use Find VLC or Browse.");
        }

        if (_settings.SelectedMonitorDeviceNames.Count == 0)
        {
            problems.Add("No monitors are selected.");
        }

        var result = problems.Count == 0
            ? new HealthCheckResult(true, "Everything looks ready.")
            : new HealthCheckResult(false, string.Join(Environment.NewLine, problems));

        if (showMessage)
        {
            MessageBox.Show(
                this,
                result.Message,
                result.Ok ? "TrailerWall check passed" : "TrailerWall needs attention",
                MessageBoxButtons.OK,
                result.Ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        Log(result.Ok ? "Health check passed." : "Health check found: " + result.Message.Replace(Environment.NewLine, " "));
        RefreshHealth();
        return result;
    }

    private void RefreshHealth()
    {
        if (_folderValue is null)
        {
            return;
        }

        var folderExists = Directory.Exists(_folderBox.Text.Trim());
        var vlcExists = File.Exists(_vlcBox.Text.Trim());
        var videos = folderExists ? CountVideos(_folderBox.Text.Trim()) : 0;
        var selected = 0;

        foreach (DataGridViewRow row in _monitorGrid.Rows)
        {
            if (row.Cells["Use"].Value is true)
            {
                selected++;
            }
        }

        _folderValue.Text = folderExists ? "OK" : "Missing";
        _folderValue.ForeColor = folderExists ? Good : Bad;
        _vlcValue.Text = vlcExists ? "OK" : "Missing";
        _vlcValue.ForeColor = vlcExists ? Good : Bad;
        _videoCountValue.Text = videos.ToString();
        _videoCountValue.ForeColor = videos > 0 ? Good : Warn;
        _monitorCountValue.Text = selected.ToString();
        _monitorCountValue.ForeColor = selected > 0 ? Good : Bad;
        _hotkeyValue.Text = _hotkeyRegistered ? "F8" : "Button";
        _hotkeyValue.ForeColor = _hotkeyRegistered ? Good : Warn;
    }

    private void SetState(string state, string detail)
    {
        _stateValue.Text = state;
        _stateValue.ForeColor = state switch
        {
            "RUNNING" => Good,
            "READY" => Good,
            "OFFLINE" => Warn,
            "STARTING" => Accent,
            "ERROR" => Bad,
            _ => Color.White,
        };

        Text = $"TrailerWall Control Panel - {detail}";
    }

    private void SetSelectedMonitorStatuses(string text)
    {
        foreach (DataGridViewRow row in _monitorGrid.Rows)
        {
            if (row.Cells["Use"].Value is true)
            {
                row.Cells["Status"].Value = text;
            }
        }
    }

    private void SetMonitorStatus(string deviceName, string text)
    {
        if (_monitorRows.TryGetValue(deviceName, out var row) && row >= 0 && row < _monitorGrid.Rows.Count)
        {
            _monitorGrid.Rows[row].Cells["Status"].Value = text;
        }
    }

    private void Log(string message)
    {
        if (_logBox is null || _logBox.IsDisposed)
        {
            return;
        }

        var line = $"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}";
        _logBox.AppendText(line);
    }

    private void BrowseFolder(object? sender, EventArgs e)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Choose your trailers folder",
            SelectedPath = Directory.Exists(_folderBox.Text)
                ? _folderBox.Text
                : Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _folderBox.Text = dialog.SelectedPath;
            ApplySettingsFromUi(save: true);
            RefreshHealth();
            Log("Trailer folder changed.");
        }
    }

    private void BrowseVlc(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Choose vlc.exe",
            Filter = "VLC executable|vlc.exe|Executables|*.exe|All files|*.*",
            FileName = File.Exists(_vlcBox.Text) ? _vlcBox.Text : "vlc.exe",
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _vlcBox.Text = dialog.FileName;
            ApplySettingsFromUi(save: true);
            RefreshHealth();
            Log("VLC path changed.");
        }
    }

    private void AutoFindVlc()
    {
        var vlc = AppSettings.FindVlc();

        if (vlc is null)
        {
            MessageBox.Show(this, "I could not find VLC automatically. Use Browse and choose vlc.exe.", "TrailerWall", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            Log("Could not find VLC automatically.");
            return;
        }

        _vlcBox.Text = vlc;
        ApplySettingsFromUi(save: true);
        RefreshHealth();
        Log("VLC found: " + vlc);
    }

    private static void OpenFolder(string path)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = path,
            UseShellExecute = true,
        });
    }

    private void OnClosing(object? sender, FormClosingEventArgs e)
    {
        ApplySettingsFromUi(save: true);

        if (_hotkeyRegistered)
        {
            UnregisterHotKey(Handle, 1);
        }

        _statusTimer.Stop();
        _controller.Dispose();
    }

    private static int CountVideos(string folder)
    {
        try
        {
            return Directory.EnumerateFiles(folder, "*.*", SearchOption.TopDirectoryOnly)
                .Count(file => AppSettings.VideoExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase));
        }
        catch
        {
            return 0;
        }
    }

    private static Label Label(string text, int top = 0)
    {
        return new Label
        {
            Text = text,
            AutoSize = true,
            ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 10),
            Margin = new Padding(0, top, 0, 4),
        };
    }

    private static Control Field(string text, Control input)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 1,
            RowCount = 2,
            AutoSize = true,
            Margin = new Padding(0, 14, 14, 0),
        };
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.Controls.Add(Label(text));
        input.Dock = DockStyle.Top;
        panel.Controls.Add(input);
        return panel;
    }

    private static NumericUpDown NumberBox(int min, int max, int increment)
    {
        return new NumericUpDown
        {
            Minimum = min,
            Maximum = max,
            Increment = increment,
            Dock = DockStyle.Top,
        };
    }

    private static CheckBox DarkCheckBox(string text)
    {
        return new CheckBox
        {
            Text = text,
            AutoSize = true,
            ForeColor = Color.FromArgb(222, 228, 240),
            Margin = new Padding(0, 6, 18, 6),
        };
    }

    private static Button AccentButton(string text)
    {
        return new Button
        {
            Text = text,
            Dock = DockStyle.Fill,
            FlatStyle = FlatStyle.Flat,
            BackColor = Accent,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 11, FontStyle.Bold),
            Margin = new Padding(8, 4, 0, 4),
        };
    }

    private static Button SecondaryButton(string text)
    {
        return new Button
        {
            Text = text,
            Height = 32,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(42, 51, 66),
            ForeColor = Color.White,
            Margin = new Padding(4),
            AutoSize = true,
            MinimumSize = new Size(86, 32),
        };
    }

    private static void ApplyTheme(Control control)
    {
        control.BackColor = Color.FromArgb(18, 23, 32);
        control.ForeColor = Color.FromArgb(222, 228, 240);

        foreach (Control child in control.Controls)
        {
            ApplyTheme(child);
        }
    }

    private static decimal Clamp(int value, NumericUpDown box)
    {
        return Math.Max(box.Minimum, Math.Min(box.Maximum, value));
    }

    private static readonly Color Accent = Color.FromArgb(68, 123, 255);
    private static readonly Color Good = Color.FromArgb(65, 214, 143);
    private static readonly Color Warn = Color.FromArgb(245, 188, 78);
    private static readonly Color Bad = Color.FromArgb(255, 99, 116);

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, int fsModifiers, Keys vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}

public sealed class TrailerWallController : IDisposable
{
    private readonly List<Process> _vlcProcesses = [];
    private readonly List<Form> _statusScreens = [];

    public event EventHandler<string>? StateChanged;
    public event EventHandler<MonitorStatus>? MonitorStatusChanged;

    public async Task StartAsync(AppSettings settings)
    {
        CloseStatusScreens();
        StopVlcOnly();

        var monitors = GetTargetScreens(settings).ToList();

        if (monitors.Count == 0)
        {
            throw new InvalidOperationException("No monitors selected.");
        }

        StateChanged?.Invoke(this, $"Preparing {monitors.Count} monitor(s).");

        foreach (var screen in monitors)
        {
            ShowStatusScreen(settings.StartingMessage, screen.Bounds, settings);
            MonitorStatusChanged?.Invoke(this, new MonitorStatus(screen.DeviceName, ScreenName(screen), "Starting screen"));
        }

        foreach (var screen in monitors)
        {
            MonitorStatusChanged?.Invoke(this, new MonitorStatus(screen.DeviceName, ScreenName(screen), "Launching VLC"));
            StateChanged?.Invoke(this, $"Launching VLC on {ScreenName(screen)}.");

            var process = StartVlc(settings);
            _vlcProcesses.Add(process);

            await Task.Delay(settings.StartupDelayMs);

            var handle = await WaitForMainWindowAsync(process, TimeSpan.FromSeconds(settings.WindowTimeoutSeconds));

            if (handle == IntPtr.Zero)
            {
                MonitorStatusChanged?.Invoke(this, new MonitorStatus(screen.DeviceName, ScreenName(screen), "No VLC window found"));
                continue;
            }

            MonitorStatusChanged?.Invoke(this, new MonitorStatus(screen.DeviceName, ScreenName(screen), "Moving window"));
            MoveWindowToScreen(handle, screen.Bounds);

            await Task.Delay(settings.FullscreenDelayMs);
            SetForegroundWindow(handle);
            await Task.Delay(250);

            SendKeys.SendWait("f");
            MonitorStatusChanged?.Invoke(this, new MonitorStatus(screen.DeviceName, ScreenName(screen), "Running"));
        }

        await Task.Delay(700);
        CloseStatusScreens();
        StateChanged?.Invoke(this, "Trailer wall is running.");
    }

    public void Stop(AppSettings settings)
    {
        StopVlcOnly();

        if (settings.ShowOfflineAfterStop)
        {
            ShowOfflineScreens(settings);
        }
        else
        {
            CloseStatusScreens();
        }

        StateChanged?.Invoke(this, "Stopped.");
    }

    public void EmergencyStop()
    {
        StopVlcOnly();
        CloseStatusScreens();
        StateChanged?.Invoke(this, "Emergency stop complete.");
    }

    public void ShowOfflineScreens(AppSettings settings)
    {
        CloseStatusScreens();

        foreach (var screen in GetTargetScreens(settings))
        {
            ShowStatusScreen(settings.OfflineMessage, screen.Bounds, settings);
            MonitorStatusChanged?.Invoke(this, new MonitorStatus(screen.DeviceName, ScreenName(screen), "Offline"));
        }
    }

    public void ShowStartingScreens(AppSettings settings)
    {
        CloseStatusScreens();

        foreach (var screen in GetTargetScreens(settings))
        {
            ShowStatusScreen(settings.StartingMessage, screen.Bounds, settings);
            MonitorStatusChanged?.Invoke(this, new MonitorStatus(screen.DeviceName, ScreenName(screen), "Starting screen"));
        }
    }

    public void CloseStatusScreens()
    {
        foreach (var form in _statusScreens.ToArray())
        {
            try
            {
                if (!form.IsDisposed)
                {
                    form.Close();
                }
            }
            catch
            {
                // Best effort cleanup.
            }
        }

        _statusScreens.Clear();
    }

    public void Dispose()
    {
        StopVlcOnly();
        CloseStatusScreens();
    }

    private void StopVlcOnly()
    {
        foreach (var process in _vlcProcesses.ToArray())
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch
            {
                // Best effort cleanup.
            }
        }

        _vlcProcesses.Clear();
    }

    private static IEnumerable<Screen> GetTargetScreens(AppSettings settings)
    {
        foreach (var screen in Screen.AllScreens)
        {
            if (settings.SkipPrimaryMonitor && screen.Primary)
            {
                continue;
            }

            if (settings.SelectedMonitorDeviceNames.Count > 0 &&
                !settings.SelectedMonitorDeviceNames.Contains(screen.DeviceName))
            {
                continue;
            }

            yield return screen;
        }
    }

    private static Process StartVlc(AppSettings settings)
    {
        var args = new List<string>
        {
            Quote(settings.TrailerFolder),
            "--no-one-instance",
            "--no-qt-privacy-ask",
        };

        if (settings.Loop)
        {
            args.Add("--loop");
        }

        if (settings.Random)
        {
            args.Add("--random");
        }

        if (settings.HideVideoTitle)
        {
            args.Add("--no-video-title-show");
        }

        if (settings.NoAudio)
        {
            args.Add("--no-audio");
        }

        if (settings.KeepVideoOnTop)
        {
            args.Add("--video-on-top");
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = settings.VlcPath,
            Arguments = string.Join(" ", args),
            UseShellExecute = false,
        };

        return Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start VLC.");
    }

    private static async Task<IntPtr> WaitForMainWindowAsync(Process process, TimeSpan timeout)
    {
        var start = DateTime.UtcNow;

        while (DateTime.UtcNow - start < timeout)
        {
            if (process.HasExited)
            {
                return IntPtr.Zero;
            }

            process.Refresh();

            if (process.MainWindowHandle != IntPtr.Zero)
            {
                return process.MainWindowHandle;
            }

            await Task.Delay(250);
        }

        return IntPtr.Zero;
    }

    private static void MoveWindowToScreen(IntPtr handle, Rectangle bounds)
    {
        ShowWindow(handle, SW_RESTORE);
        SetWindowPos(handle, HWND_TOP, bounds.Left, bounds.Top, bounds.Width, bounds.Height, SWP_SHOWWINDOW);
    }

    private void ShowStatusScreen(string text, Rectangle bounds, AppSettings settings)
    {
        var form = new Form
        {
            StartPosition = FormStartPosition.Manual,
            FormBorderStyle = FormBorderStyle.None,
            Bounds = bounds,
            BackColor = Color.Black,
            TopMost = true,
            ShowInTaskbar = false,
            KeyPreview = true,
        };

        var label = new Label
        {
            Dock = DockStyle.Fill,
            Text = text,
            ForeColor = Color.White,
            BackColor = Color.Black,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", settings.StatusFontSize, FontStyle.Bold),
            AutoEllipsis = true,
        };

        form.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                form.Close();
            }
        };

        form.Controls.Add(label);
        form.Show();
        _statusScreens.Add(form);
    }

    private static string ScreenName(Screen screen)
    {
        return screen.Primary ? "Primary monitor" : "Secondary monitor";
    }

    private static string Quote(string value)
    {
        return "\"" + value.Replace("\"", "\\\"") + "\"";
    }

    private const int SW_RESTORE = 9;
    private const int SWP_SHOWWINDOW = 0x0040;
    private static readonly IntPtr HWND_TOP = IntPtr.Zero;

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}

public sealed class AppSettings
{
    public string TrailerFolder { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
        "trailers");
    public string VlcPath { get; set; } = FindVlc() ?? @"C:\Program Files\VideoLAN\VLC\vlc.exe";
    public string OfflineMessage { get; set; } = "TrailerSystem: Offline";
    public string StartingMessage { get; set; } = "TrailerSystem: Starting...";
    public bool Random { get; set; } = true;
    public bool Loop { get; set; } = true;
    public bool SkipPrimaryMonitor { get; set; } = true;
    public bool ShowOfflineOnLaunch { get; set; } = true;
    public bool ShowOfflineAfterStop { get; set; } = true;
    public bool NoAudio { get; set; }
    public bool KeepVideoOnTop { get; set; } = true;
    public bool HideVideoTitle { get; set; } = true;
    public int StartupDelayMs { get; set; } = 1000;
    public int FullscreenDelayMs { get; set; } = 700;
    public int WindowTimeoutSeconds { get; set; } = 12;
    public int StatusFontSize { get; set; } = 48;
    public HashSet<string> SelectedMonitorDeviceNames { get; set; } = [];

    public static readonly string[] VideoExtensions =
    [
        ".mp4",
        ".mkv",
        ".avi",
        ".mov",
        ".wmv",
        ".m4v",
        ".webm",
        ".mpg",
        ".mpeg",
        ".ts",
    ];

    [JsonIgnore]
    public static string SettingsDirectory
    {
        get
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "TrailerWall");

            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    [JsonIgnore]
    private static string SettingsPath => Path.Combine(SettingsDirectory, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
            {
                return new AppSettings();
            }

            var json = File.ReadAllText(SettingsPath);
            return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save()
    {
        var json = JsonSerializer.Serialize(this, new JsonSerializerOptions
        {
            WriteIndented = true,
        });

        File.WriteAllText(SettingsPath, json);
    }

    public static string? FindVlc()
    {
        var candidates = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "VideoLAN", "VLC", "vlc.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "VideoLAN", "VLC", "vlc.exe"),
            @"C:\Program Files\VideoLAN\VLC\vlc.exe",
            @"C:\Program Files (x86)\VideoLAN\VLC\vlc.exe",
        };

        return candidates.FirstOrDefault(File.Exists);
    }
}

public sealed record MonitorStatus(string DeviceName, string Name, string Text);

public sealed record HealthCheckResult(bool Ok, string Message);
