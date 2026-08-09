namespace LinaTray;

// Windows'un yerleşik ekran projeksiyon modu değiştirme aracını (DisplaySwitch.exe -
// Win+P kısayolunun arkasındaki tam olarak budur) çağırır. Böylece sanal ekranı
// Sunshine'a hedef yaparken kullanıcının Win+P ile elle "Genişlet"e/"Yinele"ye
// almasına gerek kalmıyor.
internal static class DisplayModeSwitcher
{
    // Güvenlik gereği varsayılan: sanal ekran fiziksel ekranla AYNI içeriği gösterir
    // (yinele/clone) - "extend" modunda olduğu gibi görünmeyen bir ikinci masaüstü
    // alanında yanlışlıkla hassas içerik bırakma riski olmaz.
    public static void SwitchToClone() => Run("/clone");

    // Tray menüsünden istendiğinde elle geçiş için - iki ekranı ayrı masaüstü
    // alanları olarak kullanmak istediğinde (ör. dock'ta çalışırken).
    public static void SwitchToExtend() => Run("/extend");

    private static void Run(string argument)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "DisplaySwitch.exe",
                Arguments = argument,
                UseShellExecute = true
            });
        }
        catch
        {
            // DisplaySwitch.exe bulunamadi/calistirilamadi - kritik degil, kullanici
            // Win+P ile elle deneyebilir.
        }
    }
}
