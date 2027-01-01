using System.Diagnostics;

namespace GasbynOptimizer.Core;

/// <summary>Jedno resetovací tlačítko na stránce Vrácení změn.</summary>
public sealed record ResetAction(string Group, string Title, string Description, string Confirm, Func<(bool Ok, string Message)> Run, bool Restart = false);

public static class Resets
{
    private static string Local => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    private static string Roaming => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

    private static (bool, string) Script(string script, string done, int timeoutMs = 120000)
    {
        var result = Shell.RunPowerShell(script, timeoutMs);
        Log.Write("Reset skript, kód " + result.ExitCode + ": " + result.Output);
        return result.ExitCode == 0
            ? (true, done)
            : (false, "Nepodařilo se: " + (result.Output.Length > 0 ? result.Output : "kód " + result.ExitCode));
    }

    private static (bool, string) Tools(string done, params (string Exe, string Args)[] commands) => Tools(done, 120000, commands);

    private static (bool, string) Tools(string done, int timeoutMs, params (string Exe, string Args)[] commands)
    {
        var failed = new List<string>();
        foreach (var (exe, args) in commands)
        {
            var result = Shell.Run(Shell.System32(exe), args, timeoutMs);
            Log.Write("Reset: " + exe + " " + args + " -> " + result.ExitCode);
            // „netsh int ip reset“ vrací 1 i po úspěšném resetu (jeden chráněný klíč Windows nepustí).
            if (result.ExitCode != 0 && !(args == "int ip reset" && result.ExitCode == 1)) failed.Add(exe + " " + args + " (kód " + result.ExitCode + ")");
        }
        return failed.Count == 0 ? (true, done) : (false, "Část se nepodařila: " + string.Join(", ", failed));
    }

    private static void Close(params string[] processes)
    {
        foreach (var name in processes)
            foreach (var process in Process.GetProcessesByName(name))
            {
                try { process.Kill(); process.WaitForExit(5000); }
                catch (Exception ex) { Log.Write("Nelze ukončit " + name + ": " + ex.Message); }
                finally { process.Dispose(); }
            }
    }

    private static (bool, string) ClearFolders(string app, string[] processes, params string[] folders)
    {
        var existing = folders.Where(Directory.Exists).ToList();
        if (existing.Count == 0) return (false, app + ": na tomto počítači není co resetovat.");
        Close(processes);
        long bytes = 0;
        var files = 0;
        foreach (var folder in existing) Maintenance.DeleteContents(folder, ref bytes, ref files);
        return (true, app + ": smazáno " + files + " souborů mezipaměti (" + bytes / 1024 / 1024 + " MB).");
    }

    private static (bool, string) ResetStoreApp(string package, string name) => Script(
        "$ErrorActionPreference = 'Stop'\n" +
        "$p = Get-AppxPackage -Name '" + package + "'\n" +
        "if (-not $p) { Write-Output 'Aplikace není nainstalovaná.'; exit 2 }\n" +
        "$p | Reset-AppxPackage\n",
        name + ": aplikace je resetovaná.");

    public static IReadOnlyList<ResetAction> All()
    {
        const string internet = "Internet a síť";
        const string look = "Vzhled a Průzkumník";
        const string windows = "Windows";
        const string winApps = "Aplikace Windows";
        const string apps = "Programy a hry";

        var list = new List<ResetAction>
        {
            new(internet, "Reset internetu", "Obnoví Winsock, TCP/IP, proxy a mezipaměť DNS. Pomáhá, když nejde internet nebo zlobí ping.",
                "Resetovat internet?\n\nRučně nastavená IP adresa se smaže a některé VPN bude potřeba přeinstalovat. Po resetu restartuj PC.",
                () =>
                {
                    using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", true))
                        key?.SetValue("ProxyEnable", 0, Microsoft.Win32.RegistryValueKind.DWord);
                    return Tools("Internet je resetovaný. Restartuj počítač.",
                        ("ipconfig.exe", "/flushdns"), ("netsh.exe", "winsock reset"), ("netsh.exe", "int ip reset"), ("netsh.exe", "winhttp reset proxy"));
                }, true),
            new(internet, "DNS zpět na automatické", "Síťové karty si znovu vezmou DNS od routeru.",
                "Vrátit DNS na automatické?",
                () => Script("$ErrorActionPreference = 'Stop'\nGet-NetAdapter -Physical | Set-DnsClientServerAddress -ResetServerAddresses\nClear-DnsClientCache\n",
                    "DNS je zase automatické.")),
            new(internet, "Reset firewallu", "Vrátí bránu Windows Defender do výchozího stavu.",
                "Resetovat firewall?\n\nSmažou se všechna vlastní pravidla. Hry a programy se mohou znovu zeptat na povolení.",
                () => Tools("Firewall je ve výchozím stavu.", ("netsh.exe", "advfirewall reset"))),
            new(internet, "Reset souboru hosts", "Vrátí prázdný výchozí soubor hosts (blokování a přesměrování webů). Starý se zazálohuje.",
                "Resetovat soubor hosts?\n\nVlastní záznamy přestanou platit, záloha zůstane ve stejné složce.",
                () =>
                {
                    var path = Path.Combine(Environment.SystemDirectory, "drivers", "etc", "hosts");
                    if (File.Exists(path)) File.Copy(path, path + ".gasbyn-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), true);
                    File.WriteAllText(path, "# Výchozí soubor hosts Windows\r\n");
                    return (true, "Soubor hosts je resetovaný, záloha je vedle něj.");
                }),

            new(look, "Reset vzhledu", "Animace, průhlednost, efekty a hlavní panel zpět na výchozí nastavení Windows.",
                "Vrátit vzhled na výchozí?\n\nPřepíše i optimalizace vzhledu, které máš zapnuté. Plocha na chvíli zmizí.",
                () => Script(
                    "$ErrorActionPreference = 'SilentlyContinue'\n" +
                    "$e = 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer'\n" +
                    "Set-ItemProperty \"$e\\VisualEffects\" VisualFXSetting 0 -Type DWord\n" +
                    "Set-ItemProperty 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize' EnableTransparency 1 -Type DWord\n" +
                    "Set-ItemProperty 'HKCU:\\Control Panel\\Desktop' UserPreferencesMask ([byte[]](0x9E,0x3E,0x07,0x80,0x12,0x00,0x00,0x00)) -Type Binary\n" +
                    "Set-ItemProperty 'HKCU:\\Control Panel\\Desktop' DragFullWindows '1'\n" +
                    "Set-ItemProperty 'HKCU:\\Control Panel\\Desktop\\WindowMetrics' MinAnimate '1'\n" +
                    "Set-ItemProperty \"$e\\Advanced\" TaskbarAnimations 1 -Type DWord\n" +
                    "Set-ItemProperty \"$e\\Advanced\" ListviewAlphaSelect 1 -Type DWord\n" +
                    "Set-ItemProperty \"$e\\Advanced\" ListviewShadow 1 -Type DWord\n" +
                    "'TaskbarAl','ShowTaskViewButton','TaskbarMn','TaskbarDa' | ForEach-Object { Remove-ItemProperty \"$e\\Advanced\" $_ }\n" +
                    "Remove-ItemProperty 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Search' SearchboxTaskbarMode\n" +
                    "Stop-Process -Name explorer -Force\nexit 0\n",
                    "Vzhled je na výchozím nastavení. Část se projeví po odhlášení."), true),
            new(look, "Restartovat Průzkumníka", "Pomůže, když se zasekne hlavní panel, Start nebo plocha.",
                "Restartovat Průzkumníka? Otevřená okna složek se zavřou.",
                () => Script("Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue\nexit 0\n", "Průzkumník je restartovaný.")),
            new(look, "Opravit ikony a náhledy", "Smaže mezipaměť ikon a náhledů, Windows je vytvoří znovu.",
                "Obnovit ikony a náhledy? Plocha na chvíli zmizí.",
                () => Script("Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue\n" +
                             "Remove-Item \"$env:LOCALAPPDATA\\Microsoft\\Windows\\Explorer\\iconcache*\",\"$env:LOCALAPPDATA\\Microsoft\\Windows\\Explorer\\thumbcache*\",\"$env:LOCALAPPDATA\\IconCache.db\" -Force -ErrorAction SilentlyContinue\nexit 0\n",
                    "Mezipaměť ikon a náhledů je obnovená.")),

            new(windows, "Reset Windows Update", "Pomáhá, když se aktualizace zasekávají nebo končí chybou.",
                "Resetovat Windows Update?\n\nStažené aktualizace a historie se odloží a Windows si je stáhne znovu.",
                () => Script(
                    "$ErrorActionPreference = 'SilentlyContinue'\n" +
                    "$s = 'wuauserv','bits','cryptsvc','msiserver'\n" +
                    "$s | ForEach-Object { Stop-Service $_ -Force }\n" +
                    "$t = Get-Date -Format yyyyMMddHHmmss\n" +
                    "Rename-Item \"$env:SystemRoot\\SoftwareDistribution\" \"SoftwareDistribution.old-$t\"\n" +
                    "$a = $?\n" +
                    "Rename-Item \"$env:SystemRoot\\System32\\catroot2\" \"catroot2.old-$t\"\n" +
                    "$s | ForEach-Object { Start-Service $_ }\n" +
                    "if (-not $a) { Write-Output 'Složku aktualizací drží jiný proces, zkus to po restartu.'; exit 1 }\nexit 0\n",
                    "Windows Update je resetovaný. Restartuj počítač."), true),
            new(windows, "Opravit systémové soubory", "Spustí DISM a SFC. Může trvat i půl hodiny.",
                "Zkontrolovat a opravit systémové soubory? Může to trvat i půl hodiny.",
                () => Tools("Kontrola a oprava systémových souborů je hotová.", 3600000,
                    ("Dism.exe", "/Online /Cleanup-Image /RestoreHealth"), ("sfc.exe", "/scannow"))),
            new(windows, "Restartovat zvuk", "Když přestane hrát zvuk nebo zlobí mikrofon.",
                "Restartovat zvukové služby?",
                () => Script("$ErrorActionPreference = 'Stop'\nRestart-Service Audiosrv -Force\n", "Zvuk je restartovaný.")),
            new(windows, "Obnovit index hledání", "Když hledání ve Windows nenachází soubory nebo aplikace.",
                "Vytvořit index hledání znovu? Na pozadí to chvíli potrvá.",
                () => Script("$ErrorActionPreference = 'Stop'\nSet-ItemProperty 'HKLM:\\SOFTWARE\\Microsoft\\Windows Search' SetupCompletedSuccessfully 0 -Type DWord\nRestart-Service WSearch -Force\n",
                    "Index hledání se vytváří znovu.")),
            new(windows, "Vyčistit tiskovou frontu", "Smaže zaseknuté tiskové úlohy.",
                "Smazat všechny čekající tiskové úlohy?",
                () => Script("$ErrorActionPreference = 'Stop'\nStop-Service Spooler -Force\nRemove-Item \"$env:SystemRoot\\System32\\spool\\PRINTERS\\*\" -Force -ErrorAction SilentlyContinue\nStart-Service Spooler\n",
                    "Tisková fronta je prázdná.")),
            new(windows, "Synchronizovat čas", "Opraví špatný čas, kvůli kterému nejdou weby a hry.",
                "Synchronizovat čas z internetu?",
                () => Script("Start-Service w32time -ErrorAction SilentlyContinue\nw32tm /resync /force | Out-Null\nexit $LASTEXITCODE\n", "Čas je synchronizovaný.")),
            new(windows, "Výchozí plány napájení", "Vrátí plány napájení Windows do továrního stavu.",
                "Obnovit výchozí plány napájení?\n\nVlastní plány (i Gasbyn) se smažou. Gasbyn plán můžeš potom použít znovu.",
                () => Tools("Plány napájení jsou výchozí.", ("powercfg.exe", "-restoredefaultschemes"))),

            new(winApps, "Opravit všechny aplikace Windows", "Znovu zaregistruje aplikace z Windows (Start, Nastavení, Store a další). Data zůstanou.",
                "Opravit registraci aplikací Windows? Může to trvat několik minut.",
                () => Script("Get-AppxPackage | Where-Object InstallLocation | ForEach-Object { Add-AppxPackage -DisableDevelopmentMode -Register \"$($_.InstallLocation)\\AppXManifest.xml\" -ErrorAction SilentlyContinue }\nexit 0\n",
                    "Aplikace Windows jsou opravené.", 600000)),
            new(winApps, "Vyčistit cache Microsoft Store", "Když se Store neotevře nebo nestahuje.",
                "Vyčistit mezipaměť Microsoft Store? Store se potom sám otevře.",
                () => Tools("Mezipaměť Store je vyčištěná.", ("wsreset.exe", "")))
        };

        foreach (var (package, name) in new[]
                 {
                     ("Microsoft.WindowsStore", "Microsoft Store"), ("Microsoft.Windows.Photos", "Fotky"), ("Microsoft.WindowsCalculator", "Kalkulačka"),
                     ("Microsoft.ScreenSketch", "Výstřižky"), ("Microsoft.WindowsNotepad", "Poznámkový blok"), ("Microsoft.Paint", "Malování"),
                     ("Microsoft.WindowsCamera", "Kamera"), ("Microsoft.WindowsTerminal", "Terminál"), ("Microsoft.GamingApp", "Xbox")
                 })
        {
            list.Add(new ResetAction(winApps, "Resetovat: " + name, "Uvede aplikaci do stavu jako po instalaci.",
                "Resetovat aplikaci " + name + "?\n\nSmaže se její nastavení a data v aplikaci.",
                () => ResetStoreApp(package, name)));
        }

        list.AddRange(new ResetAction[]
        {
            new(apps, "Discord: vyčistit cache", "Když se Discord seká nebo nenačítá. Přihlášení zůstane.",
                "Discord se zavře a smaže se jeho mezipaměť. Pokračovat?",
                () => ClearFolders("Discord", new[] { "Discord" }, Path.Combine(Roaming, "discord", "Cache"),
                    Path.Combine(Roaming, "discord", "Code Cache"), Path.Combine(Roaming, "discord", "GPUCache"))),
            new(apps, "Steam: vyčistit cache", "Když se nenačítá obchod nebo knihovna.",
                "Steam se zavře a smaže se jeho webová mezipaměť. Pokračovat?",
                () => ClearFolders("Steam", new[] { "steam", "steamwebhelper" }, Path.Combine(Local, "Steam", "htmlcache"))),
            new(apps, "Epic Games: vyčistit cache", "Když launcher ukazuje prázdnou stránku. Možná bude potřeba se znovu přihlásit.",
                "Epic Games Launcher se zavře a smaže se jeho webová mezipaměť. Pokračovat?",
                () =>
                {
                    var saved = Path.Combine(Local, "EpicGamesLauncher", "Saved");
                    var caches = Directory.Exists(saved) ? Directory.GetDirectories(saved, "webcache*") : Array.Empty<string>();
                    return ClearFolders("Epic Games", new[] { "EpicGamesLauncher" }, caches);
                }),
            new(apps, "Fortnite: výchozí nastavení hry", "Odloží soubor s nastavením grafiky a ovládání, hra si vytvoří nový.",
                "Resetovat nastavení Fortnite?\n\nFortnite musí být zavřený. Staré nastavení se zazálohuje vedle.",
                () =>
                {
                    if (Process.GetProcessesByName("FortniteClient-Win64-Shipping").Length > 0) return (false, "Nejdřív zavři Fortnite.");
                    var file = Path.Combine(Local, "FortniteGame", "Saved", "Config", "WindowsClient", "GameUserSettings.ini");
                    if (!File.Exists(file)) return (false, "Nastavení Fortnite na tomto počítači není.");
                    File.SetAttributes(file, FileAttributes.Normal);
                    File.Move(file, file + ".gasbyn-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                    return (true, "Nastavení Fortnite je resetované, záloha je ve stejné složce.");
                })
        });
        return list;
    }
}
