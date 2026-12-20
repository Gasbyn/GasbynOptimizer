using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GasbynOptimizer.Core;

/// <summary>Nainstalovaná klasická aplikace (z registru Windows).</summary>
public sealed record InstalledApp(string Name, string Publisher, string Version, long SizeKb, string UninstallString) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    private System.Windows.Media.ImageSource? _icon;

    /// <summary>Logo aplikace, načítá se na pozadí po zobrazení seznamu.</summary>
    public System.Windows.Media.ImageSource? Icon
    {
        get => _icon;
        set
        {
            _icon = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Icon)));
        }
    }

    /// <summary>Soubor, ze kterého se bere ikona (z registru DisplayIcon, nebo logo aplikace z Obchodu).</summary>
    public string IconPath { get; init; } = "";
    public int IconIndex { get; init; }

    /// <summary>Aplikace z Microsoft Store (balíček AppX). Odinstalace jde přes PowerShell.</summary>
    public bool IsStore => UninstallString.StartsWith(StorePrefix, StringComparison.Ordinal);
    public const string StorePrefix = "appx:";

    /// <summary>Složka s programem (z registru), podle ní se hledá, kdy byl naposledy spuštěn.</summary>
    public string InstallLocation { get; init; } = "";

    /// <summary>Počet dní od posledního spuštění, nebo null, když se to nepodařilo zjistit.</summary>
    public int? UnusedDays { get; set; }

    public const int UnusedThresholdDays = 31;

    public bool IsUnused => UnusedDays >= UnusedThresholdDays;

    /// <summary>Nainstalováno od posledního spuštění aplikace (chytrý štítek NOVÉ).</summary>
    public bool IsNewInstall { get; set; }

    public System.Windows.Visibility NewVisibility => IsNewInstall ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;

    public System.Windows.Visibility UnusedVisibility => IsUnused ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;

    public string UsageText => UnusedDays is { } d
        ? (d >= UnusedThresholdDays ? "Nepoužito " + d + " dní, doporučeno odinstalovat" : "Naposledy spuštěno před " + d + " dny")
        : "";

    public string Details
    {
        get
        {
            var parts = new List<string>();
            if (Publisher.Length > 0) parts.Add(Publisher);
            if (Version.Length > 0) parts.Add("verze " + Version);
            if (SizeKb > 0) parts.Add(SizeKb >= 1024 * 1024 ? (SizeKb / 1024.0 / 1024.0).ToString("0.0") + " GB" : SizeKb >= 1024 ? (SizeKb / 1024) + " MB" : SizeKb + " kB");
            return string.Join("  ·  ", parts);
        }
    }
}

public static class InstalledApps
{
    private static readonly (RegistryHive Hive, RegistryView View, string Path)[] Sources =
    {
        (RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
        (RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
        (RegistryHive.CurrentUser, RegistryView.Registry64, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
        (RegistryHive.CurrentUser, RegistryView.Registry32, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")
    };

    private static string Tail(string text)
    {
        var line = text.Replace("\r", "").Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.Length > 0) ?? "";
        return line.Length > 250 ? line[..250] + "…" : line;
    }

    private static string Str(RegistryKey key, string name) => (key.GetValue(name) as string)?.Trim() ?? "";

    public static List<InstalledApp> List(bool includeStore = true)
    {
        var result = new List<InstalledApp>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (hive, view, path) in Sources)
        {
            try
            {
                using var root = RegistryKey.OpenBaseKey(hive, view);
                using var uninstall = root.OpenSubKey(path, false);
                if (uninstall == null) continue;

                foreach (var name in uninstall.GetSubKeyNames())
                {
                    try
                    {
                        using var key = uninstall.OpenSubKey(name, false);
                        if (key == null) continue;

                        var display = Str(key, "DisplayName");
                        var command = Str(key, "UninstallString");
                        if (command.Length == 0) command = Str(key, "QuietUninstallString");
                        // Instalace přes Windows Installer bez uvedeného příkazu se odinstaluje podle GUID klíče.
                        if (command.Length == 0 && key.GetValue("WindowsInstaller") is int wi && wi == 1 &&
                            Regex.IsMatch(name, @"^\{[0-9A-Fa-f-]{36}\}$"))
                            command = "MsiExec.exe /X" + name;
                        if (display.Length == 0 || command.Length == 0) continue;

                        // Systémové součásti, aktualizace a opravy do seznamu nepatří.
                        if (key.GetValue("SystemComponent") is int sc && sc == 1) continue;
                        if (key.GetValue("NoRemove") is int nr && nr == 1) continue;
                        if (Str(key, "ParentKeyName").Length > 0) continue;
                        var release = Str(key, "ReleaseType");
                        if (release.Equals("Update", StringComparison.OrdinalIgnoreCase) ||
                            release.Equals("Hotfix", StringComparison.OrdinalIgnoreCase) ||
                            release.Equals("Security Update", StringComparison.OrdinalIgnoreCase)) continue;
                        if (display.StartsWith("Gasbyn Optimizer", StringComparison.OrdinalIgnoreCase)) continue;
                        if (Regex.IsMatch(display, @"^(Security )?Update for ", RegexOptions.IgnoreCase)) continue;

                        var version = Str(key, "DisplayVersion");
                        var uniq = display + "|" + version;
                        if (!seen.Add(uniq)) continue;

                        var size = key.GetValue("EstimatedSize") is int kb && kb > 0 ? kb : 0;
                        var location = Str(key, "InstallLocation").Trim('"');
                        if (location.Length == 0)
                        {
                            var icon = Str(key, "DisplayIcon").Trim('"');
                            var comma = icon.LastIndexOf(',');
                            if (comma > 3) icon = icon[..comma].Trim('"');
                            try { if (icon.Length > 3 && icon.Contains('\\')) location = Path.GetDirectoryName(icon) ?? ""; } catch { }
                        }
                        var iconSpec = Str(key, "DisplayIcon").Trim();
                        var iconIndex = 0;
                        var iconPath = iconSpec;
                        var iconComma = iconSpec.LastIndexOf(',');
                        if (iconComma > 2 && int.TryParse(iconSpec[(iconComma + 1)..].Trim(), out var parsedIndex))
                        {
                            iconIndex = parsedIndex;
                            iconPath = iconSpec[..iconComma];
                        }
                        iconPath = Environment.ExpandEnvironmentVariables(iconPath.Trim().Trim('"'));

                        result.Add(new InstalledApp(display, Str(key, "Publisher"), version, size, command)
                        {
                            InstallLocation = location,
                            IconPath = iconPath,
                            IconIndex = iconIndex
                        });
                    }
                    catch
                    {
                        // Poškozený záznam přeskočíme.
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Write("Seznam aplikací: čtení registru selhalo (" + path + "): " + ex.Message);
            }
        }

        if (includeStore)
        {
            try { result.AddRange(ListStoreApps(result)); }
            catch (Exception ex) { Log.Write("Seznam aplikací z Obchodu selhal: " + ex.Message); }
        }

        try { AppUsage.Apply(result); }
        catch (Exception ex) { Log.Write("Zjištění používání aplikací selhalo: " + ex.Message); }

        return result.OrderByDescending(a => a.IsUnused).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Aplikace z Microsoft Store (včetně předinstalovaných, třeba Hodiny), které jde odinstalovat.</summary>
    private static List<InstalledApp> ListStoreApps(List<InstalledApp> existing)
    {
        var apps = new List<InstalledApp>();
        const string script = @"
$ErrorActionPreference = 'SilentlyContinue'
$names = @{}
Get-StartApps | ForEach-Object { if ($_.AppID -match '^([^!]+)!') { $names[$Matches[1]] = $_.Name } }
Get-AppxPackage | Where-Object { -not $_.IsFramework -and -not $_.NonRemovable -and $_.SignatureKind -ne 'System' } | ForEach-Object {
    $n = $names[$_.PackageFamilyName]
    if ($n) { 'APP|' + $n + '|' + $_.PackageFullName + '|' + ($_.Publisher -replace '^CN=([^,]+).*', '$1') + '|' + $_.Version + '|' + $_.InstallLocation }
}";
        var result = Shell.RunPowerShell(script, 60000);
        var seen = new HashSet<string>(existing.Select(a => a.Name), StringComparer.OrdinalIgnoreCase);

        foreach (var raw in result.Output.Replace("\r", "").Split('\n'))
        {
            var line = raw.Trim();
            if (!line.StartsWith("APP|", StringComparison.Ordinal)) continue;
            var parts = line.Split('|');
            if (parts.Length < 6 || parts[1].Length == 0 || parts[2].Length == 0) continue;
            if (!seen.Add(parts[1])) continue;

            apps.Add(new InstalledApp(parts[1], parts[3], parts[4], 0, InstalledApp.StorePrefix + parts[2])
            {
                InstallLocation = parts[5],
                IconPath = StoreLogo(parts[5])
            });
        }
        return apps;
    }

    /// <summary>Najde soubor s logem aplikace z Obchodu podle jejího manifestu.</summary>
    private static string StoreLogo(string location)
    {
        try
        {
            var manifest = Path.Combine(location, "AppxManifest.xml");
            if (!File.Exists(manifest)) return "";
            var text = File.ReadAllText(manifest);
            var match = Regex.Match(text, "Square44x44Logo=\"([^\"]+)\"");
            if (!match.Success) match = Regex.Match(text, "<Logo>([^<]+)</Logo>");
            if (!match.Success) return "";

            var relative = match.Groups[1].Value.Replace('/', '\\');
            var dir = Path.GetDirectoryName(Path.Combine(location, relative)) ?? location;
            var baseName = Path.GetFileNameWithoutExtension(relative);
            if (!Directory.Exists(dir)) return "";

            var files = Directory.GetFiles(dir, baseName + "*.png");
            var best = files.FirstOrDefault(f => f.Contains("targetsize-48") && !f.Contains("altform"))
                       ?? files.FirstOrDefault(f => f.Contains("targetsize-44") && !f.Contains("altform"))
                       ?? files.FirstOrDefault(f => f.Contains("scale-200"))
                       ?? files.FirstOrDefault(f => f.Contains("scale-100"))
                       ?? files.FirstOrDefault();
            return best ?? "";
        }
        catch { return ""; }
    }

    /// <summary>Spustí odinstalátor aplikace a počká na jeho dokončení. Odinstalátor zobrazí vlastní okno.</summary>
    public static (bool Ok, string Message) Uninstall(InstalledApp app)
    {
        try
        {
            if (app.IsStore)
            {
                var full = app.UninstallString[InstalledApp.StorePrefix.Length..].Replace("'", "''");
                Log.Write("Odinstalace aplikace z Obchodu: " + app.Name + " (" + full + ")");
                var removal = Shell.RunPowerShell(
                    "try { Remove-AppxPackage -Package '" + full + "' -ErrorAction Stop; exit 0 } catch { Write-Output $_.Exception.Message; exit 1 }", 180000);
                return removal.ExitCode == 0
                    ? (true, "Odinstalováno.")
                    : (false, "Aplikaci se nepodařilo odinstalovat: " + Tail(removal.Output));
            }

            var command = app.UninstallString.Trim();

            // MSI: příkaz „/I{GUID}“ aplikaci opravuje, k odinstalaci je potřeba „/X{GUID}“.
            if (command.StartsWith("msiexec", StringComparison.OrdinalIgnoreCase))
                command = Regex.Replace(command, @"/I\s*(\{)", "/X$1", RegexOptions.IgnoreCase);

            Log.Write("Odinstalace: " + app.Name + " -> " + command);

            var psi = new ProcessStartInfo
            {
                FileName = Shell.System32("cmd.exe"),
                // Vnější uvozovky jsou nutné, aby cmd správně zpracoval příkaz s cestou v uvozovkách.
                Arguments = "/c \"" + command + "\"",
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);
            if (process == null) return (false, "Odinstalátor se nepodařilo spustit.");
            process.WaitForExit();
            var code = process.ExitCode;

            // Spolehlivější než kód odinstalátoru je podívat se, jestli aplikace ze seznamu opravdu zmizela.
            var stillThere = List(includeStore: false).Any(a => a.Name == app.Name && a.Version == app.Version);
            if (!stillThere) return (true, code == 3010 || code == 1641 ? "Odinstalováno. Dokonči to restartem počítače." : "Odinstalováno.");

            return code switch
            {
                1618 => (false, "Právě běží jiná instalace nebo odinstalace. Počkej, až skončí, a zkus to znovu."),
                1602 or 1223 => (false, "Odinstalace byla zrušena."),
                0 => (false, "Odinstalátor skončil, ale aplikace je stále v seznamu. Odinstalace se nejspíš nedokončila."),
                _ => (false, "Odinstalátor skončil s kódem " + code + " a aplikace je stále v seznamu.")
            };
        }
        catch (Exception ex)
        {
            Log.Write("Odinstalace selhala: " + ex.Message);
            return (false, ex.Message);
        }
    }
}

public sealed record UpgradableApp(string Name, string Id, string Version, string Available) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    private System.Windows.Media.ImageSource? _icon;

    /// <summary>Logo aplikace (podle nainstalovaného programu stejného jména).</summary>
    public System.Windows.Media.ImageSource? Icon
    {
        get => _icon;
        set
        {
            _icon = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Icon)));
        }
    }

    public string VersionText => (Version.Length > 0 ? Version : "?") + "  →  " + Available;

    public string Subtitle => Id + "    " + VersionText;
}

public sealed record WingetResult(bool Available, int ExitCode, string Output);

/// <summary>Aktualizace aplikací přes Windows Package Manager (winget), pokud je ve Windows k dispozici.</summary>
public static class Winget
{
    private const string Common = " --accept-source-agreements --disable-interactivity";
    private const string InstallCommon = " --silent --accept-package-agreements --accept-source-agreements --disable-interactivity";

    public static async Task<WingetResult> RunAsync(string arguments, int timeoutMs, Action<int>? onPercent = null)
    {
        return await Task.Run(() =>
        {
            var psi = new ProcessStartInfo
            {
                FileName = "winget.exe",
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            try
            {
                using var process = new Process { StartInfo = psi };
                process.Start();

                var outTask = onPercent == null
                    ? process.StandardOutput.ReadToEndAsync()
                    : Task.Run(() => ReadWithProgress(process.StandardOutput, onPercent));
                var errTask = process.StandardError.ReadToEndAsync();

                if (!process.WaitForExit(timeoutMs))
                {
                    try { process.Kill(true); } catch { }
                    return new WingetResult(true, -1, "Vypršel časový limit.");
                }

                process.WaitForExit();
                return new WingetResult(true, process.ExitCode, outTask.Result + Environment.NewLine + errTask.Result);
            }
            catch (Win32Exception)
            {
                return new WingetResult(false, -2, "");
            }
        });
    }

    private static readonly Regex PercentRegex = new(@"(\d{1,3})\s*%", RegexOptions.Compiled);
    private static readonly Regex SizeRegex = new(@"([\d.,]+)\s*(KB|MB|GB)\s*/\s*([\d.,]+)\s*(KB|MB|GB)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static double ToBytes(string number, string unit)
    {
        if (!double.TryParse(number.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v)) return 0;
        return unit.ToUpperInvariant() switch { "KB" => v * 1024, "MB" => v * 1024 * 1024, _ => v * 1024 * 1024 * 1024 };
    }

    /// <summary>Čte výstup wingetu průběžně a hlásí procenta stahování (ze znaku % nebo z „12 MB / 40 MB“).</summary>
    private static string ReadWithProgress(StreamReader reader, Action<int> onPercent)
    {
        var all = new StringBuilder();
        var line = new StringBuilder();
        var last = -1;

        void Report()
        {
            var text = Clean(line.ToString());
            line.Clear();
            var percent = -1;
            var size = SizeRegex.Match(text);
            if (size.Success)
            {
                var total = ToBytes(size.Groups[3].Value, size.Groups[4].Value);
                if (total > 0) percent = (int)Math.Min(100, ToBytes(size.Groups[1].Value, size.Groups[2].Value) * 100 / total);
            }
            else
            {
                var m = PercentRegex.Match(text);
                if (m.Success && int.TryParse(m.Groups[1].Value, out var v) && v is >= 0 and <= 100) percent = v;
            }
            if (percent < 0 || percent == last) return;
            last = percent;
            try { onPercent(percent); } catch { /* jen informace v okně */ }
        }

        int c;
        while ((c = reader.Read()) >= 0)
        {
            all.Append((char)c);
            if (c is '\r' or '\n') Report();
            else line.Append((char)c);
        }
        Report();
        return all.ToString();
    }

    /// <summary>Vrátí seznam aplikací s dostupnou aktualizací. Při chybě výstupu vrací null a v raw je celý výstup.</summary>
    public static async Task<(List<UpgradableApp>? Apps, WingetResult Raw)> ListUpgradesAsync()
    {
        var raw = await RunAsync("upgrade" + Common, 180000);
        if (!raw.Available) return (null, raw);
        return (Parse(raw.Output), raw);
    }

    public static Task<WingetResult> UpgradeOneAsync(string id, Action<int>? onPercent = null) =>
        RunAsync("upgrade --id \"" + id + "\" --exact" + InstallCommon, 1800000, onPercent);

    public static Task<WingetResult> UpgradeAllAsync(Action<int>? onPercent = null) =>
        RunAsync("upgrade --all" + InstallCommon, 3600000, onPercent);

    /// <summary>Odstraní řídicí znaky a animaci průběhu, které winget vypisuje před tabulku.</summary>
    private static string Clean(string line)
    {
        line = Regex.Replace(line, "\u001b\\[[0-9;?]*[A-Za-z]", "");
        // Točící se kolečko: znak následovaný Backspace.
        line = Regex.Replace(line, "[^\\u0008]\\u0008", "");
        line = line.Replace("\u0008", "");
        return line.TrimEnd();
    }

    /// <summary>Tabulku z winget upgrade čteme podle pozic sloupců v hlavičce (funguje i v češtině).</summary>
    internal static List<UpgradableApp>? Parse(string output)
    {
        var lines = output.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Select(Clean).ToArray();

        var dashIndex = -1;
        for (var i = 1; i < lines.Length; i++)
        {
            if (Regex.IsMatch(lines[i].Trim(), "^-{10,}$"))
            {
                dashIndex = i;
                break;
            }
        }

        if (dashIndex < 1) return new List<UpgradableApp>(); // žádná tabulka = žádné aktualizace

        var header = lines[dashIndex - 1];
        // Názvy sloupců jsou jednoslovné (Name, Id, Version, Available, Source). U sloupce Version bývá mezera jen jedna,
        // proto se hlavička dělí po slovech. Víceslovné lokalizované názvy se hledají podle dvou a více mezer.
        var words = Regex.Matches(header, @"\S+").Select(m => m.Index).ToList();
        var columns = words.Count is 4 or 5
            ? words
            : Regex.Matches(header, @"\S+(?: \S+)*").Select(m => m.Index).ToList();
        if (columns.Count < 4) return null;

        string Cell(string line, int column)
        {
            var start = columns[column];
            if (start >= line.Length) return "";
            var end = column + 1 < columns.Count ? Math.Min(columns[column + 1], line.Length) : line.Length;
            return line.Substring(start, end - start).Trim();
        }

        var apps = new List<UpgradableApp>();
        for (var i = dashIndex + 1; i < lines.Length; i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line)) break;

            var id = Cell(line, 1);
            var available = Cell(line, 3);
            if (id.Length == 0 || available.Length == 0) break; // zápatí typu „3 aktualizací k dispozici“

            apps.Add(new UpgradableApp(Cell(line, 0), id, Cell(line, 2), available));
        }

        return apps;
    }
}

public sealed record BrowserCleanResult(bool Done, long Bytes, int Files, List<string> RunningBrowsers, List<string> Cleaned);

/// <summary>Čištění prohlížečů: smaže mezipaměť a cookies (po vyčištění je potřeba se na webech znovu přihlásit).</summary>
public static class BrowserCleaner
{
    private static readonly (string Name, string Process)[] Known =
    {
        ("Chrome", "chrome"), ("Edge", "msedge"), ("Brave", "brave"), ("Opera", "opera"),
        ("Vivaldi", "vivaldi"), ("Firefox", "firefox")
    };

    public static List<string> RunningBrowsers()
    {
        var running = new List<string>();
        foreach (var (name, process) in Known)
        {
            try
            {
                var found = Process.GetProcessesByName(process);
                if (found.Length > 0) running.Add(name);
                foreach (var p in found) p.Dispose();
            }
            catch
            {
                // Bez přístupu k procesům nic nehlásíme.
            }
        }
        return running;
    }

    private static readonly string[] ChromiumCacheFolders =
    {
        "Cache", "Code Cache", "GPUCache", "DawnCache", @"Service Worker\CacheStorage", @"Service Worker\ScriptCache"
    };

    private static readonly string[] ChromiumCookieFiles =
    {
        @"Network\Cookies", @"Network\Cookies-journal", "Cookies", "Cookies-journal"
    };

    private static void CleanChromiumProfile(string profile, ref long bytes, ref int files)
    {
        foreach (var folder in ChromiumCacheFolders)
            Maintenance.DeleteContents(Path.Combine(profile, folder), ref bytes, ref files);

        foreach (var file in ChromiumCookieFiles)
            Maintenance.DeleteFile(Path.Combine(profile, file), ref bytes, ref files);
    }

    public static BrowserCleanResult Clean()
    {
        var running = RunningBrowsers();
        if (running.Count > 0)
            return new BrowserCleanResult(false, 0, 0, running, new List<string>());

        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        long bytes = 0;
        var files = 0;
        var cleaned = new List<string>();

        // Chromium prohlížeče s profily Default a Profile N.
        var chromium = new (string Name, string Root)[]
        {
            ("Chrome", Path.Combine(local, "Google", "Chrome", "User Data")),
            ("Edge", Path.Combine(local, "Microsoft", "Edge", "User Data")),
            ("Brave", Path.Combine(local, "BraveSoftware", "Brave-Browser", "User Data")),
            ("Vivaldi", Path.Combine(local, "Vivaldi", "User Data"))
        };

        foreach (var (name, root) in chromium)
        {
            if (!Directory.Exists(root)) continue;

            try
            {
                var profiles = Directory.EnumerateDirectories(root)
                    .Where(d =>
                    {
                        var n = Path.GetFileName(d);
                        return n.Equals("Default", StringComparison.OrdinalIgnoreCase) ||
                               n.StartsWith("Profile ", StringComparison.OrdinalIgnoreCase);
                    })
                    .ToList();

                foreach (var profile in profiles)
                    CleanChromiumProfile(profile, ref bytes, ref files);

                if (profiles.Count > 0) cleaned.Add(name);
            }
            catch (Exception ex)
            {
                Log.Write("Čištění prohlížeče " + name + " selhalo: " + ex.Message);
            }
        }

        // Opera ukládá profil přímo do složky prohlížeče.
        foreach (var (name, root) in new[]
                 {
                     ("Opera", Path.Combine(roaming, "Opera Software", "Opera Stable")),
                     ("Opera GX", Path.Combine(roaming, "Opera Software", "Opera GX Stable"))
                 })
        {
            if (!Directory.Exists(root)) continue;
            CleanChromiumProfile(root, ref bytes, ref files);
            cleaned.Add(name);
        }

        // Firefox: mezipaměť je v Local, cookies v Roaming profilu.
        try
        {
            var firefoxCache = Path.Combine(local, "Mozilla", "Firefox", "Profiles");
            if (Directory.Exists(firefoxCache))
            {
                foreach (var profile in Directory.EnumerateDirectories(firefoxCache))
                    Maintenance.DeleteContents(Path.Combine(profile, "cache2"), ref bytes, ref files);
            }

            var firefoxRoaming = Path.Combine(roaming, "Mozilla", "Firefox", "Profiles");
            var any = false;
            if (Directory.Exists(firefoxRoaming))
            {
                foreach (var profile in Directory.EnumerateDirectories(firefoxRoaming))
                {
                    foreach (var file in new[] { "cookies.sqlite", "cookies.sqlite-wal", "cookies.sqlite-shm" })
                        Maintenance.DeleteFile(Path.Combine(profile, file), ref bytes, ref files);
                    any = true;
                }
            }
            if (any) cleaned.Add("Firefox");
        }
        catch (Exception ex)
        {
            Log.Write("Čištění Firefoxu selhalo: " + ex.Message);
        }

        Log.Write("Vyčištěny prohlížeče (" + string.Join(", ", cleaned) + "): " + files + " souborů, " + bytes / 1024 / 1024 + " MB");
        return new BrowserCleanResult(true, bytes, files, running, cleaned);
    }
}


/// <summary>
/// Zjišťuje, kdy se programy naposledy spustily. Zdrojem je záznam UserAssist, který Windows vede pro programy
/// spuštěné uživatelem. Co v záznamu není (třeba hry spuštěné přes Steam), se nepovažuje za nepoužívané.
/// </summary>
internal static class AppUsage
{
    private static readonly (string Guid, string Folder)[] KnownFolders =
    {
        ("{6D809377-6AF0-444B-8957-A3773F02200E}", "%ProgramFiles%"),
        ("{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}", "%ProgramFiles(x86)%"),
        ("{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}", "%SystemRoot%\\System32"),
        ("{F38BF404-1D43-42F2-9305-67DE0B28FC23}", "%SystemRoot%"),
        ("{905E63B6-C1BF-494E-B29C-65B732D3D21A}", "%ProgramFiles%"),
        ("{F1B32785-6FBA-4FCF-9D55-7B8E7F157091}", "%LocalAppData%"),
        ("{3EB685DB-65F9-4CF6-A03A-E3EF65729F3D}", "%AppData%")
    };

    private static string Rot13(string text) => new(text.Select(c =>
        c is >= 'a' and <= 'z' ? (char)('a' + (c - 'a' + 13) % 26) :
        c is >= 'A' and <= 'Z' ? (char)('A' + (c - 'A' + 13) % 26) : c).ToArray());

    private static Dictionary<string, DateTime> LastRuns()
    {
        var result = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        using var root = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\UserAssist", false);
        if (root == null) return result;

        foreach (var guid in root.GetSubKeyNames())
        {
            using var count = root.OpenSubKey(guid + "\\Count", false);
            if (count == null) continue;
            foreach (var encoded in count.GetValueNames())
            {
                try
                {
                    if (count.GetValue(encoded) is not byte[] { Length: >= 68 } data) continue;
                    var ticks = BitConverter.ToInt64(data, 60);
                    if (ticks <= 0) continue;

                    var path = Rot13(encoded);
                    foreach (var (g, folder) in KnownFolders)
                        if (path.StartsWith(g, StringComparison.OrdinalIgnoreCase))
                            path = Environment.ExpandEnvironmentVariables(folder) + path[g.Length..];

                    var when = DateTime.FromFileTimeUtc(ticks).ToLocalTime();
                    if (!result.TryGetValue(path, out var old) || when > old) result[path] = when;
                }
                catch { /* neplatný záznam se přeskočí */ }
            }
        }
        return result;
    }

    public static void Apply(List<InstalledApp> apps)
    {
        var runs = LastRuns();
        if (runs.Count == 0) return;

        foreach (var app in apps)
        {
            var location = app.InstallLocation.TrimEnd('\\');
            // Příliš obecná složka (celý Program Files, disk) by přiřadila cizí programy.
            if (location.Length < 8 || location.Count(c => c == '\\') < 2) continue;

            DateTime? latest = null;
            foreach (var (path, when) in runs)
                if (path.StartsWith(location + "\\", StringComparison.OrdinalIgnoreCase) && (latest == null || when > latest))
                    latest = when;

            if (latest != null)
                app.UnusedDays = Math.Max(0, (int)(DateTime.Now - latest.Value).TotalDays);
        }
    }
}
