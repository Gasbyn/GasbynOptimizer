namespace GasbynOptimizer.Core;

/// <summary>Optimalizace přidané ve verzi 2.0.0.27: tisk, mapy, dotyk a pero a odinstalace známých aplikací.</summary>
internal static class CatalogV27
{
    public static IReadOnlyList<Tweak> Create()
    {
        var list = new List<Tweak>
        {
            new()
            {
                Id = "printing-features", Category = CatalogHardware.CatHardware,
                Name = "Vypnout některé funkce tiskáren (tisk přes web, stahování ovladačů)",
                Description = "Vypne tisk přes internet a automatické ovladače tiskáren.",
                Note = "Zavírá známé cesty útoků na tisk a šetří provoz na pozadí. Úplné vypnutí tisku je v Pokročilých.",
                Ops = new TweakOp[]
                {
                    Catalog.Hklm(@"SOFTWARE\Policies\Microsoft\Windows NT\Printers", "DisableHTTPPrinting", 1, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\Microsoft\Windows NT\Printers", "DisableWebPnPDownload", 1, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\Microsoft\Windows NT\Printers", "RegisterSpoolerRemoteRpcEndPoint", 2, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\Microsoft\Windows NT\Printers\PointAndPrint", "RestrictDriverInstallationToAdministrators", 1, null),
                    Catalog.Hkcu(@"Software\Microsoft\Windows NT\CurrentVersion\Windows", "LegacyDefaultPrinterMode", 1, null)
                }
            },
            new()
            {
                Id = "offline-maps", Category = Catalog.CatPrivacy,
                Name = "Vypnout offline mapy (automatické stahování a aktualizace map)",
                Description = "Windows nebude na pozadí stahovat a aktualizovat offline mapy a nebude kvůli nim komunikovat přes síť.",
                Note = "Už stažené mapy zůstanou, jen se neaktualizují. Aplikace Mapy lze odinstalovat v kategorii Debloat.",
                Ops = new TweakOp[]
                {
                    Catalog.Hklm(@"SOFTWARE\Policies\Microsoft\Windows\Maps", "AutoDownloadAndUpdateMapData", 0, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\Microsoft\Windows\Maps", "AllowUntriggeredNetworkTrafficOnSettingsPage", 0, null)
                }
            },
            new()
            {
                Id = "touch-off", Category = CatalogHardware.CatHardware, Experimental = true,
                Name = "Vypnout dotykové funkce (dotyková klávesnice, rukopis)",
                Description = "Zakáže službu Dotykové klávesnice a panelu rukopisu a dotykové gesto. Na počítači bez dotykové obrazovky ušetří paměť a procesor.",
                Note = "Nepoužívej na dotykovém zařízení nebo tabletu. Vypnutí vrátí původní stav.",
                Ops = new TweakOp[]
                {
                    Catalog.Service("TabletInputService", "demand"),
                    Catalog.Hkcu(@"Software\Microsoft\Wisp\Touch", "TouchGate", 0, null)
                }
            },
            new()
            {
                Id = "pen-ink-off", Category = CatalogHardware.CatHardware, Experimental = true,
                Name = "Vypnout pero a kreslení (Windows Ink)",
                Description = "Vypne Windows Ink Workspace (kreslení perem, náčrty na obrazovce) a návrhy aplikací pro pero.",
                Note = "Vhodné, pokud pero ani kreslicí tablet nepoužíváš.",
                Ops = new TweakOp[]
                {
                    Catalog.Hklm(@"SOFTWARE\Policies\Microsoft\WindowsInkWorkspace", "AllowWindowsInkWorkspace", 0, null),
                    Catalog.Hklm(@"SOFTWARE\Policies\Microsoft\WindowsInkWorkspace", "AllowSuggestedAppsInWindowsInkWorkspace", 0, null),
                    Catalog.Hkcu(@"Software\Microsoft\Windows\CurrentVersion\PenWorkspace", "PenWorkspaceAppSuggestionsEnabled", 0, null)
                }
            }
        };

        void App(string id, string name, string packages, string desc, bool recommended, bool isNew = false) => list.Add(new Tweak
        {
            Id = "app-" + id, Category = CatalogDebloat.CatDebloat, ApplyOnly = true, Recommended = recommended, IsNew = isNew,
            DoneText = "Odinstalováno", TodoText = "Nainstalováno",
            Name = name + (recommended ? ": doporučeno odinstalovat" : ": odinstalovat"),
            Description = desc + " Odinstaluje aplikaci pro všechny uživatele.",
            Note = "Aplikaci lze kdykoli znovu nainstalovat z Microsoft Store.",
            Confirm = "Odinstalovat aplikaci „" + name + "“?\n\nZpět půjde nainstalovat jen z Microsoft Store.",
            Ops = new TweakOp[] { new StoreAppOp(packages.Split('|')) }
        });

        App("copilot", "Copilot", "Microsoft.Copilot|Microsoft.Windows.Ai.Copilot.Provider", "Asistent Copilot s umělou inteligencí; většině hráčů jen zabírá místo a paměť.", true);
        App("clock", "Hodiny (budík, časovače)", "Microsoft.WindowsAlarms", "Aplikace Hodiny, budíky a časovače.", true);
        App("camera", "Fotoaparát", "Microsoft.WindowsCamera", "Aplikace Fotoaparát. Webkamera v jiných programech (Discord, OBS) dál funguje.", true);
        App("clipchamp", "Clipchamp (video editor)", "Clipchamp.Clipchamp", "Předinstalovaný video editor.", true);
        App("news", "Zprávy (Bing News)", "Microsoft.BingNews", "Aplikace Zprávy.", true);
        App("weather", "Počasí", "Microsoft.BingWeather", "Aplikace Počasí.", true);
        App("solitaire", "Microsoft Solitaire Collection", "Microsoft.MicrosoftSolitaireCollection", "Karetní hry s reklamami.", true);
        App("phonelink", "Phone Link (Váš telefon)", "Microsoft.YourPhone", "Propojení telefonu s Windows.", true);
        App("mobiledevices", "Mobilní zařízení (Cross Device)", "MicrosoftWindows.CrossDevice", "Součást „Mobilní zařízení“ v Nastavení: kamera a soubory z telefonu ve Windows.", false);
        App("quickassist", "Rychlá pomoc (připojení k jinému PC)", "MicrosoftCorporationII.QuickAssist", "Aplikace pro vzdálené připojení k jinému počítači. Často ji zneužívají podvodníci.", true);
        App("gethelp", "Získat pomoc", "Microsoft.GetHelp", "Aplikace Získat pomoc.", true);
        App("tips", "Tipy", "Microsoft.Getstarted", "Aplikace Tipy.", true);
        App("feedback", "Centrum zpětné vazby", "Microsoft.WindowsFeedbackHub", "Odesílání zpětné vazby Microsoftu.", true);
        App("3dviewer", "3D Viewer a Mixed Reality", "Microsoft.Microsoft3DViewer|Microsoft.MixedReality.Portal", "Prohlížeč 3D modelů a portál smíšené reality.", true);
        App("paint3d", "Paint 3D", "Microsoft.MSPaint", "Paint 3D (klasický Malování zůstává).", true);
        App("skype", "Skype", "Microsoft.SkypeApp", "Aplikace Skype.", true);
        App("maps", "Mapy", "Microsoft.WindowsMaps", "Aplikace Mapy.", true);
        App("officehub", "Microsoft 365 (Office hub)", "Microsoft.MicrosoftOfficeHub", "Reklamní odkaz na Microsoft 365.", true);
        App("people", "Lidé", "Microsoft.People", "Aplikace Lidé.", true);
        App("movies", "Filmy a TV", "Microsoft.ZuneVideo", "Přehrávač Filmy a TV.", true);
        App("groove", "Groove hudba / Media Player", "Microsoft.ZuneMusic", "Přehrávač hudby Groove.", true);
        App("cortana", "Cortana", "Microsoft.549981C3F5F10", "Hlasová asistentka Cortana.", true);
        App("powerautomate", "Power Automate", "Microsoft.PowerAutomateDesktop", "Automatizace úloh Power Automate.", true);
        App("teams", "Microsoft Teams (osobní)", "MicrosoftTeams|MSTeams", "Předinstalované Teams pro osobní použití.", true);
        App("devhome", "Dev Home", "Microsoft.Windows.DevHome", "Nástroj pro vývojáře Dev Home.", true);
        App("stickynotes", "Sticky Notes (Poznámky)", "Microsoft.MicrosoftStickyNotes", "Lepící poznámky. Pokud je používáš, nech je.", false);
        App("todo", "Microsoft To Do", "Microsoft.Todos", "Seznam úkolů. Pokud ho používáš, nech ho.", false);
        App("outlookapp", "Outlook (nový)", "Microsoft.OutlookForWindows", "Nový poštovní klient. Pokud ho používáš, nech ho.", false);
        App("spotify", "Spotify (z Microsoft Store)", "SpotifyAB.SpotifyMusic", "Verze Spotify z Microsoft Store. Klasický Spotify odinstaluješ v Údržbě.", false, true);
        App("netflix", "Netflix (předinstalovaná)", "4DF9E0F8.Netflix", "Předinstalovaná aplikace Netflix.", true, true);
        App("primevideo", "Prime Video", "AmazonVideo.PrimeVideo", "Předinstalovaná aplikace Prime Video.", true, true);
        App("disneyplus", "Disney+", "Disney.37853FC22B2CE", "Předinstalovaná aplikace Disney+.", true, true);
        App("tiktok", "TikTok", "BytedancePte.Ltd.TikTok", "Předinstalovaná aplikace TikTok.", true, true);
        const string overlay = @"SOFTWARE\Classes\ms-gamingoverlay";
        list.Add(new Tweak
        {
            Id = "app-gamebar", Category = CatalogDebloat.CatDebloat, ApplyOnly = true, Experimental = true,
            DoneText = "Odinstalováno", TodoText = "Nainstalováno",
            Name = "Xbox Game Bar: odinstalovat",
            Description = "Odinstaluje Game Bar a nastaví Windows tak, aby se při spuštění hry neptal na chybějící aplikaci.",
            Note = "Vyplatí se jen, když Game Bar nepoužíváš (Win+G, nahrávání, Xbox chat). Nedělej to na procesorech Ryzen X3D se dvěma čipy (7900X3D, 7950X3D, 9900X3D, 9950X3D), Game Bar tam pomáhá hrám běžet na správných jádrech. Zpět z Microsoft Store.",
            Confirm = "Odinstalovat Xbox Game Bar?\n\nZpět půjde nainstalovat jen z Microsoft Store.",
            Ops = new TweakOp[]
            {
                new StoreAppOp("Microsoft.XboxGamingOverlay", "Microsoft.XboxGameOverlay"),
                // Bez tohohle by Windows po odinstalaci ukazoval okno „K otevření tohoto odkazu potřebujete novou aplikaci“.
                Catalog.HklmStr(overlay, "URL Protocol", "", null),
                Catalog.HklmStr(overlay + @"\shell\open\command", "", "\"%SystemRoot%\\System32\\systray.exe\"", null)
            }
        });
        list.Add(new Tweak
        {
            Id = "app-store", Category = CatalogDebloat.CatDebloat, ApplyOnly = true, Experimental = true,
            DoneText = "Odinstalováno", TodoText = "Nainstalováno",
            Name = "Microsoft Store: odinstalovat úplně",
            Description = "Odinstaluje Microsoft Store. Aplikace ze Storu půjde instalovat jen přes winget.",
            Note = "Experimentální. Zpět: příkaz „wsreset -i“ v příkazovém řádku (Windows 11).",
            Confirm = "Odinstalovat Microsoft Store?\n\nAplikace ze Storu už nepůjdou instalovat ani aktualizovat. Store jde vrátit příkazem wsreset -i.",
            Ops = new TweakOp[] { new StoreAppOp("Microsoft.WindowsStore", "Microsoft.StorePurchaseApp") }
        });

        return list;
    }
}
