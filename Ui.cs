using System.Drawing.Drawing2D;
namespace MicroTask;

static class Theme
{
    public static readonly Color Back = Hex(0x101010), Surface = Hex(0x181818), Border = Hex(0x292929), Hover = Hex(0x262626),
        Fore = Hex(0xEEEEEE), Dim = Hex(0x929292), Purple = Hex(0x8B5CF6), Red = Hex(0xEF4444);
    static Color Hex(int v) => Color.FromArgb(unchecked((int)0xFF000000) | v);

    public static void Icon(Graphics g, string glyph, Rectangle r, Color? tint)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, h = r.Height * 0.22f;
        using var brush = new SolidBrush(tint ?? (glyph == "record" ? Red : glyph == "play" ? Purple : Fore));
        if (glyph == "record") g.FillEllipse(brush, cx - h, cy - h, h * 2, h * 2);
        else if (glyph == "play") g.FillPolygon(brush, new PointF[] { new(cx - h * .7f, cy - h), new(cx + h, cy), new(cx - h * .7f, cy + h) });
        else if (glyph == "stop") g.FillRectangle(brush, cx - h * .8f, cy - h * .8f, h * 1.6f, h * 1.6f);
        else
        {
            using var font = new Font("Segoe MDL2 Assets", r.Height * 0.46f, GraphicsUnit.Pixel);
            TextRenderer.DrawText(g, glyph, font, r, brush.Color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}

sealed class IconButton : Control
{
    public string Glyph;
    public Color? Tint;
    public bool Flat;
    bool _hover;
    public IconButton(string glyph) { Glyph = glyph; DoubleBuffered = true; Cursor = Cursors.Hand; SetStyle(ControlStyles.Selectable, false); }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (!Flat || _hover)
        {
            using var path = MainWindow.Round(new Rectangle(0, 0, Width - 1, Height - 1), Height / 5);
            using var fill = new SolidBrush(_hover ? Theme.Hover : Theme.Surface);
            using var pen = new Pen(Tint ?? Theme.Border);
            g.FillPath(fill, path);
            if (!Flat) g.DrawPath(pen, path);
        }
        Theme.Icon(g, Glyph, ClientRectangle, Tint);
    }
}

// Hover popup: arrow, icon, divider, title and description. Never takes focus.
sealed class Bubble : Form
{
    readonly Font _bold = new("Segoe UI", 9f, FontStyle.Bold), _small = new("Segoe UI", 8f);
    string _glyph, _title, _desc;
    float _s = 1;
    int _arrow;
    public Bubble()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None; BackColor = Theme.Surface; DoubleBuffered = true;
    }
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80 | 0x8; return p; } // no-activate, tool, topmost
    }
    int S(int v) => (int)Math.Round(v * _s);

    public void ShowFor(Control c, string glyph, string title, string desc)
    {
        (_glyph, _title, _desc, _s) = (glyph, title, desc, c.DeviceDpi / 96f);
        int w = Math.Max(TextRenderer.MeasureText(title, _bold).Width, TextRenderer.MeasureText(desc, _small).Width) + S(52), h = S(53);
        var a = c.PointToScreen(new Point(c.Width / 2, c.Height));
        var screen = Screen.FromControl(c).WorkingArea;
        int x = Math.Clamp(a.X - S(30), screen.Left, Math.Max(screen.Left, screen.Right - w));
        bool above = a.Y + h > screen.Bottom;
        _arrow = above ? -1 : a.X - x;
        Bounds = new Rectangle(x, above ? a.Y - c.Height - h : a.Y, w, h);
        using var body = MainWindow.Round(new Rectangle(0, S(7), w, h - S(7)), S(7));
        var region = new Region(body);
        if (_arrow >= 0)
        {
            using var tip = new GraphicsPath();
            tip.AddPolygon(new[] { new Point(_arrow - S(8), S(8)), new Point(_arrow, 0), new Point(_arrow + S(8), S(8)) });
            region.Union(tip);
        }
        Region = region;
        Owner = c.FindForm(); // owned windows always stay above their owner
        Show();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(Theme.Border, S(1));
        using var body = MainWindow.Round(new Rectangle(0, S(7), Width - 1, Height - S(7) - 1), S(7));
        g.DrawPath(pen, body);
        if (_arrow >= 0)
        {
            var pts = new[] { new Point(_arrow - S(8), S(7)), new Point(_arrow, 0), new Point(_arrow + S(8), S(7)) };
            using var fill = new SolidBrush(BackColor);
            g.FillPolygon(fill, pts);
            g.DrawLines(pen, pts);
        }
        Theme.Icon(g, _glyph, new Rectangle(S(5), S(15), S(30), S(30)), null);
        g.DrawLine(pen, S(39), S(16), S(39), S(44));
        TextRenderer.DrawText(g, _title, _bold, new Point(S(44), S(13)), Theme.Fore);
        TextRenderer.DrawText(g, _desc, _small, new Point(S(44), S(30)), Theme.Dim);
    }
}

sealed class DarkRenderer : ToolStripProfessionalRenderer
{
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(Theme.Surface);
    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var pen = new Pen(Theme.Border);
        e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
    }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected) return;
        using var b = new SolidBrush(Theme.Border);
        e.Graphics.FillRectangle(b, new Rectangle(Point.Empty, e.Item.Size));
    }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = Theme.Fore; base.OnRenderItemText(e); }
    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Theme.Fore; base.OnRenderArrow(e); }
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) => Theme.Icon(e.Graphics, "record", e.ImageRectangle, Theme.Purple);
}
