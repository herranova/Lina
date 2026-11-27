using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LinaTray;

// Moonlight/Sunshine protokolü ekran seçimini desteklemiyor, bu yüzden aynı LAN üzerinde
// ayrı, hafif bir HTTP kanalı açıyoruz. Sadece token bilen eşleştirilmiş cihazlar (telefon)
// buraya istek atabilir.
public static class TransferService
{
    public const int Port = 47992;

    private static HttpListener? _listener;
    private static string _token = "";

    // GET /token yalnizca bu zamana kadar acik (UTC). Varsayilan: kapali.
    private static long _pairingWindowUntilTicks = DateTime.MinValue.Ticks;

    public static string Token => _token;

    // Token bir cihaza verildiginde (istek yapan IP ile) tetiklenir - tepside bildirim icin.
    public static event Action<string>? TokenIssued;

    public static bool IsPairingWindowOpen =>
        DateTime.UtcNow.Ticks < Interlocked.Read(ref _pairingWindowUntilTicks);

    // Yeni bir telefonun token'i otomatik alabilmesi icin kisa sureli kapi acar. PIN
    // eslestirmesi basarili olunca ve tepsi menusunden elle cagrilir.
    public static void OpenPairingWindow(TimeSpan duration) =>
        Interlocked.Exchange(ref _pairingWindowUntilTicks, (DateTime.UtcNow + duration).Ticks);

    public static void ClosePairingWindow() =>
        Interlocked.Exchange(ref _pairingWindowUntilTicks, DateTime.MinValue.Ticks);

    // Tum eslestirilmis cihazlarin dosya/ekran erisimini iptal eder (token degisir).
    public static void ResetToken()
    {
        ClosePairingWindow();
        _token = TransferTokenStore.Regenerate();
    }

    public static void Start()
    {
        _token = TransferTokenStore.LoadOrCreate();

        _listener = new HttpListener();
        _listener.Prefixes.Add($"http://+:{Port}/");
        try
        {
            _listener.Start();
        }
        catch (HttpListenerException)
        {
            // Yönetici olmadan url reservation olmayabilir; localhost'a düş.
            _listener = new HttpListener();
            _listener.Prefixes.Add($"http://localhost:{Port}/");
            _listener.Start();
        }

        _ = Task.Run(AcceptLoopAsync);
    }

    public static void Stop()
    {
        _listener?.Stop();
        _listener?.Close();
    }

    private static async Task AcceptLoopAsync()
    {
        while (_listener is { IsListening: true })
        {
            HttpListenerContext ctx;
            try
            {
                ctx = await _listener.GetContextAsync();
            }
            catch
            {
                break;
            }

            _ = Task.Run(() => HandleRequestAsync(ctx));
        }
    }

    private static async Task HandleRequestAsync(HttpListenerContext ctx)
    {
        try
        {
            // /token, telefonun ilk kez token almasi icin var - o yuzden token'in kendisiyle
            // korunamaz. GUVENLIK (1.1.0): eskiden /token her zaman, her agdan, hicbir dogrulama
            // olmadan cevap veriyordu; token da tum disk uzerinde dosya okuma/YAZMA yetkisi
            // verdiginden ayni agdaki herhangi biri (kafe/otel Wi-Fi'si dahil) bilgisayara dosya
            // birakabiliyordu (ornegin Baslangic klasorune -> kod calistirma). Artik token yalnizca
            // (1) PIN eslestirmesinden hemen sonra ya da tepsiden acilan kisa pencerede ve
            // (2) yerel agdaki bir adrese veriliyor; her verilisinde tepside bildirim cikiyor.
            bool isTokenBootstrap = ctx.Request.HttpMethod == "GET" && ctx.Request.Url?.AbsolutePath == "/token";
            if (isTokenBootstrap && (!IsPairingWindowOpen || !IsLocalNetworkAddress(ctx.Request.RemoteEndPoint?.Address)))
            {
                ctx.Response.StatusCode = 403;
                await WriteJsonAsync(ctx, JsonSerializer.Serialize(new { error = "pairing_window_closed" }));
                return;
            }

            if (!isTokenBootstrap && !TokenMatches(ctx.Request.Headers["X-Lina-Token"]))
            {
                ctx.Response.StatusCode = 401;
                ctx.Response.Close();
                return;
            }

            switch (ctx.Request.HttpMethod, ctx.Request.Url?.AbsolutePath)
            {
                case ("GET", "/token"):
                    await HandleGetTokenAsync(ctx);
                    break;
                case ("GET", "/displays"):
                    await HandleGetDisplaysAsync(ctx);
                    break;
                case ("POST", "/displays/select"):
                    await HandleSelectDisplayAsync(ctx);
                    break;
                case ("GET", "/files/list"):
                    await HandleFilesListAsync(ctx);
                    break;
                case ("GET", "/files/download"):
                    await HandleFilesDownloadAsync(ctx);
                    break;
                case ("POST", "/files/upload"):
                    await HandleFilesUploadAsync(ctx);
                    break;
                default:
                    ctx.Response.StatusCode = 404;
                    ctx.Response.Close();
                    break;
            }
        }
        catch
        {
            try
            {
                ctx.Response.StatusCode = 500;
                ctx.Response.Close();
            }
            catch
            {
                // yanıt zaten kapanmış olabilir
            }
        }
    }

    // Telefon Moonlight/Sunshine PIN eşleşmesini tamamladıktan hemen sonra, kullanıcıya ayrıca
    // uzun bir kod yazdırmadan ekran-seçim token'ını otomatik almak için çağrılır.
    private static async Task HandleGetTokenAsync(HttpListenerContext ctx)
    {
        await WriteJsonAsync(ctx, JsonSerializer.Serialize(new { token = _token }));
        try
        {
            TokenIssued?.Invoke(ctx.Request.RemoteEndPoint?.Address?.ToString() ?? "?");
        }
        catch
        {
            // bildirim hatasi istegi etkilemesin
        }
    }

    // Loopback, RFC1918 ozel IPv4, link-local ve IPv6 ULA adresleri. Port yonlendirmesiyle
    // internetten gelen bir istek token alamasin diye (guvenlik duvari kuralina ek savunma).
    private static bool IsLocalNetworkAddress(IPAddress? address)
    {
        if (address is null)
        {
            return false;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address))
        {
            return true;
        }

        if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return b[0] == 10
                   || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                   || (b[0] == 192 && b[1] == 168)
                   || (b[0] == 169 && b[1] == 254);
        }

        return address.IsIPv6LinkLocal || address.IsIPv6UniqueLocal;
    }

    // Telefondan "Ekran Seç" menüsünü açtığında LinaTray'in zaten sunshine.log'dan
    // okuduğu ekran listesini döner - Windows tarafına gitmeden telefon üzerinden
    // hangi ekranın yayınlanacağını görebilsin diye.
    private static async Task HandleGetDisplaysAsync(HttpListenerContext ctx)
    {
        var credentials = CredentialsStore.Load();
        if (credentials is null)
        {
            ctx.Response.StatusCode = 412;
            await WriteJsonAsync(ctx, JsonSerializer.Serialize(new { error = "credentials_missing" }));
            return;
        }

        var displays = await Task.Run(SunshineDisplayHelper.FindDisplays);
        var json = JsonSerializer.Serialize(new
        {
            displays = displays.Select(d => new
            {
                deviceId = d.DeviceId,
                friendlyName = d.FriendlyName,
                displayName = d.DisplayName,
                isVirtual = d.IsVirtual,
                isPrimary = d.IsPrimary
            })
        });
        await WriteJsonAsync(ctx, json);
    }

    // Ekran hedefini telefondan LinaTray tepsi menüsündeki "Ekran Hedefini Değiştir" ile aynı
    // yolu izleyerek değiştirir: Sunshine'a output_name yazar ve servisi yeniden başlatır.
    // Bu yüzden seçimden sonra akışın başlaması birkaç saniye gecikebilir.
    private static async Task HandleSelectDisplayAsync(HttpListenerContext ctx)
    {
        var credentials = CredentialsStore.Load();
        if (credentials is null)
        {
            ctx.Response.StatusCode = 412;
            await WriteJsonAsync(ctx, JsonSerializer.Serialize(new { error = "credentials_missing" }));
            return;
        }

        using var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8);
        var body = await reader.ReadToEndAsync();
        string deviceId;
        try
        {
            var payload = JsonSerializer.Deserialize<SelectDisplayPayload>(body);
            deviceId = payload?.deviceId ?? "";
        }
        catch (JsonException)
        {
            ctx.Response.StatusCode = 400;
            ctx.Response.Close();
            return;
        }

        bool saved;
        try
        {
            saved = await SunshineClient.SetOutputNameAsync(credentials, deviceId);
        }
        catch
        {
            ctx.Response.StatusCode = 502;
            ctx.Response.Close();
            return;
        }

        if (!saved)
        {
            ctx.Response.StatusCode = 502;
            ctx.Response.Close();
            return;
        }

        await SunshineClient.RestartAsync(credentials);

        // Telefona "tamam, artık bağlanabilirsin" demeden önce Sunshine'in yeniden başlamayı
        // gerçekten bitirdiğinden emin oluyoruz - aksi halde telefon hemen bağlanmaya çalışırsa
        // Sunshine henüz tam ayağa kalkmadığı için "503 Service Unavailable" alabiliyordu.
        var ready = await SunshineClient.WaitUntilReadyAsync(TimeSpan.FromSeconds(25));

        var json = JsonSerializer.Serialize(new { ready });
        await WriteJsonAsync(ctx, json);
    }

    // StarDesk/ToDesk tarzı dosya yöneticisi paneli için: "path" query parametresi boşsa
    // sürücü listesini, doluysa o klasörün içeriğini döner.
    private static async Task HandleFilesListAsync(HttpListenerContext ctx)
    {
        var path = ctx.Request.QueryString["path"] ?? "";
        var json = await Task.Run(() => RemoteFileBrowser.ListJson(path));
        await WriteJsonAsync(ctx, json);
    }

    private static async Task HandleFilesDownloadAsync(HttpListenerContext ctx)
    {
        var path = ctx.Request.QueryString["path"] ?? "";
        if (!RemoteFileBrowser.TryGetDownloadPath(path, out var fullPath, out var error))
        {
            ctx.Response.StatusCode = error == "file_not_found" ? 404 : 400;
            await WriteJsonAsync(ctx, JsonSerializer.Serialize(new { error }));
            return;
        }

        try
        {
            ctx.Response.Headers.Add("X-Lina-Filename", Path.GetFileName(fullPath));
            ctx.Response.ContentType = "application/octet-stream";
            await using var fileStream = File.OpenRead(fullPath);
            ctx.Response.ContentLength64 = fileStream.Length;
            await fileStream.CopyToAsync(ctx.Response.OutputStream);
            ctx.Response.Close();
        }
        catch
        {
            try { ctx.Response.Close(); } catch { /* yanıt zaten kapanmış olabilir */ }
        }
    }

    private static async Task HandleFilesUploadAsync(HttpListenerContext ctx)
    {
        var dirPath = ctx.Request.QueryString["path"] ?? "";
        if (!RemoteFileBrowser.TryGetUploadDirectory(dirPath, out var fullDir, out var error))
        {
            ctx.Response.StatusCode = 400;
            await WriteJsonAsync(ctx, JsonSerializer.Serialize(new { error }));
            return;
        }

        var fileName = ctx.Request.Headers["X-Lina-Filename"];
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = "lina_upload_" + DateTime.Now.Ticks;
        }
        fileName = string.Join("_", fileName.Split(Path.GetInvalidFileNameChars()));

        var destPath = MakeUnique(Path.Combine(fullDir, fileName));

        try
        {
            await using (var fileStream = File.Create(destPath))
            {
                await ctx.Request.InputStream.CopyToAsync(fileStream);
            }

            ctx.Response.StatusCode = 200;
            ctx.Response.Close();
        }
        catch (Exception e)
        {
            ctx.Response.StatusCode = 500;
            await WriteJsonAsync(ctx, JsonSerializer.Serialize(new { error = e.Message }));
        }
    }

    private static string MakeUnique(string path)
    {
        if (!File.Exists(path))
        {
            return path;
        }

        var dir = Path.GetDirectoryName(path)!;
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        var i = 1;
        string candidate;
        do
        {
            candidate = Path.Combine(dir, $"{name} ({i}){ext}");
            i++;
        } while (File.Exists(candidate));

        return candidate;
    }

    // Basit '!=' karşılaştırması, ilk farklı baytta durup token'ın doğru kısmının
    // uzunluğunu zamanlama farkından sızdırabilir (timing attack). Sabit uzunluklu
    // karşılaştırma bunu önler.
    private static bool TokenMatches(string? candidate)
    {
        if (candidate is null)
        {
            return false;
        }

        var candidateBytes = Encoding.UTF8.GetBytes(candidate);
        var tokenBytes = Encoding.UTF8.GetBytes(_token);
        return candidateBytes.Length == tokenBytes.Length && CryptographicOperations.FixedTimeEquals(candidateBytes, tokenBytes);
    }

    private static async Task WriteJsonAsync(HttpListenerContext ctx, string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        ctx.Response.ContentType = "application/json";
        ctx.Response.ContentLength64 = bytes.Length;
        await ctx.Response.OutputStream.WriteAsync(bytes);
        ctx.Response.Close();
    }

    private sealed class SelectDisplayPayload
    {
        public string? deviceId { get; set; }
    }
}
