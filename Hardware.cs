using System.ComponentModel;
using System.Runtime.InteropServices;

namespace SimpleFPSCounter;

internal record HardwareSnapshot(float? CpuLoad, float? CpuTemp, float? GpuLoad,
    float? GpuTemp, float? RamUsed, float? RamAvailable, float? VramUsed, float? VramTotal);

internal sealed class Hardware : IDisposable
{
    private const uint MoreData = 0x800007D2;
    private const uint NoData = 0x800007D5;
    private const uint NoInstance = 0x800007D1;
    private const uint DoubleFormat = 0x00000200 | 0x00008000;
    private IntPtr query;
    private IntPtr gpuCounter;
    private IntPtr vramCounter;
    private ulong lastIdle, lastKernel, lastUser;
    public List<string> Warnings { get; } = new();

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length, MemoryLoad;
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile;
        public ulong TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CounterValue
    {
        public uint Status;
        public double Value;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CounterItem
    {
        public IntPtr Name;
        public CounterValue Value;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(string? dataSource, IntPtr userData, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);
    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format,
        ref uint bufferSize, out uint itemCount, IntPtr buffer);
    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);

    public Hardware()
    {
        if (!GetSystemTimes(out lastIdle, out lastKernel, out lastUser))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Não foi possível iniciar a leitura da CPU.");
        uint result = PdhOpenQuery(null, IntPtr.Zero, out query);
        if (result != 0) throw new InvalidOperationException($"Não foi possível abrir os contadores do Windows (0x{result:X8}).");
        AddCounter(@"\GPU Engine(*)\Utilization Percentage", out gpuCounter, "uso da GPU");
        AddCounter(@"\GPU Adapter Memory(*)\Dedicated Usage", out vramCounter, "VRAM");
        if (gpuCounter != IntPtr.Zero || vramCounter != IntPtr.Zero)
        {
            result = PdhCollectQueryData(query);
            if (result != 0 && result != NoData)
                Warnings.Add($"Não foi possível iniciar a leitura da GPU (0x{result:X8}).");
        }
    }

    private void AddCounter(string path, out IntPtr counter, string name)
    {
        uint result = PdhAddEnglishCounter(query, path, IntPtr.Zero, out counter);
        if (result != 0)
        {
            counter = IntPtr.Zero;
            Warnings.Add($"Contador de {name} indisponível (0x{result:X8}).");
        }
    }

    public HardwareSnapshot Read()
    {
        if (!GetSystemTimes(out ulong idle, out ulong kernel, out ulong user))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Não foi possível ler o uso da CPU.");
        ulong idleDelta = idle - lastIdle, totalDelta = (kernel - lastKernel) + (user - lastUser);
        lastIdle = idle; lastKernel = kernel; lastUser = user;
        float? cpu = totalDelta > 0 && idleDelta <= totalDelta
            ? (float)(100.0 * (totalDelta - idleDelta) / totalDelta) : null;
        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref memory))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Não foi possível ler a memória RAM.");

        float? gpu = null, vram = null;
        if (gpuCounter != IntPtr.Zero || vramCounter != IntPtr.Zero)
        {
            uint result = PdhCollectQueryData(query);
            if (result != 0 && result != NoData)
                throw new InvalidOperationException($"Não foi possível atualizar os contadores da GPU (0x{result:X8}).");
            if (result == 0)
            {
                var engines = ReadCounter(gpuCounter)
                    .Where(x => x.Name.Contains("_luid_", StringComparison.OrdinalIgnoreCase))
                    .GroupBy(x => x.Name[x.Name.IndexOf("_luid_", StringComparison.OrdinalIgnoreCase)..],
                        StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.Sum(x => x.Value)).ToArray();
                if (engines.Length > 0) gpu = (float)Math.Clamp(engines.Max(), 0, 100);
                var memoryCounters = ReadCounter(vramCounter).Select(x => x.Value).ToArray();
                if (memoryCounters.Length > 0) vram = (float)(memoryCounters.Max() / (1024 * 1024));
            }
        }
        return new(cpu, null, gpu, null,
            (float)((memory.TotalPhysical - memory.AvailablePhysical) / 1073741824.0),
            (float)(memory.AvailablePhysical / 1073741824.0), vram, null);
    }

    private static List<(string Name, double Value)> ReadCounter(IntPtr counter)
    {
        var values = new List<(string, double)>();
        if (counter == IntPtr.Zero) return values;
        uint size = 0;
        uint result = PdhGetFormattedCounterArray(counter, DoubleFormat, ref size, out _, IntPtr.Zero);
        if (result is NoData or NoInstance || (result == 0 && size == 0)) return values;
        if (result != MoreData) throw new InvalidOperationException($"Não foi possível consultar os contadores (0x{result:X8}).");
        for (int attempt = 0; attempt < 3; attempt++)
        {
            IntPtr buffer = Marshal.AllocHGlobal(checked((int)size));
            try
            {
                result = PdhGetFormattedCounterArray(counter, DoubleFormat, ref size, out uint count, buffer);
                if (result == MoreData) continue;
                if (result is NoData or NoInstance) return values;
                if (result != 0) throw new InvalidOperationException($"Não foi possível ler os contadores (0x{result:X8}).");
                int stride = Marshal.SizeOf<CounterItem>();
                for (int i = 0; i < count; i++)
                {
                    var item = Marshal.PtrToStructure<CounterItem>(IntPtr.Add(buffer, checked(i * stride)));
                    if (item.Value.Status <= 1 && double.IsFinite(item.Value.Value) && item.Value.Value >= 0)
                        values.Add((Marshal.PtrToStringUni(item.Name) ?? "", item.Value.Value));
                }
                return values;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        throw new InvalidOperationException("Os contadores da GPU mudaram durante a leitura; tente novamente.");
    }

    public void Dispose()
    {
        if (query == IntPtr.Zero) return;
        uint result = PdhCloseQuery(query);
        query = IntPtr.Zero;
        if (result != 0) throw new InvalidOperationException($"Não foi possível fechar os contadores do Windows (0x{result:X8}).");
    }
}
