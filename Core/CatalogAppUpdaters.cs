namespace GasbynOptimizer.Core;

/// <summary>Aktualizace aplikací jen ručně, vysoká priorita her a streamovacích programů, Windows Update jen ručně.</summary>
internal static class CatalogAppUpdaters
{
    private const string Ifeo = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options";

    public static IReadOnlyList<Tweak> Create()
    {
        return new List<Tweak>
        {
            new()
            {
                Id = "explorer-no-home", Category = Catalog.CatUi, RequiresRestart = false, MinBuild = 22000,
                Name = "Průzkumník: skrýt tlačítko Domů (Home)",
                Description = "V levém panelu Průzkumníka zmizí položka Domů (Home). Průzkumník se otevře na „Tento počítač“. " + Catalog.Win11,
                Note = "Projeví se po restartu Průzkumníka nebo odhlášení. Vypnutí položku vrátí.",
                Ops = new TweakOp[]
                {
                    Catalog.Hkcu(@"Software\Classes\CLSID\{f874310e-b6b7-47dc-bc84-b9e6b38f5903}", "System.IsPinnedToNameSpaceTree", 0, null),
                    Catalog.Hkcu(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "LaunchTo", 1, 2)
                }
            },
            new()
            {
                Id = "net-mld-icmp", Category = Catalog.CatInternet, Experimental = true,
                Name = "Síť: vypnout MLD/IGMP a ICMP přesměrování",
                Description = "Vypne IGMP/MLD multicast a ICMP přesměrování. Méně zbytečných paketů v síti.",
                Note = "Experimentální: pokud ti po zapnutí přestane fungovat FiveM, vypni tuhle úpravu a dej vědět. Multicast používá objevování zařízení v síti (např. sdílení médií, Chromecast).",
                Ops = new TweakOp[]
                {
                    Catalog.Hklm(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters", "IGMPLevel", 0, null),
                    Catalog.Hklm(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters", "EnableICMPRedirect", 0, 1)
                }
            },
            new()
            {
                Id = "upd-chrome", Category = Catalog.CatUpdate, AutoReapply = true, RequiresRestart = false,
                Name = "Chrome / Google Update: vypnout aktualizace na pozadí",
                Description = "Zakáže služby a úlohy Google Update, i s verzovanými názvy. Chrome se aktualizuje jen ručně.",
                Note = "Optimalizace hlídá i nové služby, které Google po každé aktualizaci vytvoří. Aplikace je při spuštění znovu vypne. Zabezpečení: aktualizuj Chrome pravidelně ručně.",
                InstalledCheck = () => Directory.Exists(Environment.ExpandEnvironmentVariables(@"%ProgramFiles%\Google\Chrome")) || Directory.Exists(Environment.ExpandEnvironmentVariables(@"%ProgramFiles(x86)%\Google\Chrome")),
                Ops = new TweakOp[]
                {
                    new ServicePatternOp("gupdate"),
                    new ServicePatternOp("GoogleUpdater"),
                    new TaskPatternOp("", "GoogleUpdateTaskMachine"),
                    new TaskPatternOp("", "GoogleUpdaterTaskSystem"),
                    Catalog.Hklm(@"SOFTWARE\Policies\Google\Update", "AutoUpdateCheckPeriodMinutes", 0, null)
                }
            },
            new()
            {
                Id = "upd-brave", Category = Catalog.CatUpdate, AutoReapply = true, RequiresRestart = false,
                Name = "Brave: vypnout aktualizace na pozadí",
                Description = "Zakáže služby Brave Update (brave, bravem, verzované služby) a jeho naplánované úlohy. Brave se aktualizuje ručně přes O prohlížeči Brave.",
                Note = "Aplikace nové služby po aktualizacích znovu vypne při spuštění.",
                InstalledCheck = () => Directory.Exists(Environment.ExpandEnvironmentVariables(@"%ProgramFiles%\BraveSoftware")),
                Ops = new TweakOp[]
                {
                    new ServicePatternOp("brave"),
                    new ServicePatternOp("BraveElevationService"),
                    new TaskPatternOp("", "BraveSoftwareUpdateTask")
                }
            },
            new()
            {
                Id = "upd-firefox", Category = Catalog.CatUpdate, AutoReapply = true, RequiresRestart = false,
                Name = "Firefox: vypnout aktualizace na pozadí",
                Description = "Zakáže službu Mozilla Maintenance a úlohu Firefox Background Update. Firefox se aktualizuje jen ručně nebo při otevření.",
                Note = "Aktualizace pak provedeš v Nastavení → Obecné → Aktualizace Firefoxu.",
                InstalledCheck = () => Directory.Exists(Environment.ExpandEnvironmentVariables(@"%ProgramFiles%\Mozilla Firefox")),
                Ops = new TweakOp[]
                {
                    new ServicePatternOp("MozillaMaintenance"),
                    new TaskPatternOp("Mozilla", "Firefox Background Update")
                }
            },
            new()
            {
                Id = "upd-opera", Category = Catalog.CatUpdate, AutoReapply = true, RequiresRestart = false,
                Name = "Opera: vypnout aktualizace na pozadí",
                Description = "Zakáže naplánované úlohy Opera scheduled Autoupdate, které běží na pozadí.",
                Note = "Opera se aktualizuje při spuštění nebo ručně přes O programu Opera.",
                InstalledCheck = () => Directory.Exists(Environment.ExpandEnvironmentVariables(@"%LocalAppData%\Programs\Opera")) || Directory.Exists(Environment.ExpandEnvironmentVariables(@"%LocalAppData%\Programs\Opera GX")),
                Ops = new TweakOp[]
                {
                    new TaskPatternOp("", "Opera scheduled Autoupdate"),
                    new TaskPatternOp("", "Opera GX scheduled Autoupdate")
                }
            },
            new()
            {
                Id = "upd-adobe", Category = Catalog.CatUpdate, AutoReapply = true, RequiresRestart = false,
                Name = "Adobe (Acrobat, Creative Cloud): vypnout aktualizace na pozadí",
                Description = "Zakáže služby Adobe Acrobat Update a Adobe Genuine Software a úlohu Adobe Acrobat Update Task.",
                Note = "Adobe programy se pak aktualizují ručně (Nápověda → Zkontrolovat aktualizace).",
                InstalledCheck = () => Directory.Exists(Environment.ExpandEnvironmentVariables(@"%ProgramFiles(x86)%\Common Files\Adobe")) || Directory.Exists(Environment.ExpandEnvironmentVariables(@"%ProgramFiles%\Adobe")),
                Ops = new TweakOp[]
                {
                    new ServicePatternOp("AdobeARMservice"),
                    new ServicePatternOp("AGSService"),
                    new ServicePatternOp("AGMService"),
                    new TaskPatternOp("", "Adobe Acrobat Update Task")
                }
            },
            new()
            {
                Id = "upd-dropbox", Category = Catalog.CatUpdate, AutoReapply = true, RequiresRestart = false,
                Name = "Dropbox: vypnout aktualizace na pozadí",
                Description = "Zakáže služby Dropbox Update (dbupdate, dbupdatem) a úlohy DropboxUpdateTask. Dropbox se aktualizuje při spuštění.",
                Note = "Synchronizace funguje dál, jen se přestane samo aktualizovat na pozadí.",
                InstalledCheck = () => Directory.Exists(Environment.ExpandEnvironmentVariables(@"%ProgramFiles(x86)%\Dropbox")) || Directory.Exists(Environment.ExpandEnvironmentVariables(@"%ProgramFiles%\Dropbox")),
                Ops = new TweakOp[]
                {
                    new ServicePatternOp("dbupdate"),
                    new TaskPatternOp("", "DropboxUpdateTaskMachine")
                }
            },
            new()
            {
                Id = "wu-manual-only", Category = Catalog.CatUpdate, RequiresRestart = false,
                Name = "Windows Update jen ručně",
                Description = "Windows se neaktualizuje samo. Aktualizace spustíš ručně v Nastavení.",
                Note = "Nezapomeň aktualizovat ručně alespoň jednou za měsíc kvůli bezpečnostním záplatám.",
                Ops = new TweakOp[]
                {
                    Catalog.Hklm(@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoUpdate", 1, null)
                }
            },
            new()
            {
                Id = "game-priority-apps", Category = Catalog.CatGaming, Experimental = true, RequiresRestart = false, IsNew = true,
                Name = "Priorita pro známé aplikace",
                Description = "Vysoká priorita pro OBS, Streamlabs a známé hry: Fortnite, Roblox, Minecraft, CS2, Valorant, GTA V, Rocket League, EA FC, Elden Ring, Apex, Call of Duty a další.",
                Note = "Experimentální: u Minecraftu Java se priorita nastaví všem programům javaw.exe. Anti-cheaty (Vanguard, Easy Anti-Cheat) by to neměly blokovat, ale je to zásah do nastavení spouštění, takže při problémech vypni. Projeví se po dalším spuštění programu.",
                Ops = new TweakOp[]
                {
                    Catalog.Hklm(Ifeo + @"\obs64.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\obs32.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\Streamlabs Desktop.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\Streamlabs OBS.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\FortniteClient-Win64-Shipping.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\RobloxPlayerBeta.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\Minecraft.Windows.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\javaw.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\cs2.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\VALORANT-Win64-Shipping.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\RocketLeague.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\FC26.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\FC25.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\FC24.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\GTA5.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\RDR2.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\eldenring.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\ForzaHorizon5.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\r5apex.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\cod.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\HaloInfinite.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\Cyberpunk2077.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\FallGuys_client_game.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\Overwatch.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\Brawlhalla.exe\PerfOptions", "CpuPriorityClass", 3, null)
                }
            }
        };
    }
}
