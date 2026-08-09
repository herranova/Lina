using System.Text.Json;

namespace LinaTray;

// StarDesk/ToDesk tarzı uygulamalardaki gibi: gerçek bir OS sürükle-bırağı yerine, telefon
// tarafında PC'nin dosya sistemini gezip (klasöre gir, dosya seç) açıkça "İndir"/"Yükle"
// diyerek transfer eden basit bir dosya yöneticisi. Arka planda otomatik hiçbir şey yok -
// her aksiyon kullanıcının tek bir dokunuşuyla, senkron bir istek/cevap olarak çalışıyor.
// Bu, önceki (sürükle-bırak + arka plan servisi + otomatik pano) denemenin debug edilmesi
// çok zor olan karmaşıklığından kaçınmak için bilinçli bir tercih.
public static class RemoteFileBrowser
{
    public sealed class Entry
    {
        public required string Name { get; init; }
        public required bool IsDirectory { get; init; }
        public long Size { get; init; }
        public string Modified { get; init; } = "";
    }

    // path boşsa sürücü listesini (C:\, D:\ ...) döner - Windows Gezgin'in "Bu Bilgisayar"
    // görünümüne denk gelir.
    public static string ListJson(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            var drives = DriveInfo.GetDrives()
                .Where(d => d.IsReady)
                .Select(d => new Entry { Name = d.Name, IsDirectory = true });
            return Serialize("", drives);
        }

        var entries = new List<Entry>();
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(path))
            {
                try
                {
                    var info = new DirectoryInfo(dir);
                    entries.Add(new Entry { Name = info.Name, IsDirectory = true, Modified = FormatIso(info.LastWriteTimeUtc) });
                }
                catch
                {
                    // Erişim reddedilen tek bir alt klasör (ör. System Volume Information)
                    // tüm listelemeyi bozmasın diye atlıyoruz.
                }
            }

            foreach (var file in Directory.EnumerateFiles(path))
            {
                try
                {
                    var info = new FileInfo(file);
                    entries.Add(new Entry { Name = info.Name, IsDirectory = false, Size = info.Length, Modified = FormatIso(info.LastWriteTimeUtc) });
                }
                catch
                {
                    // aynı şekilde tek bir dosya erişim hatası tüm listeyi bozmasın
                }
            }
        }
        catch (Exception e)
        {
            return Serialize(path, Array.Empty<Entry>(), e.Message);
        }

        return Serialize(path, entries);
    }

    public static bool TryGetDownloadPath(string path, out string fullPath, out string error)
    {
        fullPath = "";
        error = "";
        try
        {
            fullPath = Path.GetFullPath(path);
            if (!File.Exists(fullPath))
            {
                error = "file_not_found";
                return false;
            }
            return true;
        }
        catch (Exception e)
        {
            error = e.Message;
            return false;
        }
    }

    public static bool TryGetUploadDirectory(string path, out string fullPath, out string error)
    {
        fullPath = "";
        error = "";
        try
        {
            fullPath = Path.GetFullPath(path);
            if (!Directory.Exists(fullPath))
            {
                error = "directory_not_found";
                return false;
            }
            return true;
        }
        catch (Exception e)
        {
            error = e.Message;
            return false;
        }
    }

    private static string Serialize(string path, IEnumerable<Entry> entries, string? error = null)
    {
        var payload = new
        {
            path,
            error,
            entries = entries
                .OrderByDescending(e => e.IsDirectory)
                .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                .Select(e => new { name = e.Name, isDirectory = e.IsDirectory, size = e.Size, modified = e.Modified })
        };
        return JsonSerializer.Serialize(payload);
    }

    private static string FormatIso(DateTime utc) => utc.ToString("yyyy-MM-ddTHH:mm:ss'Z'");
}
