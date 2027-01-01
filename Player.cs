using System.Diagnostics;
using System.Runtime.InteropServices;
using static MicroTask.Native;
namespace MicroTask;

sealed class Player
{
    Thread _thread;
    readonly ManualResetEventSlim _cancel = new();
    public volatile bool Loop;          // continuous playback
    public volatile int Loops = 1;      // otherwise this many passes
    volatile bool _running;
    public bool Active => _running;

    public void Start(List<Ev> events, double speed, bool relative, bool snap, Action<string> done)
    {
        if (Active || events.Count == 0) return;
        _cancel.Reset();
        var copy = events.ToArray();
        _thread = new Thread(() => Run(copy, speed, relative, snap, done)) { IsBackground = true, Priority = ThreadPriority.Highest };
        _running = true;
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
        // button codes: left 2/4, right 8/16, middle 32/64 (press/release)
        var log = new List<string> { $"relative={relative}, snap={snap}, speed={speed}, left presses in file={events.Count(x => x.Type == 1 && x.Data == 2)}" };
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
        bool rawRight = events.Any(x => x.Type == 5 && x.Data is 8 or 16);
        int pass = 0;
        int worst = 0; // largest gap between the recorded and actual cursor position
        try
        {
            try { owned = mutex.WaitOne(0); } catch (AbandonedMutexException) { owned = true; }
            if (!owned) throw new InvalidOperationException("Another playback is already running.");
            // let the user release the hotkey modifiers first
            while (!_cancel.IsSet && (GetAsyncKeyState(0x10) < 0 || GetAsyncKeyState(0x11) < 0 || GetAsyncKeyState(0x12) < 0)) _cancel.Wait(10);
            // Injected relative moves go through the pointer acceleration thresholds, so switch acceleration off
            // while playing (not written to the user profile) and restore it afterwards.
            if (relative && events.Any(x => x.Type is 1 or 5 && x.Data == 8))
            {
                var current = new int[3];
                if (SystemParametersInfo(3, 0, current, 0) && SystemParametersInfo(4, 0, new int[3], 0)) accel = current;
            }
            do
            {
                int first = Array.FindIndex(events, x => x.Type <= 2);
                if (snap && first >= 0) SetCursorPos(events[first].X, events[first].Y);
                Point? at = null; // last recorded position
                var clock = Stopwatch.StartNew();
                foreach (var e in events)
                {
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

                    // Recorded positions everywhere. Raw movement only while the right button turns a camera.
                    bool camera = relative && (buttons & 8) != 0;
                    switch (e.Type)
                    {
                        case 0:
                            if (!snap && e.Us == 0) break;
                            at = new(e.X, e.Y);
                            if (camera) break;
                            Move(e.X, e.Y);
                            if (SystemInformation.VirtualScreen.Contains(e.X, e.Y))
                                worst = Math.Max(worst, Math.Abs(Cursor.Position.X - e.X) + Math.Abs(Cursor.Position.Y - e.Y));
                            break;
                        case 1:
                        case 5:
                            if ((e.Type == 5) != (relative && rawRight && e.Data is 8 or 16)) break;
                            bool down = e.Data is 2 or 8 or 32;
                            Point? spot = e.Type == 1 ? new Point(e.X, e.Y) : at;
                            if (!camera && spot is Point s) SetCursorPos(s.X, s.Y);
                            if (down) buttons |= e.Data; else buttons &= ~(e.Data >> 1);
                            Relative(0, 0, e.Data, 0); // the button only, at the cursor
                            if (log.Count < 2000)
                                log.Add($"due {due:0} ms, sent {clock.Elapsed.TotalMilliseconds:0} ms, button {e.Data}, " +
                                    $"recorded {e.X},{e.Y}, cursor {Cursor.Position.X},{Cursor.Position.Y}, camera={camera}");
                            break;
                        case 2:
                            if (!camera) SetCursorPos(e.X, e.Y);
                            Relative(0, 0, e.Flags == 1 ? 0x1000 : 0x800, e.Data);
                            break;
                        case 3:
                            if ((e.Flags & 2) == 0) keys[e.Data] = e; else keys.Remove(e.Data);
                            Key(e);
                            break;
                        case 4:
                            if (camera) Relative(e.X, e.Y, 1, 0);
                            break;
                    }
                }
                ReleaseHeld(); // nothing stays held into the next loop
            } while ((Loop || ++pass < Loops) && !_cancel.Wait(10));
        }
        catch (Exception ex) { error = ex.Message; }
        finally
        {
            ReleaseHeld();
            if (accel != null) SystemParametersInfo(4, 0, accel, 0);
            log.Add($"largest position error {worst} px, screen {SystemInformation.VirtualScreen}");
            try { File.WriteAllLines(Path.Combine(AppContext.BaseDirectory, "last-playback.txt"), log); } catch { }
            if (owned) mutex.ReleaseMutex();
            if (timer != IntPtr.Zero) CloseHandle(timer);
            timeEndPeriod(1);
            _running = false;
            done(error ?? (_cancel.IsSet ? "Stopped" : null));
        }
    }

    // As TinyTask does it: a real input event so apps and games see the move, then the exact pixel.
    static void Move(int x, int y)
    {
        var area = new Rectangle(Point.Empty, SystemInformation.PrimaryMonitorSize);
        int flags = 0x8001; // MOVE | ABSOLUTE, primary screen
        if (!area.Contains(x, y)) { area = SystemInformation.VirtualScreen; flags = 0xC001; }
        Relative((int)(((x - area.Left) * 65536L + area.Width - 1) / area.Width),
                 (int)(((y - area.Top) * 65536L + area.Height - 1) / area.Height), flags, 0);
        SetCursorPos(x, y);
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
