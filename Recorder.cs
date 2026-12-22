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
    public Func<Keys, bool> IsHotkey = _ => false;
    public bool Active => _kh != IntPtr.Zero;

    public Recorder() { _key = OnKey; _mouse = OnMouse; }

    public void Start()
    {
        _events = new();
        _clock.Restart();
        var mod = GetModuleHandle(null);
        _kh = SetWindowsHookEx(13, _key, mod, 0);
        _mh = SetWindowsHookEx(14, _mouse, mod, 0);
        if (_kh == IntPtr.Zero || _mh == IntPtr.Zero) { Dispose(); throw new InvalidOperationException("Could not install input hooks."); }
    }

    public List<Ev> Stop() { Dispose(); return Clean(_events); }

    public void Dispose()
    {
        if (_kh != IntPtr.Zero) UnhookWindowsHookEx(_kh);
        if (_mh != IntPtr.Zero) UnhookWindowsHookEx(_mh);
        _kh = _mh = IntPtr.Zero;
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
