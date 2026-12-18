using SimpleFPSCounter;
using System.Drawing;

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
static bool Near(double? actual, double expected) => actual.HasValue && Math.Abs(actual.Value - expected) < 0.0001;

var csv = new PresentCsv();
Check(!csv.TryRead("Application,ProcessID,SwapChainAddress,FrameType,MsBetweenDisplayChange", out _, out _, out _, out _), "Header is not a frame.");
Check(csv.TryRead("\"Game, Inc\",42,0x123,AMD AFMF,16.5", out int pid, out string chain, out double ms, out string type)
    && pid == 42 && chain == "0x123" && ms == 16.5 && type == "AMD AFMF", "CSV data and quoted names.");
Check(!csv.TryRead("game,42,0x123,Application,NA", out _, out _, out _, out _), "Undisplayed frames are rejected.");
Check(!csv.TryRead("game,42,0x123,Application,NaN", out _, out _, out _, out _), "Non-finite durations are rejected.");

var metrics = new FrameMetrics();
Check(metrics.Snapshot(0).Fps is null, "Empty input has no FPS.");
for (int i = 0; i < 99; i++) metrics.Add(i / 100.0, 10, "Application");
metrics.Add(0.99, 100, "AMD AFMF");
var snapshot = metrics.Snapshot(1);
Check(Near(snapshot.Fps, 100000.0 / 1090), "Current FPS uses display intervals.");
Check(Near(snapshot.Low, 10), "1% low averages the slowest intervals.");
Check(snapshot.GeneratedFrames == 1 && snapshot.ApplicationFrames == 99, "Frame type counts.");
Check(Near(snapshot.ApplicationFps, 99000.0 / 1090), "Application FPS is measured over total display time.");
Check(snapshot.Stutters[^1], "A long frame is marked as a possible stutter.");
Check(metrics.Snapshot(3.1).Fps is null, "FPS expires without frames.");
Check(metrics.Snapshot(61).Low is null, "Old data expires.");
metrics.Add(62, 16, "Application");
metrics.Reset();
Check(metrics.Snapshot(62).Low is null, "Reset clears process history.");
metrics.Add(63, 10, "Application");
Check(metrics.Snapshot(63).ApplicationFps is null, "No FG claim without identified generated frames.");
metrics.Add(63.1, 10, "AMD AFMF");
metrics.Add(63.2, 10, "Unknown");
Check(metrics.Snapshot(63.2).ApplicationFps is null, "Unrecognized frame types make separation unavailable.");
metrics.Reset();
metrics.Add(64, 10, "Intel XeSS-FG");
Check(metrics.Snapshot(64).ApplicationFps is null, "Generated-only sample cannot establish the application FPS.");
var area = new Rectangle(-1920, 40, 1920, 1040);
var size = new Size(200, 80);
var corners = new[] { new Point(-1908, 52), new Point(-212, 52), new Point(-212, 988), new Point(-1908, 988) };
for (int i = 0; i < 4; i++)
{
    Check(CornerPlacement.Position(area, size, 12, i) == corners[i], $"Corner {i} position.");
    Check(CornerPlacement.Next(area, new Rectangle(corners[i], size), 12) == (i + 1) % 4, $"Corner {i} cycle.");
}
Check(CornerPlacement.Next(area, new Rectangle(-1890, 70, 200, 80), 12) == 1, "Free placement uses nearest corner.");
Check(CornerPlacement.Position(new Rectangle(0, 0, 100, 100), new Size(200, 200), 12, 2) == new Point(12, 12),
    "Oversized overlay is not placed outside the working area's origin.");
Console.WriteLine("Metrics and CSV tests passed.");

if (args.Length == 2 && args[0] == "--presentmon")
{
    var start = new System.Diagnostics.ProcessStartInfo(args[1])
    {
        UseShellExecute = false, CreateNoWindow = true,
        RedirectStandardOutput = true, RedirectStandardError = true
    };
    foreach (string arg in new[] { "--output_stdout", "--no_console_stats", "--track_frame_type",
                 "--session_name", $"SimpleFPSCounter-test-{Environment.ProcessId}",
                 "--timed", "3", "--terminate_after_timed" })
        start.ArgumentList.Add(arg);
    using var process = System.Diagnostics.Process.Start(start) ?? throw new Exception("PresentMon failed to start.");
    Task<string> errors = process.StandardError.ReadToEndAsync();
    var live = new PresentCsv();
    int count = 0;
    string? line;
    while ((line = process.StandardOutput.ReadLine()) != null)
        if (live.TryRead(line, out _, out _, out _, out _)) count++;
    process.WaitForExit();
    Check(process.ExitCode == 0, $"PresentMon exited with {process.ExitCode}: {errors.GetAwaiter().GetResult()}");
    Check(count > 0, "PresentMon did not report display frames; keep a graphical application active.");
    Console.WriteLine($"PresentMon integration passed ({count} display intervals).");
}
