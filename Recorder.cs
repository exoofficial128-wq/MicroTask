using System.Diagnostics;
using System.Runtime.InteropServices;
using static MicroTask.Native;
namespace MicroTask;

sealed class Recorder : IDisposable
{
    readonly HookProc _key, _mouse; // fields keep the delegates alive
    IntPtr _kh, _mh;
    readonly Stopwatch _clock = new();
    List<Ev> _events = new();
    RawWindow _raw;
    Point? _start;
    public Func<Keys, bool> IsHotkey = _ => false;
    public bool Active => _kh != IntPtr.Zero;

    public Recorder() { _key = OnKey; _mouse = OnMouse; }

    public void Start()
    {
        _events = new();
        // unknown if recording was started by clicking MicroTask; the first recorded mouse event is used then
        _start = Own(WindowFromPoint(Cursor.Position)) ? null : Cursor.Position;
        _clock.Restart();
        var mod = GetModuleHandle(null);
        _kh = SetWindowsHookEx(13, _key, mod, 0);
        _mh = SetWindowsHookEx(14, _mouse, mod, 0);
        if (_kh == IntPtr.Zero || _mh == IntPtr.Zero) { Dispose(); throw new InvalidOperationException("Could not install input hooks."); }
        // Raw Input gives physical deltas: cursor repositioning and recentering (SetCursorPos) never show up here.
        try { _raw = new RawWindow((dx, dy) => { if (!Own(WindowFromPoint(Cursor.Position))) Add(4, dx, dy, 0, 0); }); }
        catch { Dispose(); throw; }
    }

    public List<Ev> Stop()
    {
        Dispose();
        var list = Clean(_events);
        if (list.Count > 0 && _start is Point p) list.Insert(0, new Ev(0, p.X, p.Y, 0, 0, 0)); // where the cursor began
        return list;
    }

    public void Dispose()
    {
        if (_kh != IntPtr.Zero) UnhookWindowsHookEx(_kh);
        if (_mh != IntPtr.Zero) UnhookWindowsHookEx(_mh);
        _kh = _mh = IntPtr.Zero;
        _raw?.Dispose();
        _raw = null;
    }

    sealed class RawWindow : NativeWindow, IDisposable
    {
        readonly Action<int, int> _moved;
        public RawWindow(Action<int, int> moved)
        {
            _moved = moved;
            CreateHandle(new CreateParams());
            if (!Register(0x100, Handle)) // RIDEV_INPUTSINK: receive while in background
            {
                DestroyHandle();
                throw new InvalidOperationException("Could not register for raw mouse input.");
            }
        }
        static bool Register(int flags, IntPtr target) => RegisterRawInputDevices(
            new[] { new RawDevice { Page = 1, Usage = 2, Flags = flags, Target = target } }, 1, Marshal.SizeOf<RawDevice>());
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0xFF) // WM_INPUT
            {
                int size = Marshal.SizeOf<RawMouse>();
                if (GetRawInputData(m.LParam, 0x10000003, out var r, ref size, 8 + 2 * IntPtr.Size) > 0
                    && r.Type == 0 && (r.Flags & 1) == 0 && (r.X != 0 || r.Y != 0)) _moved(r.X, r.Y);
            }
            base.WndProc(ref m);
        }
        public void Dispose() { Register(1, IntPtr.Zero); DestroyHandle(); } // RIDEV_REMOVE
    }

    static bool Own(IntPtr h) { GetWindowThreadProcessId(h, out int pid); return pid == Environment.ProcessId; }
    void Add(byte type, int x, int y, int data, int flags) =>
        _events.Add(new Ev(type, x, y, data, flags, _clock.Elapsed.Ticks / 10));

    IntPtr OnKey(int code, IntPtr w, IntPtr l)
    {
        if (code >= 0 && !Own(GetForegroundWindow()))
        {
            var k = Marshal.PtrToStructure<KeyHook>(l);
            var combo = (Keys)k.Vk;
            if (GetAsyncKeyState(0x11) < 0) combo |= Keys.Control;
            if (GetAsyncKeyState(0x12) < 0) combo |= Keys.Alt;
            if (GetAsyncKeyState(0x10) < 0) combo |= Keys.Shift;
            if (k.Vk != 0xE7 && !IsHotkey(combo))
                Add(3, k.Scan, 0, k.Vk, (k.Flags & 1) | ((k.Flags & 0x80) != 0 ? 2 : 0));
        }
        return CallNextHookEx(_kh, code, w, l);
    }

    IntPtr OnMouse(int code, IntPtr w, IntPtr l)
    {
        if (code >= 0)
        {
            var m = Marshal.PtrToStructure<MouseHook>(l);
            int msg = (int)w;
            if (!Own(WindowFromPoint(m.Pt)))
            {
                int button = msg switch { 0x201 => 2, 0x202 => 4, 0x204 => 8, 0x205 => 16, 0x207 => 32, 0x208 => 64, _ => 0 };
                if (msg == 0x200) Add(0, m.Pt.X, m.Pt.Y, 0, 0);
                else if (button != 0) Add(1, m.Pt.X, m.Pt.Y, button, 0);
                else if (msg == 0x20A) Add(2, m.Pt.X, m.Pt.Y, (short)(m.Data >> 16), 0);
            }
        }
        return CallNextHookEx(_mh, code, w, l);
    }

    // Drops half key presses, such as the hotkey's Ctrl+Alt at the start and end.
    static List<Ev> Clean(List<Ev> src)
    {
        var keep = new bool[src.Count];
        var open = new Dictionary<int, List<int>>();
        for (int i = 0; i < src.Count; i++)
        {
            var e = src[i];
            if (e.Type != 3) { keep[i] = true; continue; }
            if ((e.Flags & 2) == 0)
            {
                if (!open.TryGetValue(e.Data, out var l)) open[e.Data] = l = new();
                l.Add(i);
            }
            else if (open.Remove(e.Data, out var downs)) { foreach (var d in downs) keep[d] = true; keep[i] = true; }
        }
        return src.Where((_, i) => keep[i]).ToList();
    }
}
