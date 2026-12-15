using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;

namespace GasbynOptimizer.Core;

/// <summary>Ovladač nalezený v katalogu Microsoft Update Catalog (nezávislý na službě Windows Update a jejích zásadách).</summary>
public sealed class CatalogDriver
{
    public string UpdateId { get; init; } = "";
    public string Title { get; init; } = "";
    public string DeviceName { get; init; } = "";
    public string DeviceClass { get; init; } = "";
    public string InstalledVersion { get; init; } = "";
    public string InstalledDate { get; init; } = "";
    public string NewVersion { get; init; } = "";
    public string NewDate { get; init; } = "";
    public string Size { get; init; } = "";

    /// <summary>Přímý odkaz od výrobce (např. NVIDIA). Prázdný = balíček z katalogu Microsoftu.</summary>
    public string DirectUrl { get; init; } = "";
    public string SourceText { get; init; } = "";
    public string Signer { get; init; } = "";
    public string SilentArgs { get; init; } = "";
    /// <summary>Balíček ZIP od výrobce desky: rozbalí se a spustí se jeho instalátor.</summary>
    public bool IsZipPackage { get; init; }

    public string Source => SourceText.Length > 0 ? SourceText : "Microsoft Update Catalog (catalog.update.microsoft.com)";

    public bool IsRecommended => DeviceClass.Equals("DISPLAY", StringComparison.OrdinalIgnoreCase) ||
                                 DeviceClass.Equals("NET", StringComparison.OrdinalIgnoreCase);

    public string VersionChange =>
        "Nainstalováno: " + InstalledVersion + (InstalledDate.Length > 0 ? " (" + InstalledDate + ")" : "") +
        "  →  Nová verze: " + NewVersion + (NewDate.Length > 0 ? " (" + NewDate + ")" : "");
}

public sealed record DriverInstallOutcome(bool Ok, bool RebootRequired, string Message);

/// <summary>
/// Hledání, stahování a instalace ovladačů z katalogu Microsoft Update Catalog podle ID zařízení. Funguje i s vypnutým
/// Windows Update. Soubor s ovladačem se před instalací ověří (podpis Microsoftu) a instaluje se přes pnputil.
/// </summary>
public static class DriverCatalog
{
    private const string Base = "https://www.catalog.update.microsoft.com/";

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All }) { Timeout = TimeSpan.FromMinutes(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) GasbynOptimizer");
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US,en;q=0.8");
        return client;
    }

    private static readonly Regex[] IdPatterns =
    {
        new(@"^PCI\\VEN_[0-9A-F]{4}&DEV_[0-9A-F]{4}", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^HDAUDIO\\FUNC_\d+&VEN_[0-9A-F]{4}&DEV_[0-9A-F]{4}", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^USB\\VID_[0-9A-F]{4}&PID_[0-9A-F]{4}", RegexOptions.IgnoreCase | RegexOptions.Compiled),
    };

    private static string? Query(string hardwareId)
    {
        foreach (var pattern in IdPatterns)
        {
            var m = pattern.Match(hardwareId);
            if (m.Success) return m.Value;
        }
        return null;
    }

    /// <summary>Projde důležité nainstalované ovladače (grafika, síť, zvuk, Bluetooth, čipová sada) a najde novější verze.</summary>
    public static async Task<List<CatalogDriver>> FindUpdatesAsync(List<InstalledDriver> installed, IProgress<string>? status, CancellationToken ct)
    {
        var vendor = new List<CatalogDriver>();
        var covered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var gpu in installed.Where(VendorDrivers.IsNvidiaGpu).GroupBy(d => d.Name).Select(g => g.First()))
        {
            status?.Report("Hledám ovladač na webu výrobce (NVIDIA)…");
            try
            {
                var (handled, update) = await VendorDrivers.FindNvidiaAsync(gpu, ct);
                if (handled)
                {
                    if (Query(gpu.HardwareId) is { } q) covered.Add(q);
                    if (update != null) vendor.Add(update);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.Write("Web výrobce (NVIDIA): " + ex.Message);
            }
        }

        try
        {
            status?.Report("Hledám ovladače pro základní desku na webu výrobce…");
            vendor.AddRange(await BoardDrivers.FindAsync(installed, ct));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Write("Web výrobce desky: " + ex.Message);
        }

        var targets = installed
            .Where(d => Query(d.HardwareId) != null)
            .Where(d => !d.Manufacturer.Contains("Microsoft", StringComparison.OrdinalIgnoreCase))
            .Where(d => !covered.Contains(Query(d.HardwareId)!))
            .GroupBy(d => Query(d.HardwareId)!, StringComparer.OrdinalIgnoreCase)
            .Select(g => (Query: g.Key, Device: g.OrderBy(d => d.Priority).First()))
            .OrderBy(t => t.Device.Priority)
            .Take(60)
            .ToList();

        var found = new ConcurrentBag<CatalogDriver>();
        var done = 0;
        using var gate = new SemaphoreSlim(3);

        var tasks = targets.Select(async target =>
        {
            await gate.WaitAsync(ct);
            try
            {
                var item = await FindBestAsync(target.Query, target.Device, ct);
                if (item != null) found.Add(item);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.Write("Katalog ovladačů: " + target.Query + ": " + ex.Message);
            }
            finally
            {
                gate.Release();
                var n = Interlocked.Increment(ref done);
                status?.Report("Hledám ovladače v katalogu Microsoftu… (" + n + "/" + targets.Count + ")");
            }
        }).ToList();

        await Task.WhenAll(tasks);
        return vendor.Concat(found).OrderByDescending(d => d.IsRecommended).ThenBy(d => d.DeviceClass).ThenBy(d => d.DeviceName).ToList();
    }

    private static readonly Regex RowRegex = new(@"<tr[^>]*id=""([0-9a-fA-F-]{36})_R\d+""[^>]*>(.*?)</tr>", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex CellRegex = new(@"<td[^>]*>(.*?)</td>", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex TagRegex = new(@"<[^>]+>", RegexOptions.Compiled);
    private static readonly Regex DateRegex = new(@"^\d{1,2}/\d{1,2}/\d{4}$", RegexOptions.Compiled);

    private static string Text(string html) => WebUtility.HtmlDecode(TagRegex.Replace(html, " ")).Replace(' ', ' ').Trim();

    private static async Task<CatalogDriver?> FindBestAsync(string query, InstalledDriver device, CancellationToken ct)
    {
        if (!Version.TryParse(device.Version, out var current)) return null;

        var html = await Http.GetStringAsync(Base + "Search.aspx?q=" + Uri.EscapeDataString(query), ct);

        CatalogDriver? best = null;
        Version? bestVersion = null;
        DateTime bestDate = DateTime.MinValue;

        foreach (Match row in RowRegex.Matches(html))
        {
            var cells = CellRegex.Matches(row.Groups[2].Value).Select(m => Text(m.Groups[1].Value)).ToList();
            var d = cells.FindIndex(c => DateRegex.IsMatch(c));
            if (d < 3 || d + 2 >= cells.Count) continue;

            var title = cells[d - 3];
            var products = cells[d - 2];
            var classification = cells[d - 1];
            var versionText = cells[d + 1];
            var size = cells[d + 2];

            if (!classification.Contains("Driver", StringComparison.OrdinalIgnoreCase)) continue;
            if (!products.Contains("Windows 10", StringComparison.OrdinalIgnoreCase) && !products.Contains("Windows 11", StringComparison.OrdinalIgnoreCase)) continue;
            if (products.Contains("Server", StringComparison.OrdinalIgnoreCase) || title.Contains("ARM64", StringComparison.OrdinalIgnoreCase)) continue;
            if (!Version.TryParse(versionText, out var version)) continue;
            if (!DateTime.TryParse(cells[d], CultureInfo.GetCultureInfo("en-US"), DateTimeStyles.None, out var date)) continue;
            if (version <= current) continue;

            if (best == null || version > bestVersion || (version == bestVersion && date > bestDate))
            {
                bestVersion = version;
                bestDate = date;
                best = new CatalogDriver
                {
                    UpdateId = row.Groups[1].Value,
                    Title = title,
                    DeviceName = device.Name,
                    DeviceClass = device.Class,
                    InstalledVersion = device.Version,
                    InstalledDate = device.Date,
                    NewVersion = versionText,
                    NewDate = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    Size = size
                };
            }
        }

        return best;
    }

    /// <summary>Vrátí odkaz na stažení balíčku ovladače (jen z domén Microsoftu), nebo null.</summary>
    public static async Task<string?> GetDownloadUrlAsync(string updateId, CancellationToken ct)
    {
        var json = "[{\"size\":0,\"languages\":\"\",\"uidInfo\":\"" + updateId + "\",\"updateID\":\"" + updateId + "\"}]";
        using var content = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("updateIDs", json) });
        using var response = await Http.PostAsync(Base + "DownloadDialog.aspx", content, ct);
        var html = await response.Content.ReadAsStringAsync(ct);

        var urls = Regex.Matches(html, @"downloadInformation\[\d+\]\.files\[\d+\]\.url\s*=\s*'([^']+)'")
            .Select(m => m.Groups[1].Value)
            .Where(IsTrustedUrl)
            .ToList();

        return urls.FirstOrDefault(u => u.EndsWith(".cab", StringComparison.OrdinalIgnoreCase)) ?? urls.FirstOrDefault();
    }

    private static bool IsTrustedUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) return false;
        var host = uri.Host.ToLowerInvariant();
        return host.EndsWith(".microsoft.com") || host.EndsWith(".windowsupdate.com") || host.EndsWith(".delivery.mp.microsoft.com");
    }

    public static async Task DownloadAsync(string url, string path, IProgress<double> progress, CancellationToken ct)
    {
        using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        var total = response.Content.Headers.ContentLength ?? 0;

        await using var input = await response.Content.ReadAsStreamAsync(ct);
        await using var output = File.Create(path);
        var buffer = new byte[128 * 1024];
        long done = 0;
        int read;
        var last = -1;
        while ((read = await input.ReadAsync(buffer, ct)) > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, read), ct);
            done += read;
            if (total <= 0) continue;
            var percent = (int)(done * 100 / total);
            if (percent == last) continue;
            last = percent;
            progress.Report(done / (double)total);
        }
        progress.Report(1);
    }

    /// <summary>Rozbalí balíček ZIP od výrobce desky a spustí jeho instalátor (pokud má platný digitální podpis).</summary>
    public static DriverInstallOutcome ExtractAndLaunch(string zipPath, string destDir)
    {
        if (Directory.Exists(destDir)) Directory.Delete(destDir, true);
        System.IO.Compression.ZipFile.ExtractToDirectory(zipPath, destDir);

        var exes = Directory.EnumerateFiles(destDir, "*.exe", SearchOption.TopDirectoryOnly).ToList();
        var installer = exes.FirstOrDefault(f => Path.GetFileName(f).Equals("Setup.exe", StringComparison.OrdinalIgnoreCase))
                        ?? exes.FirstOrDefault(f => Path.GetFileName(f).Contains("install", StringComparison.OrdinalIgnoreCase))
                        ?? exes.FirstOrDefault()
                        ?? Directory.EnumerateFiles(destDir, "Setup.exe", SearchOption.AllDirectories).FirstOrDefault();

        if (installer == null)
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = destDir, UseShellExecute = true });
            return new DriverInstallOutcome(true, false, "Balíček neobsahuje instalátor, otevřel jsem jeho složku. Ovladač nainstaluješ ručně přes Správce zařízení.");
        }

        var sig = Shell.RunPowerShell("(Get-AuthenticodeSignature -LiteralPath '" + installer.Replace("'", "''") + "').Status", 120000);
        if (!sig.Output.Contains("Valid", StringComparison.OrdinalIgnoreCase))
            return new DriverInstallOutcome(false, false, "Instalátor v balíčku nemá platný digitální podpis, nespustil jsem ho. Složka: " + destDir);

        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = installer, WorkingDirectory = Path.GetDirectoryName(installer)!, UseShellExecute = true });
        return new DriverInstallOutcome(true, false, "Instalátor od výrobce je spuštěný. Dokonči instalaci v jeho okně, případně restartuj počítač.");
    }

    /// <summary>Ověří podpis instalátoru výrobce a spustí ho potichu.</summary>
    public static DriverInstallOutcome InstallExe(string exePath, string signer, string args)
    {
        var sig = Shell.RunPowerShell(
            "$s = Get-AuthenticodeSignature -LiteralPath '" + exePath.Replace("'", "''") + "'; " +
            "Write-Output ('SIG|' + $s.Status + '|' + $s.SignerCertificate.Subject)", 120000);
        var line = sig.Output.Replace("\r", "").Split('\n').FirstOrDefault(l => l.StartsWith("SIG|", StringComparison.Ordinal)) ?? "";
        var parts = line.Split('|');
        if (parts.Length < 3 || parts[1] != "Valid" || !parts[2].Contains(signer, StringComparison.OrdinalIgnoreCase))
            return new DriverInstallOutcome(false, false, "Instalátor nemá platný podpis výrobce, instalace byla z bezpečnostních důvodů zrušena.");

        var run = Shell.Run(exePath, args, 1800000);
        Log.Write("Instalátor ovladače (kód " + run.ExitCode + ")");
        var ok = run.ExitCode == 0 || run.ExitCode == 1 || run.ExitCode == 3010;
        return new DriverInstallOutcome(ok, ok, ok ? "" : "Instalace ovladače selhala (kód " + run.ExitCode + ").");
    }

    /// <summary>Ověří podpis balíčku, rozbalí ho a nainstaluje všechny ovladače v něm přes pnputil.</summary>
    public static DriverInstallOutcome Install(string cabPath, string extractDir)
    {
        var sig = Shell.RunPowerShell(
            "$s = Get-AuthenticodeSignature -LiteralPath '" + cabPath.Replace("'", "''") + "'; " +
            "Write-Output ('SIG|' + $s.Status + '|' + $s.SignerCertificate.Subject)", 120000);
        var line = sig.Output.Replace("\r", "").Split('\n').FirstOrDefault(l => l.StartsWith("SIG|", StringComparison.Ordinal)) ?? "";
        var parts = line.Split('|');
        if (parts.Length < 3 || parts[1] != "Valid" || !parts[2].Contains("Microsoft", StringComparison.OrdinalIgnoreCase))
            return new DriverInstallOutcome(false, false, "Balíček nemá platný podpis Microsoftu, instalace byla z bezpečnostních důvodů zrušena.");

        Directory.CreateDirectory(extractDir);
        var expand = Shell.Run(Shell.System32("expand.exe"), "-F:* \"" + cabPath + "\" \"" + extractDir + "\"", 300000);
        if (expand.ExitCode != 0 && !Directory.EnumerateFiles(extractDir, "*.inf", SearchOption.AllDirectories).Any())
            return new DriverInstallOutcome(false, false, "Balíček se nepodařilo rozbalit.");

        var pnp = Shell.Run(Shell.System32("pnputil.exe"), "/add-driver \"" + Path.Combine(extractDir, "*.inf") + "\" /subdirs /install", 900000);
        var reboot = pnp.ExitCode == 3010 || pnp.Output.Contains("reboot", StringComparison.OrdinalIgnoreCase) && pnp.Output.Contains("required", StringComparison.OrdinalIgnoreCase);
        var ok = pnp.ExitCode == 0 || pnp.ExitCode == 3010;
        Log.Write("pnputil (kód " + pnp.ExitCode + "): " + pnp.Output.Trim());
        return new DriverInstallOutcome(ok, reboot, ok ? "" : "Instalace ovladače selhala (kód " + pnp.ExitCode + ").");
    }
}
