namespace GasbynOptimizer.Core;

/// <summary>Zvuk, herní ovladače (gamepad) a zpoždění obrazu.</summary>
internal static class CatalogMedia
{
    private const string Ifeo = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options";
    private const string Mmcss = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Audio";

    public static IReadOnlyList<Tweak> Create()
    {
        return new List<Tweak>
        {
            new()
            {
                Id = "audio-latency", Category = Catalog.CatGaming, RequiresRestart = false,
                Name = "Zvuk: nižší zpoždění a stabilní přehrávání",
                Description = "Zvukový systém Windows dostane vyšší prioritu. Menší zpoždění zvuku a méně lupanců při zátěži.",
                Note = "Změna se projeví po dalším spuštění zvukové služby nebo restartu. Vypnutí vrátí původní priority.",
                Ops = new TweakOp[]
                {
                    Catalog.Hklm(Ifeo + @"\audiodg.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.HklmStr(Mmcss, "Scheduling Category", "High", "Medium"),
                    Catalog.HklmStr(Mmcss, "SFIO Priority", "High", "Normal")
                }
            },
            new()
            {
                Id = "audio-no-ducking", Category = Catalog.CatGaming, RequiresRestart = false,
                Name = "Zvuk: nesnižovat hlasitost při hovorech",
                Description = "Windows nebude ztlumovat hry a hudbu, když Discord nebo jiný program zachytí hovor. Zvuk zůstane stejně hlasitý.",
                Ops = new TweakOp[]
                {
                    Catalog.Hkcu(@"Software\Microsoft\Multimedia\Audio", "UserDuckingPreference", 3, null)
                }
            },
            new()
            {
                Id = "gamepad-priority", Category = Catalog.CatGaming, RequiresRestart = false,
                Name = "Gamepad: vyšší priorita pro herní ovladače",
                Description = "Vysoká priorita pro programy gamepadu: DS4Windows, DualSenseX, reWASD, JoyToKey, x360ce a Xpadder. Klávesnice a myš se nemění.",
                Note = "Projeví se po dalším spuštění programu. Pokud žádný z těchto programů nepoužíváš, nic se nezmění.",
                Ops = new TweakOp[]
                {
                    Catalog.Hklm(Ifeo + @"\DS4Windows.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\DualSenseX.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\reWASD.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\JoyToKey.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\x360ce.exe\PerfOptions", "CpuPriorityClass", 3, null),
                    Catalog.Hklm(Ifeo + @"\Xpadder.exe\PerfOptions", "CpuPriorityClass", 3, null),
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
