using System.Text;
using System.Text.Json;

namespace LinaTray;

public sealed class DisplayInfo
{
    public string DeviceId { get; set; } = "";
    public string FriendlyName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool IsVirtual { get; set; }
    public bool IsPrimary { get; set; }

    public override string ToString()
    {
        var name = FriendlyName;
        if (IsVirtual)
        {
            name += " (Sanal)";
        }
        if (IsPrimary)
        {
            name += " (Varsayılan)";
        }
        return name;
    }
}

// Sunshine, kurulu ekranların listesini her başlangıçta sunshine.log'a "Currently
// available display devices" başlığıyla JSON olarak yazıyor. Ekran hedefi değiştirme
// özelliği için bu listeyi (fiziksel + sanal, hepsini) buradan okuyoruz.
public static class SunshineDisplayHelper
{
    // Sunshine %ProgramFiles% ya da %ProgramFiles(x86)% altına kurulmuş olabilir.
    private static IEnumerable<string> CandidateLogPaths()
    {
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Sunshine", "config", "sunshine.log");
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Sunshine", "config", "sunshine.log");
    }

    private static string? ResolveLogPath() => CandidateLogPaths().FirstOrDefault(File.Exists);

    // Sunshine yeni yeniden başlamışsa (ör. bir önceki ekran hedefi değişikliğinin
    // hemen ardından) log dosyası henüz "Currently available display devices" bölümünü
    // yazmamış olabilir - Sunshine bunu başlangıçta biraz gecikmeyle logluyor. Bu yüzden
    // hemen boş dönmek yerine birkaç kez kısa aralıklarla tekrar deniyoruz.
    public static List<DisplayInfo> FindDisplays()
    {
        for (var attempt = 1; attempt <= 4; attempt++)
        {
            var results = FindDisplaysOnce();
            if (results.Count > 0 || attempt == 4)
            {
                return results;
            }

            Thread.Sleep(400);
        }

        return new List<DisplayInfo>();
    }

    private static List<DisplayInfo> FindDisplaysOnce()
    {
        var results = new List<DisplayInfo>();

        var logPath = ResolveLogPath();
        if (logPath is null)
        {
            return results;
        }

        string[] lines;
        try
        {
            // Sunshine, log dosyasini yazarken kendine ozel bir paylasim kilidiyle acik
            // tutuyor; File.ReadAllLines'in varsayilan paylasim modu bu yuzden "dosya
            // baska bir islem tarafindan kullaniliyor" hatasi veriyor. ReadWrite+Delete
            // paylasimiyla acmak Sunshine calisirken de okumayi mumkun kiliyor.
            using var stream = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var lineList = new List<string>();
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                lineList.Add(line);
            }
            lines = lineList.ToArray();
        }
        catch
        {
            return results;
        }

        // Log dosyasi Sunshine her yeniden baslattiginda ayni basligi tekrar yazabilir;
        // en guncel (son) listeyi kullanmak icin sondan basa dogru ariyoruz.
        var markerIndex = -1;
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].Contains("Currently available display devices"))
            {
                markerIndex = i;
            }
        }

        if (markerIndex < 0)
        {
            return results;
        }

        var jsonBuilder = new StringBuilder();
        var depth = 0;
        var started = false;
        for (var i = markerIndex + 1; i < lines.Length; i++)
        {
            foreach (var c in lines[i])
            {
                if (c is '[' or '{')
                {
                    depth++;
                    started = true;
                }
                else if (c is ']' or '}')
                {
                    depth--;
                }
            }

            jsonBuilder.AppendLine(lines[i]);

            if (started && depth <= 0)
            {
                break;
            }
        }

        try
        {
            using var doc = JsonDocument.Parse(jsonBuilder.ToString());
            foreach (var element in doc.RootElement.EnumerateArray())
            {
                if (!element.TryGetProperty("device_id", out var deviceIdProp))
                {
                    continue;
                }

                var friendlyName = element.TryGetProperty("friendly_name", out var fn) ? fn.GetString() ?? "" : "";
                var manufacturer = "";
                if (element.TryGetProperty("edid", out var edid) && edid.TryGetProperty("manufacturer_id", out var mid))
                {
                    manufacturer = mid.GetString() ?? "";
                }

                var displayName = element.TryGetProperty("display_name", out var dn) ? dn.GetString() ?? "" : "";

                var isVirtual = friendlyName.Contains("VDD", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(manufacturer, "MTT", StringComparison.OrdinalIgnoreCase);

                var isPrimary = element.TryGetProperty("info", out var info)
                                 && info.TryGetProperty("primary", out var primaryProp)
                                 && primaryProp.ValueKind == JsonValueKind.True;

                // Fiziksel (dizüstü) ekranlar çoğu zaman friendly_name boş dönüyor - Windows'un
                // kendisi de bunu göstermiyor. "(isimsiz ekran)" yerine "\\.\DISPLAY1" gibi
                // display_name'den okunabilir bir "Ekran 1" ismi türetip, varsa üretici kodunu
                // da ekleyerek en azından hangi ekran olduğunu ayırt edilebilir yapıyoruz.
                if (string.IsNullOrEmpty(friendlyName))
                {
                    var displayNumber = displayName.TrimStart('\\', '.').Replace("DISPLAY", "");
                    friendlyName = string.IsNullOrEmpty(displayNumber) ? "Ekran" : $"Ekran {displayNumber}";
                    if (!string.IsNullOrEmpty(manufacturer))
                    {
                        friendlyName += $" ({manufacturer})";
                    }
                }

                results.Add(new DisplayInfo
                {
                    DeviceId = deviceIdProp.GetString() ?? "",
                    FriendlyName = friendlyName,
                    DisplayName = displayName,
                    IsVirtual = isVirtual,
                    IsPrimary = isPrimary
                });
            }
        }
        catch (JsonException)
        {
            return results;
        }

        return results;
    }
}
