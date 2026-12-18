using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace SimpleFPSCounter;

internal static class Screenshot
{
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr window);

    public static string PicturesDirectory()
    {
        string directory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures,
            Environment.SpecialFolderOption.DoNotVerify);
        if (string.IsNullOrWhiteSpace(directory))
            throw new InvalidOperationException("Não foi possível localizar a pasta Imagens do usuário.");
        return directory;
    }

    public static Rectangle MonitorBounds(IntPtr lastTarget)
    {
        IntPtr window = GetForegroundWindow();
        if (window == IntPtr.Zero)
            window = lastTarget;
        else
        {
            GetWindowThreadProcessId(window, out uint pid);
            if (pid == Environment.ProcessId) window = lastTarget;
        }
        if (window == IntPtr.Zero || !IsWindow(window) || IsIconic(window))
            throw new InvalidOperationException("Coloque o jogo em primeiro plano antes de capturar a tela.");
        return Screen.FromHandle(window).Bounds;
    }

    public static string Capture(Rectangle bounds, string directory)
    {
        using var bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format24bppRgb);
        using (var graphics = Graphics.FromImage(bitmap))
            graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size, CopyPixelOperation.SourceCopy);
        return Save(bitmap, directory);
    }

    internal static string Save(Bitmap bitmap, string directory)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, $"screenshot-{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}-{Guid.NewGuid():N}.png");
        bool complete = false;
        try
        {
            using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                bitmap.Save(output, ImageFormat.Png);
            complete = true;
            return path;
        }
        finally
        {
            if (!complete && File.Exists(path)) File.Delete(path);
        }
    }
}
