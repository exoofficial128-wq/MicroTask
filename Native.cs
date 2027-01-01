using System.Runtime.InteropServices;
namespace MicroTask;

static class Native
{
    public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] public struct KeyHook { public int Vk, Scan, Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] public struct MouseHook { public Point Pt; public int Data, Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] public struct MouseInput { public int Dx, Dy, Data, Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] public struct KeyInput { public ushort Vk, Scan; public int Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Explicit)] public struct Union { [FieldOffset(0)] public MouseInput Mouse; [FieldOffset(0)] public KeyInput Key; }
    [StructLayout(LayoutKind.Sequential)] public struct Input { public int Type; public Union U; }

    [StructLayout(LayoutKind.Sequential)] public struct RawDevice { public ushort Page, Usage; public int Flags; public IntPtr Target; }
    // RAWINPUTHEADER followed by RAWMOUSE
    [StructLayout(LayoutKind.Sequential)] public struct RawMouse { public int Type, Size; public IntPtr Device, WParam; public ushort Flags, Pad; public uint Buttons, RawButtons; public int X, Y; public uint Extra; }
    [DllImport("user32", SetLastError = true)] public static extern bool RegisterRawInputDevices(RawDevice[] devices, int count, int size);
    [DllImport("user32")] public static extern int GetRawInputData(IntPtr input, int command, out RawMouse data, ref int size, int headerSize);
    [DllImport("user32", EntryPoint = "SystemParametersInfoW")] public static extern bool SystemParametersInfo(int action, int param, int[] value, int winIni);

    [DllImport("user32", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr mod, int thread);
    [DllImport("user32")] public static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32")] public static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr w, IntPtr l);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32", SetLastError = true)] public static extern int SendInput(int n, Input[] inputs, int size);
    [DllImport("user32")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, int flags);
    [DllImport("user32")] public static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("kernel32", EntryPoint = "CreateWaitableTimerExW")] public static extern IntPtr CreateWaitableTimerEx(IntPtr security, IntPtr name, int flags, int access);
    [DllImport("kernel32")] public static extern bool SetWaitableTimer(IntPtr timer, ref long due, int period, IntPtr routine, IntPtr arg, bool resume);
    [DllImport("kernel32")] public static extern int WaitForSingleObject(IntPtr handle, int ms);
    [DllImport("kernel32")] public static extern bool CloseHandle(IntPtr handle);
    [StructLayout(LayoutKind.Sequential)] public struct Msg { public IntPtr Hwnd; public int Message; public IntPtr WParam, LParam; public int Time; public Point Pt; }
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool PeekMessage(out Msg msg, IntPtr h, int min, int max, int remove);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr DispatchMessage(ref Msg msg);
    [StructLayout(LayoutKind.Sequential)] public struct CursorInfo { public int Size, Flags; public IntPtr Cursor; public Point Pt; }
    [DllImport("user32")] public static extern bool GetCursorInfo(ref CursorInfo info);
    [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] public static extern IntPtr GetAncestor(IntPtr h, int flags);
    [DllImport("user32")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32")] public static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32")] public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32")] public static extern bool RegisterHotKey(IntPtr h, int id, int mods, int vk);
    [DllImport("user32")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32")] public static extern bool ReleaseCapture();
    [DllImport("user32")] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("winmm")] public static extern int timeBeginPeriod(int ms);
    [DllImport("winmm")] public static extern int timeEndPeriod(int ms);
}
