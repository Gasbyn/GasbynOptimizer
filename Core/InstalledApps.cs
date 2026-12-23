using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GasbynOptimizer.Core;

/// <summary>
/// Které programy a hry na tomto PC jsou. Hledá v seznamu nainstalovaných programů, v knihovnách Steamu a Epicu,
/// mezi aplikacemi ze Storu, v obvyklých složkách a mezi běžícími procesy. Seznam se načte jednou za spuštění.
/// </summary>
internal static class InstalledApps
{
    private static readonly Lazy<List<(string Name, string Folder)>> Programs = new(ReadPrograms);

    private static readonly Dictionary<string, (string? Pattern, string[] Paths)> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["obs64.exe"] = ("^OBS Studio", new[] { @"%ProgramFiles%\obs-studio\bin\64bit\obs64.exe" }),
        ["obs32.exe"] = ("^OBS Studio", new[] { @"%ProgramFiles(x86)%\obs-studio\bin\32bit\obs32.exe" }),
        ["Streamlabs Desktop.exe"] = ("Streamlabs", new[] { @"%ProgramFiles%\Streamlabs OBS\Streamlabs OBS.exe", @"%ProgramFiles%\Streamlabs Desktop\Streamlabs Desktop.exe" }),
        ["Streamlabs OBS.exe"] = ("Streamlabs", new[] { @"%ProgramFiles%\Streamlabs OBS\Streamlabs OBS.exe" }),
        ["FortniteClient-Win64-Shipping.exe"] = ("^Fortnite", Array.Empty<string>()),
        ["RobloxPlayerBeta.exe"] = ("Roblox", new[] { @"%LocalAppData%\Roblox\Versions" }),
        ["Minecraft.Windows.exe"] = ("^Minecraft", Array.Empty<string>()),
        ["javaw.exe"] = ("Minecraft|^Java ", new[] { @"%AppData%\.minecraft" }),
        ["cs2.exe"] = ("Counter-Strike", Array.Empty<string>()),
        ["VALORANT-Win64-Shipping.exe"] = ("VALORANT", new[] { @"C:\Riot Games\VALORANT" }),
        ["RocketLeague.exe"] = ("Rocket League", Array.Empty<string>()),
        ["FC26.exe"] = ("FC.{0,3}26", Array.Empty<string>()),
        ["FC25.exe"] = ("FC.{0,3}25", Array.Empty<string>()),
        ["FC24.exe"] = ("FC.{0,3}24", Array.Empty<string>()),
        ["GTA5.exe"] = ("Grand Theft Auto V", Array.Empty<string>()),
        ["RDR2.exe"] = ("Red Dead Redemption 2", Array.Empty<string>()),
        ["eldenring.exe"] = ("ELDEN RING", Array.Empty<string>()),
        ["ForzaHorizon5.exe"] = ("Forza Horizon 5", Array.Empty<string>()),
        ["r5apex.exe"] = ("Apex Legends", Array.Empty<string>()),
        ["cod.exe"] = ("Call of Duty", Array.Empty<string>()),
        ["HaloInfinite.exe"] = ("Halo Infinite", Array.Empty<string>()),
        ["Cyberpunk2077.exe"] = ("Cyberpunk 2077", Array.Empty<string>()),
        ["FallGuys_client_game.exe"] = ("Fall Guys", Array.Empty<string>()),
        ["Overwatch.exe"] = ("Overwatch", Array.Empty<string>()),
        ["Brawlhalla.exe"] = ("Brawlhalla", Array.Empty<string>()),
        ["steam.exe"] = ("^Steam$", new[] { @"%ProgramFiles(x86)%\Steam\steam.exe" }),
        ["steamwebhelper.exe"] = ("^Steam$", new[] { @"%ProgramFiles(x86)%\Steam\steam.exe" }),
        ["EpicGamesLauncher.exe"] = ("Epic Games Launcher", new[] { @"%ProgramFiles(x86)%\Epic Games\Launcher" }),
        ["EpicWebHelper.exe"] = ("Epic Games Launcher", new[] { @"%ProgramFiles(x86)%\Epic Games\Launcher" }),
        ["CurseForge.exe"] = ("CurseForge", new[] { @"%LocalAppData%\Programs\CurseForge Windows\CurseForge.exe", @"%ProgramFiles%\CurseForge Windows\CurseForge.exe" }),
        ["Overwolf.exe"] = ("^Overwolf", new[] { @"%ProgramFiles(x86)%\Overwolf\Overwolf.exe" }),
        ["Battle.net.exe"] = ("Battle\\.net", new[] { @"%ProgramFiles(x86)%\Battle.net\Battle.net.exe" }),
        ["GalaxyClient.exe"] = ("GOG GALAXY", new[] { @"%ProgramFiles(x86)%\GOG Galaxy\GalaxyClient.exe" }),
        ["EADesktop.exe"] = ("^EA app", new[] { @"%ProgramFiles%\Electronic Arts\EA Desktop\EA Desktop\EADesktop.exe" }),
        ["UbisoftConnect.exe"] = ("Ubisoft Connect", new[] { @"%ProgramFiles(x86)%\Ubisoft\Ubisoft Game Launcher\UbisoftConnect.exe" })
    };

    /// <summary>Je program nainstalovaný? Neznámý program se bere jako nainstalovaný, ať se nic nevynechá omylem.</summary>
    public static bool Has(string exe)
    {
        if (!Known.TryGetValue(exe, out var app)) return true;
        try
        {
            if (AppPresence.ByExe(exe)) return true;
            foreach (var path in app.Paths)
            {
                var full = Environment.ExpandEnvironmentVariables(path);
                if (File.Exists(full) || Directory.Exists(full)) return true;
            }
            if (app.Pattern != null && Programs.Value.Any(p => Regex.IsMatch(p.Name, app.Pattern, RegexOptions.IgnoreCase))) return true;
            return Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)).Length > 0;
        }
        catch { return true; }
    }

    /// <summary>Cesta k obs64.exe (klasická instalace i verze ze Steamu), nebo null.</summary>
    public static string? ObsExe()
    {
        var folders = new List<string> { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "obs-studio") };
        folders.AddRange(Programs.Value.Where(p => p.Name.StartsWith("OBS Studio", StringComparison.OrdinalIgnoreCase) && p.Folder.Length > 0).Select(p => p.Folder));
        foreach (var folder in folders)
        {
            var exe = Path.Combine(folder, "bin", "64bit", "obs64.exe");
            if (File.Exists(exe)) return exe;
        }
        return null;
    }

    private static List<(string, string)> ReadPrograms()
    {
        var found = new List<(string, string)>();
        const string uninstall = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
        foreach (var (hive, view) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32), (RegistryHive.CurrentUser, RegistryView.Registry64) })
        {
            try
            {
                using var root = RegistryKey.OpenBaseKey(hive, view);
                using var key = root.OpenSubKey(uninstall);
                if (key == null) continue;
                foreach (var child in key.GetSubKeyNames())
                {
                    using var entry = key.OpenSubKey(child);
                    if (entry?.GetValue("DisplayName") is string name)
                        found.Add((name, (entry.GetValue("InstallLocation") as string ?? "").Trim('"')));
                }
            }
            catch { /* bez přístupu se klíč přeskočí */ }
        }

        // Aplikace ze Storu (Minecraft, Roblox).
        try
        {
            using var packages = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages");
            foreach (var package in packages?.GetSubKeyNames() ?? Array.Empty<string>())
            {
                if (package.StartsWith("Microsoft.MinecraftUWP_", StringComparison.OrdinalIgnoreCase)) found.Add(("Minecraft", ""));
                if (package.StartsWith("ROBLOXCORPORATION.ROBLOX_", StringComparison.OrdinalIgnoreCase)) found.Add(("Roblox", ""));
            }
        }
        catch { /* jen doplňkové */ }

        // Hry ze Steamu ve všech knihovnách a hry z Epicu.
        try
        {
            using var steam = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            if (steam?.GetValue("SteamPath") is string steamPath)
            {
                var libraries = new List<string> { steamPath };
                var list = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
                if (File.Exists(list))
                    libraries.AddRange(Regex.Matches(File.ReadAllText(list), "\"path\"\\s+\"([^\"]+)\"").Select(m => m.Groups[1].Value.Replace(@"\\", @"\")));
                foreach (var library in libraries.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    var apps = Path.Combine(library, "steamapps");
                    if (!Directory.Exists(apps)) continue;
                    foreach (var manifest in Directory.GetFiles(apps, "appmanifest_*.acf"))
                    {
                        var text = File.ReadAllText(manifest);
                        var name = Regex.Match(text, "\"name\"\\s+\"([^\"]+)\"").Groups[1].Value;
                        var dir = Regex.Match(text, "\"installdir\"\\s+\"([^\"]+)\"").Groups[1].Value;
                        if (name.Length > 0) found.Add((name, Path.Combine(apps, "common", dir)));
                    }
                }
            }
        }
        catch (Exception ex) { Log.Write("Knihovny Steamu se nenačetly: " + ex.Message); }

        try
        {
            var manifests = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic", "EpicGamesLauncher", "Data", "Manifests");
            if (Directory.Exists(manifests))
                foreach (var item in Directory.GetFiles(manifests, "*.item"))
                {
                    var name = Regex.Match(File.ReadAllText(item), "\"DisplayName\"\\s*:\\s*\"([^\"]+)\"").Groups[1].Value;
                    if (name.Length > 0) found.Add((name, ""));
                }
        }
        catch (Exception ex) { Log.Write("Seznam her z Epicu se nenačetl: " + ex.Message); }

        return found;
    }
}

/// <summary>
/// Krok optimalizace, který platí jen, když na PC je to, čeho se týká (program, druh disku). Jinak se přeskočí a do stavu
/// se nepočítá. Když se program nainstaluje později, optimalizace se ukáže jako částečná.
/// </summary>
public sealed class OnlyIfOp : TweakOp
{
    private readonly Func<bool> _present;
    private readonly TweakOp _inner;

    public OnlyIfOp(Func<bool> present, TweakOp inner)
    {
        _present = present;
        _inner = inner;
    }

    public override string Key => _inner.Key;
    public override OpState Detect() => _present() ? _inner.Detect() : OpState.Missing;
    public override string Preview(bool enable) => _present() ? _inner.Preview(enable) : "";

    public override void Apply(TweakBackup backup)
    {
        if (_present()) _inner.Apply(backup);
    }

    public override void Revert(TweakBackup backup) => _inner.Revert(backup);
}
