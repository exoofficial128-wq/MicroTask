namespace MicroTask;

// Type: 0 move, 1 button (Data = SendInput flag), 2 wheel (Data = delta), 3 key (Data = vk, X = scan, Flags: 1 extended, 2 up)
public record struct Ev(byte Type, int X, int Y, int Data, int Flags, long Us);

static class RecordingFile
{
    const uint Magic = 0x4B53544D; // "MTSK"
    const int Version = 1, Size = 25;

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
        if (r.ReadInt32() != Version) throw new InvalidDataException("Unsupported recording version.");
        r.ReadInt64();
        int n = r.ReadInt32();
        if (n < 0 || (long)n * Size != data.Length - 20) throw new InvalidDataException("Recording is corrupted.");
        var list = new List<Ev>(n);
        long last = 0;
        for (int i = 0; i < n; i++)
        {
            var e = new Ev(r.ReadByte(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt64());
            if (e.Type > 3 || e.Us < last) throw new InvalidDataException("Recording is corrupted.");
            last = e.Us;
            list.Add(e);
        }
        return list;
    }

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
