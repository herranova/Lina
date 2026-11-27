using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LinaTray;

// Pano/dosya transfer servisine erişim için basit bir paylaşılan token. Sunshine
// hesabından bağımsız: eşleştirilen cihaza bir kere gösterilir, cihaz bunu saklar.
// Diskte DPAPI ile bu kullanıcı hesabına şifreli tutulur (CredentialsStore'daki
// Sunshine şifresiyle aynı standart - başka bir yerel işlem/kötü amaçlı yazılım
// düz metin okuyamasın diye).
public static class TransferTokenStore
{
    private static readonly string ConfigDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Lina");
    private static readonly string TokenPath = Path.Combine(ConfigDir, "transfer_token.json");

    private sealed class StoredToken
    {
        public string ProtectedToken { get; set; } = "";

        // Eski (şifresiz) format - artık yazılmıyor, sadece geriye dönük okunuyor ki
        // önceden eşleştirilmiş PC-PC bağlantıları bu güncellemeyle sessizce bozulmasın.
        public string Token { get; set; } = "";
    }

    public static string LoadOrCreate()
    {
        if (File.Exists(TokenPath))
        {
            try
            {
                var stored = JsonSerializer.Deserialize<StoredToken>(File.ReadAllText(TokenPath));
                if (!string.IsNullOrEmpty(stored?.ProtectedToken))
                {
                    var protectedBytes = Convert.FromBase64String(stored.ProtectedToken);
                    var tokenBytes = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser);
                    return Encoding.UTF8.GetString(tokenBytes);
                }

                if (!string.IsNullOrEmpty(stored?.Token))
                {
                    // Eski şifresiz dosya: mevcut token'ı koru (aksi halde önceden
                    // eşleştirilmiş cihazların token'ı geçersiz kalır), sadece diskteki
                    // gösterimi şifreliye taşı.
                    Save(stored.Token);
                    return stored.Token;
                }
            }
            catch
            {
                // bozuksa yeniden oluştur
            }
        }

        return Regenerate();
    }

    // Yeni rastgele token uretip kaydeder; eski token'a sahip tum cihazlarin erisimi biter.
    public static string Regenerate()
    {
        // Telefon uygulamasiyla uyum icin bicim ayni kaliyor (32 hex karakter, CSPRNG kaynakli).
        var token = Guid.NewGuid().ToString("N");
        Save(token);
        return token;
    }

    private static void Save(string token)
    {
        Directory.CreateDirectory(ConfigDir);
        var protectedBytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(token), null, DataProtectionScope.CurrentUser);
        File.WriteAllText(TokenPath, JsonSerializer.Serialize(new StoredToken { ProtectedToken = Convert.ToBase64String(protectedBytes) }));
    }
}
