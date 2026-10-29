using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Security.Principal;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;

namespace HardwareLens;

public static class SensorSetup
{
    public const string OfficialInstaller="https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe";
    public const string InstallerSha256="1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032";
    public static string? DriverVersion
    {
        get{using var registry=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Registry64);using var key=registry.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO");return key?.GetValue("DisplayVersion")?.ToString();}
    }
    public static bool Administrator=>new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
    public static string DeviceAccess()
    {
        using var device=CreateFile(@"\\?\GLOBALROOT\Device\PawnIO",0xC0000000,3,0,3,0,0);
        return !device.IsInvalid ? "Available" : "Unavailable · Windows Error "+Marshal.GetLastWin32Error();
    }
    [DllImport("kernel32.dll",EntryPoint="CreateFileW",CharSet=CharSet.Unicode,SetLastError=true)]private static extern SafeFileHandle CreateFile(string path,uint access,uint share,nint security,uint creation,uint flags,nint template);
    public static bool Verify(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).Equals(InstallerSha256,StringComparison.OrdinalIgnoreCase);
    public static async Task<int> InstallAsync(CancellationToken token=default)
    {
        using var client=new HttpClient {Timeout=TimeSpan.FromSeconds(90)};
        byte[] bytes=await client.GetByteArrayAsync(OfficialInstaller,token);
        if(!Verify(bytes))throw new InvalidDataException("The driver download did not match the verified official release.");
        string directory=Path.Combine(AppPaths.ProfileDirectory,"Downloads");Directory.CreateDirectory(directory);
        string path=Path.Combine(directory,"PawnIO_setup.exe");await File.WriteAllBytesAsync(path,bytes,token);
        using var process=Process.Start(new ProcessStartInfo(path,"-install"){UseShellExecute=true,Verb="runas"}) ?? throw new IOException("The driver installer could not be started.");
        await process.WaitForExitAsync(token);return process.ExitCode;
    }
}
