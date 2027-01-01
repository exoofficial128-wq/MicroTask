using System.Drawing.Drawing2D;
using static MicroTask.Native;
namespace MicroTask;

sealed class MainWindow : Form
{
    static readonly Color Back = Color.FromArgb(0x10, 0x10, 0x10), Fore = Color.FromArgb(0xEE, 0xEE, 0xEE),
        Dim = Color.FromArgb(0x92, 0x92, 0x92), Purple = Color.FromArgb(0x8B, 0x5C, 0xF6), Red = Color.FromArgb(0xEF, 0x44, 0x44);
    const string Filter = "MicroTask recording (*.mtsk)|*.mtsk";

    readonly Settings _settings = Settings.Load();
    readonly Recorder _recorder = new();
    readonly Player _player = new();
    readonly Bubble _bubble = new();
    readonly System.Windows.Forms.Timer _delay = new() { Interval = 350 };
    readonly Label _speed = new();
    readonly System.Windows.Forms.Timer _keepTop = new() { Interval = 500 };
    Func<(string, string, string)> _info;
    Control _hovered;
    readonly Label _status = new();
    readonly IconButton _rec, _play, _repeat, _save, _open, _gear;
    List<Ev> _events = new();
    bool _dirty, _modal;
    float _scale;

    public static GraphicsPath Round(Rectangle r, int radius)
    {
        var p = new GraphicsPath();
        int d = Math.Max(2, radius * 2);
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    int S(int v) => (int)Math.Round(v * _scale);

    public MainWindow()
    {
        Text = "MicroTask"; FormBorderStyle = FormBorderStyle.None; BackColor = Back; ForeColor = Fore;
        AutoScaleMode = AutoScaleMode.None; TopMost = _settings.TopMost; DoubleBuffered = true;
        Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath);
        ToolStripManager.Renderer = new DarkRenderer();
        _scale = DeviceDpi / 96f;
        ClientSize = new Size(S(320), S(104));
        Region = new Region(Round(new Rectangle(0, 0, Width, Height), S(9)));
        StartPosition = FormStartPosition.CenterScreen;
        var saved = new Rectangle(_settings.X, _settings.Y, Width, Height);
        if (Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(saved))) { StartPosition = FormStartPosition.Manual; Location = saved.Location; }

        var title = new Label { Text = "MicroTask", Font = new Font("Segoe UI", 10f), Bounds = new Rectangle(S(33), S(2), S(215), S(28)), TextAlign = ContentAlignment.MiddleLeft };
        title.MouseDown += (_, e) => Drag(e);
        MouseDown += (_, e) => { if (e.Y < S(32)) Drag(e); };
        Controls.Add(title);
        Add("\uE921", 258, 4, 26, 24, () => WindowState = FormWindowState.Minimized, () => ("\uE921", "Minimize", "Hide to the taskbar")).Flat = true;
        Add("\uE8BB", 288, 4, 26, 24, Close, () => ("\uE8BB", "Close", "Exit MicroTask")).Flat = true;

        _rec = Add("record", 10, 36, 40, 34, ToggleRecord, () => _recorder.Active
            ? ("stop", "Stop recording", Key(0)) : ("record", "Record", "Record mouse and keyboard  " + Key(0)));
        _play = Add("play", 62, 36, 40, 34, TogglePlay, () => _player.Active
            ? ("stop", "Stop", "Stop playback  " + Key(2)) : ("play", "Play", "Start playback of the recording  " + Key(1)));
        _repeat = Add("\uE8EE", 114, 36, 40, 34, ToggleRepeat, () => ("\uE8EE", "Repeat: " + (_settings.Repeat ? "On" : "Off"), "Loop playback until you stop it  " + Key(3)));
        _save = Add("\uE74E", 166, 36, 40, 34, () => SaveFile(), () => ("\uE74E", "Save", "Save the recording to a file  " + Key(4)));
        _open = Add("\uE838", 218, 36, 40, 34, OpenFile, () => ("\uE838", "Open", "Load a saved recording  " + Key(5)));
        _gear = Add("\uE713", 270, 36, 40, 34, ShowSettings, () => ("\uE713", "Settings", "Speed, hotkeys, always on top, Compile to EXE"));

        _status.Bounds = new Rectangle(S(18), S(79), S(214), S(22));
        _status.ForeColor = Dim; _status.TextAlign = ContentAlignment.MiddleLeft; _status.AutoEllipsis = true;
        _speed.Bounds = new Rectangle(S(236), S(79), S(74), S(22));
        _speed.ForeColor = Purple; _speed.TextAlign = ContentAlignment.MiddleRight; _speed.Cursor = Cursors.Hand;
        _speed.Padding = new Padding(0, 0, S(14), 0);
        _speed.Paint += (_, e) =>
        {
            using var pen = new Pen(Purple, S(1));
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.DrawLines(pen, new[] { new Point(S(64), S(10)), new Point(S(68), S(14)), new Point(S(72), S(10)) });
        };
        _speed.Click += (_, _) => { var menu = new ContextMenuStrip(); AddSpeeds(menu.Items); menu.Show(_speed, new Point(0, _speed.Height)); };
        Hover(_speed, () => ("play", "Speed", "Change playback speed"));
        Controls.Add(_status); Controls.Add(_speed);

        _delay.Tick += (_, _) =>
        {
            _delay.Stop();
            var (glyph, head, desc) = _info();
            _bubble.ShowFor(_hovered, glyph, head, desc);
        };
        _recorder.IsHotkey = k => k != Keys.None && (_settings.Binds.Contains(k) || (k & Keys.KeyCode) is Keys.Pause or Keys.Scroll);
        _player.Loop = _settings.Repeat;
        Refresh("Ready");
    }

    string Key(int i) => _settings.Binds[i] == Keys.None ? "" : "(" + Hotkeys.Name(_settings.Binds[i]) + ")";
    string SpeedText(double v) => v.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture) + "\u00D7";
    void Drag(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, 0xA1, 2, 0); } }
    void HideTip() { _delay.Stop(); _bubble.Hide(); }

    void Hover(Control c, Func<(string, string, string)> info)
    {
        c.MouseEnter += (_, _) => { _hovered = c; _info = info; _delay.Start(); };
        c.MouseLeave += (_, _) => HideTip();
        c.MouseDown += (_, _) => HideTip();
    }

    IconButton Add(string glyph, int x, int y, int w, int h, Action click, Func<(string, string, string)> info)
    {
        var b = new IconButton(glyph) { Bounds = new Rectangle(S(x), S(y), S(w), S(h)) };
        b.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) click(); };
        Hover(b, info);
        Controls.Add(b);
        return b;
    }

    void AddSpeeds(ToolStripItemCollection items)
    {
        foreach (var v in new[] { 0.5, 0.75, 1, 1.5, 2, 4, 8, 100 })
            items.Add(new ToolStripMenuItem(SpeedText(v), null, (_, _) => { _settings.Speed = v; Refresh("Speed set for next play"); }) { Checked = v == _settings.Speed });
        items.Add(new ToolStripMenuItem("Custom speed...", null, (_, _) =>
        {
            int chosen = AskNumber("Playback speed (1-100)", _settings.CustomSpeed, 100);
            if (chosen == 0) return;
            _settings.Speed = _settings.CustomSpeed = chosen;
            Refresh("Custom speed set");
        }));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var border = new Pen(Theme.Border);
        using var path = Round(new Rectangle(0, 0, Width - 1, Height - 1), S(9));
        g.DrawPath(border, path);
        g.DrawLine(border, 0, S(77), Width, S(77));
        using var logo = new Pen(Purple, 3.2f * _scale) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(logo, new[] { new Point(S(11), S(22)), new Point(S(14), S(10)), new Point(S(19), S(18)), new Point(S(24), S(10)), new Point(S(27), S(22)) });
        using var bar = new SolidBrush(_recorder.Active ? Red : Purple);
        g.FillRectangle(bar, S(10), S(83), S(3), S(14));
    }

    void Refresh(string text)
    {
        _status.Text = text;
        _speed.Text = SpeedText(_settings.Speed);
        _rec.Tint = _recorder.Active ? Red : null;
        _rec.Glyph = _recorder.Active ? "stop" : "record";
        _play.Tint = _player.Active ? Purple : null;
        _play.Glyph = _player.Active ? "stop" : "play";
        _repeat.Tint = _settings.Repeat ? Purple : null;
        _rec.Invalidate(); _play.Invalidate(); _repeat.Invalidate(); Invalidate();
    }

    void ToggleRecord()
    {
        if (_player.Active) return;
        if (_recorder.Active)
        {
            var result = _recorder.Stop();
            if (result.Count > 0) { _events = result; _dirty = true; }
            Refresh(result.Count > 0 ? $"Recorded {result.Count} events" : "Nothing recorded");
        }
        else if (ConfirmDiscard())
        {
            try { _recorder.Area = Bounds; _recorder.Start(); Refresh("Recording"); }
            catch (Exception e) { Error(e); }
        }
    }

    void TogglePlay()
    {
        if (_recorder.Active) return;
        if (_player.Active) { StopAll(); return; }
        if (_events.Count == 0) { Refresh("Nothing recorded"); return; }
        bool relative = _settings.Relative && !RecordingFile.LacksRelative(_events); // old files: absolute
        if (_recorder.Target != IntPtr.Zero) SetForegroundWindow(_recorder.Target);
        _player.Loops = _settings.Loops;
        _player.Start(_events, _settings.Speed, relative, _settings.SnapToStart, err =>
        {
            if (IsHandleCreated && !IsDisposed) BeginInvoke(() => { if (!_player.Active) { StopKeys(false); Refresh(err ?? "Playback finished"); } });
        });
        StopKeys(true);
        Refresh((relative ? "Playing relative" : "Playing") + (_settings.Repeat ? " (loop)" : ""));
    }

    void StopAll()
    {
        if (_recorder.Active) ToggleRecord();
        else if (_player.Active) { _player.Stop(); StopKeys(false); Refresh("Stopped"); }
    }

    void ToggleRepeat()
    {
        _settings.Repeat = _player.Loop = !_settings.Repeat;
        Refresh(_settings.Repeat ? "Repeat on" : "Repeat off");
    }

    // named Ask because Form already has a "Modal" property
    T Ask<T>(Func<T> show) { _modal = true; try { return show(); } finally { _modal = false; } }
    void Error(Exception e) { Ask(() => MessageBox.Show(this, e.Message, "MicroTask")); Refresh("Error"); }

    bool ConfirmDiscard()
    {
        if (!_dirty) return true;
        var r = Ask(() => MessageBox.Show(this, "Save the current recording first?", "MicroTask", MessageBoxButtons.YesNoCancel));
        return r == DialogResult.No || (r == DialogResult.Yes && SaveFile());
    }

    string AskPath(FileDialog d) { using (d) return Ask(() => d.ShowDialog(this)) == DialogResult.OK ? d.FileName : null; }

    bool SaveFile()
    {
        if (_recorder.Active || _events.Count == 0) { Refresh("Nothing to save"); return false; }
        var path = AskPath(new SaveFileDialog { Filter = Filter });
        if (path == null) return false;
        try { RecordingFile.Save(path, _events); _dirty = false; Refresh("Saved"); return true; }
        catch (Exception e) { Error(e); return false; }
    }

    void OpenFile()
    {
        if (_recorder.Active || _player.Active || !ConfirmDiscard()) return;
        var path = AskPath(new OpenFileDialog { Filter = Filter });
        if (path == null) return;
        try { _events = RecordingFile.Load(path); _dirty = false; _recorder.Target = IntPtr.Zero; Refresh($"Loaded {_events.Count} events"); }
        catch (Exception e) { Error(e); }
    }

    void Compile()
    {
        if (_recorder.Active || _events.Count == 0) { Refresh("Nothing to compile"); return; }
        bool relative = _settings.Relative && !RecordingFile.LacksRelative(_events); // old files: absolute
        var path = AskPath(new SaveFileDialog { Filter = "Program (*.exe)|*.exe" });
        if (path == null) return;
        try { ExeCompiler.Compile(path, new Job(_events, _settings.Speed, _settings.Repeat, _settings.Binds[2], relative, _settings.SnapToStart, _settings.Loops)); Refresh("EXE created"); }
        catch (Exception e) { Error(e); }
    }

    void ShowSettings()
    {
        var menu = new ContextMenuStrip();
        var speed = new ToolStripMenuItem("Speed");
        AddSpeeds(speed.DropDownItems);
        menu.Items.Add(speed);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripLabel("Mouse Movement Mode"));
        foreach (var mode in new[] { "Absolute", "Relative" })
            menu.Items.Add(new ToolStripMenuItem(mode == "Absolute" ? "Absolute Positioning" : "Relative Movement", null,
                (_, _) => { _settings.MouseMode = mode; _settings.Save(); Refresh(mode + " mouse mode"); })
                { Checked = _settings.Relative == (mode == "Relative") });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Snap cursor to start position", null,
            (_, _) => { _settings.SnapToStart = !_settings.SnapToStart; _settings.Save(); Refresh(_settings.SnapToStart ? "Cursor snap: on" : "Cursor snap: off"); })
            { Checked = _settings.SnapToStart });
        menu.Items.Add($"Playback loops: {_settings.Loops}...", null, (_, _) =>
        {
            int chosen = AskNumber("Number of playback loops", _settings.Loops, 100_000);
            if (chosen == 0) return;
            _settings.Loops = chosen;
            _settings.Save();
            Refresh($"Loops: {_settings.Loops}");
        });
        menu.Items.Add("Hotkeys...", null, (_, _) => ShowHotkeys());
        menu.Items.Add(new ToolStripMenuItem("Always on top", null, (_, _) => ToggleTop()) { Checked = _settings.TopMost });
        menu.Items.Add("Compile to EXE...", null, (_, _) => Compile());
        menu.Show(_gear, new Point(0, _gear.Height));
    }

    void ShowHotkeys()
    {
        if (_recorder.Active || _player.Active) { Refresh("Stop first"); return; }
        UnregisterKeys();
        Ask(() => { using var f = new HotkeyWindow(_settings.Binds); return f.ShowDialog(this); });
        _settings.Save();
        Refresh("Hotkeys updated");
        RegisterKeys();
    }

    // Playback may be holding Shift, Ctrl or Alt, so while playing also accept Stop with extra modifiers.
    void StopKeys(bool on)
    {
        // TinyTask's stop keys: Pause and Scroll Lock
        UnregisterHotKey(Handle, 200);
        UnregisterHotKey(Handle, 201);
        if (on) { RegisterHotKey(Handle, 200, 0, 0x13); RegisterHotKey(Handle, 201, 0, 0x91); }
        var k = _settings.Binds[2];
        int mods = (k.HasFlag(Keys.Alt) ? 1 : 0) | (k.HasFlag(Keys.Control) ? 2 : 0) | (k.HasFlag(Keys.Shift) ? 4 : 0);
        for (int m = 0; m < 16; m++)
        {
            UnregisterHotKey(Handle, 100 + m);
            if (on && (m | mods) == m && m != mods) RegisterHotKey(Handle, 100 + m, m | 0x4000, (int)(k & Keys.KeyCode));
        }
    }

    int AskNumber(string title, int value, int max)
    {
        using var f = new Form { Text = title, FormBorderStyle = FormBorderStyle.FixedToolWindow, StartPosition = FormStartPosition.CenterScreen,
            ClientSize = new Size(S(260), S(72)), TopMost = true, BackColor = Back, ForeColor = Fore };
        var box = new NumericUpDown { Minimum = 1, Maximum = max, Value = Math.Clamp(value, 1, max), Bounds = new Rectangle(S(10), S(10), S(240), S(24)) };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Bounds = new Rectangle(S(170), S(40), S(80), S(26)), FlatStyle = FlatStyle.Flat };
        f.Controls.Add(box);
        f.Controls.Add(ok);
        f.AcceptButton = ok;
        return Ask(() => f.ShowDialog(this)) == DialogResult.OK ? (int)box.Value : 0; // 0 = cancelled
    }

    void UnregisterKeys() { for (int i = 0; i < _settings.Binds.Length; i++) UnregisterHotKey(Handle, i); }

    void RegisterKeys()
    {
        var failed = Enumerable.Range(0, _settings.Binds.Length).Where(i => !Hotkeys.Register(Handle, i, _settings.Binds[i]))
            .Select(i => Hotkeys.Name(_settings.Binds[i])).ToList();
        if (failed.Count > 0) Refresh("Hotkey in use: " + string.Join(", ", failed));
    }

    void ToggleTop()
    {
        _settings.TopMost = !_settings.TopMost;
        _settings.Save();
        ApplyTop();
        Refresh(_settings.TopMost ? "Always on top: on" : "Always on top: off");
    }

    void ApplyTop()
    {
        TopMost = _settings.TopMost;
        // HWND_TOPMOST (-1) or HWND_NOTOPMOST (-2); keep size and position, never steal focus
        SetWindowPos(Handle, _settings.TopMost ? -1 : -2, 0, 0, 0, 0, 0x13);
    }

    // Borderless games and other topmost windows can cover us, so re-apply while another app has focus.
    void KeepOnTop()
    {
        if (!_settings.TopMost || _modal || _bubble.Visible) return;
        GetWindowThreadProcessId(GetForegroundWindow(), out int pid);
        if (pid != Environment.ProcessId) SetWindowPos(Handle, -1, 0, 0, 0, 0, 0x13);
    }

    protected override void OnShown(EventArgs e) { base.OnShown(e); RegisterKeys(); ApplyTop(); _keepTop.Tick += (_, _) => KeepOnTop(); _keepTop.Start(); }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x312 && !_modal)
        {
            int id = (int)m.WParam;
            if (id is 4 or 5 or 6) Activate(); // so the file dialog is in front
            switch (id)
            {
                case 0: ToggleRecord(); break;
                case 1: if (!_player.Active) TogglePlay(); break;
                case 2: StopAll(); break;
                case 3: ToggleRepeat(); break;
                case 4: SaveFile(); break;
                case 5: OpenFile(); break;
                case 6: Compile(); break;
                case 7: ToggleTop(); break;
                default: if (id >= 100) StopAll(); break;
            }
        }
        base.WndProc(ref m);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        HideTip();
        StopAll();
        if (e.CloseReason == CloseReason.UserClosing && !ConfirmDiscard()) { e.Cancel = true; return; }
        if (e.CloseReason != CloseReason.UserClosing && _dirty)
            try { RecordingFile.Save(Path.Combine(AppContext.BaseDirectory, $"autosave-{DateTime.Now:yyyyMMdd-HHmmss}.mtsk"), _events); } catch { }
        if (WindowState == FormWindowState.Normal) { _settings.X = Left; _settings.Y = Top; }
        _settings.Save();
        UnregisterKeys();
        _recorder.Dispose();
        base.OnFormClosing(e);
    }
}
