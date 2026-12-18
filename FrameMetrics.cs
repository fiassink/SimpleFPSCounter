using System.Globalization;
using System.Text;

namespace SimpleFPSCounter;

internal record FrameSample(double Time, double Milliseconds, string Type);
internal record FrameSnapshot(double? Fps, double? Minimum, double? Maximum, double? Low,
    double? FrameTime, double[] Graph, bool[] Stutters, int ApplicationFrames, int GeneratedFrames,
    double? ApplicationFps);

internal sealed class FrameMetrics
{
    private readonly Queue<FrameSample> samples = new();
    private readonly Queue<(double Time, double Fps)> rates = new();
    private double lastRateTime;
    private double lastFrameTime;

    public void Reset()
    {
        samples.Clear();
        rates.Clear();
        lastRateTime = 0;
        lastFrameTime = 0;
    }

    public void Add(double now, double milliseconds, string type)
    {
        if (!double.IsFinite(milliseconds) || milliseconds <= 0 || milliseconds > 10000) return;
        samples.Enqueue(new(now, milliseconds, type));
        lastFrameTime = now;
        Prune(now);
    }

    private void Prune(double now)
    {
        while (samples.TryPeek(out var sample) && now - sample.Time > 60) samples.Dequeue();
        while (rates.TryPeek(out var rate) && now - rate.Time > 60) rates.Dequeue();
    }

    public FrameSnapshot Snapshot(double now)
    {
        Prune(now);
        var frames = samples.ToArray();
        var recent = frames.Where(s => now - s.Time <= 1).ToArray();
        double? fps = recent.Length > 0 && now - lastFrameTime <= 2
            ? 1000.0 * recent.Length / recent.Sum(s => s.Milliseconds) : null;
        if (fps.HasValue && now - lastRateTime >= 1)
        {
            rates.Enqueue((now, fps.Value));
            lastRateTime = now;
        }

        var slowest = frames.Select(s => s.Milliseconds).OrderByDescending(x => x)
            .Take((int)Math.Ceiling(frames.Length * 0.01)).ToArray();
        double? low = slowest.Length > 0 ? 1000.0 / slowest.Average() : null;
        var graph = frames.TakeLast(120).Select(s => s.Milliseconds).ToArray();
        var sorted = graph.OrderBy(x => x).ToArray();
        double threshold = sorted.Length == 0 ? 50 : Math.Max(50, sorted[sorted.Length / 2] * 2);
        int applicationFrames = recent.Count(s => s.Type == "Application");
        int generatedFrames = recent.Count(s => s.Type is "Intel XeSS-FG" or "AMD AFMF");
        double? applicationFps = fps.HasValue && generatedFrames > 0 && applicationFrames > 0 &&
            applicationFrames + generatedFrames == recent.Length
            ? fps.Value * applicationFrames / recent.Length : null;
        return new(fps, rates.Count > 0 ? rates.Min(r => r.Fps) : null,
            rates.Count > 0 ? rates.Max(r => r.Fps) : null, low,
            recent.Length > 0 ? recent[^1].Milliseconds : null, graph,
            graph.Select(x => x > threshold).ToArray(),
            applicationFrames, generatedFrames, applicationFps);
    }
}

internal sealed class PresentCsv
{
    private Dictionary<string, int>? columns;

    public bool TryRead(string line, out int pid, out string chain, out double ms, out string type)
    {
        pid = 0; chain = ""; ms = 0; type = "";
        var fields = Split(line);
        if (fields.Contains("ProcessID", StringComparer.OrdinalIgnoreCase) &&
            fields.Contains("MsBetweenDisplayChange", StringComparer.OrdinalIgnoreCase))
        {
            columns = fields.Select((name, index) => (name, index))
                .ToDictionary(x => x.name, x => x.index, StringComparer.OrdinalIgnoreCase);
            return false;
        }
        if (columns == null) return false;
        string Get(string name) => columns.TryGetValue(name, out int index) && index < fields.Count ? fields[index] : "";
        chain = Get("SwapChainAddress");
        type = Get("FrameType");
        return int.TryParse(Get("ProcessID"), out pid) && chain.Length > 0
            && double.TryParse(Get("MsBetweenDisplayChange"), NumberStyles.Float, CultureInfo.InvariantCulture, out ms)
            && double.IsFinite(ms) && ms > 0;
    }

    private static List<string> Split(string line)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                if (quoted && i + 1 < line.Length && line[i + 1] == '"') { field.Append('"'); i++; }
                else quoted = !quoted;
            }
            else if (c == ',' && !quoted) { fields.Add(field.ToString()); field.Clear(); }
            else field.Append(c);
        }
        fields.Add(field.ToString());
        return fields;
    }
}
