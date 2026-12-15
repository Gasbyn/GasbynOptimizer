using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace GasbynOptimizer.Core;

/// <summary>
/// Ovladače od výrobce základní desky (zatím Gigabyte): zjistí model desky, najde jeho oficiální stránku podpory a z ní
/// vybere nejnovější balíčky pro tvoje Windows (čipová sada, zvuk, síť, Wi-Fi, Bluetooth, grafika APU).
/// </summary>
public static class BoardDrivers
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All, AllowAutoRedirect = true }) { Timeout = TimeSpan.FromSeconds(40) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) GasbynOptimizer");
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US,en;q=0.8");
        return client;
    }

    public sealed record Board(string Manufacturer, string Product, string Version);

    public static Board? Detect()
    {
        var r = Shell.RunPowerShell("$b = Get-CimInstance Win32_BaseBoard; 'BRD|' + $b.Manufacturer + '|' + $b.Product + '|' + $b.Version", 60000);
        var line = r.Output.Replace("\r", "").Split('\n').FirstOrDefault(l => l.StartsWith("BRD|", StringComparison.Ordinal));
        var p = line?.Split('|');
        return p is { Length: >= 4 } ? new Board(p[1].Trim(), p[2].Trim(), p[3].Trim()) : null;
    }

    private static readonly Regex LinkRegex = new(@"https://download\.gigabyte\.com/FileList/Driver/[^""'\s<>]+\.zip(\?v=[0-9a-fA-F]+)?", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex VersionRegex = new(@"\d+(\.\d+){2,}", RegexOptions.Compiled);

    private static IEnumerable<string> Candidates(Board board)
    {
        var slug = Regex.Replace(board.Product.Trim(), @"\s+", "-");
        var revs = new List<string>();
        var m = Regex.Match(board.Version, @"^(\d)\.([\dxX])");
        if (m.Success) revs.Add("-rev-" + m.Groups[1].Value + m.Groups[2].Value.ToLowerInvariant());
        foreach (var r in new[] { "-rev-1x", "-rev-10", "-rev-11", "-rev-12", "-rev-13", "-rev-20", "-rev-21", "-rev-30", "" })
            if (!revs.Contains(r)) revs.Add(r);
        foreach (var r in revs) yield return "https://www.gigabyte.com/Motherboard/" + slug + r + "/support";
    }

    private static (string Category, string Class)? Classify(string file)
    {
        var f = file.ToLowerInvariant();
        if (f.Contains("preinstall") || f.Contains("raid") || f.Contains("bios") || f.Contains("utility") || f.Contains("_ui_")) return null;
        if (f.Contains("chipset")) return ("Čipová sada (chipset)", "SYSTEM");
        if (f.Contains("realtekdch") || f.Contains("audio")) return ("Zvuk", "MEDIA");
        if (f.Contains("apu") || f.Contains("vga") || f.Contains("graphic")) return ("Grafika (APU)", "DISPLAY");
        if (f.Contains("wifi") || f.Contains("wlan") || f.Contains("wireless")) return ("Wi-Fi", "NET");
        if (f.Contains("bluetooth") || f.Contains("_bt_")) return ("Bluetooth", "BLUETOOTH");
        if (f.Contains("_w11_") || f.Contains("_w10_") || f.Contains("lan")) return ("Síť (LAN)", "NET");
        if (f.Contains("usb")) return ("USB", "USB");
        return null;
    }

    private static int[] Parts(string version) => version.Split('.').Select(x => int.TryParse(x, out var n) ? n : 0).ToArray();

    private static int Compare(int[] a, int[] b)
    {
        for (var i = 0; i < Math.Max(a.Length, b.Length); i++)
        {
            var d = (i < a.Length ? a[i] : 0).CompareTo(i < b.Length ? b[i] : 0);
            if (d != 0) return d;
        }
        return 0;
    }

    /// <summary>Najde nejnovější balíčky od výrobce desky. Prázdný seznam = výrobce nepodporovaný nebo stránka nenalezena.</summary>
    public static async Task<List<CatalogDriver>> FindAsync(List<InstalledDriver> installed, CancellationToken ct)
    {
        var result = new List<CatalogDriver>();
        var board = await Task.Run(Detect, ct);
        if (board == null || !board.Manufacturer.Contains("GIGABYTE", StringComparison.OrdinalIgnoreCase) || board.Product.Length == 0) return result;

        string? html = null;
        foreach (var url in Candidates(board))
        {
            try
            {
                var page = await Http.GetStringAsync(url, ct);
                if (LinkRegex.IsMatch(page)) { html = page; break; }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { /* zkusíme další revizi */ }
        }
        if (html == null) { Log.Write("Gigabyte: stránka podpory pro desku " + board.Product + " nenalezena."); return result; }

        var win11 = Environment.OSVersion.Version.Build >= 22000;
        var items = LinkRegex.Matches(WebUtility.HtmlDecode(html)).Select(m => m.Value).Distinct()
            .Select(u =>
            {
                var file = Uri.UnescapeDataString(new Uri(u).Segments.Last());
                var cls = Classify(file);
                var v = VersionRegex.Matches(file).LastOrDefault()?.Value;
                return (Url: u, File: file, Cls: cls, Version: v);
            })
            .Where(x => x.Cls != null && x.Version != null && new Uri(x.Url).Host.Equals("download.gigabyte.com", StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (var group in items.GroupBy(x => x.Cls!.Value.Category))
        {
            var list = group.ToList();
            var preferred = list.Where(x => x.File.Contains(win11 ? "_w11_" : "_w10_", StringComparison.OrdinalIgnoreCase)).ToList();
            if (preferred.Count > 0) list = preferred;
            else list = list.Where(x => !x.File.Contains(win11 ? "_w10_" : "_w11_", StringComparison.OrdinalIgnoreCase)).ToList();
            if (list.Count == 0) continue;

            var best = list.OrderByDescending(x => Parts(x.Version!), Comparer<int[]>.Create(Compare)).First();
            var (category, cls) = best.Cls!.Value;

            // Verzi umíme srovnat jen u zvuku (Realtek má stejné číslování ve Windows i na webu).
            var match = category == "Zvuk"
                ? installed.FirstOrDefault(d => d.Class.Equals("MEDIA", StringComparison.OrdinalIgnoreCase) && d.Name.Contains("Realtek", StringComparison.OrdinalIgnoreCase))
                : null;
            if (match != null && Compare(Parts(best.Version!), Parts(match.Version)) <= 0) continue;

            result.Add(new CatalogDriver
            {
                UpdateId = "gigabyte-" + cls.ToLowerInvariant() + "-" + best.Version,
                Title = "Gigabyte " + board.Product + " – " + category,
                DeviceName = category + " (základní deska " + board.Product + ")",
                DeviceClass = cls,
                InstalledVersion = match?.Version ?? "neznámá",
                InstalledDate = match?.Date ?? "",
                NewVersion = best.Version!,
                DirectUrl = best.Url,
                IsZipPackage = true,
                SourceText = "Gigabyte (gigabyte.com, oficiální podpora desky " + board.Product + ")"
            });
        }
        return result;
    }
}
