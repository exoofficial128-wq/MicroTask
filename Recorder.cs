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
    Thread _thread;
    Point? _start, _last;
    int _locked;
    readonly bool[] _held = new bool[256]; // keys already down when recording started
    public IntPtr Target; // window the recording was made in
    public Rectangle Area; // MicroTask's window
    public Func<Keys, bool> IsHotkey = _ => false;
    public bool Active => _thread != null;

    public Recorder() { _key = OnKey; _mouse = OnMouse; }

    // Capture runs on its own high-priority thread, so UI work can't delay events or their timestamps.
    public void Start()
    {
        _events = new();
        _last = null;
        _locked = 0;
        for (int key = 8; key < 256; key++) _held[key] = GetAsyncKeyState(key) < 0;
        var front = GetForegroundWindow();
        Target = Own(front) ? IntPtr.Zero : front;
        // unknown if recording was started by clicking MicroTask; the first recorded mouse event is used then
        _start = Own(WindowFromPoint(Cursor.Position)) ? null : Cursor.Position;
        _clock.Restart();
        using var ready = new ManualResetEventSlim();
        Exception error = null;
        _thread = new Thread(() =>
        {
            try
            {
                var mod = GetModuleHandle(null);
                _kh = SetWindowsHookEx(13, _key, mod, 0);
                _mh = SetWindowsHookEx(14, _mouse, mod, 0);
                if (_kh == IntPtr.Zero || _mh == IntPtr.Zero) throw new InvalidOperationException("Could not install input hooks.");
                _raw = new RawWindow(OnRaw);
            }
            catch (Exception e) { error = e; Uninstall(); ready.Set(); return; }
            ready.Set();
            Application.Run();
            Uninstall();
        }) { IsBackground = true, Priority = ThreadPriority.Highest };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        ready.Wait();
        if (error != null) { _thread = null; throw error; }
    }

    // Movement, buttons and wheel come from one Raw Input stream, so their order can't get mixed up.
    void OnRaw(RawMouse r)
    {
        if (Mine(Cursor.Position)) return;
        if ((r.Flags & 1) == 0 && (r.X != 0 || r.Y != 0)) Add(4, r.X, r.Y, 0, 0);
        for (int bit = 1; bit <= 32; bit <<= 1)
            if ((r.Buttons & bit) != 0) Add(5, 0, 0, bit << 1, 0); // raw bit -> SendInput flag
        // exact signed delta, so high-resolution wheels (steps under 120) keep their precision
        if ((r.Buttons & 0x400) != 0) Add(6, 0, 0, (short)(r.Buttons >> 16), 0); // vertical
        if ((r.Buttons & 0x800) != 0) Add(6, 0, 0, (short)(r.Buttons >> 16), 1); // horizontal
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
        if (_thread == null) return;
        PostMessage(_raw.Handle, 0x400, 0, 0); // ask the capture thread to exit
        _thread.Join(2000);
        _thread = null;
    }

    void Uninstall()
    {
        if (_kh != IntPtr.Zero) UnhookWindowsHookEx(_kh);
        if (_mh != IntPtr.Zero) UnhookWindowsHookEx(_mh);
        _kh = _mh = IntPtr.Zero;
        _raw?.Dispose();
        _raw = null;
    }

    sealed class RawWindow : NativeWindow, IDisposable
    {
        readonly Action<RawMouse> _input;
        public RawWindow(Action<RawMouse> input)
        {
            _input = input;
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
            if (m.Msg == 0x400) Application.ExitThread();
            if (m.Msg == 0xFF) // WM_INPUT
            {
                int size = Marshal.SizeOf<RawMouse>();
                if (GetRawInputData(m.LParam, 0x10000003, out var r, ref size, 8 + 2 * IntPtr.Size) > 0
                    && r.Type == 0) _input(r);
            }
            base.WndProc(ref m);
        }
        public void Dispose() { Register(1, IntPtr.Zero); DestroyHandle(); } // RIDEV_REMOVE
    }

    static bool Own(IntPtr h) { GetWindowThreadProcessId(h, out int pid); return pid == Environment.ProcessId; }
    // WindowFromPoint can be slow with a busy game, so only ask when it could be our own window.
    bool Mine(Point p) => (Area.Contains(p) || Own(GetForegroundWindow())) && Own(WindowFromPoint(p));
    static bool CursorHidden()
    {
        var c = new CursorInfo { Size = Marshal.SizeOf<CursorInfo>() };
        return GetCursorInfo(ref c) && (c.Flags & 1) == 0;
    }
    void Add(byte type, int x, int y, int data, int flags) =>
        _events.Add(new Ev(type, x, y, data, flags, _clock.Elapsed.Ticks / 10));

    // Windows runs hook calls before queued WM_INPUT. Record the waiting raw input first, so a key or cursor
    // position can never be saved ahead of movement or clicks that happened earlier.
    void Drain()
    {
        while (_raw != null && PeekMessage(out var msg, _raw.Handle, 0xFF, 0xFF, 1)) DispatchMessage(ref msg);
    }

    IntPtr OnKey(int code, IntPtr w, IntPtr l)
    {
        if (code >= 0) Drain();
        if (code >= 0 && !Own(GetForegroundWindow()))
        {
            var k = Marshal.PtrToStructure<KeyHook>(l);
            var combo = (Keys)k.Vk;
            if (GetAsyncKeyState(0x11) < 0) combo |= Keys.Control;
            if (GetAsyncKeyState(0x12) < 0) combo |= Keys.Alt;
            if (GetAsyncKeyState(0x10) < 0) combo |= Keys.Shift;
            if (Target == IntPtr.Zero) Target = GetForegroundWindow();
            // ignore the start hotkey (and anything else already held) until it is released
            if (_held[k.Vk & 255]) { if ((k.Flags & 0x80) != 0) _held[k.Vk & 255] = false; }
            else if (k.Vk != 0xE7 && !IsHotkey(combo))
                Add(3, k.Scan, 0, k.Vk, (k.Flags & 1) | ((k.Flags & 0x80) != 0 ? 2 : 0));
        }
        return CallNextHookEx(_kh, code, w, l);
    }

    IntPtr OnMouse(int code, IntPtr w, IntPtr l)
    {
        if (code >= 0)
        {
            Drain();
            var m = Marshal.PtrToStructure<MouseHook>(l);
            int msg = (int)w;
            if (Mine(m.Pt)) _last = null;
            else
            {
                int button = msg switch { 0x201 => 2, 0x202 => 4, 0x204 => 8, 0x205 => 16, 0x207 => 32, 0x208 => 64, _ => 0 };
                if (msg == 0x200)
                {
                    // During the hook the cursor hasn't moved yet. If it isn't where the last event put it,
                    // something is recentering it (a game camera). Screen edges are ignored.
                    var cur = Cursor.Position;
                    var v = SystemInformation.VirtualScreen;
                    bool edge = cur.X <= v.Left || cur.Y <= v.Top || cur.X >= v.Right - 1 || cur.Y >= v.Bottom - 1;
                    if (_last is Point last && !edge && cur != last) _locked = 25;
                    else if (_locked > 0) _locked--;
                    _last = m.Pt;
                    Add(0, m.Pt.X, m.Pt.Y, 0, _locked > 0 || CursorHidden() ? 1 : 0); // 1 = a game has the cursor
                }
                if (button is 4 or 16 && Target == IntPtr.Zero && !Own(GetForegroundWindow())) Target = GetForegroundWindow();
                if (button != 0) Add(1, m.Pt.X, m.Pt.Y, button, 0);
                else if (msg is 0x20A or 0x20E) Add(2, m.Pt.X, m.Pt.Y, (short)(m.Data >> 16), msg == 0x20E ? 1 : 0);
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
        // keys (not modifiers) still held when recording stopped are kept, with a release at the end
        var releases = new List<Ev>();
        foreach (var (vk, downs) in open)
        {
            if (vk is (>= 0x10 and <= 0x12) or (>= 0xA0 and <= 0xA5)) continue;
            foreach (var d in downs) keep[d] = true;
            releases.Add(src[downs[0]] with { Flags = src[downs[0]].Flags | 2, Us = src[^1].Us });
        }
        var list = src.Where((_, i) => keep[i]).ToList();
        list.AddRange(releases);
        return list;
    }
}
