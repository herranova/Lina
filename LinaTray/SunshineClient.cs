using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace LinaTray;

public static class SunshineClient
{
    public const int WebUiPort = 47990;

    // GameStream'in eski/plain HTTP portu - eslesme oncesi bile her zaman cevap verir,
    // bu yuzden Sunshine'in yeniden baslamasinin bitip bitmedigini anlamak icin ideal.
    private const int GameStreamHttpPort = 47989;

    private static HttpClient CreateClient(SunshineCredentials credentials)
    {
        var handler = new HttpClientHandler
        {
            // Sunshine varsayılan olarak kendi kendine imzalı bir sertifika kullanıyor.
            ServerCertificateCustomValidationCallback = (_, _, _, _) => true
        };

        var client = new HttpClient(handler) { BaseAddress = new Uri($"https://localhost:{WebUiPort}") };
        var authBytes = Encoding.UTF8.GetBytes($"{credentials.Username}:{credentials.Password}");
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Basic", Convert.ToBase64String(authBytes));
        return client;
    }

    // PIN'i Sunshine'a gönderip eşleştirmeyi tamamlar. Sunshine web arayüzüne hiç
    // girmeden, doğrudan Lina Tray üzerinden PIN eşleştirme yapılmasını sağlar.
    public static async Task<bool> SubmitPinAsync(SunshineCredentials credentials, string pin, string deviceName)
    {
        using var client = CreateClient(credentials);
        var response = await client.PostAsJsonAsync("/api/pin", new { pin, name = deviceName });
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<PinResponse>();
        return result?.status ?? false;
    }

    public static async Task<bool> VerifyCredentialsAsync(SunshineCredentials credentials)
    {
        try
        {
            using var client = CreateClient(credentials);
            var response = await client.GetAsync("/api/apps");
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    // Sunshine'in hangi ekrani yakalayacagini (adaptor/monitor) device_id ile sabitler.
    // Bos deviceId, Sunshine'i "Windows'un o an birincil saydigi ekrani otomatik yakala"
    // varsayilan davranisina dondurur.
    public static Task<bool> SetOutputNameAsync(SunshineCredentials credentials, string deviceId) =>
        UpdateConfigAsync(credentials, "output_name", deviceId);

    // Sunshine'in hangi GPU/API ile encode yapacagini secer. Bos deger, Sunshine'in kendi
    // otomatik secimine (genelde ilk bulunan donanim enkoder) donuyor. "nvenc" NVIDIA GPU'yu,
    // "quicksync" Intel'in entegre GPU'sunu kullanir - oyun oynamadigimiz zamanlarda Quick Sync'e
    // gecmek NVIDIA GPU'yu tamamen boşta birakip isinma/guc tuketimini azaltir.
    public static Task<bool> SetEncoderAsync(SunshineCredentials credentials, string encoder) =>
        UpdateConfigAsync(credentials, "encoder", encoder);

    // Sunshine'in POST /api/config'i sunshine.conf'u GONDERILEN anahtarlarla SIFIRDAN yazar
    // (birlestirmez). Eskiden sadece {output_name} ya da {encoder} gonderildigi icin her ekran/
    // encoder degisikligi kurulumun yazdigi quicksync/fec/lan_encryption/system_tray ayarlarini
    // ve bir onceki secimi siliyordu. Artik mevcut config okunup tek anahtar degistirilerek
    // tamami geri yaziliyor. Okuma basarisizsa hicbir sey yazilmaz (kismi yazim = ayar kaybi).
    private static readonly HashSet<string> NonConfigKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "status", "platform", "version", "restart_supported"
    };

    public static async Task<bool> UpdateConfigAsync(SunshineCredentials credentials, string key, string? value)
    {
        using var client = CreateClient(credentials);

        using var getResponse = await client.GetAsync("/api/config");
        if (!getResponse.IsSuccessStatusCode)
        {
            return false;
        }

        var config = new Dictionary<string, string>(StringComparer.Ordinal);
        using (var doc = JsonDocument.Parse(await getResponse.Content.ReadAsStringAsync()))
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (NonConfigKeys.Contains(prop.Name))
                {
                    continue;
                }

                config[prop.Name] = prop.Value.ValueKind switch
                {
                    JsonValueKind.String => prop.Value.GetString() ?? "",
                    JsonValueKind.Null => "",
                    _ => prop.Value.GetRawText()
                };
            }
        }

        // Bos deger = anahtari kaldir = Sunshine varsayilanina don (Sunshine bos degerleri zaten yazmaz).
        if (string.IsNullOrEmpty(value))
        {
            config.Remove(key);
        }
        else
        {
            config[key] = value;
        }

        using var postResponse = await client.PostAsJsonAsync("/api/config", config);
        return postResponse.IsSuccessStatusCode;
    }

    // Yeni config'in etkili olmasi icin Sunshine servisini yeniden baslatir. Sunshine
    // yeniden baslarken baglanti koptugu icin baglanti hatasi beklenen durumdur (basari);
    // ama 401 (yanlis sifre) gibi acik bir red artik sessizce "yeniden baslatildi" denmiyor.
    public static async Task<bool> RestartAsync(SunshineCredentials credentials)
    {
        try
        {
            using var client = CreateClient(credentials);
            using var response = await client.PostAsync("/api/restart", null);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            // Beklenen davranis: servis yeniden baslarken baglanti kapanir.
            return true;
        }
    }

    // Sunshine yeniden baslarken birkaç saniye hicbir portu dinlemiyor, sonra GameStream
    // portu (47989) tekrar ayaga kalkiyor ama enkoder/capture pipeline'i hazir olmadan da
    // kisa bir sure 503 donebiliyor. Telefon bu yuzden ekran degistirdikten hemen sonra
    // baglanmaya calisirsa "503 Service Unavailable" alabiliyor. Bu yuzden ekran secim
    // istegine 200 donmeden once Sunshine'in gercekten hazir oldugunu (serverinfo'nun
    // basarili ve tutarli sekilde cevap verdigini) dogruluyoruz.
    public static async Task<bool> WaitUntilReadyAsync(TimeSpan timeout)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var deadline = DateTime.UtcNow + timeout;
        var consecutiveSuccesses = 0;

        while (DateTime.UtcNow < deadline)
        {
            try
            {
                var response = await client.GetAsync($"http://localhost:{GameStreamHttpPort}/serverinfo");
                if (response.IsSuccessStatusCode)
                {
                    consecutiveSuccesses++;
                    // Sadece bir kez basarili olmak yetmiyor - restart sirasinda portun
                    // aninda acilip hemen ardindan tekrar kapanabildigini gorduk, o yuzden
                    // ust uste birkac basarili yanit isteniyor.
                    if (consecutiveSuccesses >= 2)
                    {
                        return true;
                    }

                    await Task.Delay(300);
                    continue;
                }
            }
            catch
            {
                // Henuz ayakta degil - tekrar denemeden once bekle.
            }

            consecutiveSuccesses = 0;
            await Task.Delay(500);
        }

        return false;
    }

    private sealed class PinResponse
    {
        public bool status { get; set; }
    }
}
