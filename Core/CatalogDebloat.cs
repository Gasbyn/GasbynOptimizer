using System.Text;

namespace GasbynOptimizer.Core;

/// <summary>Odstranění balastu v prohlížečích a herních aplikacích (a Microsoft Edge).</summary>
internal static class CatalogDebloat
{
    internal const string CatDebloat = "Debloat";

    internal static string EdgeExe =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe");

    /// <summary>Edge je odinstalovaný, když neexistuje msedge.exe.</summary>
    internal static OpState EdgeUninstalledState() => File.Exists(EdgeExe) ? OpState.Off : OpState.On;

    private const string UninstallScript = @"
$ErrorActionPreference = 'Stop'
$base = Join-Path ${env:ProgramFiles(x86)} 'Microsoft\Edge\Application'
$exe = Join-Path $base 'msedge.exe'

# Instalátor najdeme přes záznam o odinstalaci (správná verze), jinak podle nejvyšší složky s verzí.
$setup = $null
$us = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Microsoft Edge' -ErrorAction SilentlyContinue).UninstallString
if ($us) { $cand = ($us -split ' --')[0].Trim([char]34); if (Test-Path $cand) { $setup = $cand } }
if (-not $setup) {
    $c = Get-ChildItem (Join-Path $base '*\Installer\setup.exe') -ErrorAction SilentlyContinue |
        Sort-Object { try { [version]$_.Directory.Parent.Name } catch { [version]'0.0' } } -Descending | Select-Object -First 1
    if ($c) { $setup = $c.FullName }
}
if (-not (Test-Path $exe)) { exit 0 }
if (-not $setup) { throw 'Instalátor Edge nebyl nalezen.' }

New-Item -Path 'HKLM:\SOFTWARE\Microsoft\EdgeUpdate' -Force | Out-Null
Set-ItemProperty -Path 'HKLM:\SOFTWARE\Microsoft\EdgeUpdate' -Name 'DoNotUpdateToEdgeWithChromium' -Value 1 -Type DWord

# Mimo EU Windows odinstalaci blokuje (kód 93 nebo 532). Pokus 1: oficiální přepínač AllowUninstall a atrapa starého Edge.
New-Item -Path 'HKLM:\SOFTWARE\Microsoft\EdgeUpdateDev' -Force | Out-Null
Set-ItemProperty -Path 'HKLM:\SOFTWARE\Microsoft\EdgeUpdateDev' -Name 'AllowUninstall' -Value '' -Type String
$dummyDir = Join-Path $env:SystemRoot 'SystemApps\Microsoft.MicrosoftEdge_8wekyb3d8bbwe'
$dummy = Join-Path $dummyDir 'MicrosoftEdge.exe'
$createdDir = $false
$createdFile = $false
if (-not (Test-Path $dummyDir)) { New-Item -ItemType Directory -Path $dummyDir -Force | Out-Null; $createdDir = $true }
if (-not (Test-Path $dummy)) { New-Item -ItemType File -Path $dummy -Force | Out-Null; $createdFile = $true }

function Stop-Edge { Get-Process msedge, msedgewebview2, MicrosoftEdgeUpdate -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 800 }
$code = -1
$geoKey = 'HKCU:\Control Panel\International\Geo'
$oldNation = $null; $oldName = $null
try {
    Stop-Edge
    $code = (Start-Process -FilePath $setup -ArgumentList '--uninstall --system-level --verbose-logging --force-uninstall' -Wait -PassThru).ExitCode

    # Pokus 2: instalátor se na dobu odinstalace tváří, že je region v EU (Irsko). Region se potom vrátí.
    if (Test-Path $exe) {
        $g = Get-ItemProperty $geoKey -ErrorAction SilentlyContinue
        $oldNation = $g.Nation; $oldName = $g.Name
        Set-ItemProperty $geoKey -Name Nation -Value '68'
        Set-ItemProperty $geoKey -Name Name -Value 'IE'
        Stop-Edge
        $code = (Start-Process -FilePath $setup -ArgumentList '--uninstall --system-level --verbose-logging --force-uninstall' -Wait -PassThru).ExitCode
    }
}
finally {
    if ($oldNation) { Set-ItemProperty $geoKey -Name Nation -Value $oldNation -ErrorAction SilentlyContinue }
    if ($oldName) { Set-ItemProperty $geoKey -Name Name -Value $oldName -ErrorAction SilentlyContinue }
    if ($createdFile) { Remove-Item $dummy -Force -ErrorAction SilentlyContinue }
    if ($createdDir) { Remove-Item $dummyDir -Force -Recurse -ErrorAction SilentlyContinue }
}

# Pokus 3: ruční odstranění souborů Edge (WebView2 a aktualizační služba zůstávají).
if (Test-Path $exe) {
    Stop-Edge
    & takeown.exe /f $base /r /d y 2>&1 | Out-Null
    & icacls.exe $base /grant 'Administrators:F' /t /c /q 2>&1 | Out-Null
    Remove-Item $base -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Microsoft Edge' -Recurse -Force -ErrorAction SilentlyContinue
    foreach ($lnk in @((Join-Path $env:PUBLIC 'Desktop\Microsoft Edge.lnk'), (Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\Microsoft Edge.lnk'))) {
        Remove-Item $lnk -Force -ErrorAction SilentlyContinue
    }
}

if (-not (Test-Path $exe)) { exit 0 }
throw ('Odinstalace Edge selhala (kód ' + $code + '). Soubory Edge se nepodařilo odstranit, zkus je zavřít a spustit znovu.')
";

    internal static string EdgeUninstallScript => UninstallScript;

    private static IEnumerable<TweakOp> BrowserOps()
    {
        var chromium = new[]
        {
            @"SOFTWARE\Policies\Google\Chrome", @"SOFTWARE\Policies\Chromium", @"SOFTWARE\Policies\Microsoft\Edge",
            @"SOFTWARE\Policies\BraveSoftware\Brave", @"SOFTWARE\Policies\Vivaldi"
        };
        foreach (var root in chromium)
        {
            foreach (var name in new[] { "MetricsReportingEnabled", "BackgroundModeEnabled", "UserFeedbackAllowed", "UrlKeyedAnonymizedDataCollectionEnabled", "PromotionalTabsEnabled" })
                yield return Catalog.Hklm(root, name, 0, null);
        }

        // Chrome a Edge navíc
        foreach (var root in new[] { chromium[0], chromium[2] })
            yield return Catalog.Hklm(root, "StartupBoostEnabled", 0, null);
        yield return Catalog.Hklm(chromium[0], "ShoppingListEnabled", 0, null);
        foreach (var name in new[] { "EdgeShoppingAssistantEnabled", "HubsSidebarEnabled", "ShowMicrosoftRewards", "PersonalizationReportingEnabled", "DiagnosticData", "ShowRecommendationsEnabled" })
            yield return Catalog.Hklm(chromium[2], name, 0, null);

        // Brave
        foreach (var name in new[] { "BraveRewardsDisabled", "BraveWalletDisabled", "BraveVPNDisabled" })
            yield return Catalog.Hklm(chromium[3], name, 1, null);
        yield return Catalog.Hklm(chromium[3], "BraveAIChatEnabled", 0, null);

        // Firefox
        foreach (var name in new[] { "DisableTelemetry", "DisableFirefoxStudies", "DisablePocket", "DisableFeedbackCommands" })
            yield return Catalog.Hklm(@"SOFTWARE\Policies\Mozilla\Firefox", name, 1, null);
    }

    /// <summary>Původní optimalizace pro jednotlivé prohlížeče. Používají se jen k vrácení při přechodu na společnou optimalizaci.</summary>
    internal static IReadOnlyList<Tweak> LegacyBrowserTweaks()
    {
        return new List<Tweak>
        {
            new()
            {
                Id = "debloat-chrome", Category = CatalogDebloat.CatDebloat, InstalledCheck = () => AppPresence.ByExe("chrome.exe", @"%ProgramFiles%\Google\Chrome\Application\chrome.exe", @"%ProgramFiles(x86)%\Google\Chrome\Application\chrome.exe", @"%LocalAppData%\Google\Chrome\Application\chrome.exe"),
                Name = "Chrome: odstranit balast a hlášení",
                Description = "Vypne hlášení statistik, běh na pozadí, rychlé spuštění, reklamní karty, nákupního asistenta a zpětnou vazbu přes zásady Chrome.",
                Note = "Chrome v nastavení ukáže „Spravováno vaší organizací“. Vypnutí to vrátí.",
                Ops = new TweakOp[]
                {
                    Catalog.Hklm(@"SOFTWARE\Policies\Google\Chrome", "MetricsReportingEnabled", 0, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\Google\Chrome", "BackgroundModeEnabled", 0, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\Google\Chrome", "StartupBoostEnabled", 0, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\Google\Chrome", "PromotionalTabsEnabled", 0, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\Google\Chrome", "ShoppingListEnabled", 0, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\Google\Chrome", "UserFeedbackAllowed", 0, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\Google\Chrome", "UrlKeyedAnonymizedDataCollectionEnabled", 0, null)
                }
            },
            new()
            {
                Id = "debloat-brave", Category = CatalogDebloat.CatDebloat, InstalledCheck = () => AppPresence.ByExe("brave.exe", @"%ProgramFiles%\BraveSoftware\Brave-Browser\Application\brave.exe", @"%ProgramFiles(x86)%\BraveSoftware\Brave-Browser\Application\brave.exe", @"%LocalAppData%\BraveSoftware\Brave-Browser\Application\brave.exe"),
                Name = "Brave: odstranit balast",
                Description = "Vypne Brave Rewards, peněženku, VPN, AI chat, hlášení statistik a běh na pozadí přes zásady Brave.",
                Note = "Brave v nastavení ukáže „Spravováno vaší organizací“. Vypnutí to vrátí.",
                Ops = new TweakOp[]
                {
                    Catalog.Hklm(@"SOFTWARE\Policies\BraveSoftware\Brave", "BraveRewardsDisabled", 1, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\BraveSoftware\Brave", "BraveWalletDisabled", 1, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\BraveSoftware\Brave", "BraveVPNDisabled", 1, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\BraveSoftware\Brave", "BraveAIChatEnabled", 0, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\BraveSoftware\Brave", "MetricsReportingEnabled", 0, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\BraveSoftware\Brave", "BackgroundModeEnabled", 0, null)
                }
            },
            new()
            {
                Id = "debloat-edge", Category = CatalogDebloat.CatDebloat, InstalledCheck = () => File.Exists(CatalogDebloat.EdgeExe),
                Name = "Edge: odstranit balast a hlášení",
                Description = "Vypne rychlé spuštění, nákupního asistenta, postranní panel, Microsoft Rewards, personalizaci a odesílání diagnostiky v Edge.",
                Note = "Edge v nastavení ukáže „Spravováno vaší organizací“. Vypnutí to vrátí.",
                Ops = new TweakOp[]
                {
                    Catalog.Hklm(@"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 0, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\Microsoft\Edge", "EdgeShoppingAssistantEnabled", 0, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\Microsoft\Edge", "HubsSidebarEnabled", 0, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\Microsoft\Edge", "ShowMicrosoftRewards", 0, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\Microsoft\Edge", "PersonalizationReportingEnabled", 0, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\Microsoft\Edge", "DiagnosticData", 0, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\Microsoft\Edge", "ShowRecommendationsEnabled", 0, null)
                }
            },
        };
    }

    public static IReadOnlyList<Tweak> Create()
    {
        return new List<Tweak>
        {
            new()
            {
                Id = "debloat-browsers", Category = CatalogDebloat.CatDebloat,
                Name = "Prohlížeče: odstranit balast a hlášení",
                Description = "Vypne hlášení statistik, reklamy, nákupní asistenty a běh na pozadí v Chrome, Chromium, Edge, Brave, Vivaldi a Firefoxu.",
                Note = "Prohlížeče v nastavení ukážou „Spravováno vaší organizací“. Vypnutí to vrátí.",
                Ops = BrowserOps().ToArray()
            },
            new()
            {
                Id = "debloat-edge-off", Category = CatalogDebloat.CatDebloat, AutoReapply = true, InstalledCheck = () => File.Exists(CatalogDebloat.EdgeExe),
                Name = "Edge: vypnout úplně (aktualizace a služby)",
                Description = "Vypne běh Edge na pozadí a zakáže jeho aktualizace a služby (Edge Update, Elevation Service). Prohlížeč zůstane nainstalovaný, ale nic nedělá na pozadí.",
                Note = "Experimentální: Edge se přestane aktualizovat, což může být riziko, pokud ho používáš. Vypnutí vše vrátí.",
                Ops = new TweakOp[]
                {
                    Catalog.Hklm(@"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled", 0, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\Microsoft\EdgeUpdate", "Update{56EB18F8-B008-4CBD-B6D2-8C97FE7E9062}", 0, null),
                    Catalog.Service("edgeupdate", "delayed-auto"),
                    Catalog.Service("edgeupdatem", "demand"),
                    Catalog.Service("MicrosoftEdgeElevationService", "demand"),
                    new TaskPatternOp("", "MicrosoftEdgeUpdateTaskMachine")
                }
            },
            new()
            {
                Id = "debloat-edge-uninstall", Category = CatalogDebloat.CatDebloat, IsNew = true, Experimental = true, ApplyOnly = true, Recommended = true, DoneText = "Odinstalováno", TodoText = "Nainstalováno",
                Name = "Edge: odinstalovat úplně",
                Description = "Odinstaluje Microsoft Edge z počítače a zablokuje jeho automatickou přeinstalaci. WebView2 zůstává, aby fungovaly aplikace, které ho potřebují.",
                Note = "Experimentální a nevratné: zpět se Edge dostane jen novou instalací z webu Microsoftu. Zajisti si jiný prohlížeč.",
                Confirm = "Odinstalovat Microsoft Edge?\n\nTuto akci nejde vrátit zpět tlačítkem. Edge půjde nainstalovat jen znovu z webu Microsoftu. Ujisti se, že máš jiný prohlížeč (Chrome, Brave, Firefox).",
                Ops = new TweakOp[]
                {
                    new CommandOp("edge-uninstall", CatalogDebloat.EdgeUninstalledState, Shell.PowerShellExe, Shell.PowerShellScript(CatalogDebloat.EdgeUninstallScript), Shell.System32("cmd.exe"), "/c exit 0")
                }
            },
            new()
            {
                Id = "debloat-spotify", Category = CatalogDebloat.CatDebloat,
                Name = "Spotify: nespouštět se systémem",
                Description = "Spotify se přestane spouštět samo po startu Windows. Aplikace zůstane nainstalovaná.",
                Note = "Dostupné, jen když Spotify má položku automatického spuštění.",
                Ops = new TweakOp[]
                {
                    new StartupEntryOp("Spotify")
                }
            },
            new()
            {
                Id = "debloat-discord", Category = CatalogDebloat.CatDebloat,
                Name = "Discord: nespouštět se systémem",
                Description = "Discord se přestane spouštět sám po startu Windows. Aplikace zůstane nainstalovaná.",
                Note = "Dostupné, jen když Discord má položku automatického spuštění.",
                Ops = new TweakOp[]
                {
                    new StartupEntryOp("Discord")
                }
            },
            new()
            {
                Id = "debloat-steam", Category = CatalogDebloat.CatDebloat,
                Name = "Steam: nespouštět se systémem",
                Description = "Steam se přestane spouštět sám po startu Windows. Hry a knihovna zůstanou beze změny.",
                Note = "Dostupné, jen když Steam má položku automatického spuštění.",
                Ops = new TweakOp[]
                {
                    new StartupEntryOp("Steam")
                }
            },
            new()
            {
                Id = "debloat-epic", Category = CatalogDebloat.CatDebloat,
                Name = "Epic Games Launcher: nespouštět se systémem",
                Description = "Epic Games Launcher se přestane spouštět sám po startu Windows. Hry zůstanou beze změny.",
                Note = "Dostupné, jen když Epic Games Launcher má položku automatického spuštění.",
                Ops = new TweakOp[]
                {
                    new StartupEntryOp("EpicGamesLauncher")
                }
            }
        };
    }
}
