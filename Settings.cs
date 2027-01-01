using System.Text.Json;
namespace MicroTask;

public class Settings
{
    public int X { get; set; } = int.MinValue;
    public int Y { get; set; } = int.MinValue;
    public double Speed { get; set; } = 1;
    public bool Repeat { get; set; }
    public string MouseMode { get; set; } = "Relative";
    [System.Text.Json.Serialization.JsonIgnore] public bool Relative => MouseMode != "Absolute"; // anything else = relative
    public int Loops { get; set; } = 1;
    public int CustomSpeed { get; set; } = 8;
    public bool SnapToStart { get; set; } = true;
    public bool TopMost { get; set; } = true;
    public Keys[] Binds { get; set; } = Defaults();
    public static Keys[] Defaults() => new[] { Keys.Control | Keys.Shift | Keys.Alt | Keys.R, Keys.Control | Keys.Shift | Keys.Alt | Keys.P,
        Keys.Control | Keys.Alt | Keys.F11, Keys.None, Keys.None, Keys.None, Keys.None, Keys.None };

    static string FilePath => Path.Combine(AppContext.BaseDirectory, "settings.json");

    public static Settings Load()
    {
        try
        {
            var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath));
            if (s.Binds?.Length != 8) s.Binds = Defaults();
            if (!(s.Speed >= 0.5 && s.Speed <= 100)) s.Speed = 1;
            s.Loops = Math.Clamp(s.Loops, 1, 100_000);
            return s;
        }
        catch { return new Settings(); }
    }
    public void Save() { try { File.WriteAllText(FilePath, JsonSerializer.Serialize(this)); } catch { } }
}
