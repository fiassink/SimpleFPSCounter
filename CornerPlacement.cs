using System.Drawing;

namespace SimpleFPSCounter;

internal static class CornerPlacement
{
    public static Point Position(Rectangle area, Size size, int margin, int corner)
    {
        int left = area.Left + margin;
        int top = area.Top + margin;
        int right = Math.Max(left, area.Right - margin - size.Width);
        int bottom = Math.Max(top, area.Bottom - margin - size.Height);
        return corner switch
        {
            0 => new Point(left, top),
            1 => new Point(right, top),
            2 => new Point(right, bottom),
            3 => new Point(left, bottom),
            _ => throw new ArgumentOutOfRangeException(nameof(corner))
        };
    }

    public static int Next(Rectangle area, Rectangle window, int margin)
    {
        int nearest = 0;
        double shortest = double.MaxValue;
        for (int i = 0; i < 4; i++)
        {
            Point p = Position(area, window.Size, margin, i);
            double dx = (double)window.Left - p.X;
            double dy = (double)window.Top - p.Y;
            double distance = dx * dx + dy * dy;
            if (distance < shortest) { shortest = distance; nearest = i; }
        }
        return (nearest + 1) % 4;
    }
}
