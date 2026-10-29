using System.IO;
using System.Text.Json;

namespace HardwareLens;

public static class AppPaths
{
    public static string? TestRoot { get; set; }
    public static string Marker => Path.Combine(TestRoot ?? AppContext.BaseDirectory,"portable.flag");
    public static bool Portable => File.Exists(Marker);
    public static string ProfileDirectory
    {
        get
        {
            if(TestRoot is not null)return Path.Combine(TestRoot,Portable ? "Portable" : "Local");
            if(Portable)return Path.Combine(AppContext.BaseDirectory,"Data");
            string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),target=Path.Combine(local,"ApexSys");
            Migrate(Path.Combine(local,"HardwareLens"),target);return target;
        }
    }
    public static void Migrate(string source,string destination)
    {
        if(!Directory.Exists(source))return;
        Directory.CreateDirectory(destination);
        foreach(string name in new[]{"settings.json","benchmarks.json","simulation-history.json","errors.log"})
        {
            string from=Path.Combine(source,name),to=Path.Combine(destination,name);
            if(File.Exists(from) && !File.Exists(to))File.Copy(from,to,false);
        }
    }
    public static void SetPortable(bool enabled)
    {
        string before=ProfileDirectory;
        if(enabled)File.WriteAllText(Marker,"ApexSys Portable Profile");else if(File.Exists(Marker))File.Delete(Marker);
        string after=ProfileDirectory;Directory.CreateDirectory(after);
        foreach(string file in new[]{"settings.json","benchmarks.json","simulation-history.json"})
        {
            string source=Path.Combine(before,file),target=Path.Combine(after,file);
            if(source!=target && File.Exists(source) && !File.Exists(target))File.Copy(source,target);
        }
    }
}
public sealed class UserSettings
{
    public string? SelectedGpu { get; set; }
    public List<string> OverviewCards { get; set; }=["CPU","GPU","Memory"];
    public bool RedactReports { get; set; }=true;
    public bool AdaptivePolling { get; set; }=true;
    public bool Fahrenheit { get; set; }
    public bool ThermalAlerts { get; set; }
    public int CpuLimit { get; set; }=90;
    public int GpuLimit { get; set; }=85;
    public string BenchmarkProfile { get; set; }="Standard";
    public int BenchmarkRepetitions { get; set; }=3;
    public static readonly string[] CardOptions=["CPU","GPU","Memory","VRAM","Network","Storage"];
    public void Validate()
    {
        if(OverviewCards is null || OverviewCards.Count is <1 or >3 || OverviewCards.Distinct().Count()!=OverviewCards.Count || OverviewCards.Any(c=>!CardOptions.Contains(c)))throw new InvalidDataException("Choose one to three different overview cards.");
        if(CpuLimit is <40 or >110 || GpuLimit is <40 or >110)throw new InvalidDataException("Temperature limits must be 40–110 °C.");
        if(!new[]{"Quick","Standard","Extended"}.Contains(BenchmarkProfile) || !new[]{1,3,5}.Contains(BenchmarkRepetitions))throw new InvalidDataException("Invalid benchmark profile or repetition count.");
    }
    public static UserSettings Load()
    {
        string path=Path.Combine(AppPaths.ProfileDirectory,"settings.json");
        if(!File.Exists(path))return new();
        if(new FileInfo(path).Length>65536)throw new InvalidDataException("Settings file is too large.");
        var result=JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(path)) ?? throw new InvalidDataException("Invalid settings.");result.Validate();return result;
    }
    public void Save()
    {
        Validate();Directory.CreateDirectory(AppPaths.ProfileDirectory);
        string path=Path.Combine(AppPaths.ProfileDirectory,"settings.json"),temp=path+".tmp";
        File.WriteAllText(temp,JsonSerializer.Serialize(this,Reports.JsonOptions));File.Move(temp,path,true);
    }
}
