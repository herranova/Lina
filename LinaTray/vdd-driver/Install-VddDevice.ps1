param(
    [Parameter(Mandatory = $true)][string]$InfPath,
    [string]$HardwareId = "Root\MttVDD"
)

# "pnputil /add-driver ... /install" only stages a driver package into the driver store and
# installs it on devices that ALREADY exist. Root\MttVDD is a root-enumerated software device
# (no physical hardware ever reports it), so nothing ever creates the device node, and the
# driver stays staged-but-unused forever - no virtual monitor ever appears. This recreates,
# via documented SetupAPI/newdev.dll calls, what Microsoft's devcon.exe / the driver's own
# "nefconw.exe install <inf> <hwid>" does: create the device node, then bind the driver to it.
# 2026-07-26'da canli MSI dizustunde tespit edildi ve bu script ile dogrulandi.

$signature = @"
using System;
using System.Runtime.InteropServices;

public static class VddDeviceInstaller
{
    public const int DICD_GENERATE_ID = 0x00000001;
    public const int SPDRP_HARDWAREID = 0x00000001;
    public const int DIF_REGISTERDEVICE = 0x00000019;

    [StructLayout(LayoutKind.Sequential)]
    public struct SP_DEVINFO_DATA
    {
        public int cbSize;
        public Guid ClassGuid;
        public int DevInst;
        public IntPtr Reserved;
    }

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
    static extern IntPtr SetupDiCreateDeviceInfoList(ref Guid ClassGuid, IntPtr hwndParent);

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
    static extern bool SetupDiCreateDeviceInfo(IntPtr DeviceInfoSet, string DeviceName, ref Guid ClassGuid,
        string DeviceDescription, IntPtr hwndParent, int CreationFlags, ref SP_DEVINFO_DATA DeviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
    static extern bool SetupDiSetDeviceRegistryProperty(IntPtr DeviceInfoSet, ref SP_DEVINFO_DATA DeviceInfoData,
        int Property, byte[] PropertyBuffer, int PropertyBufferSize);

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
    static extern bool SetupDiCallClassInstaller(int InstallFunction, IntPtr DeviceInfoSet, ref SP_DEVINFO_DATA DeviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

    [DllImport("newdev.dll", SetLastError = true, CharSet = CharSet.Auto)]
    static extern bool UpdateDriverForPlugAndPlayDevices(IntPtr hwndParent, string HardwareId,
        string FullInfPath, int InstallFlags, ref bool bRebootRequired);

    public static int Run(string infPath, string hardwareId)
    {
        Guid classGuid = new Guid("4d36e968-e325-11ce-bfc1-08002be10318"); // Display class

        IntPtr deviceInfoSet = SetupDiCreateDeviceInfoList(ref classGuid, IntPtr.Zero);
        if (deviceInfoSet == IntPtr.Zero)
        {
            Console.WriteLine("SetupDiCreateDeviceInfoList failed: " + Marshal.GetLastWin32Error());
            return 1;
        }

        var deviceInfoData = new SP_DEVINFO_DATA();
        deviceInfoData.cbSize = Marshal.SizeOf(deviceInfoData);

        if (!SetupDiCreateDeviceInfo(deviceInfoSet, "Display", ref classGuid, "", IntPtr.Zero,
                DICD_GENERATE_ID, ref deviceInfoData))
        {
            Console.WriteLine("SetupDiCreateDeviceInfo failed: " + Marshal.GetLastWin32Error());
            SetupDiDestroyDeviceInfoList(deviceInfoSet);
            return 1;
        }

        byte[] hwIdBytes = System.Text.Encoding.Unicode.GetBytes(hardwareId + "\0\0");
        if (!SetupDiSetDeviceRegistryProperty(deviceInfoSet, ref deviceInfoData, SPDRP_HARDWAREID, hwIdBytes, hwIdBytes.Length))
        {
            Console.WriteLine("SetupDiSetDeviceRegistryProperty failed: " + Marshal.GetLastWin32Error());
            SetupDiDestroyDeviceInfoList(deviceInfoSet);
            return 1;
        }

        if (!SetupDiCallClassInstaller(DIF_REGISTERDEVICE, deviceInfoSet, ref deviceInfoData))
        {
            Console.WriteLine("SetupDiCallClassInstaller(DIF_REGISTERDEVICE) failed: " + Marshal.GetLastWin32Error());
            SetupDiDestroyDeviceInfoList(deviceInfoSet);
            return 1;
        }

        SetupDiDestroyDeviceInfoList(deviceInfoSet);

        bool rebootRequired = false;
        if (!UpdateDriverForPlugAndPlayDevices(IntPtr.Zero, hardwareId, infPath, 0, ref rebootRequired))
        {
            Console.WriteLine("UpdateDriverForPlugAndPlayDevices failed: " + Marshal.GetLastWin32Error());
            return 1;
        }

        Console.WriteLine(rebootRequired ? "Installed. Reboot required." : "Installed.");
        return 0;
    }
}
"@

Add-Type -TypeDefinition $signature -Language CSharp

# 2026-07-26'da tespit edildi: Root\MttVDD gibi root-enumerated bir aygit icin bu script
# her calistirildiginda YENI bir aygit ORNEGI yaratir (ROOT\DISPLAY\0000, sonra 0001, 0002...)
# - ayni donanim ID'sine sahip olsa bile var olani GUNCELLEMEZ. Installer script "zaten kurulu"
# kontrolunu gecse bile (ornegin kullanici installer'i elle birden fazla calistirirsa, ya da
# reboot sonrasi kontrol yanlissa) her cagirmada bir sanal monitor daha eklenip cogaliyordu.
# Once ayni donanim ID'sine sahip TUM mevcut ornekleri kaldirip, tam olarak BIR tane temiz
# aygit yaratarak bu scripti kac kez calistirilirsa calistirilsin sonucun hep ayni (tek
# sanal ekran) olmasini garantiliyoruz.
& pnputil.exe /remove-device /deviceid $HardwareId 2>$null | Out-Null

$code = [VddDeviceInstaller]::Run($InfPath, $HardwareId)
exit $code
