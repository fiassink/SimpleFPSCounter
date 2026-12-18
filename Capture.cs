using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace SimpleFPSCounter;

internal sealed class Capture : IDisposable
{
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();

    private readonly object gate = new();
    private readonly FrameMetrics metrics = new();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly string session = $"SimpleFPSCounter-{Environment.ProcessId}";
    private Process? process;
    private int target;
    private string? chain;
    private volatile bool stopping;
    private readonly StringBuilder error = new();
    public event Action<string>? Failed;
    public string TargetName { get; private set; } = "Aguardando aplicativo";
    public IntPtr TargetWindow { get; private set; }
    public bool IsRunning => process is { HasExited: false };

    public void Start(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("Selecione o executável oficial do PresentMon.", path);
        var start = new ProcessStartInfo(path)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var arg in new[] { "--output_stdout", "--no_console_stats",
                     "--track_frame_type", "--session_name", session })
            start.ArgumentList.Add(arg);
        var child = new Process { StartInfo = start, EnableRaisingEvents = true };
        if (!child.Start()) throw new InvalidOperationException("Não foi possível iniciar o PresentMon.");
        process = child;
        var output = ReadOutput(child);
        var errors = ReadErrors(child);
        _ = MonitorExit(child, output, errors);
    }

    public void UpdateTarget()
    {
        IntPtr window = GetForegroundWindow();
        if (window == IntPtr.Zero || window == GetShellWindow()) return;
        GetWindowThreadProcessId(window, out uint id);
        if (id == 0 || id == Environment.ProcessId) return;
        lock (gate)
        {
            TargetWindow = window;
            if (target == (int)id) return;
            target = (int)id;
            chain = null;
            metrics.Reset();
            try { using var p = Process.GetProcessById(target); TargetName = p.ProcessName; }
            catch (ArgumentException) { TargetName = $"PID {target}"; }
            catch (InvalidOperationException) { TargetName = $"PID {target}"; }
        }
    }

    public FrameSnapshot Snapshot()
    {
        lock (gate) return metrics.Snapshot(clock.Elapsed.TotalSeconds);
    }

    private async Task ReadOutput(Process child)
    {
        var csv = new PresentCsv();
        string? line;
        while ((line = await child.StandardOutput.ReadLineAsync()) != null)
        {
            if (!csv.TryRead(line, out int pid, out string swapchain, out double ms, out string type))
            {
                if (!line.Contains(',') && line.Length > 0) AppendError(line);
                continue;
            }
            lock (gate)
            {
                if (pid != target) continue;
                chain ??= swapchain;
                if (chain == swapchain) metrics.Add(clock.Elapsed.TotalSeconds, ms, type);
            }
        }
    }

    private async Task ReadErrors(Process child)
    {
        string? line;
        while ((line = await child.StandardError.ReadLineAsync()) != null) AppendError(line);
    }

    private void AppendError(string line)
    {
        lock (error)
            if (error.Length < 3000) error.AppendLine(line);
    }

    private async Task MonitorExit(Process child, Task output, Task errors)
    {
        await child.WaitForExitAsync();
        await Task.WhenAll(output, errors);
        if (!stopping)
        {
            string detail;
            lock (error) detail = error.ToString().Trim();
            Failed?.Invoke($"PresentMon encerrou (código {child.ExitCode}). " +
                (detail.Length > 0 ? detail : "Verifique permissões e a versão do executável."));
        }
    }

    public void Dispose()
    {
        stopping = true;
        if (process is not { } child) return;
        if (!child.HasExited)
        {
            child.Kill();
            child.WaitForExit(3000);
            try
            {
                var stop = new ProcessStartInfo(child.StartInfo.FileName) { UseShellExecute = false, CreateNoWindow = true };
                stop.ArgumentList.Add("--session_name");
                stop.ArgumentList.Add(session);
                stop.ArgumentList.Add("--terminate_existing_session");
                using var cleanup = Process.Start(stop);
                cleanup?.WaitForExit(3000);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                System.Diagnostics.Debug.WriteLine($"Falha ao encerrar sessão ETW: {ex.Message}");
            }
        }
        // The asynchronous readers retain the process until they observe EOF.
    }
}
