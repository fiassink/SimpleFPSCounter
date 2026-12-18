using SimpleFPSCounter;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        var legacy = new Settings { Fps = true, MinMax = true, Low = true, FrameTime = true,
            Graph = true, FrameTypes = true, Cpu = true, Gpu = true, Ram = true, Vram = true, X = 123, PresentMonPath = "test" };
        Check(legacy.Migrate() && legacy.Fps && !legacy.Cpu && !legacy.Graph && !legacy.Vram &&
            legacy.X == 123 && legacy.PresentMonPath == "test", "Legacy default migration.");
        legacy.Cpu = true;
        Check(!legacy.Migrate() && legacy.Cpu, "Migrated choices persist.");
        var custom = new Settings { Fps = true, Cpu = true };
        Check(custom.Migrate() && custom.Cpu, "Legacy custom choices persist.");
        var current = new Settings { SettingsVersion = 2, Fps = true, MinMax = true, Low = true,
            FrameTime = true, Graph = true, FrameTypes = true, Cpu = true, Gpu = true, Ram = true, Vram = true };
        Check(!current.Migrate() && current.Graph && current.Vram, "Current all-metrics choice persists.");
        var oldDefault = new Settings { SettingsVersion = 1, PresentMonPath = Path.GetFullPath("PresentMon-2.4.1-x64.exe") };
        Check(oldDefault.Migrate() && oldDefault.PresentMonPath == "", "Equivalent legacy PresentMon uses the included copy.");
        var missingDefault = new Settings { SettingsVersion = 1, PresentMonPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "PresentMon-2.4.1-x64.exe") };
        Check(missingDefault.Migrate() && missingDefault.PresentMonPath == "", "Missing legacy default uses the included copy.");
        var customCapture = new Settings { SettingsVersion = 1, PresentMonPath = "custom-PresentMon.exe" };
        Check(customCapture.Migrate() && customCapture.PresentMonPath == "custom-PresentMon.exe", "Custom capture path persists.");

        var metrics = new FrameMetrics();
        metrics.Add(1, 16, "Application");
        var settings = new Settings();
        using var overlay = new Overlay(settings);
        var area = (Screen.PrimaryScreen ?? Screen.FromPoint(Point.Empty)).WorkingArea;
        int margin = (int)Math.Ceiling(12 * overlay.DeviceDpi / 96f);
        Check(overlay.Location == CornerPlacement.Position(area, overlay.Size, margin, 0),
            "Default position is the primary screen's top-left working-area corner.");
        var savedPoint = new Point(area.Left + 80, area.Top + 90);
        using var savedOverlay = new Overlay(new Settings { X = savedPoint.X, Y = savedPoint.Y });
        Check(savedOverlay.Location == savedPoint, "Saved position is preserved.");
        using var offscreenOverlay = new Overlay(new Settings { X = int.MinValue, Y = int.MinValue });
        Check(offscreenOverlay.Location == CornerPlacement.Position(area, offscreenOverlay.Size, margin, 0),
            "Off-screen saved positions fall back to the top-left corner.");
        overlay.UpdateData(metrics.Snapshot(1), null);
        int screenshotClicks = 0;
        overlay.ScreenshotRequested += () => screenshotClicks++;
        Rectangle camera = overlay.ScreenshotButton;
        Point buttonPoint = new(camera.Left + camera.Width / 2, camera.Top + camera.Height / 2);
        Point originalPosition = overlay.Location;
        var down = new MouseEventArgs(MouseButtons.Left, 1, buttonPoint.X, buttonPoint.Y, 0);
        typeof(Control).GetMethod("OnMouseDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(overlay, new object[] { down });
        typeof(Control).GetMethod("OnMouseUp", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(overlay, new object[] { down });
        Check(screenshotClicks == 1 && overlay.Location == originalPosition, "Screenshot button triggers without dragging.");
        Size fpsSize = overlay.Size;
        settings.Cpu = true;
        overlay.UpdateData(metrics.Snapshot(1), new HardwareSnapshot(30, null, null, null, null, null, null, null));
        Check(overlay.Height > fpsSize.Height, "Selected metric increases height.");
        settings.Cpu = false;
        overlay.UpdateData(metrics.Snapshot(1), null);
        Check(overlay.Size == fpsSize, "Deselecting restores compact size.");
        settings.Fps = false;
        settings.Cpu = true;
        overlay.UpdateData(null, new HardwareSnapshot(30, null, null, null, null, null, null, null));
        Check(overlay.HasContent && overlay.Height < fpsSize.Height, "Only the selected metric is laid out.");
        settings.Cpu = false;
        Check(!overlay.HasContent, "No selected metrics produces no visible content.");

        string expectedPictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures,
            Environment.SpecialFolderOption.DoNotVerify);
        Check(Screenshot.PicturesDirectory() == expectedPictures, "Captures use the user's Windows Pictures folder.");
        string imageDirectory = Path.Combine(Path.GetTempPath(), $"SimpleFPSCounter-images-test-{Guid.NewGuid():N}");
        string? firstImage = null;
        string? secondImage = null;
        try
        {
            using var bitmap = new Bitmap(4, 3);
            bitmap.SetPixel(1, 1, Color.Lime);
            firstImage = Screenshot.Save(bitmap, imageDirectory);
            secondImage = Screenshot.Save(bitmap, imageDirectory);
            Check(firstImage != secondImage && Path.GetExtension(firstImage) == ".png", "Captures have distinct PNG paths.");
            using var loaded = new Bitmap(firstImage);
            Check(loaded.Size == bitmap.Size && loaded.GetPixel(1, 1).ToArgb() == Color.Lime.ToArgb(),
                "PNG preserves image dimensions and pixels.");
        }
        finally
        {
            if (firstImage != null && File.Exists(firstImage)) File.Delete(firstImage);
            if (secondImage != null && File.Exists(secondImage)) File.Delete(secondImage);
            if (Directory.Exists(imageDirectory)) Directory.Delete(imageDirectory);
        }

        if (args.Contains("--screen"))
        {
            string directory = Path.Combine(Path.GetTempPath(), $"SimpleFPSCounter-screen-test-{Guid.NewGuid():N}");
            string? path = null;
            using var fixture = new TestWindow
            {
                StartPosition = FormStartPosition.Manual,
                Location = new Point(area.Left + 50, area.Top + 50),
                ClientSize = new Size(80, 80),
                FormBorderStyle = FormBorderStyle.None,
                BackColor = Color.Magenta,
                ShowInTaskbar = false,
                TopMost = true
            };
            try
            {
                fixture.Show();
                Application.DoEvents();
                Thread.Sleep(200);
                var location = fixture.PointToScreen(new Point(40, 40));
                path = Screenshot.Capture(new Rectangle(location, new Size(1, 1)), directory);
                using var captured = new Bitmap(path);
                Check(captured.Size == new Size(1, 1) && captured.GetPixel(0, 0).ToArgb() == Color.Magenta.ToArgb(),
                    "Screen capture reads pixels from the displayed test window.");
            }
            finally
            {
                fixture.Close();
                if (path != null && File.Exists(path)) File.Delete(path);
                if (Directory.Exists(directory)) Directory.Delete(directory);
            }
        }

        if (args.Contains("--hotkeys"))
        {
            using var hotkeys = new GlobalHotkeys();
            int calls = 0;
            hotkeys.Screenshot += () => calls++;
            var failures = hotkeys.Register();
            Check(!failures.Any(f => f.StartsWith("F9:", StringComparison.Ordinal)), "F9 is available for registration.");
            Check(PostMessage(hotkeys.Handle, 0x0312, new IntPtr(4), IntPtr.Zero), "Post F9 hotkey message.");
            Application.DoEvents();
            Check(calls == 1, "F9 dispatches the screenshot action.");
        }

        if (args.Contains("--component"))
        {
            string directory = Path.Combine(Path.GetTempPath(), $"SimpleFPSCounter-test-{Guid.NewGuid():N}");
            string destination = Path.Combine(directory, "PresentMon-2.4.1-x64.exe");
            try
            {
                string path = BundledPresentMon.Extract(directory);
                Check(path == destination && File.Exists(path), "Embedded PresentMon is extracted.");
                Check(BundledPresentMon.Extract(directory) == path, "Verified component is reused.");
                File.WriteAllText(path, "corrupted");
                bool rejected = false;
                try { BundledPresentMon.Extract(directory); }
                catch (InvalidDataException) { rejected = true; }
                Check(rejected && File.ReadAllText(path) == "corrupted", "A modified component is rejected without replacement.");
                var customVersion = new Settings { SettingsVersion = 1, PresentMonPath = path };
                Check(customVersion.Migrate() && customVersion.PresentMonPath == path,
                    "A different executable with the default name remains a custom selection.");
            }
            finally
            {
                if (File.Exists(destination)) File.Delete(destination);
                if (Directory.Exists(directory)) Directory.Delete(directory);
            }
        }

        if (args.Contains("--hardware"))
        {
            using var hardware = new Hardware();
            Thread.Sleep(1200);
            var sample = hardware.Read();
            Check(sample.CpuLoad is >= 0 and <= 100 && sample.RamUsed > 0 && sample.RamAvailable.HasValue,
                "Windows CPU and RAM readings.");
            Console.WriteLine($"CPU {sample.CpuLoad:0.0}% | GPU {sample.GpuLoad:0.0}% | VRAM {sample.VramUsed:0.0} MiB");
            foreach (string warning in hardware.Warnings) Console.WriteLine(warning);
        }
        Console.WriteLine("Settings and overlay tests passed.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    private sealed class TestWindow : Form
    {
        protected override bool ShowWithoutActivation => true;
    }
}
