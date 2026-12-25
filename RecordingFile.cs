namespace MicroTask;

// Type: 5 raw button, 6 raw wheel (version 3, relative mode), 4 relative move (X, Y = raw deltas, version 2), 0 move, 1 button (Data = SendInput flag), 2 wheel (Data = delta), 3 key (Data = vk, X = scan, Flags: 1 extended, 2 up)
public record struct Ev(byte Type, int X, int Y, int Data, int Flags, long Us);

static class RecordingFile
{
    const uint Magic = 0x4B53544D; // "MTSK"
    const int Version = 3, Size = 25;

    public static byte[] ToBytes(List<Ev> events)
    {
        var m = new MemoryStream();
        var w = new BinaryWriter(m);
        w.Write(Magic); w.Write(Version); w.Write(DateTime.UtcNow.Ticks); w.Write(events.Count);
        foreach (var e in events) { w.Write(e.Type); w.Write(e.X); w.Write(e.Y); w.Write(e.Data); w.Write(e.Flags); w.Write(e.Us); }
        return m.ToArray();
    }

    public static List<Ev> FromBytes(byte[] data)
    {
        var r = new BinaryReader(new MemoryStream(data));
        if (data.Length < 20 || r.ReadUInt32() != Magic) throw new InvalidDataException("Not a MicroTask recording.");
        int version = r.ReadInt32();
        if (version is not (1 or 2 or Version)) throw new InvalidDataException("Unsupported recording version.");
        r.ReadInt64();
        int n = r.ReadInt32();
        if (n < 0 || (long)n * Size != data.Length - 20) throw new InvalidDataException("Recording is corrupted.");
        var list = new List<Ev>(n);
        long last = 0;
        for (int i = 0; i < n; i++)
        {
            var e = new Ev(r.ReadByte(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt64());
            if (e.Type > (version == 1 ? 3 : version == 2 ? 4 : 6) || e.Us < last) throw new InvalidDataException("Recording is corrupted.");
            last = e.Us;
            list.Add(e);
        }
        return list;
    }

    // Mouse movement exists but no deltas (version 1 file, or an absolute-only device such as remote desktop).
    public static bool LacksRelative(List<Ev> e) => e.Any(x => x.Type == 0 && x.Us > 0) && !e.Any(x => x.Type == 4);

    public static void Save(string path, List<Ev> events)
    {
        File.WriteAllBytes(path + ".tmp", ToBytes(events));
        File.Move(path + ".tmp", path, true);
    }
    public static List<Ev> Load(string path)
    {
        if (new FileInfo(path).Length > 100_000_000) throw new InvalidDataException("File is too large.");
        return FromBytes(File.ReadAllBytes(path));
    }
}
