using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LinaTray;

public sealed class SunshineCredentials
{
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
}

// Sunshine web arayüzü kullanıcı adı/şifresini kullanıcının tekrar tekrar girmesine
// gerek kalmaması için yerelde saklar. Şifre, Windows DPAPI ile bu kullanıcı hesabına
// özel şekilde şifrelenip diske yazılır (düz metin olarak tutulmaz).
public static class CredentialsStore
{
    private static readonly string ConfigDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Lina");
    private static readonly string ConfigPath = Path.Combine(ConfigDir, "config.json");

    private sealed class StoredConfig
    {
        public string Username { get; set; } = "";
        public string ProtectedPassword { get; set; } = "";
    }

    // Install-Lina.bat, Sunshine'i "sunshine.exe --creds ..." ile kurulum aninda
    // ayarladigi kimlik bilgilerini bu dosyanin ayni formatinda (DPAPI ile bu
    // makine/kullanici hesabina sifrelenmis) dogrudan yazar - boylece PIN
    // eslestirme hicbir zaman sifre sormaz, ama sifre LinaTray.exe icine hic
    // gomulmez (yalniz kurulum sirasinda, kurulumu yapan kisinin bilgisayarinda
    // yerel ve sifreli olarak saklanir).
    public static SunshineCredentials? Load()
    {
        if (!File.Exists(ConfigPath))
        {
            return null;
        }

        try
        {
            var stored = JsonSerializer.Deserialize<StoredConfig>(File.ReadAllText(ConfigPath));
            if (stored is null || string.IsNullOrEmpty(stored.Username))
            {
                return null;
            }

            var protectedBytes = Convert.FromBase64String(stored.ProtectedPassword);
            var passwordBytes = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser);
            return new SunshineCredentials
            {
                Username = stored.Username,
                Password = Encoding.UTF8.GetString(passwordBytes)
            };
        }
        catch
        {
            return null;
        }
    }

    public static void Save(SunshineCredentials credentials)
    {
        Directory.CreateDirectory(ConfigDir);

        var passwordBytes = Encoding.UTF8.GetBytes(credentials.Password);
        var protectedBytes = ProtectedData.Protect(passwordBytes, null, DataProtectionScope.CurrentUser);

        var stored = new StoredConfig
        {
            Username = credentials.Username,
            ProtectedPassword = Convert.ToBase64String(protectedBytes)
        };

        File.WriteAllText(ConfigPath, JsonSerializer.Serialize(stored));
    }
}
