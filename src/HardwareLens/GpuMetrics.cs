namespace HardwareLens;

public sealed record GpuMetrics(string Name, float? Temperature, float? Usage)
{
    public static GpuMetrics? Select(Snapshot snapshot,string? preferred=null)
    {
        var names = snapshot.Categories.FirstOrDefault(c => c.Name == "Graphics")?.Devices.Select(d => d.Name).ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
        var devices = (snapshot.Sample?.Sensors ?? []).Where(s => s.HardwareType?.StartsWith("Gpu", StringComparison.Ordinal) == true || names.Contains(s.Hardware))
            .GroupBy(s => s.Hardware)
            .OrderBy(g=>g.Key==preferred ? 0 : 1).ThenBy(g => g.Any(s => s.HardwareType is "GpuNvidia" or "GpuAmd") ? 0 : 1).ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase);
        foreach(var device in devices)
        {
            // Never substitute memory temperature or memory/power utilization for GPU core readings.
            float? Find(string type, params string[] preferredNames)
            {
                foreach(string name in preferredNames)
                {
                    var sensor = device.FirstOrDefault(s => s.Type == type && s.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && s.Value is float v && float.IsFinite(v) && (type=="Load" ? v>=0 && v<=100 : v>0 && v<=150));
                    if(sensor is not null) return sensor.Value;
                }
                return null;
            }
            return new(device.Key, Find("Temperature", "GPU Core", "GPU Temperature", "GPU"), Find("Load", "GPU Core", "D3D 3D", "GPU Total"));
        }
        return null;
    }
}
