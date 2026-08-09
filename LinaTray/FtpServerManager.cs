using System.Diagnostics;

namespace LinaTray;

// Windows'un yerlesik IIS FTP servisini (FTPSVC - bkz. Install-Lina-FTP.ps1) durum
// sorgulama/acma-kapama icin sarmalar. ServiceController (System.ServiceProcess) yerine
// sc.exe kullaniliyor - projenin geri kalani gibi disaridan NuGet paketi eklemeden var
// olan Windows araclarina sadik kaliniyor.
internal static class FtpServerManager
{
    private const string ServiceName = "FTPSVC";

    public static bool IsInstalled()
    {
        var (exitCode, _) = RunQuery($"query {ServiceName}");
        return exitCode == 0;
    }

    public static bool IsRunning()
    {
        var (exitCode, output) = RunQuery($"query {ServiceName}");
        return exitCode == 0 && output.Contains("RUNNING", StringComparison.OrdinalIgnoreCase);
    }

    // Servis baslatma/durdurma yonetici izni gerektiriyor; LinaTray normal kullanici olarak
    // calistigindan burada ayri, yukseltilmis bir surecte UAC istemi tetikleniyor. Kullanici
    // UAC'i reddederse Process.Start Win32Exception firlatir - cagiran taraf bunu yakalar.
    public static void Start()
    {
        RunElevated($"start {ServiceName}");
        WaitForState(running: true);
    }

    public static void Stop()
    {
        RunElevated($"stop {ServiceName}");
        WaitForState(running: false);
    }

    // "sc start/stop" komutu servise sadece durum degisikligini talep eder ve hemen doner -
    // gercek gecis (START_PENDING/STOP_PENDING) birkac saniye surebilir, bu yuzden menudeki
    // metnin dogru gorunmesi icin kisa bir sure bekleyip asil durumu tekrar sorguluyoruz.
    private static void WaitForState(bool running)
    {
        for (var i = 0; i < 10 && IsRunning() != running; i++)
        {
            Thread.Sleep(500);
        }
    }

    private static void RunElevated(string scArgs)
    {
        using var process = Process.Start(new ProcessStartInfo("sc.exe", scArgs)
        {
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden
        });
        process?.WaitForExit(10_000);
    }

    private static (int ExitCode, string Output) RunQuery(string scArgs)
    {
        using var process = Process.Start(new ProcessStartInfo("sc.exe", scArgs)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            CreateNoWindow = true
        })!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit(5_000);
        return (process.ExitCode, output);
    }
}
