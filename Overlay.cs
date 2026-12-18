using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace SimpleFPSCounter;

internal sealed class Overlay : Form
{
    private readonly Settings settings;
    private readonly Font valueFont = new("Segoe UI", 26, FontStyle.Bold);
    private readonly Font labelFont = new("Segoe UI", 11, FontStyle.Bold);
    private readonly Font detailFont = new("Segoe UI", 11, FontStyle.Regular);
    private Point dragOrigin;
    private bool capturePressed;
    private FrameSnapshot? frames;
    private HardwareSnapshot? hardware;
    private readonly List<string> detailLines = new();
    private int? anchoredCorner;
    private static readonly Color TextColor = Color.FromArgb(226, 232, 240);
    private static readonly Color Green = Color.FromArgb(94, 234, 134);
    public event Action? PositionChanged;
    public event Action? ScreenshotRequested;

    public Overlay(Settings settings)
    {
        this.settings = settings;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = Color.FromArgb(8, 12, 19);
        ForeColor = TextColor;
        Opacity = 0.88;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(160, 65);
        Point? saved = settings.X is int x && settings.Y is int y ? new Point(x, y) : null;
        if (saved is Point position && Screen.AllScreens.Any(s => s.WorkingArea.Contains(position)))
            Location = position;
        else
        {
            Rectangle area = (Screen.PrimaryScreen ?? Screen.FromPoint(Point.Empty)).WorkingArea;
            Location = CornerPlacement.Position(area, Size, ScalePx(12), 0);
        }
        MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            capturePressed = ScreenshotButton.Contains(e.Location);
            if (!capturePressed) { dragOrigin = e.Location; anchoredCorner = null; }
        };
        MouseMove += (_, e) =>
        {
            Cursor = ScreenshotButton.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
            if (e.Button == MouseButtons.Left && !capturePressed)
                Location = new Point(Left + e.X - dragOrigin.X, Top + e.Y - dragOrigin.Y);
        };
        MouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            if (capturePressed)
            {
                capturePressed = false;
                if (ScreenshotButton.Contains(e.Location)) ScreenshotRequested?.Invoke();
                return;
            }
            settings.X = Left; settings.Y = Top; PositionChanged?.Invoke();
        };
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x00000080; return p; }
    }

    private int ScalePx(float value) => (int)Math.Ceiling(value * DeviceDpi / 96f);
    internal Rectangle ScreenshotButton => new(ClientSize.Width - ScalePx(36), ScalePx(7), ScalePx(28), ScalePx(28));

    public void MoveToNextCorner()
    {
        Rectangle area = Screen.FromRectangle(Bounds).WorkingArea;
        int margin = ScalePx(12);
        anchoredCorner = CornerPlacement.Next(area, Bounds, margin);
        Location = CornerPlacement.Position(area, Size, margin, anchoredCorner.Value);
        settings.X = Left;
        settings.Y = Top;
        PositionChanged?.Invoke();
    }

    public bool HasContent => settings.Fps || settings.MinMax || settings.Low || settings.FrameTime ||
        settings.Graph || settings.FrameTypes || settings.Cpu || settings.Gpu || settings.Ram || settings.Vram;

    public void UpdateData(FrameSnapshot? value, HardwareSnapshot? sensors)
    {
        frames = value; hardware = sensors;
        detailLines.Clear();
        string Num(double? n, string unit = "") => n.HasValue ? $"{n.Value:0.0}{unit}" : "—";
        string Sensor(float? n, string unit) => n.HasValue ? $"{n.Value:0.0}{unit}" : "—";
        if (settings.MinMax) detailLines.Add($"Mín / máx: {Num(frames?.Minimum)} / {Num(frames?.Maximum)} FPS");
        if (settings.Low) detailLines.Add($"1% low: {Num(frames?.Low)} FPS");
        if (settings.FrameTime) detailLines.Add($"Frame time: {Num(frames?.FrameTime, " ms")}");
        if (settings.FrameTypes)
        {
            string types = frames is { GeneratedFrames: > 0 } f
                ? $"jogo {f.ApplicationFrames} / gerados {f.GeneratedFrames}"
                : "indisponível";
            detailLines.Add($"Tipos (último segundo): {types}");
        }
        if (settings.Cpu) detailLines.Add($"CPU: {Sensor(hardware?.CpuLoad, "%")}  |  {Sensor(hardware?.CpuTemp, " °C")}");
        if (settings.Gpu) detailLines.Add($"GPU: {Sensor(hardware?.GpuLoad, "%")}  |  {Sensor(hardware?.GpuTemp, " °C")}");
        if (settings.Ram) detailLines.Add($"RAM: {Sensor(hardware?.RamUsed, " GiB")} / {Sensor(
            hardware?.RamUsed is float used && hardware.RamAvailable is float free ? used + free : null, " GiB")}");
        if (settings.Vram) detailLines.Add($"VRAM: {Sensor(hardware?.VramUsed, " MiB")} / {Sensor(hardware?.VramTotal, " MiB")}");

        bool fg = settings.Fps && value is { GeneratedFrames: > 0 };
        bool graphOnly = !settings.Fps && detailLines.Count == 0 && settings.Graph;
        int headerHeight = settings.Fps ? ScalePx(fg ? 92 : 56) : graphOnly ? ScalePx(32) : 0;
        using var graphics = CreateGraphics();
        int contentWidth = 0;
        if (settings.Fps)
        {
            string fpsText = frames?.Fps is double fps ? $"{fps:0}" : "—";
            using var format = (StringFormat)StringFormat.GenericTypographic.Clone();
            format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
            contentWidth = (int)Math.Ceiling(graphics.MeasureString(fpsText, valueFont, int.MaxValue, format).Width +
                graphics.MeasureString("FPS", labelFont, int.MaxValue, format).Width + ScalePx(6));
        }
        foreach (string line in detailLines)
            contentWidth = Math.Max(contentWidth, TextRenderer.MeasureText(graphics, line, detailFont,
                Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width);
        if (fg)
        {
            string real = value!.ApplicationFps is double app ? $"~{app:0}" : "—";
            contentWidth = Math.Max(contentWidth, TextRenderer.MeasureText(graphics, $"FG  •  FPS do jogo: {real}",
                detailFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width);
        }
        if (settings.Graph) contentWidth = Math.Max(contentWidth, ScalePx(216));
        int width = contentWidth + ScalePx(58);
        int height = ScalePx(16) + headerHeight + detailLines.Count * ScalePx(25) + (settings.Graph ? ScalePx(80) : 0);
        var newSize = new Size(width, Math.Max(ScalePx(40), height));
        if (HasContent && ClientSize != newSize) ClientSize = newSize;
        Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
        using var path = new GraphicsPath();
        int r = ScalePx(12);
        int d = r * 2;
        var bounds = ClientRectangle;
        path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        Region? old = Region;
        Region = new Region(path);
        old?.Dispose();
        if (anchoredCorner is int corner)
            Location = CornerPlacement.Position(Screen.FromRectangle(Bounds).WorkingArea, Size, ScalePx(12), corner);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        float s = DeviceDpi / 96f;
        int y = ScalePx(8);
        void Line(string text, Color color)
        {
            TextRenderer.DrawText(e.Graphics, text, detailFont,
                new Rectangle(ScalePx(12), y, ClientSize.Width - ScalePx(24), ScalePx(25)),
                color, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
            y += ScalePx(25);
        }

        if (settings.Fps)
        {
            string value = frames?.Fps is double fps ? $"{fps:0}" : "—";
            Color color = frames?.Fps switch
            {
                >= 60 => Green,
                >= 30 => Color.FromArgb(255, 209, 102),
                not null => Color.FromArgb(255, 107, 107),
                _ => TextColor
            };
            using var brush = new SolidBrush(color);
            using var labelBrush = new SolidBrush(TextColor);
            using var format = (StringFormat)StringFormat.GenericTypographic.Clone();
            format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
            float valueWidth = e.Graphics.MeasureString(value, valueFont, int.MaxValue, format).Width;
            e.Graphics.DrawString(value, valueFont, brush, 12 * s, y, format);
            e.Graphics.DrawString("FPS", labelFont, labelBrush, 18 * s + valueWidth, y + 22 * s, format);
            y += ScalePx(56);
            if (frames is { GeneratedFrames: > 0 } fg)
            {
                string real = fg.ApplicationFps is double app ? $"~{app:0}" : "—";
                Line($"FG  •  FPS do jogo: {real}", Green);
                y += ScalePx(11);
            }
        }

        foreach (string line in detailLines) Line(line, TextColor);
        if (!settings.Fps && detailLines.Count == 0 && settings.Graph) y += ScalePx(32);
        if (settings.Graph)
        {
            var rect = new Rectangle(ScalePx(12), y + ScalePx(5), ClientSize.Width - ScalePx(24), ScalePx(65));
            e.Graphics.DrawRectangle(Pens.DimGray, rect);
            if (frames is { Graph.Length: > 1 } f)
            {
                double max = Math.Max(33.3, f.Graph.Max());
                for (int i = 1; i < f.Graph.Length; i++)
                {
                    float x1 = rect.Left + (i - 1) * rect.Width / 119f;
                    float x2 = rect.Left + i * rect.Width / 119f;
                    float y1 = rect.Bottom - (float)(f.Graph[i - 1] / max * rect.Height);
                    float y2 = rect.Bottom - (float)(f.Graph[i] / max * rect.Height);
                    e.Graphics.DrawLine(f.Stutters[i] ? Pens.OrangeRed : Pens.LightGreen, x1, y1, x2, y2);
                }
            }
        }

        Rectangle button = ScreenshotButton;
        using var buttonBrush = new SolidBrush(Color.FromArgb(38, 48, 61));
        using var cameraPen = new Pen(TextColor, Math.Max(1f, 1.5f * s));
        using var buttonShape = new GraphicsPath();
        int corner = ScalePx(5);
        int diameter = corner * 2;
        buttonShape.AddArc(button.Left, button.Top, diameter, diameter, 180, 90);
        buttonShape.AddArc(button.Right - diameter, button.Top, diameter, diameter, 270, 90);
        buttonShape.AddArc(button.Right - diameter, button.Bottom - diameter, diameter, diameter, 0, 90);
        buttonShape.AddArc(button.Left, button.Bottom - diameter, diameter, diameter, 90, 90);
        buttonShape.CloseFigure();
        e.Graphics.FillPath(buttonBrush, buttonShape);
        e.Graphics.DrawRectangle(cameraPen, button.Left + 6 * s, button.Top + 9 * s, 16 * s, 12 * s);
        e.Graphics.DrawEllipse(cameraPen, button.Left + 11 * s, button.Top + 12 * s, 6 * s, 6 * s);
        e.Graphics.DrawLine(cameraPen, button.Left + 9 * s, button.Top + 7 * s, button.Left + 15 * s, button.Top + 7 * s);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { valueFont.Dispose(); labelFont.Dispose(); detailFont.Dispose(); }
        base.Dispose(disposing);
    }
}
