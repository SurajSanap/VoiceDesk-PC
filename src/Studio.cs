using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

sealed class AudioMark : Control
{
    public AudioMark() { TabStop = false; SetStyle(ControlStyles.Selectable, false); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int[] bars = { 4, 8, 12, 6, 9, 3 };
        using (var gradient = new LinearGradientBrush(new Point(0,0), new Point(32,0), Palette.Mint, Color.FromArgb(192,123,255)))
        using (var pen = new Pen(gradient,3))
        {
            pen.StartCap = pen.EndCap = LineCap.Round;
            for (int i=0; i<bars.Length; i++) g.DrawLine(pen, 3+5*i, 16-bars[i], 3+5*i, 16+bars[i]);
        }
    }
}

sealed class VoiceToggle : CheckBox
{
    public VoiceToggle() { DoubleBuffered = true; Cursor = Cursors.Hand; }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (SystemInformation.HighContrast) { base.OnPaint(e); return; }
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int y = Height/2-9;
        using (var shape = Palette.Round(new Rectangle(1, y, 32, 18), 9))
        using (var brush = new SolidBrush(Checked ? Palette.Mint : Palette.Edge))
            g.FillPath(brush, shape);
        g.FillEllipse(Checked ? Brushes.MidnightBlue : Brushes.White, Checked ? 17 : 4, y+3,12,12);
        TextRenderer.DrawText(g,Text,Font,new Rectangle(39,0,Width-39,Height),Enabled ? Palette.Light : Palette.Soft,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        if (Focused) ControlPaint.DrawFocusRectangle(g,ClientRectangle,Palette.Light,Palette.Night);
    }
}

static class Palette
{
    public static readonly Color Night = Color.FromArgb(12, 15, 27);
    public static readonly Color Panel = Color.FromArgb(24, 29, 48);
    public static readonly Color Edge = Color.FromArgb(54, 63, 88);
    public static readonly Color Light = Color.FromArgb(243, 245, 255);
    public static readonly Color Soft = Color.FromArgb(177, 189, 218);
    public static readonly Color Mint = Color.FromArgb(110, 240, 216);
    public static GraphicsPath Round(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

sealed class Surface : Panel
{
    public bool Accent;
    public Surface() { DoubleBuffered = true; ResizeRedraw = true; }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 4 || Height < 4) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var outline = Palette.Round(new Rectangle(1,1,Width-3,Height-3), 16))
        using (var fill = new SolidBrush(Palette.Panel))
        using (var pen = new Pen(Accent ? Color.FromArgb(112,113,195) : Palette.Edge))
        {
            e.Graphics.FillPath(fill, outline);
            e.Graphics.DrawPath(pen, outline);
        }
    }
}

class Pill : Button
{
    public bool Primary, Danger;
    bool hover, down;
    public Pill()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        Cursor = Cursors.Hand;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = down = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); down = true; Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); down = false; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (SystemInformation.HighContrast) { base.OnPaint(e); return; }
        if (Width < 4 || Height < 4) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        bool hot = Enabled && (hover || Focused);
        Color bg = Primary && Enabled ? Color.FromArgb(130, 121, 255) :
            Danger && Enabled ? Color.FromArgb(95,36,68) :
            hot ? Color.FromArgb(49,56,85) : Color.FromArgb(30,36,56);
        if (down && Enabled) bg = ControlPaint.Dark(bg);
        using (var shape = Palette.Round(new Rectangle(1,1,Width-3,Height-3), 13))
        using (var brush = new SolidBrush(bg))
        using (var pen = new Pen(Focused ? Palette.Mint : hot ? Palette.Soft : Primary && Enabled ? bg : Palette.Edge, Focused ? 2 : 1))
        {
            g.FillPath(brush, shape);
            g.DrawPath(pen, shape);
        }
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, Enabled ? Palette.Light : Color.FromArgb(135,145,172),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
            (ShowKeyboardCues ? 0 : TextFormatFlags.HidePrefix));
    }
}

// A local, audio-reactive field. Input is amplitude only. No PCM leaves the recognizer.
sealed class VoiceOrb : Button
{
    public double Phase, Energy;
    public bool Live, Speaking;
    bool hover;
    public VoiceOrb()
    {
        AccessibleName = "Listen once";
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        ResizeRedraw = true;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }

    static void Glow(Graphics g, float x, float y, float size, Color color)
    {
        using (var p = new GraphicsPath())
        {
            p.AddEllipse(x-size, y-size, size*2, size*2);
            using (var light = new PathGradientBrush(p))
            {
                light.CenterColor = color;
                light.SurroundColors = new[] { Color.FromArgb(0, color) };
                g.FillPath(light, p);
            }
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Height < 5 || Width < 5) return;
        Graphics g = e.Graphics;
        g.Clear(Palette.Night);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(Width / 2f, Height / 2f);
        float scale = Math.Min(Width / 470f, Height / 214f);
        g.ScaleTransform(scale, scale);
        float power = (float)Math.Min(Energy, 1);
        float size = 1 + power * .11f + (hover ? .04f : 0);
        Glow(g, -24, 0, 115, Color.FromArgb(92, 66, 88, 255));
        Glow(g, 24, 0, 109, Color.FromArgb(78, 182, 63, 253));
        for (int i = 0; i < 24; i++)
        {
            float h = 1.1f + (float)(.5 + .5 * Math.Sin(i * 1.33 + Phase * 3)) *
                (1 - i/25f) * (Live ? 3 + 35 * power : Speaking ? 19 : 6);
            using (var pen = new Pen(Color.FromArgb(200-i*6, Live ? Palette.Mint : Color.FromArgb(137,147,237)), 2.6f))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                float x = 101 + 5.5f * i;
                g.DrawLine(pen, x, -h, x, h);
                g.DrawLine(pen, -x, -h, -x, h);
            }
        }
        g.ScaleTransform(size, size);
        using (var core = new LinearGradientBrush(new Point(-54,-65), new Point(54,65),
            Color.FromArgb(27,84,150), Color.FromArgb(67,19,122)))
            g.FillEllipse(core, -68,-68,136,136);
        Glow(g, -31,-20, 61, Color.FromArgb(210,21,211,255));
        Glow(g, 34,-11, 59, Color.FromArgb(220,234,66,211));
        Glow(g, 0,34, 53, Color.FromArgb(215,85,70,255));
        var points = new PointF[121];
        for (int band = 0; band < 3; band++)
        using (var brush = new LinearGradientBrush(new Point(-96, -32), new Point(96, 32),
            band == 2 ? Color.FromArgb(74,169,255) : Color.FromArgb(69,255,232),
            band == 1 ? Color.FromArgb(255,157,235) : Color.FromArgb(170,102,255)))
        {
            for (int line = 0; line < 17; line++)
            {
                double drift = Phase * (band % 2 == 0 ? 1 : -1) + band * 2.1 + line * .055;
                for (int i = 0; i < points.Length; i++)
                {
                    double a = i * Math.PI / 60;
                    double r = 64 + line * .55 + (8 + power * 5) * Math.Sin(3*a+drift) + 4*Math.Cos(2*a-drift);
                    points[i] = new PointF((float)(r*Math.Cos(a)), (float)(r*Math.Sin(a)));
                }
                using (var pen = new Pen(brush, line == 16 ? 1.6f : .75f)) g.DrawLines(pen, points);
            }
        }
        Glow(g, 0, 0, 55, Color.FromArgb(235,17,19,54));
        using (var pen = new Pen(Color.White, 3.6f))
        using (var capsule = Palette.Round(new RectangleF(-9,-23,18,31),9))
        {
            pen.StartCap = pen.EndCap = LineCap.Round;
            if (Live)
            {
                using (var square = Palette.Round(new Rectangle(-14,-14,28,28),5))
                    g.FillPath(Brushes.White, square);
            }
            else
            {
                g.DrawPath(pen, capsule);
                g.DrawArc(pen,-17,-18,34,34,0,180);
                g.DrawLine(pen,0,16,0,23);
                g.DrawLine(pen,-7,23,7,23);
            }
        }
        if (Focused) using (var pen = new Pen(Palette.Mint, 1.5f)) g.DrawEllipse(pen,-88,-88,176,176);
    }
}
