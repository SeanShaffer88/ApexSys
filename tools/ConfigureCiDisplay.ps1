param([switch]$InspectOnly)
$ErrorActionPreference = 'Stop'
if (-not $InspectOnly -and ($env:GITHUB_ACTIONS -ne 'true' -or $env:CI -ne 'true')) { throw 'Display changes are restricted to the GitHub Actions CI desktop. Use -InspectOnly locally.' }
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class CiNativeDisplay
{
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    public struct Mode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string DeviceName;
        public ushort SpecVersion, DriverVersion, Size, DriverExtra;
        public uint Fields;
        public int PositionX, PositionY;
        public uint Orientation, FixedOutput;
        public short Color, Duplex, YResolution, TTOption, Collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string FormName;
        public ushort LogPixels;
        public uint BitsPerPixel, Width, Height, Flags, Frequency, IcmMethod, IcmIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
    }
    [DllImport("user32.dll", CharSet=CharSet.Unicode, EntryPoint="EnumDisplaySettingsW")]
    public static extern bool EnumMode(string device, int index, ref Mode mode);
    [DllImport("user32.dll", CharSet=CharSet.Unicode, EntryPoint="ChangeDisplaySettingsW")]
    public static extern int ChangeMode(ref Mode mode, uint flags);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] public static extern uint GetDpiForSystem();
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left,Top,Right,Bottom; }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern bool SystemParametersInfo(uint action,uint parameter,out Rect area,uint flags);
    public static Rect WorkArea()
    {
        Rect area;if(!SystemParametersInfo(48,0,out area,0))throw new InvalidOperationException("Cannot read actual work area.");return area;
    }
    public static bool PublicBufferSafe(int size,int extra)
    {
        int required=Marshal.OffsetOf(typeof(Mode),"Height").ToInt32()+sizeof(uint);
        return size>=required && size<=Marshal.SizeOf(typeof(Mode)) && extra==0;
    }
    public static Mode Read(int index)
    {
        var mode=new Mode(); mode.Size=(ushort)Marshal.SizeOf(typeof(Mode));
        if(!EnumMode(null,index,ref mode)) throw new InvalidOperationException("Display mode unavailable: "+index);
        if(!PublicBufferSafe(mode.Size,0))throw new InvalidOperationException("Native public mode size is outside the allocated buffer: "+mode.Size);
        return mode;
    }
    public static Mode[] AvailableModes()
    {
        var modes=new System.Collections.Generic.List<Mode>();
        for(int index=0;index<512;index++)
        {
            var mode=new Mode();mode.Size=(ushort)Marshal.SizeOf(typeof(Mode));
            if(!EnumMode(null,index,ref mode))break;
            modes.Add(mode);
        }
        return modes.ToArray();
    }
}
'@
$current = [CiNativeDisplay]::Read(-1)
$dpi = [CiNativeDisplay]::GetDpiForSystem()
$scale = $dpi / 96.0
$work = [CiNativeDisplay]::WorkArea()
Write-Output "Actual logical work area: $(($work.Right-$work.Left)/$scale)x$(($work.Bottom-$work.Top)/$scale)"
if ([CiNativeDisplay]::PublicBufferSafe(179,0) -or [CiNativeDisplay]::PublicBufferSafe(221,0) -or [CiNativeDisplay]::PublicBufferSafe(188,1) -or -not [CiNativeDisplay]::PublicBufferSafe(188,0)) { throw 'Native public-buffer boundary validation failed.' }
Write-Output 'Public-buffer safety tests passed: short size, oversized size and nonzero private bytes rejected.'
Write-Output "Actual native mode: $($current.Width)x$($current.Height), DPI $dpi; native DEVMODE size $($current.Size), allocated layout $([Runtime.InteropServices.Marshal]::SizeOf([type][CiNativeDisplay+Mode])) bytes"
Write-Output "Offered native modes: $(([CiNativeDisplay]::AvailableModes() | ForEach-Object { "$($_.Width)x$($_.Height)" } | Sort-Object -Unique) -join ', ')"
if ($InspectOnly) { return }
if (($work.Right-$work.Left)/$scale -ge 1240 -and ($work.Bottom-$work.Top)/$scale -ge 720) { return }
$candidates = [CiNativeDisplay]::AvailableModes() | Where-Object { $_.Width/$scale -ge 1240 -and $_.Height/$scale -ge 720 } | Sort-Object @{Expression={if($_.Width -eq 1920 -and $_.Height -eq 1080){0}else{1}}},@{Expression={$_.Width*$_.Height}} -Unique
foreach ($candidate in $candidates) {
    $desired = $candidate
    $desired.DriverExtra = 0
    $desired.Fields = 0x00180000
    if (-not [CiNativeDisplay]::PublicBufferSafe($desired.Size,$desired.DriverExtra)) { Write-Output "Rejected unsafe public mode buffer: size $($desired.Size), extra $($desired.DriverExtra)"; continue }
    $testResult = [CiNativeDisplay]::ChangeMode([ref]$desired, 2)
    Write-Output "Native offered $($desired.Width)x$($desired.Height) mode test result: $testResult"
    if ($testResult -ne 0) { continue }
    if (-not [CiNativeDisplay]::PublicBufferSafe($desired.Size,$desired.DriverExtra)) { throw 'Mode buffer became unsafe before native apply.' }
    $applyResult = [CiNativeDisplay]::ChangeMode([ref]$desired, 0)
    Write-Output "Native display apply result: $applyResult"
    if ($applyResult -ne 0) { continue }
    Start-Sleep -Milliseconds 750
    $actual = [CiNativeDisplay]::Read(-1)
    $dpi = [CiNativeDisplay]::GetDpiForSystem(); $scale = $dpi/96.0; $work = [CiNativeDisplay]::WorkArea()
    Write-Output "Verified actual native mode: $($actual.Width)x$($actual.Height); logical work area $(($work.Right-$work.Left)/$scale)x$(($work.Bottom-$work.Top)/$scale), DPI $dpi"
    if ($actual.Width -eq $desired.Width -and $actual.Height -eq $desired.Height -and ($work.Right-$work.Left)/$scale -ge 1240 -and ($work.Bottom-$work.Top)/$scale -ge 720) { return }
}
throw 'Hosted desktop cannot provide an offered, natively tested/applied mode with a 1240x720 logical work area. Geometry assertions remain unchanged.'
