namespace GasbynOptimizer.Core;

/// <summary>
/// Optimalizace pro herní launchery a další aplikace. Všechny se v běžném režimu ukážou jen tehdy,
/// když aplikaci program na tomto počítači najde (jinak jsou nedostupné a zobrazí se až v pokročilém režimu).
/// </summary>
internal static class CatalogLaunchers
{
    private const string Ifeo = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options";

    private static Tweak Startup(string id, string app, string note, params string[] names) => new()
    {
        Id = id, Category = CatalogDebloat.CatDebloat,
        Name = app + ": nespouštět se systémem",
        Description = app + " se přestane spouštět sám po startu Windows. Aplikace zůstane nainstalovaná a půjde spustit ručně.",
        Note = note,
        Ops = names.Select(n => (TweakOp)new StartupEntryOp(n)).ToArray()
    };

    public static IReadOnlyList<Tweak> Create()
    {
        const string when = "Dostupné, jen když aplikace má položku automatického spuštění.";
        return new List<Tweak>
        {
            Startup("debloat-curseforge", "CurseForge", when, "CurseForge"),
            Startup("debloat-overwolf", "Overwolf", when, "Overwolf"),
            Startup("debloat-battlenet", "Battle.net", when, "Battle.net", "Blizzard Battle.net"),
            Startup("debloat-gog", "GOG Galaxy", when, "GOG Galaxy", "GalaxyClient"),
            Startup("debloat-ea", "EA app", when, "EADM", "EA Desktop", "EABackgroundService"),
            Startup("debloat-ubisoft", "Ubisoft Connect", when, "UbisoftConnect", "Ubisoft Connect", "Uplay"),
            Startup("debloat-riot", "Riot Client", when, "RiotClient", "Riot Client"),
            Startup("debloat-wallpaper-engine", "Wallpaper Engine", when, "Wallpaper Engine", "wallpaper_engine"),
            Startup("debloat-logitech-ghub", "Logitech G HUB", when, "LGHUB", "Logitech G HUB"),
            Startup("debloat-icue", "Corsair iCUE", when, "iCUE", "Corsair iCUE"),
            Startup("debloat-razer", "Razer Synapse", when, "Razer Synapse 3", "RazerSynapse", "Razer Synapse"),
            Startup("debloat-telegram", "Telegram", when, "Telegram Desktop", "Telegram"),
            Startup("debloat-slack", "Slack", when, "com.squirrel.slack.slack", "Slack"),
            Startup("debloat-teams", "Microsoft Teams", when, "com.squirrel.Teams.Teams", "Teams"),
            Startup("debloat-zoom", "Zoom", when, "Zoom", "ZoomLauncher"),
            Startup("debloat-skype", "Skype", when, "Skype"),
            new()
            {
                Id = "launchers-low-priority", Category = Catalog.CatGaming,
                Name = "Herní launchery: nižší priorita (Steam, Epic, CurseForge a další)",
                Description = "Procesy launcherů (Steam, Epic, CurseForge, Overwolf, Battle.net, GOG, EA, Ubisoft) poběží s nižší prioritou procesoru. Při hraní tak nesoutěží o výkon s hrou.",
                Note = "Dostupné, jen když je některý z launcherů nainstalovaný. Stahování her může být o kousek pomalejší, když zároveň hraješ.",
                InstalledCheck = () =>
                    AppPresence.ByExe("steam.exe", @"%ProgramFiles(x86)%\Steam\steam.exe", @"%ProgramFiles%\Steam\steam.exe")
                    || AppPresence.ByExe("EpicGamesLauncher.exe", @"%ProgramFiles(x86)%\Epic Games\Launcher\Portal\Binaries\Win32\EpicGamesLauncher.exe")
                    || AppPresence.ByExe("CurseForge.exe", @"%LocalAppData%\Programs\CurseForge Windows\CurseForge.exe", @"%ProgramFiles%\CurseForge Windows\CurseForge.exe")
                    || AppPresence.ByExe("Overwolf.exe", @"%ProgramFiles(x86)%\Overwolf\Overwolf.exe", @"%ProgramFiles%\Overwolf\Overwolf.exe")
                    || AppPresence.ByExe("Battle.net.exe", @"%ProgramFiles(x86)%\Battle.net\Battle.net.exe")
                    || AppPresence.ByExe("GalaxyClient.exe", @"%ProgramFiles(x86)%\GOG Galaxy\GalaxyClient.exe")
                    || AppPresence.ByExe("EADesktop.exe", @"%ProgramFiles%\Electronic Arts\EA Desktop\EA Desktop\EADesktop.exe")
                    || AppPresence.ByExe("UbisoftConnect.exe", @"%ProgramFiles(x86)%\Ubisoft\Ubisoft Game Launcher\UbisoftConnect.exe"),
                Ops = new TweakOp[]
                {
                    Catalog.Hklm(Ifeo + @"\steamwebhelper.exe\PerfOptions", "CpuPriorityClass", 5, null),
                    Catalog.Hklm(Ifeo + @"\steam.exe\PerfOptions", "CpuPriorityClass", 5, null),
                    Catalog.Hklm(Ifeo + @"\EpicWebHelper.exe\PerfOptions", "CpuPriorityClass", 5, null),
                    Catalog.Hklm(Ifeo + @"\EpicGamesLauncher.exe\PerfOptions", "CpuPriorityClass", 5, null),
                    Catalog.Hklm(Ifeo + @"\CurseForge.exe\PerfOptions", "CpuPriorityClass", 5, null),
                    Catalog.Hklm(Ifeo + @"\Overwolf.exe\PerfOptions", "CpuPriorityClass", 5, null),
                    Catalog.Hklm(Ifeo + @"\Battle.net.exe\PerfOptions", "CpuPriorityClass", 5, null),
                    Catalog.Hklm(Ifeo + @"\GalaxyClient.exe\PerfOptions", "CpuPriorityClass", 5, null),
                    Catalog.Hklm(Ifeo + @"\EADesktop.exe\PerfOptions", "CpuPriorityClass", 5, null),
                    Catalog.Hklm(Ifeo + @"\UbisoftConnect.exe\PerfOptions", "CpuPriorityClass", 5, null)
                }
            }
        };
    }
}
