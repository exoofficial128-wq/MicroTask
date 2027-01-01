using System.Text;
namespace MicroTask;

record Job(List<Ev> Events, double Speed, bool Loop, Keys StopKey, bool Relative, bool Snap, int Loops);

// Output = a copy of this single-file app + job data + length + magic.
static class ExeCompiler
{
    static readonly byte[] Magic = Encoding.ASCII.GetBytes("MTSKEXE1");

    public static void Compile(string output, Job job)
    {
#pragma warning disable IL3000
        if (typeof(ExeCompiler).Assembly.Location != "")
            throw new InvalidOperationException("Compile needs the published exe. Run build.bat and use publish\\MicroTask.exe.");
#pragma warning restore IL3000
        var self = Environment.ProcessPath;
        if (string.Equals(Path.GetFullPath(output), self, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose a different file name.");
        var m = new MemoryStream();
        var w = new BinaryWriter(m);
        w.Write(job.Speed); w.Write(job.Loop); w.Write((int)job.StopKey); w.Write(job.Relative); w.Write(job.Snap); w.Write(job.Loops); w.Write(RecordingFile.ToBytes(job.Events));
        var data = m.ToArray();
        using var f = File.Create(output);
        using (var s = File.OpenRead(self)) s.CopyTo(f);
        f.Write(data); f.Write(BitConverter.GetBytes(data.Length)); f.Write(Magic);
    }

    public static Job ReadEmbedded()
    {
        using var f = File.OpenRead(Environment.ProcessPath);
        if (f.Length < 12) return null;
        var tail = new byte[12];
        f.Seek(-12, SeekOrigin.End); f.ReadExactly(tail);
        if (!tail.AsSpan(4).SequenceEqual(Magic)) return null;
        int len = BitConverter.ToInt32(tail);
        if (len < 39 || len > f.Length - 12) throw new InvalidDataException("Embedded recording is corrupted.");
        var data = new byte[len];
        f.Seek(-12 - len, SeekOrigin.End); f.ReadExactly(data);
        double speed = BitConverter.ToDouble(data);
        if (!(speed >= 0.5 && speed <= 100)) speed = 1;
        return new Job(RecordingFile.FromBytes(data[19..]), speed, data[8] != 0, (Keys)BitConverter.ToInt32(data, 9), data[13] != 0, data[14] != 0, BitConverter.ToInt32(data, 15));
    }
}

// Small visible window shown by compiled exes so playback can always be stopped.
class PlayerWindow : Form
{
    readonly Player _player = new();
    readonly Job _job;
    public PlayerWindow(Job job)
    {
        _job = job;
        Text = "MicroTask playback"; TopMost = true; MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedSingle; AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(260, 50); StartPosition = FormStartPosition.Manual; Location = new Point(10, 10);
        var b = new Button { Text = "Stop (" + Hotkeys.Name(job.StopKey) + ")", Dock = DockStyle.Fill };
        b.Click += (_, _) => Close();
        Controls.Add(b);
    }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (!Hotkeys.Register(Handle, 1, _job.StopKey)) MessageBox.Show("Stop hotkey is unavailable. Use the Stop button.");
        _player.Loop = _job.Loop;
        _player.Loops = _job.Loops;
        Hotkeys.Register(Handle, 2, Keys.Pause);
        Hotkeys.Register(Handle, 3, Keys.Scroll);
        if (_job.Events.Count == 0) Close();
        _player.Start(_job.Events, _job.Speed, _job.Relative, _job.Snap, err => { if (!IsDisposed) BeginInvoke(() => { if (err != null) MessageBox.Show(err); Close(); }); });
    }
    protected override void WndProc(ref Message m) { if (m.Msg == 0x312) Close(); else base.WndProc(ref m); }
    protected override void OnFormClosing(FormClosingEventArgs e) { _player.Stop(); base.OnFormClosing(e); }
}
