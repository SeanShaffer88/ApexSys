using System.Runtime.InteropServices;
using System.Net.NetworkInformation;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.PawnIo;
using System.Security.Principal;

namespace HardwareLens;

public sealed class MonitorService : IDisposable
{
    private Computer? computer;
    private ulong previousIdle, previousKernel, previousUser;
    private readonly Dictionary<string, (long Received, long Sent)> lastNetwork = [];
    private long previousTick;
    public string? SensorWarning { get; private set; }
    public static string? AccessWarning => !PawnIo.IsInstalled
        ? "CPU temperature requires the PawnIO driver. Install the official signed driver from https://pawnio.eu, then restart Hardware Lens."
        : !new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)
            ? "CPU temperature requires administrator access. Restart Hardware Lens as administrator."
            : null;
    public void Initialize()
    {
        try
        {
            SensorWarning = AccessWarning;
            computer = new Computer { IsCpuEnabled = true, IsGpuEnabled = true, IsMemoryEnabled = true, IsMotherboardEnabled = true, IsStorageEnabled = true };
            computer.Open();
        }
        catch (Exception e) { SensorWarning = "Some hardware sensors could not be opened: " + e.Message; }
    }
    public LiveSample Read()
    {
        double? cpu = null;
        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            ulong total = (kernel - previousKernel) + (user - previousUser), idleDelta = idle - previousIdle;
            if (previousKernel != 0 && total > 0) cpu = Math.Clamp(100d * (total - Math.Min(total,idleDelta)) / total, 0, 100);
            previousIdle = idle; previousKernel = kernel; previousUser = user;
        }
        var mem = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref mem)) throw new InvalidOperationException("Windows could not read memory status.");
        var tick = Environment.TickCount64;
        double seconds = (tick-previousTick)/1000d, receive = 0, send = 0;
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.OperationalStatus == OperationalStatus.Up))
        {
            try
            {
                var stats = n.GetIPStatistics();
                if (previousTick != 0 && seconds > 0 && lastNetwork.TryGetValue(n.Id, out var last))
                {
                    receive += Math.Max(0,stats.BytesReceived-last.Received)/seconds;
                    send += Math.Max(0,stats.BytesSent-last.Sent)/seconds;
                }
                lastNetwork[n.Id] = (stats.BytesReceived, stats.BytesSent);
            }
            catch (NetworkInformationException) { }
        }
        previousTick = tick;
        var sensors = new List<SensorReading>();
        if (computer is not null)
        {
            try { foreach (var hw in computer.Hardware) Visit(hw, sensors); }
            catch (Exception e) { SensorWarning = "Some sensor readings are unavailable: " + e.Message; }
        }
        return new LiveSample(DateTimeOffset.Now, cpu, mem.TotalPhysical > 0 ? 100d*(mem.TotalPhysical-mem.AvailablePhysical)/mem.TotalPhysical : 0,
            mem.TotalPhysical-mem.AvailablePhysical, mem.TotalPhysical, receive, send, sensors);
    }
    private static void Visit(IHardware hardware, List<SensorReading> readings)
    {
        hardware.Update();
        foreach (var s in hardware.Sensors)
        {
            if (s.Value is not float value || !float.IsFinite(value)) continue;
            // PC temperature interfaces sometimes return 0 when a privileged read failed.
            // Do not present these invalid temperatures as usable readings.
            if(s.SensorType == SensorType.Temperature && (value <= 0 || value > 150)) continue;
            string unit = s.SensorType switch { SensorType.Temperature => "°C", SensorType.Load or SensorType.Control or SensorType.Level => "%", SensorType.Clock => "MHz", SensorType.Fan => "RPM", SensorType.Voltage => "V", SensorType.Power => "W", SensorType.Data => "GB", SensorType.SmallData => "MB", SensorType.Throughput => "B/s", _ => s.SensorType.ToString() };
            readings.Add(new(hardware.Name, s.Name, s.SensorType.ToString(), value, unit, hardware.HardwareType.ToString()));
        }
        foreach (var child in hardware.SubHardware) Visit(child, readings);
    }
    public void Dispose() { try { computer?.Close(); } catch { } }
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    [StructLayout(LayoutKind.Sequential)] private struct MemoryStatus
    {
        public uint Length, MemoryLoad;
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile, TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }
}
