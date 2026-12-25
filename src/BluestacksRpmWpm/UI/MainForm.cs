using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BluestacksRpmWpm;

public sealed class MainForm : Form
{
    private readonly EspConfig _cfg = new();
    private readonly OverlayForm _overlay;
    private readonly System.Windows.Forms.Timer _uiTimer;
    private readonly Label _statusLbl;
    private readonly Button _connectBtn;
    private readonly ComboBox _gameCombo;
    private bool _workerRunning = true;

    public MainForm()
    {
        Text = "BlueStacks 5 ESP Tester (C# .NET 4.8)";
        Size = new Size(420, 680);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(14, 17, 25);
        ForeColor = Color.FromArgb(226, 232, 240);
        Font = new Font("Segoe UI", 9.5f);

        _overlay = new OverlayForm(_cfg);
        _overlay.Show();

        var title = new Label
        {
            Text = "SMARTY C# ESP CHECKER",
            Font = new Font("Segoe UI", 13f, FontStyle.Bold),
            ForeColor = Color.FromArgb(56, 189, 248),
            Location = new Point(20, 16),
            AutoSize = true
        };
        Controls.Add(title);

        _gameCombo = new ComboBox
        {
            Location = new Point(20, 52),
            Width = 175,
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Color.FromArgb(24, 29, 42),
            ForeColor = Color.White
        };
        _gameCombo.Items.AddRange(new object[] { "FF V7A (Normal)", "FF Max" });
        _gameCombo.SelectedIndex = 0;
        _gameCombo.SelectedIndexChanged += (_, _) => _cfg.IsFfMax = _gameCombo.SelectedIndex == 1;
        Controls.Add(_gameCombo);

        _connectBtn = new Button
        {
            Text = "Connect BlueStacks",
            Location = new Point(205, 50),
            Size = new Size(180, 28),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(37, 99, 235),
            ForeColor = Color.White
        };
        _connectBtn.FlatAppearance.BorderSize = 0;
        _connectBtn.Click += async (_, _) => await ConnectAsync();
        Controls.Add(_connectBtn);

        _statusLbl = new Label
        {
            Text = "Status: Disconnected",
            Location = new Point(20, 88),
            Size = new Size(370, 38),
            ForeColor = Color.FromArgb(148, 163, 184)
        };
        Controls.Add(_statusLbl);

        int y = 136;
        AddToggle("Master ESP", true, v => _cfg.MasterEsp = v, ref y);
        AddToggle("Snaplines (Top)", true, v => _cfg.Snaplines = v, ref y);
        AddToggle("Glow Lines", false, v => _cfg.GlowLines = v, ref y);
        AddToggle("Rainbow Lines", false, v => _cfg.RainbowLines = v, ref y);
        AddToggle("Corner Box", true, v => _cfg.BoxEnabled = v, ref y);
        AddToggle("Filled Box", false, v => _cfg.FilledBox = v, ref y);
        AddToggle("Skeleton", false, v => _cfg.Skeleton = v, ref y);
        AddToggle("Health Bar", true, v => _cfg.HealthBar = v, ref y);
        AddToggle("Player Name", true, v => _cfg.ShowName = v, ref y);
        AddToggle("Distance (m)", true, v => _cfg.ShowDistance = v, ref y);
        AddToggle("Weapon Name", true, v => _cfg.ShowWeapon = v, ref y);
        AddToggle("Player Level", false, v => _cfg.ShowLevel = v, ref y);
        AddToggle("Player ID", false, v => _cfg.ShowId = v, ref y);
        AddToggle("Moco Triangle", false, v => _cfg.MocoTriangle = v, ref y);
        AddToggle("Enemy Stats", false, v => _cfg.ShowNearEnemyCount = v, ref y);
        AddToggle("Head Dot", true, v => _cfg.HeadDot = v, ref y);
        AddToggle("Show Bots", true, v => _cfg.ShowBots = v, ref y);

        var distLbl = new Label { Text = "Max Distance: 500m", Location = new Point(20, y + 6), AutoSize = true };
        var distBar = new TrackBar
        {
            Location = new Point(16, y + 28),
            Width = 370,
            Minimum = 50,
            Maximum = 500,
            Value = 500,
            TickStyle = TickStyle.None
        };
        distBar.Scroll += (_, _) =>
        {
            _cfg.MaxDistance = distBar.Value;
            distLbl.Text = $"Max Distance: {distBar.Value}m";
        };
        Controls.Add(distLbl);
        Controls.Add(distBar);

        new Thread(() => EspData.DataLoop(_cfg, () => _workerRunning))
        {
            IsBackground = true,
            Priority = ThreadPriority.AboveNormal
        }.Start();

        new Thread(() =>
        {
            while (_workerRunning)
            {
                try
                {
                    if (_overlay.IsHandleCreated && !_overlay.IsDisposed)
                        _overlay.SyncToEmulator();
                }
                catch
                {
                }
                if (EspData.InMatch)
                    Thread.Sleep(0);
                else
                    Thread.Sleep(30);
            }
        })
        {
            IsBackground = true,
            Priority = ThreadPriority.AboveNormal
        }.Start();

        _uiTimer = new System.Windows.Forms.Timer { Interval = 200 };
        _uiTimer.Tick += (_, _) =>
        {
            if (BluestacksMemory.IsReady)
            {
                _statusLbl.Text = $"Connected | CR3 0x{BluestacksMemory.Cr3:X} | il2cpp 0x{EspData.Il2CppBase:X}\nInMatch: {EspData.InMatch} | Entities: {EspData.Entities.Count}";
            }
        };
        _uiTimer.Start();
    }

    private void AddToggle(string text, bool initial, Action<bool> onChange, ref int y)
    {
        var cb = new CheckBox
        {
            Text = text,
            Checked = initial,
            Location = new Point(22, y),
            AutoSize = true,
            ForeColor = Color.FromArgb(226, 232, 240)
        };
        cb.CheckedChanged += (_, _) => onChange(cb.Checked);
        Controls.Add(cb);
        y += 28;
    }

    private async Task ConnectAsync()
    {
        _connectBtn.Enabled = false;
        _statusLbl.Text = "Connecting to HD-Player.exe...";
        string pkg = _cfg.IsFfMax ? "com.dts.freefiremax" : "auto";
        bool ok = await Task.Run(() => BluestacksMemory.Setup(pkg));
        if (ok)
        {
            EspData.Il2CppBase = await Task.Run(() => BluestacksMemory.GetModuleBase("libil2cpp.so", 1));
            _statusLbl.ForeColor = Color.FromArgb(74, 222, 128);
        }
        else
        {
            _statusLbl.Text = "Failed: Run as Administrator with BlueStacks 5 + game open.";
            _statusLbl.ForeColor = Color.FromArgb(248, 113, 113);
        }
        _connectBtn.Enabled = true;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _workerRunning = false;
        _uiTimer.Stop();
        _overlay.Close();
        BluestacksMemory.Shutdown();
        base.OnFormClosed(e);
    }
}
