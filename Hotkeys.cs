using static MicroTask.Native;
namespace MicroTask;

static class Hotkeys
{
    public static bool Register(IntPtr window, int id, Keys k)
    {
        UnregisterHotKey(window, id);
        if (k == Keys.None) return true;
        int mods = 0x4000; // no auto-repeat
        if (k.HasFlag(Keys.Alt)) mods |= 1;
        if (k.HasFlag(Keys.Control)) mods |= 2;
        if (k.HasFlag(Keys.Shift)) mods |= 4;
        return RegisterHotKey(window, id, mods, (int)(k & Keys.KeyCode));
    }

    public static string Name(Keys k) => k == Keys.None ? "none" : new KeysConverter().ConvertToString(k);
}

// Waits for one key or combination. Null = cancelled, None = clear.
sealed class KeyCapture : Form
{
    Keys? _result;
    KeyCapture()
    {
        Text = "Press a key"; FormBorderStyle = FormBorderStyle.FixedToolWindow; StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(360 * DeviceDpi / 96, 70 * DeviceDpi / 96); TopMost = true;
        BackColor = Theme.Back; ForeColor = Theme.Fore;
        Controls.Add(new Label { Text = "Press any key or combination\nBackspace = clear, Esc = cancel", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter });
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if ((keyData & Keys.KeyCode) is Keys.ControlKey or Keys.Menu or Keys.ShiftKey or Keys.LWin or Keys.RWin) return true;
        if (keyData != Keys.Escape) _result = keyData is Keys.Back or Keys.Delete ? Keys.None : keyData;
        Close();
        return true;
    }
    public static Keys? Ask(IWin32Window owner)
    {
        using var f = new KeyCapture();
        f.ShowDialog(owner);
        return f._result;
    }
}

sealed class HotkeyWindow : Form
{
    static readonly string[] Actions = { "Record / stop recording", "Play", "Stop", "Repeat on/off", "Save", "Open", "Compile to EXE", "Always on top" };

    public HotkeyWindow(Keys[] binds)
    {
        float s = DeviceDpi / 96f;
        Text = "Hotkeys"; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen; TopMost = true;
        ClientSize = new Size((int)(320 * s), (int)(350 * s));
        BackColor = Theme.Back; ForeColor = Theme.Fore;
        var buttons = new Button[Actions.Length];
        Button Make(int y)
        {
            var b = new Button { Bounds = new Rectangle((int)(10 * s), (int)(y * s), (int)(300 * s), (int)(28 * s)), FlatStyle = FlatStyle.Flat, BackColor = Theme.Surface };
            b.FlatAppearance.BorderColor = Theme.Border;
            Controls.Add(b);
            return b;
        }
        void Relabel() { for (int i = 0; i < buttons.Length; i++) buttons[i].Text = Actions[i] + ":  " + Hotkeys.Name(binds[i]); }
        for (int i = 0; i < Actions.Length; i++)
        {
            int n = i;
            buttons[n] = Make(8 + n * 32);
            buttons[n].Click += (_, _) =>
            {
                if (KeyCapture.Ask(this) is not Keys k) return;
                for (int j = 0; j < binds.Length; j++) if (k != Keys.None && binds[j] == k) binds[j] = Keys.None;
                binds[n] = k;
                if (binds[2] == Keys.None) binds[2] = Settings.Defaults()[2]; // Stop must always have a key
                Relabel();
            };
        }
        Make(266).Text = "Reset to defaults";
        Controls[Controls.Count - 1].Click += (_, _) => { Settings.Defaults().CopyTo(binds, 0); Relabel(); };
        Controls.Add(new Label { Text = "Click an action to change its key. A single key (like F8 or P) stops working in other apps while MicroTask is open.",
            ForeColor = Theme.Dim, Bounds = new Rectangle((int)(10 * s), (int)(300 * s), (int)(300 * s), (int)(46 * s)) });
        Relabel();
    }
}
