using System.Globalization;
using System.Text.Json;
using HardwareLens;

var json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
return args switch
{
    ["snapshot", var file] => Run(() => Inspect(file)),
    ["compare", var baseline, var target] => Run(() => Compare(baseline, target)),
    ["report", var snapshot] => Run(() => Report(snapshot)),
    ["simulate"] => Run(() => Simulate(4201, false)),
    ["simulate", var input] when int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seed)
        => Run(() => Simulate(seed, false)),
    ["simulate-cutoff"] => Run(() => Simulate(4201, true)),
    ["--help"] or ["-h"] => Help(),
    _ => UsageError(),
};

int Help()
{
    Console.WriteLine("""
        ApexSys command line (offline and read-only)
          snapshot FILE           Check and summarize a saved ApexSys snapshot.
          compare BEFORE AFTER   Compare two snapshots after removing known identifiers.
          report FILE             Return a text report with known identifiers removed.
          simulate [SEED]         Run all five modeled phases (not a real benchmark).
          simulate-cutoff         Demonstrate the modeled heat cutoff (no hardware stress).
        Results are JSON. No window, hardware polling, driver, or workload is started.
        """);
    return 0;
}

int UsageError()
{
    Error("Invalid command or arguments. See --help.");
    return 2;
}

object Inspect(string file)
{
    var snapshot = LoadSnapshot(file);
    var categories = SnapshotTools.Redact(snapshot).Categories;
    return new
    {
        capturedAt = snapshot.CapturedAt,
        hasSample = snapshot.Sample is not null,
        sensorCount = snapshot.Sample?.Sensors.Count ?? 0,
        warningCount = snapshot.Warnings.Count,
        categories = categories.Select(category => new
        {
            name = category.Name,
            deviceCount = category.Devices.Count,
        }),
    };
}

object Compare(string baseline, string target)
{
    var changes = SnapshotTools.Compare(SnapshotTools.Redact(LoadSnapshot(baseline)),
                                        SnapshotTools.Redact(LoadSnapshot(target)));
    return new { redacted = true, changeCount = changes.Count, changes };
}

object Report(string file)
{
    var snapshot = SnapshotTools.Redact(LoadSnapshot(file));
    return new { redacted = true, text = Reports.ToText(snapshot) };
}

SimulationRun Simulate(int seed, bool cutoff)
{
    using var engine = new SimulationEngine(seed);
    engine.Start(stress: cutoff);
    for (int step = 0; step < 1000 && engine.Running; step++)
        engine.Advance();

    var result = engine.Export();
    bool completed = cutoff ? result.Cutoff : result.Status == "Completed" && result.Results.Count == 5;
    if (!completed)
        throw new InvalidDataException("The modeled run did not reach its expected end.");
    return result;
}

Snapshot LoadSnapshot(string path) => Reports.Load(path, requireExplicitHeader: true);

int Run(Func<object> operation)
{
    try
    {
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            schemaVersion = 1, ok = true, result = operation(),
        }, json));
        return 0;
    }
    catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException
                                         or ArgumentException or JsonException)
    {
        Error(exception.Message);
        return 1;
    }
}

void Error(string message) => Console.Error.WriteLine(JsonSerializer.Serialize(new
{
    schemaVersion = 1, ok = false, error = message,
}, json));
