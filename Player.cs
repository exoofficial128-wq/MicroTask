using System.Diagnostics;
using System.Runtime.InteropServices;
using static MicroTask.Native;
namespace MicroTask;

sealed class Player
{
    Thread _thread;
    readonly ManualResetEventSlim _cancel = new();
    public volatile bool Loop;
    public bool Active => _thread?.IsAlive == true;

    public void Start(List<Ev> events, double speed, bool relative, bool snap, Action<string> done)
    {
        if (Active || events.Count == 0) return;
        _cancel.Reset();
        var copy = events.ToArray();
        _thread = new Thread(() => Run(copy, speed, relative, snap, done)) { IsBackground = true, Priority = ThreadPriority.Highest };
        _thread.Start();
    }

    public void Stop() { _cancel.Set(); _thread?.Join(2000); }

    void Run(Ev[] events, double speed, bool relative, bool snap, Action<string> done)
    {
        using var mutex = new Mutex(false, "MicroTaskPlayback");
        bool owned = false;
        var keys = new Dictionary<int, Ev>();
        int buttons = 0;
        string error = null;
        int[] accel = null;
        void ReleaseHeld()
        {
            foreach (var k in keys.Values) try { Key(k with { Flags = k.Flags | 2 }); } catch { }
            foreach (int b in new[] { 2, 8, 32 })
                if ((buttons & b) != 0) try { Send(new Input { U = new Union { Mouse = new MouseInput { Flags = b << 1 } } }); } catch { }
            keys.Clear();
            buttons = 0;
        }
        timeBeginPeriod(1);
        var timer = CreateWaitableTimerEx(IntPtr.Zero, IntPtr.Zero, 2, 0x1F0003); // high resolution (Windows 10 1803+)
        // without raw events (older recordings) the hook's buttons and wheel are used instead
        bool rawButtons = events.Any(x => x.Type == 5), rawWheel = events.Any(x => x.Type == 6);
        try
        {
            try { owned = mutex.WaitOne(0); } catch (AbandonedMutexException) { owned = true; }
            if (!owned) throw new InvalidOperationException("Another playback is already running.");
            // let the user release the hotkey modifiers first
            while (!_cancel.IsSet && (GetAsyncKeyState(0x10) < 0 || GetAsyncKeyState(0x11) < 0 || GetAsyncKeyState(0x12) < 0)) _cancel.Wait(10);
            // Injected relative moves go through the pointer acceleration thresholds, so switch acceleration off
            // while playing (not written to the user profile) and restore it afterwards.
            if (relative)
            {
                var current = new int[3];
                if (SystemParametersInfo(3, 0, current, 0) && SystemParametersInfo(4, 0, new int[3], 0)) accel = current;
            }
            do
            {
                int first = Array.FindIndex(events, x => x.Type <= 2);
                if (snap && first >= 0) SetCursorPos(events[first].X, events[first].Y);
                bool locked = false; // a game had hidden or was recentering the cursor
                Point? at = null;     // last recorded position
                var clock = Stopwatch.StartNew();

                // behind schedule: a newer position is already due, so don't spend time on the old one
                bool Stale(int i)
                {
                    double now = clock.Elapsed.TotalMilliseconds * speed * 1000;
                    for (int j = i + 1; j <= i + 2 && j < events.Length; j++)
                        if (events[j].Type == 0 && events[j].Us <= now) return true;
                    return false;
                }

                for (int i = 0; i < events.Length; i++)
                {
                    var e = events[i];
                    double due = e.Us / 1000.0 / speed, left;
                    while ((left = due - clock.Elapsed.TotalMilliseconds) > 0 && !_cancel.IsSet)
                    {
                        if (left <= 0.6) Thread.SpinWait(50);
                        else if (timer != IntPtr.Zero)
                        {
                            long wait = -(long)(Math.Min(left - 0.5, 20) * 10000); // relative, in 100 ns units
                            SetWaitableTimer(timer, ref wait, 0, IntPtr.Zero, IntPtr.Zero, false);
                            WaitForSingleObject(timer, 100);
                        }
                        else _cancel.Wait(1);
                    }
                    if (_cancel.IsSet) return;

                    // Exact recorded positions everywhere, except while a camera is being turned (relative mode).
                    // With snap off, relative mode is pure raw movement.
                    bool pure = relative && !snap;
                    bool camera = relative && (locked || (buttons & 8) != 0);
                    switch (e.Type)
                    {
                        case 0:
                            if (!snap && e.Us == 0) continue;
                            locked = e.Flags == 1;
                            at = new(e.X, e.Y);
                            if (pure || (relative && (locked || (buttons & 8) != 0)) || Stale(i)) continue;
                            Mouse(e.X, e.Y, 0, 0);
                            break;
                        case 1:
                        case 5:
                            // the right button must be in the same stream as camera movement
                            bool useRaw = rawButtons && (pure || (relative && e.Data is 8 or 16));
                            if ((e.Type == 5) != useRaw) continue;
                            bool down = e.Data is 2 or 8 or 32;
                            // Place the cursor on the recorded spot first. SetCursorPos sends no raw input,
                            // so cameras don't turn. The 1 px wiggle makes games notice the new position.
                            if (!pure && (buttons & 8) == 0)
                            {
                                Point? spot = e.Type == 1 ? new Point(e.X, e.Y) : down ? at : null;
                                if (spot is Point s)
                                {
                                    SetCursorPos(s.X, s.Y);
                                    if (down) { Relative(1, 0, 1, 0); Relative(-1, 0, 1, 0); SetCursorPos(s.X, s.Y); }
                                }
                            }
                            if (down) buttons |= e.Data; else buttons &= ~(e.Data >> 1);
                            Relative(0, 0, e.Data, 0);
                            break;
                        case 2:
                        case 6:
                            if ((e.Type == 6) != (pure && rawWheel)) continue;
                            int wheel = e.Flags == 1 ? 0x1000 : 0x800;
                            if (e.Type == 2 && !pure && (buttons & 8) == 0) SetCursorPos(e.X, e.Y);
                            Relative(0, 0, wheel, e.Data);
                            break;
                        case 3:
                            if ((e.Flags & 2) == 0) keys[e.Data] = e; else keys.Remove(e.Data);
                            Key(e);
                            break;
                        case 4:
                            if (pure || camera) Relative(e.X, e.Y, 1, 0);
                            break;
                    }
                }
                ReleaseHeld(); // nothing stays held into the next loop
            } while (Loop && !_cancel.Wait(10));
        }
        catch (Exception ex) { error = ex.Message; }
        finally
        {
            ReleaseHeld();
            if (accel != null) SystemParametersInfo(4, 0, accel, 0);
            if (owned) mutex.ReleaseMutex();
            if (timer != IntPtr.Zero) CloseHandle(timer);
            timeEndPeriod(1);
            done(error ?? (_cancel.IsSet ? "Stopped" : null));
        }
    }

    static void Mouse(int x, int y, int flags, int data)
    {
        var v = SystemInformation.VirtualScreen;
        int dx = (int)(((x - v.Left) * 65536L + v.Width - 1) / v.Width);
        int dy = (int)(((y - v.Top) * 65536L + v.Height - 1) / v.Height);
        // MOVE | ABSOLUTE | VIRTUALDESK
        Send(new Input { U = new Union { Mouse = new MouseInput { Dx = dx, Dy = dy, Data = data, Flags = flags | 0xC001 } } });
    }

    static void Relative(int dx, int dy, int flags, int data) =>
        Send(new Input { U = new Union { Mouse = new MouseInput { Dx = dx, Dy = dy, Data = data, Flags = flags } } });

    static void Key(Ev e) => Send(new Input { Type = 1, U = new Union { Key = new KeyInput {
        Vk = (ushort)e.Data, Scan = (ushort)e.X, Flags = (e.Flags & 1) | (e.Flags & 2) } } });

    static void Send(Input i)
    {
        if (SendInput(1, new[] { i }, Marshal.SizeOf<Input>()) != 1)
            throw new InvalidOperationException("Windows blocked the input (elevated window or locked screen).");
    }
}
