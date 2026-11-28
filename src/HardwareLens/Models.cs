using System.Text.Json;
using System.Text;
using System.Xml.Linq;
using System.IO;

namespace HardwareLens;

public sealed record Detail(string Name, string Value);
public sealed record Device(string Name, List<Detail> Details);
public sealed record Category(string Name, List<Device> Devices);
public sealed record SensorReading(string Hardware, string Name, string Type, float? Value, string Unit, string? HardwareType = null);
public sealed record LiveSample(DateTimeOffset Time, double? CpuPercent, double MemoryPercent, ulong MemoryUsed,
    ulong MemoryTotal, double ReceiveBytesPerSecond, double SendBytesPerSecond, List<SensorReading> Sensors)
{
    public ulong? SystemDriveTotal { get; init; }
    public ulong? SystemDriveFree { get; init; }
}
public sealed class Snapshot
{
    public int SchemaVersion { get; set; } = 1;
    public string Application { get; set; } = "Hardware Lens";
    public DateTimeOffset CapturedAt { get; set; } = DateTimeOffset.Now;
    public string Machine { get; set; } = Environment.MachineName;
    public bool IsRedacted { get; set; }
    public List<Category> Categories { get; set; } = [];
    public LiveSample? Sample { get; set; }
    public List<string> Warnings { get; set; } = [];
}

public static class Reports
{
    public static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    public static void Save(Snapshot snapshot, string path)
    {
        string extension = Path.GetExtension(path).ToLowerInvariant();
        string content = extension switch
        {
            ".xml" => new XDocument(new XElement("HardwareLens", new XAttribute("schemaVersion", snapshot.SchemaVersion),
                new XElement("Machine", snapshot.Machine), new XElement("IdentifiersRedacted",snapshot.IsRedacted),new XElement("CapturedAt", snapshot.CapturedAt.ToString("O")),
                snapshot.Categories.Select(c => new XElement("Category", new XAttribute("name", c.Name),
                    c.Devices.Select(d => new XElement("Device", new XAttribute("name", d.Name),
                        d.Details.Select(p => new XElement("Property", new XAttribute("name", p.Name), p.Value)))))),
                new XElement("LiveSampleJson", JsonSerializer.Serialize(snapshot.Sample, JsonOptions)),
                new XElement("Warnings", snapshot.Warnings.Select(w => new XElement("Warning", w))))).ToString(),
            ".txt" => ToText(snapshot),
            _ => JsonSerializer.Serialize(snapshot, JsonOptions)
        };
        File.WriteAllText(path, content, new UTF8Encoding(false));
    }
    public static Snapshot Load(string path) => Load(path, requireExplicitHeader: false);

    public static Snapshot Load(string path, bool requireExplicitHeader)
    {
        if (new FileInfo(path).Length > 20 * 1024 * 1024) throw new InvalidDataException("Snapshot exceeds the 20 MB limit.");
        var content = File.ReadAllText(path);
        Snapshot? data;
        if (requireExplicitHeader)
        {
            using var document = JsonDocument.Parse(content);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                new[] { "Application", "SchemaVersion", "Machine", "CapturedAt", "Categories", "Warnings" }
                    .Any(name => !root.TryGetProperty(name, out _)))
                throw new InvalidDataException("Missing ApexSys snapshot fields.");
            data = root.Deserialize<Snapshot>(JsonOptions);
        }
        else
        {
            data = JsonSerializer.Deserialize<Snapshot>(content, JsonOptions);
        }
        if (data is null || string.IsNullOrWhiteSpace(data.Machine) || data.Application != "Hardware Lens" || data.SchemaVersion != 1 || data.Categories is null || data.Warnings is null ||
            data.Categories.Any(c => c is null || c.Name is null || c.Devices is null || c.Devices.Any(d => d is null || d.Name is null || d.Details is null || d.Details.Any(p => p is null || p.Name is null || p.Value is null))) ||
            data.Sample is { Sensors: null } || data.Sample?.Sensors.Any(s => s is null || s.Name is null || s.Hardware is null || s.Type is null || s.Unit is null) == true)
            throw new InvalidDataException("This file is not a supported Hardware Lens snapshot.");
        return data;
    }
    public static string ToText(Snapshot s)
    {
        var b = new StringBuilder($"HARDWARE LENS\n{s.Machine}\nCaptured: {s.CapturedAt:O}\n\n");
        foreach (var c in s.Categories)
        {
            b.AppendLine(c.Name.ToUpperInvariant());
            foreach (var d in c.Devices) { b.AppendLine($"  {d.Name}"); foreach (var p in d.Details) b.AppendLine($"    {p.Name}: {p.Value}"); }
            b.AppendLine();
        }
        if (s.Sample is { } l)
        {
            b.AppendLine($"LIVE READINGS at {l.Time:O}\nCPU: {l.CpuPercent?.ToString("F1") ?? "Unavailable"}%\nMemory: {l.MemoryPercent:F1}%\nReceive: {l.ReceiveBytesPerSecond:F0} B/s\nSend: {l.SendBytesPerSecond:F0} B/s");
            foreach (var x in l.Sensors) b.AppendLine($"  {x.Hardware} / {x.Name}: {x.Value?.ToString("F1") ?? "Unavailable"} {x.Unit}");
        }
        foreach (var w in s.Warnings) b.AppendLine($"Note: {w}");
        return b.ToString();
    }
}
