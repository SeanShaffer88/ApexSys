using System.Management;
using System.IO;
using System.Net.NetworkInformation;

namespace HardwareLens;

public static class Inventory
{
    public static readonly string[] Names = ["Overview", "Operating system", "Processor", "Memory", "Motherboard", "Graphics", "Storage", "Optical drives", "Audio", "Peripherals", "Network", "Sensors", "Benchmark"];
    public static Snapshot Capture()
    {
        var s = new Snapshot();
        List<Device> Query(string cls, params (string Key, string Label, string Format)[] fields)
        {
            try
            {
                using var search = new ManagementObjectSearcher(new ManagementScope("root\\cimv2"), new ObjectQuery($"SELECT {string.Join(",", fields.Select(f => f.Key).Distinct())} FROM {cls}"),
                    new System.Management.EnumerationOptions { Timeout = TimeSpan.FromSeconds(5), ReturnImmediately = true });
                using var results = search.Get();
                var devices = new List<Device>();
                foreach (ManagementObject item in results)
                {
                    using (item)
                    {
                        var details = fields.Select(f => new Detail(f.Label, Format(item[f.Key], f.Format))).ToList();
                        devices.Add(new Device(details.FirstOrDefault()?.Value ?? cls, details));
                    }
                }
                return devices;
            }
            catch (Exception e) { s.Warnings.Add($"{cls}: {e.Message}"); return []; }
        }
        void Add(string name, List<Device> devices) => s.Categories.Add(new Category(name, devices));
        Add("Operating system", Query("Win32_OperatingSystem", ("Caption","Edition",""), ("Version","Version",""), ("BuildNumber","Build",""),
            ("OSArchitecture","Architecture",""), ("InstallDate","Installed","date"), ("LastBootUpTime","Last boot","date"), ("SystemDirectory","System directory",""), ("Locale","Locale","")));
        Add("Processor", Query("Win32_Processor", ("Name","Model",""), ("Manufacturer","Manufacturer",""), ("NumberOfCores","Cores",""),
            ("NumberOfLogicalProcessors","Logical processors",""), ("MaxClockSpeed","Maximum clock","mhz"), ("SocketDesignation","Socket",""),
            ("L2CacheSize","L2 cache","kb"), ("L3CacheSize","L3 cache","kb"), ("AddressWidth","Address width","bits"), ("VirtualizationFirmwareEnabled","Virtualization in firmware","")));
        var memory = Query("Win32_PhysicalMemory", ("DeviceLocator","Slot",""), ("Manufacturer","Manufacturer",""), ("PartNumber","Part number",""),
            ("Capacity","Capacity","bytes"), ("ConfiguredClockSpeed","Configured transfer rate","mts"), ("Speed","Rated transfer rate","mts"),
            ("SMBIOSMemoryType","Memory type","memory"), ("FormFactor","Form factor","form"), ("DataWidth","Data width","bits"));
        memory.AddRange(Query("Win32_PhysicalMemoryArray", ("Location","Array location code",""), ("MemoryDevices","Slots in array",""), ("MaxCapacityEx","Maximum capacity","kbytes")));
        Add("Memory", memory);
        var board = Query("Win32_BaseBoard", ("Product","Model",""), ("Manufacturer","Manufacturer",""), ("Version","Revision",""), ("SerialNumber","Serial number",""));
        board.AddRange(Query("Win32_BIOS", ("Name","BIOS",""), ("Manufacturer","Vendor",""), ("SMBIOSBIOSVersion","Firmware version",""), ("ReleaseDate","Release date","date")));
        board.AddRange(Query("Win32_ComputerSystem", ("Model","System model",""), ("Manufacturer","Manufacturer",""), ("SystemType","System type",""), ("TotalPhysicalMemory","Usable physical memory","bytes")));
        Add("Motherboard", board);
        Add("Graphics", Query("Win32_VideoController", ("Name","Adapter",""), ("VideoProcessor","Processor",""), ("DriverVersion","Driver",""),
            ("DriverDate","Driver date","date"), ("CurrentHorizontalResolution","Width","px"), ("CurrentVerticalResolution","Height","px"),
            ("CurrentRefreshRate","Refresh rate","hz"), ("VideoModeDescription","Display mode","")));
        var storage = Query("Win32_DiskDrive", ("Model","Model",""), ("Size","Capacity","bytes"), ("InterfaceType","Interface reported by Windows",""),
            ("MediaType","Media type",""), ("FirmwareRevision","Firmware",""), ("SerialNumber","Serial number",""), ("Partitions","Partitions",""), ("Status","Windows device status",""));
        string? systemDiskModel=null;string? systemRoot=Path.GetPathRoot(Environment.SystemDirectory);
        try
        {
            using var logical=new System.Management.ManagementObject($"Win32_LogicalDisk.DeviceID='{systemRoot?.TrimEnd('\\')}'");
            using var partitions=logical.GetRelated("Win32_DiskPartition");
            foreach(System.Management.ManagementObject partition in partitions)
            {
                using(partition){using var disks=partition.GetRelated("Win32_DiskDrive");foreach(System.Management.ManagementObject disk in disks){using(disk){systemDiskModel=disk["Model"]?.ToString();if(!string.IsNullOrWhiteSpace(systemDiskModel))break;}}}
                if(!string.IsNullOrWhiteSpace(systemDiskModel))break;
            }
        }
        catch(Exception e) when(e is System.Management.ManagementException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException){s.Warnings.Add("System-volume physical disk mapping unavailable: "+e.Message);}
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady || drive.DriveType != DriveType.Fixed) continue;
                storage.Add(new Device($"Volume {drive.Name}", [new("Volume", drive.Name), new("Label", drive.VolumeLabel), new("File system", drive.DriveFormat),
                    new("Capacity", Bytes((ulong)drive.TotalSize)), new("Free", Bytes((ulong)drive.AvailableFreeSpace)), new("Used", Bytes((ulong)(drive.TotalSize-drive.AvailableFreeSpace)))]));
                if(drive.Name.Equals(systemRoot,StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(systemDiskModel))storage[^1].Details.Add(new("Backing physical disk model",systemDiskModel));
            }
            catch (IOException e) { s.Warnings.Add($"{drive.Name}: {e.Message}"); }
            catch (UnauthorizedAccessException e) { s.Warnings.Add($"{drive.Name}: {e.Message}"); }
        }
        Add("Storage", storage);
        Add("Optical drives", Query("Win32_CDROMDrive", ("Name","Device",""), ("Drive","Drive",""), ("MediaLoaded","Media loaded",""), ("Status","Status","")));
        Add("Audio", Query("Win32_SoundDevice", ("Name","Device",""), ("Manufacturer","Manufacturer",""), ("Status","Status","")));
        var peripherals = Query("Win32_Keyboard", ("Name","Keyboard",""), ("Description","Description",""), ("Status","Status",""));
        peripherals.AddRange(Query("Win32_PointingDevice", ("Name","Pointing device",""), ("Manufacturer","Manufacturer",""), ("NumberOfButtons","Buttons","")));
        peripherals.AddRange(Query("Win32_DesktopMonitor", ("Name","Monitor",""), ("MonitorManufacturer","Manufacturer",""), ("Status","Status","")));
        peripherals.AddRange(Query("Win32_USBController", ("Name","USB controller",""), ("Manufacturer","Manufacturer",""), ("Status","Status","")));
        Add("Peripherals", peripherals);
        var adapters = new List<Device>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback))
        {
            try
            {
                var ip = nic.GetIPProperties();
                adapters.Add(new Device(nic.Name, [new("Adapter", nic.Description), new("Status", nic.OperationalStatus.ToString()), new("Type", nic.NetworkInterfaceType.ToString()),
                    new("Link speed", nic.Speed > 0 ? $"{nic.Speed / 1_000_000d:N0} Mbps" : "Unavailable"), new("MAC address", nic.GetPhysicalAddress().ToString()),
                    new("IP addresses", string.Join(", ", ip.UnicastAddresses.Select(a => a.Address.ToString()))), new("Gateways", string.Join(", ", ip.GatewayAddresses.Select(g => g.Address.ToString()))),
                    new("DNS servers", string.Join(", ", ip.DnsAddresses))]));
            }
            catch (NetworkInformationException e) { s.Warnings.Add($"{nic.Name}: {e.Message}"); }
        }
        Add("Network", adapters);
        s.CapturedAt = DateTimeOffset.Now;
        return s;
    }
    public static string Bytes(ulong n)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB", "PB"];
        double value = n; int i = 0;
        while (value >= 1024 && i < units.Length-1) { value /= 1024; i++; }
        return $"{value:0.##} {units[i]}";
    }
    private static string Format(object? v, string format)
    {
        if (v is null || string.IsNullOrWhiteSpace(v.ToString())) return "Unavailable";
        try
        {
            if (format == "date") return ManagementDateTimeConverter.ToDateTime(v.ToString()!).ToString("yyyy-MM-dd HH:mm");
            if (format == "bytes") return Bytes(Convert.ToUInt64(v));
            if (format == "kbytes") return Bytes(Convert.ToUInt64(v)*1024);
            if (format == "memory") return Convert.ToInt32(v) switch { 20 => "DDR", 21 => "DDR2", 24 => "DDR3", 26 => "DDR4", 30 => "LPDDR4", 34 => "DDR5", 35 => "LPDDR5", 0 => "Unknown", var n => $"SMBIOS type {n}" };
            if (format == "form") return Convert.ToInt32(v) switch { 8 => "DIMM", 12 => "SO-DIMM", 0 => "Unknown", var n => $"SMBIOS form factor {n}" };
            if (v is bool b) return b ? "Yes" : "No";
            var suffix = format switch { "mhz" => " MHz", "mts" => " MT/s", "kb" => " KB", "bits" => "-bit", "px" => " px", "hz" => " Hz", _ => "" };
            return v.ToString()!.Trim() + suffix;
        }
        catch { return v.ToString()?.Trim() ?? "Unavailable"; }
    }
}
