namespace MicroTask;

static class SelfTest
{
    public static void Run()
    {
        var log = new List<string>();
        void Check(string name, Func<bool> test)
        {
            try { log.Add((test() ? "PASS " : "FAIL ") + name); }
            catch (Exception e) { log.Add("FAIL " + name + ": " + e.Message); }
        }
        bool Rejected(byte[] data)
        {
            try { RecordingFile.FromBytes(data); return false; }
            catch (Exception e) when (e is IOException or InvalidDataException) { return true; }
        }
        var events = new List<Ev>();
        for (int i = 0; i < 200_000; i++) events.Add(new Ev((byte)(i % 7), i, -i, i % 9, i % 2, i * 900L));
        var bytes = RecordingFile.ToBytes(events);
        Check("save/load 200,000 events", () => RecordingFile.FromBytes(bytes).SequenceEqual(events));
        Check("junk file rejected", () => Rejected(new byte[40]));
        Check("truncated file rejected", () => Rejected(bytes[..(bytes.Length / 2)]));
        Check("version 1 file loads", () =>
        {
            var m = new MemoryStream();
            var w = new BinaryWriter(m);
            w.Write(0x4B53544D); w.Write(1); w.Write(0L); w.Write(1);
            w.Write((byte)0); w.Write(5); w.Write(6); w.Write(0); w.Write(0); w.Write(7L);
            return RecordingFile.FromBytes(m.ToArray())[0] == new Ev(0, 5, 6, 0, 0, 7);
        });
        Ev Down(int vk) => new(3, 0, 0, vk, 0, 1);
        Check("stop-hotkey modifiers dropped", () => Recorder.Clean(new() { Down(0xA2), Down(0xA4) }).Count == 0);
        Check("held key gets a release", () => Recorder.Clean(new() { Down(87) }).Count == 2);
        Check("used Shift is kept", () => Recorder.Clean(new() { Down(0xA0), new Ev(1, 0, 0, 2, 0, 2) }).Count == 3);
        Check("screen pixel mapping exact", () => new[] { 1280, 1366, 1920, 2560, 3840, 5760 }
            .All(w => Enumerable.Range(0, w).All(x => (x * 65536L + w - 1) / w * w / 65536 == x)));
        File.WriteAllLines(Path.Combine(AppContext.BaseDirectory, "selftest-results.txt"), log);
    }
}
