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

    public void Start(List<Ev> events, double speed, Action<string> done)
    {
        if (Active || events.Count == 0) return;
        _cancel.Reset();
        var copy = events.ToArray();
        _thread = new Thread(() => Run(copy, speed, done)) { IsBackground = true };
        _thread.Start();
    }

    public void Stop() { _cancel.Set(); _thread?.Join(2000); }

    void Run(Ev[] events, double speed, Action<string> done)
    {
        using var mutex = new Mutex(false, "MicroTaskPlayback");
        bool owned = false;
        var keys = new Dictionary<int, Ev>();
        int buttons = 0;
        string error = null;
        timeBeginPeriod(1);
        try
        {
            try { owned = mutex.WaitOne(0); } catch (AbandonedMutexException) { owned = true; }
            if (!owned) throw new InvalidOperationException("Another playback is already running.");
            // let the user release the hotkey modifiers first
            while (!_cancel.IsSet && (GetAsyncKeyState(0x11) < 0 || GetAsyncKeyState(0x12) < 0)) _cancel.Wait(10);
            do
            {
                var clock = Stopwatch.StartNew();
                foreach (var e in events)
                {
                    double due = e.Us / 1000.0 / speed;
                    double left;
                    while ((left = due - clock.Elapsed.TotalMilliseconds) > 0 && !_cancel.IsSet)
                        if (left > 2) _cancel.Wait((int)Math.Min(left - 1, 1000)); else Thread.SpinWait(50);
                    if (_cancel.IsSet) return;
                    if (e.Type == 3)
                    {
                        if ((e.Flags & 2) == 0) keys[e.Data] = e; else keys.Remove(e.Data);
                        Key(e);
                    }
                    else
                    {
                        if (e.Type == 1)
                        {
                            if (e.Data is 2 or 8 or 32) buttons |= e.Data; else buttons &= ~(e.Data >> 1);
                        }
                        Mouse(e.X, e.Y, e.Type == 1 ? e.Data : e.Type == 2 ? 0x800 : 0, e.Type == 2 ? e.Data : 0);
                    }
                }
            } while (Loop && !_cancel.Wait(10));
        }
        catch (Exception ex) { error = ex.Message; }
        finally
        {
            foreach (var k in keys.Values) try { Key(k with { Flags = k.Flags | 2 }); } catch { }
            foreach (int b in new[] { 2, 8, 32 })
                if ((buttons & b) != 0) try { Send(new Input { U = new Union { Mouse = new MouseInput { Flags = b << 1 } } }); } catch { }
            if (owned) mutex.ReleaseMutex();
            timeEndPeriod(1);
            done(error ?? (_cancel.IsSet ? "Stopped" : null));
        }
    }

    static void Mouse(int x, int y, int flags, int data)
    {
        var v = SystemInformation.VirtualScreen;
        int dx = (int)Math.Ceiling((x - v.Left) * 65535.0 / Math.Max(1, v.Width - 1));
        int dy = (int)Math.Ceiling((y - v.Top) * 65535.0 / Math.Max(1, v.Height - 1));
        // MOVE | ABSOLUTE | VIRTUALDESK
        Send(new Input { U = new Union { Mouse = new MouseInput { Dx = dx, Dy = dy, Data = data, Flags = flags | 0xC001 } } });
    }

    static void Key(Ev e) => Send(new Input { Type = 1, U = new Union { Key = new KeyInput {
        Vk = (ushort)e.Data, Scan = (ushort)e.X, Flags = (e.Flags & 1) | (e.Flags & 2) } } });

    static void Send(Input i)
    {
        if (SendInput(1, new[] { i }, Marshal.SizeOf<Input>()) != 1)
            throw new InvalidOperationException("Windows blocked the input (elevated window or locked screen).");
    }
}
