using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Xml.Linq;

namespace GasbynOptimizer.Core;

/// <summary>
/// Hledání ovladačů přímo na webu výrobce. Zatím NVIDIA (oficiální vyhledávání ovladačů), ostatní výrobci (AMD, Intel,
/// Realtek, desky Gigabyte a další) nabízejí ovladače přes katalog Microsoftu, kam je sami nahrávají.
/// </summary>
public static class VendorDrivers
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(40) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) GasbynOptimizer");
        return client;
    }

    public static bool IsNvidiaGpu(InstalledDriver d) =>
        d.Class.Equals("DISPLAY", StringComparison.OrdinalIgnoreCase) &&
        (d.Manufacturer.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) || d.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase));

    /// <summary>Verze ovladače NVIDIA z čísla ve Windows: 32.0.15.6636 → 566.36.</summary>
    public static decimal? NvidiaVersion(string windowsVersion)
    {
        var parts = windowsVersion.Split('.');
        if (parts.Length != 4) return null;
        var digits = parts[2] + parts[3].PadLeft(4, '0');
        if (digits.Length < 5) return null;
        digits = digits[^5..];
        return decimal.TryParse(digits[..3] + "." + digits[3..], NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    private static string Norm(string s) => string.Join(' ', s.Replace("NVIDIA", "", StringComparison.OrdinalIgnoreCase).Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();

    private static async Task<List<(string Name, string Value)>> LookupAsync(int typeId, int parentId, CancellationToken ct)
    {
        var xml = await Http.GetStringAsync("https://www.nvidia.com/Download/API/lookupValueSearch.aspx?TypeID=" + typeId + "&ParentID=" + parentId, ct);
        var doc = XDocument.Parse(xml);
        return doc.Descendants("LookupValue")
            .Select(e => (Name: (e.Element("Name")?.Value ?? "").Trim(), Value: (e.Element("Value")?.Value ?? "").Trim()))
            .Where(x => x.Name.Length > 0 && x.Value.Length > 0)
            .ToList();
    }

    /// <summary>Handled = výrobce grafiku našel a odpověděl (pak se katalog Microsoftu pro ni nepoužije).</summary>
    public static async Task<(bool Handled, CatalogDriver? Update)> FindNvidiaAsync(InstalledDriver gpu, CancellationToken ct)
    {
        var current = NvidiaVersion(gpu.Version);
        if (current == null) return (false, null);

        var product = Norm(gpu.Name);
        var series = (await LookupAsync(2, 1, ct)).Where(s => s.Name.Contains("GeForce", StringComparison.OrdinalIgnoreCase)).ToList();

        string? psid = null, pfid = null;
        using var gate = new SemaphoreSlim(4);
        var lookups = series.Select(async s =>
        {
            await gate.WaitAsync(ct);
            try
            {
                var products = await LookupAsync(3, int.Parse(s.Value, CultureInfo.InvariantCulture), ct);
                var hit = products.FirstOrDefault(p => Norm(p.Name) == product);
                return hit.Value == null ? default : (Series: s.Value, Product: hit.Value);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return default;
            }
            finally { gate.Release(); }
        }).ToList();

        foreach (var r in await Task.WhenAll(lookups))
            if (r.Product != null) { psid = r.Series; pfid = r.Product; break; }
        if (psid == null || pfid == null) return (false, null);

        var os = Environment.OSVersion.Version.Build >= 22000 ? 135 : 57;
        var url = "https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php?func=DriverManualLookup" +
                  "&psid=" + psid + "&pfid=" + pfid + "&osID=" + os + "&languageCode=1033&beta=0&isWHQL=1&dltype=-1&dch=1&upCRD=0&qnf=0&sort1=0&numberOfResults=1";
        using var json = JsonDocument.Parse(await Http.GetStringAsync(url, ct));
        if (!json.RootElement.TryGetProperty("IDS", out var ids) || ids.ValueKind != JsonValueKind.Array || ids.GetArrayLength() == 0) return (false, null);
        var info = ids[0].GetProperty("downloadInfo");

        var version = info.GetProperty("Version").GetString() ?? "";
        var download = info.GetProperty("DownloadURL").GetString() ?? "";
        if (!decimal.TryParse(version, NumberStyles.Number, CultureInfo.InvariantCulture, out var latest) || !IsNvidiaUrl(download)) return (false, null);
        if (latest <= current) return (true, null);

        var date = "";
        if (info.TryGetProperty("ReleaseDateTime", out var rd) &&
            DateTime.TryParse((rd.GetString() ?? "").Replace('+', ' '), CultureInfo.GetCultureInfo("en-US"), DateTimeStyles.None, out var parsed))
            date = parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var size = info.TryGetProperty("DownloadURLFileSize", out var fs) ? fs.GetString() ?? "" : "";

        return (true, new CatalogDriver
        {
            UpdateId = "nvidia-" + version,
            Title = "NVIDIA GeForce Game Ready ovladač " + version,
            DeviceName = gpu.Name,
            DeviceClass = gpu.Class,
            InstalledVersion = current.Value.ToString("0.00", CultureInfo.InvariantCulture),
            InstalledDate = gpu.Date,
            NewVersion = version,
            NewDate = date,
            Size = size,
            DirectUrl = download,
            SourceText = "NVIDIA (nvidia.com, oficiální web výrobce)",
            Signer = "NVIDIA",
            SilentArgs = "-s -noreboot -noeula"
        });
    }

    private static bool IsNvidiaUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps &&
        (u.Host.Equals("nvidia.com", StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith(".nvidia.com", StringComparison.OrdinalIgnoreCase));
}
