using Microsoft.Win32;

namespace GasbynOptimizer.Core;

/// <summary>Oznámení, tlačítko Zobrazit plochu, vizuální efekty a chytrá virtuální paměť (stránkovací soubor).</summary>
internal static class CatalogPerf
{
    private const string Mm = @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management";
    private const string Ifeo = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options";
    private const string SearchPolicy = @"SOFTWARE\Policies\Microsoft\Windows\Windows Search";

    private static double RamGb => GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1073741824d;

    /// <summary>Hodnota nastavení v aktivním plánu napájení pro síť i baterii (výstup powercfg je lokalizovaný, čtou se jen šestnáctkové hodnoty).</summary>
    private static OpState PowerCfgIs(string subgroup, string setting, uint value)
    {
        var result = Shell.Run(Shell.System32("powercfg.exe"), "/query SCHEME_CURRENT " + subgroup + " " + setting, 15000);
        if (result.ExitCode != 0) return OpState.Missing;
        var values = System.Text.RegularExpressions.Regex.Matches(result.Output, "0x[0-9a-fA-F]{8}").Select(m => Convert.ToUInt32(m.Value, 16)).ToList();
        if (values.Count < 2) return OpState.Off;
        return values[^1] == value && values[^2] == value ? OpState.On : OpState.Off;
    }

    private static OpState MemoryCompressionState()
    {
        if (RamGb < 15.5) return OpState.Missing;
        var r = Shell.RunPowerShell("(Get-MMAgent).MemoryCompression", 60000);
        if (r.Output.Contains("False", StringComparison.OrdinalIgnoreCase)) return OpState.On;
        return r.Output.Contains("True", StringComparison.OrdinalIgnoreCase) ? OpState.Off : OpState.Missing;
    }

    private static OpState ReservedStorageState()
    {
        var r = Shell.RunPowerShell("(Get-WindowsReservedStorageState).ToString()", 90000);
        if (r.Output.Contains("Disabled", StringComparison.OrdinalIgnoreCase)) return OpState.On;
        return r.Output.Contains("Enabled", StringComparison.OrdinalIgnoreCase) ? OpState.Off : OpState.Missing;
    }

    private static OpState TrimState()
    {
        var r = Shell.Run(Shell.System32("fsutil.exe"), "behavior query DisableDeleteNotify", 15000);
        var m = System.Text.RegularExpressions.Regex.Match(r.Output, @"NTFS\s+DisableDeleteNotify\s*=\s*(\d)");
        if (!m.Success) m = System.Text.RegularExpressions.Regex.Match(r.Output, @"=\s*(\d)");
        if (!m.Success) return OpState.Missing;
        return m.Groups[1].Value == "0" ? OpState.On : OpState.Off;
    }

    public static IReadOnlyList<Tweak> Create()
    {
        const string explorerAdv = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        const string push = @"Software\Microsoft\Windows\CurrentVersion\PushNotifications";
        const string notif = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";

        var list = new List<Tweak>
        {
            new()
            {
                Id = "notifications-off", Category = Catalog.CatUi, RequiresRestart = false,
                Name = "Vypnout oznámení (vyskakovací bubliny)",
                Description = "Ve Windows se přestanou zobrazovat vyskakovací oznámení a přehrávat jejich zvuky. Nic tě nevyruší ve hře ani při práci.",
                Note = "Platí pro tvůj účet. Mohou zmizet i upozornění např. z kalendáře nebo e-mailu. Vypnutím se vše vrátí.",
                Ops = new TweakOp[]
                {
                    Catalog.Hkcu(push, "ToastEnabled", 0, 1),
                    Catalog.Hkcu(@"Software\Policies\Microsoft\Windows\CurrentVersion\PushNotifications", "NoToastApplicationNotification", 1, null),
                    Catalog.Hkcu(notif, "NOC_GLOBAL_SETTING_ALLOW_NOTIFICATION_SOUND", 0, 1),
                    Catalog.Hkcu(notif, "NOC_GLOBAL_SETTING_ALLOW_TOASTS_ABOVE_LOCK", 0, 1)
                }
            },
            new()
            {
                Id = "show-desktop-off", Category = Catalog.CatUi, RequiresRestart = false, MinBuild = 22000,
                Name = "Vypnout tlačítko Zobrazit plochu na liště",
                Description = "Skryje malé tlačítko v pravém rohu hlavního panelu, na které se omylem kliká a skryje tím všechna okna.",
                Note = "Jen Windows 11. Projeví se po odhlášení nebo restartu Průzkumníka. Zkratka Win+D funguje dál.",
                Ops = new TweakOp[]
                {
                    Catalog.Hkcu(explorerAdv, "TaskbarSd", 0, 1)
                }
            },
            new()
            {
                Id = "visual-effects-perf", Category = Catalog.CatVisual, RequiresRestart = false,
                Name = "Vizuální efekty na nejlepší výkon",
                Description = "Vizuální efekty jako ve Vlastnostech systému.",
                Ops = new TweakOp[]
                {
                    Catalog.Hkcu(@"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", 3, 0),
                    new RegistryOp(false, @"Control Panel\Desktop", "UserPreferencesMask", RegistryValueKind.Binary,
                        new byte[] { 0x90, 0x12, 0x03, 0x80, 0x10, 0x00, 0x00, 0x00 },
                        new byte[] { 0x9E, 0x1E, 0x07, 0x80, 0x12, 0x00, 0x00, 0x00 }),
                    Catalog.HkcuStr(@"Control Panel\Desktop", "DragFullWindows", "0", "1"),
                    Catalog.HkcuStr(@"Control Panel\Desktop", "FontSmoothing", "2", "2"),
                    Catalog.Hkcu(explorerAdv, "ListviewAlphaSelect", 0, 1),
                    Catalog.Hkcu(explorerAdv, "ListviewShadow", 0, 1),
                    Catalog.Hkcu(explorerAdv, "TaskbarAnimations", 0, 1),
                    Catalog.Hkcu(@"Software\Microsoft\Windows\DWM", "AlwaysHibernateThumbnails", 0, null)
                }
            },
            new()
            {
                Id = "search-index-light", Category = CatalogDisk.CatDisk, RequiresRestart = false,
                Name = "Vyhledávací index: šetrný k výkonu",
                Description = "Indexování souborů poběží s nejnižší prioritou procesoru i disku, nebude se spouštět na baterii a nebude procházet e-maily v Outlooku. Hledání dál funguje a hra ani práce se nezpomalí.",
                Note = "Je to mírnější varianta než úplné vypnutí indexování (to je samostatná optimalizace). Projeví se po dalším spuštění indexování.",
                Ops = new TweakOp[]
                {
                    Catalog.Hklm(Ifeo + @"\SearchIndexer.exe\PerfOptions", "CpuPriorityClass", 1, null),
                    Catalog.Hklm(Ifeo + @"\SearchIndexer.exe\PerfOptions", "IoPriority", 0, null),
                    Catalog.Hklm(SearchPolicy, "PreventIndexOnBattery", 1, null),
                    Catalog.Hklm(SearchPolicy, "PreventIndexingOutlook", 1, null)
                }
            },
            new()
            {
                Id = "cpu-timer-resolution", Category = Catalog.CatGaming, Experimental = true, RequiresRestart = true, MinBuild = 22000,
                Name = "Přesný časovač pro hry a nižší zpoždění",
                Description = "Povolí programům a hrám žádat o přesný systémový časovač pro celý systém. Plynulejší snímky a nižší zpoždění vstupu u her, které si o něj řeknou.",
                Note = "Jen Windows 11. Procesor se může o něco víc probouzet, takže spotřeba mírně stoupne. Vyžaduje restart.",
                Ops = new TweakOp[] { Catalog.Hklm(@"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "GlobalTimerResolutionRequests", 1, null) }
            },
            new()
            {
                Id = "cpu-cooler", Category = CatalogPower.CatPower, Experimental = true,
                Name = "Nižší teploty CPU (omezí Turbo Boost)",
                Description = "Omezí maximální výkon procesoru na 99 %, čímž se vypne Turbo Boost. Procesor je chladnější, tišší a méně se přehřívá, za cenu nižšího špičkového výkonu.",
                Note = "Teplota klesne obvykle o 5 až 15 °C. Platí jen pro aktuální plán napájení. U některých procesorů nemusí mít efekt. Pro hry s vysokým FPS nedoporučujeme.",
                Ops = new TweakOp[]
                {
                    new CommandOp("cpu-cooler", () => PowerCfgIs("54533251-82be-4824-96c1-47b60b740d00", "bc5038f7-23e0-4960-96da-33abaf5935ec", 99),
                        Shell.System32("cmd.exe"), "/c powercfg /setacvalueindex SCHEME_CURRENT 54533251-82be-4824-96c1-47b60b740d00 bc5038f7-23e0-4960-96da-33abaf5935ec 99 && powercfg /setdcvalueindex SCHEME_CURRENT 54533251-82be-4824-96c1-47b60b740d00 bc5038f7-23e0-4960-96da-33abaf5935ec 99 && powercfg /setactive SCHEME_CURRENT",
                        Shell.System32("cmd.exe"), "/c powercfg /setacvalueindex SCHEME_CURRENT 54533251-82be-4824-96c1-47b60b740d00 bc5038f7-23e0-4960-96da-33abaf5935ec 100 && powercfg /setdcvalueindex SCHEME_CURRENT 54533251-82be-4824-96c1-47b60b740d00 bc5038f7-23e0-4960-96da-33abaf5935ec 100 && powercfg /setactive SCHEME_CURRENT")
                }
            },
            new()
            {
                Id = "ram-memory-compression", Category = CatalogPower.CatPower, Experimental = true, RequiresRestart = true,
                Name = "RAM: vypnout kompresi paměti (od 16 GB)",
                Description = "Windows přestane komprimovat obsah paměti. Na PC s dost RAM ušetří procesor a zkrátí zpoždění, paměť se jen víc zaplní.",
                Note = "Zobrazí se jen na počítačích s 16 GB RAM a více. Vyžaduje restart.",
                Ops = new TweakOp[]
                {
                    new CommandOp("ram-compression", MemoryCompressionState,
                        Shell.System32("cmd.exe"), "/c powershell -NoProfile -Command \"Disable-MMAgent -mc\"",
                        Shell.System32("cmd.exe"), "/c powershell -NoProfile -Command \"Enable-MMAgent -mc\"")
                }
            },
            new()
            {
                Id = "disk-ntfs-8dot3", Category = CatalogDisk.CatDisk, Experimental = true, RequiresRestart = true,
                Name = "Disk: nevytvářet krátké názvy souborů (8.3)",
                Description = "Windows přestane u každého souboru vytvářet druhý, zastaralý krátký název. Méně zápisů na disk a rychlejší práce se složkami s mnoha soubory.",
                Note = "Vadí jen velmi starým instalátorům. Už existující krátké názvy zůstanou. Vyžaduje restart.",
                Ops = new TweakOp[] { Catalog.Hklm(@"SYSTEM\CurrentControlSet\Control\FileSystem", "NtfsDisable8dot3NameCreation", 1, 2) }
            },
            new()
            {
                Id = "disk-trim", Category = CatalogDisk.CatDisk, Recommended = true, ApplyOnly = true,
                Name = "SSD: zapnout TRIM",
                Description = "Zajistí, že Windows dává SSD vědět o smazaných datech. Disk si udrží rychlost a delší životnost.",
                Note = "Na většině počítačů je TRIM zapnutý už od instalace, pak se zde zobrazí jako zapnuto.",
                Ops = new TweakOp[]
                {
                    new CommandOp("disk-trim", TrimState, Shell.System32("fsutil.exe"), "behavior set DisableDeleteNotify 0", Shell.System32("fsutil.exe"), "behavior set DisableDeleteNotify 0")
                }
            },
            new()
            {
                Id = "disk-reserved-storage", Category = CatalogDisk.CatDisk, Experimental = true, MinBuild = 19041,
                Name = "Disk: uvolnit rezervované úložiště Windows (asi 7 GB)",
                Description = "Windows si na systémovém disku nechává kolem 7 GB pro aktualizace. Vypnutím místo uvolníš.",
                Note = "Aktualizace Windows pak potřebují při instalaci víc volného místa. Při nedostatku místa může selhat.",
                Ops = new TweakOp[]
                {
                    new CommandOp("reserved-storage", ReservedStorageState,
                        Shell.System32("cmd.exe"), "/c powershell -NoProfile -Command \"Set-WindowsReservedStorageState -State Disabled\"",
                        Shell.System32("cmd.exe"), "/c powershell -NoProfile -Command \"Set-WindowsReservedStorageState -State Enabled\"")
                }
            },
            new()
            {
                Id = "smart-pagefile", Category = Catalog.CatSystem, Experimental = true, RequiresRestart = true,
                Name = "Chytrá virtuální paměť podle RAM",
                Description = "Nastaví pevnou velikost stránkovacího souboru podle tvé paměti RAM a volného místa na disku. Méně sekání při jeho zvětšování a méně chyb „nedostatek paměti“ ve hrách.",
                Note = "FPS výrazně nezvýší, hlavně přidává stabilitu. Vyžaduje restart a volné místo na systémovém disku. Vypnutí vrátí automatickou správu.",
                Ops = new TweakOp[] { new SmartPagefileOp() }
            }
        };

        if (RamGb >= 4)
        {
            list.Add(new Tweak
            {
                Id = "ram-svchost-split", Category = Catalog.CatSystem, Experimental = true, RequiresRestart = true,
                Name = "Méně procesů služeb (svchost)",
                Description = "Windows sloučí služby do menšího počtu procesů svchost. Menší spotřeba RAM a přehlednější Správce úloh.",
                Note = "Když jedna služba spadne, může s sebou stáhnout i ty, se kterými sdílí proces. Vyžaduje restart.",
                Ops = new TweakOp[] { Catalog.Hklm(@"SYSTEM\CurrentControlSet\Control", "SvcHostSplitThresholdInKB", (uint)Math.Min(Math.Round(RamGb * 1048576d), uint.MaxValue), null) }
            });
        }

        return list;
    }
}

/// <summary>
/// Pevně nastaví stránkovací soubor na systémovém disku podle RAM: počáteční velikost zaručuje stabilitu, maximum rezervu
/// pro špičky. Při malé RAM je soubor větší, při velké (32 GB a více) jen malý, protože ho Windows skoro nepoužívá.
/// </summary>
public sealed class SmartPagefileOp : TweakOp
{
    public override string Preview(bool enable) => enable
        ? "Virtuální paměť: nastavit pevnou velikost stránkovacího souboru podle RAM a volného místa"
        : "Virtuální paměť: vrátit automatickou správu Windows";

    private const string Sub = @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management";

    public override string Key => "PAGEFILE";

    /// <summary>Velikosti (počáteční, maximální) v MB podle RAM v GB a volného místa na disku v MB.</summary>
    public static (int Initial, int Maximum) Plan(double ramGb, long freeMb)
    {
        var (initial, maximum) = ramGb switch
        {
            <= 4.5 => (6144, 12288),
            <= 8.5 => (8192, 16384),
            <= 16.5 => (6144, 12288),
            <= 32.5 => (4096, 8192),
            _ => (2048, 8192)
        };

        var cap = (int)Math.Max(1024, Math.Min(maximum, freeMb / 4));
        maximum = cap;
        initial = Math.Min(initial, maximum);
        return (initial, maximum);
    }

    private static string Desired()
    {
        var root = Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";
        var ramGb = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1024d / 1024d / 1024d;
        long freeMb = 0;
        try { freeMb = new DriveInfo(root).AvailableFreeSpace / 1024 / 1024; } catch { freeMb = 20000; }
        var (initial, maximum) = Plan(ramGb, freeMb);
        return root.TrimEnd('\\') + @"\pagefile.sys " + initial + " " + maximum;
    }

    private static string[] ReadCurrent()
    {
        using var root = Reg.Base(true);
        using var key = root.OpenSubKey(Sub, false);
        return key?.GetValue("PagingFiles") as string[] ?? Array.Empty<string>();
    }

    private static string Norm(string value) => string.Join(' ', value.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    public override OpState Detect()
    {
        var current = ReadCurrent();
        return current.Length == 1 && string.Equals(Norm(current[0]), Norm(Desired()), StringComparison.OrdinalIgnoreCase)
            ? OpState.On
            : OpState.Off;
    }

    public override void Apply(TweakBackup backup)
    {
        if (Detect() == OpState.On) return;
        if (!backup.Entries.ContainsKey(Key))
            backup.Entries[Key] = new OpBackup { Existed = true, Kind = "multisz", Data = string.Join("\n", ReadCurrent()) };

        using var root = Reg.Base(true);
        using var key = root.CreateSubKey(Sub, true) ?? throw new InvalidOperationException("Nelze otevřít klíč registru: " + Sub);
        key.SetValue("PagingFiles", new[] { Desired() }, RegistryValueKind.MultiString);
    }

    public override void Revert(TweakBackup backup)
    {
        string[] original = { @"?:\pagefile.sys" };
        if (backup.Entries.TryGetValue(Key, out var saved) && saved.Existed && saved.Data.Length > 0)
            original = saved.Data.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        using var root = Reg.Base(true);
        using var key = root.CreateSubKey(Sub, true) ?? throw new InvalidOperationException("Nelze otevřít klíč registru: " + Sub);
        key.SetValue("PagingFiles", original, RegistryValueKind.MultiString);
    }
}
