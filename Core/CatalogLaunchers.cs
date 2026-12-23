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

    private static TweakOp App(string exe, uint priority) =>
        new OnlyIfOp(() => InstalledApps.Has(exe), Catalog.Hklm(Ifeo + "\\" + exe + "\\PerfOptions", "CpuPriorityClass", priority, null));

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
                InstalledCheck = () => new[] { "steam.exe", "EpicGamesLauncher.exe", "CurseForge.exe", "Overwolf.exe", "Battle.net.exe", "GalaxyClient.exe", "EADesktop.exe", "UbisoftConnect.exe" }.Any(InstalledApps.Has),
                Ops = new TweakOp[]
                {
                    App("steamwebhelper.exe", 5),
                    App("steam.exe", 5),
                    App("EpicWebHelper.exe", 5),
                    App("EpicGamesLauncher.exe", 5),
                    App("CurseForge.exe", 5),
                    App("Overwolf.exe", 5),
                    App("Battle.net.exe", 5),
                    App("GalaxyClient.exe", 5),
                    App("EADesktop.exe", 5),
                    App("UbisoftConnect.exe", 5)
                }
            }
        };
    }
}
