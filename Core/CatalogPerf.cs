using Microsoft.Win32;

namespace GasbynOptimizer.Core;

/// <summary>Oznámení, tlačítko Zobrazit plochu, vizuální efekty a chytrá virtuální paměť (stránkovací soubor).</summary>
internal static class CatalogPerf
{
    private const string Mm = @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management";

    public static IReadOnlyList<Tweak> Create()
    {
        const string explorerAdv = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        const string push = @"Software\Microsoft\Windows\CurrentVersion\PushNotifications";
        const string notif = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";

        return new List<Tweak>
        {
            new()
            {
                Id = "notifications-off", Category = Catalog.CatUi, IsNew = true, RequiresRestart = false,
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
                Id = "show-desktop-off", Category = Catalog.CatUi, IsNew = true, RequiresRestart = false, MinBuild = 22000,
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
                Id = "smart-pagefile", Category = Catalog.CatSystem, IsNew = true, Experimental = true, RequiresRestart = true,
                Name = "Chytrá virtuální paměť podle RAM",
                Description = "Nastaví pevnou velikost stránkovacího souboru podle tvé paměti RAM a volného místa na disku. Méně sekání při jeho zvětšování a méně chyb „nedostatek paměti“ ve hrách.",
                Note = "FPS výrazně nezvýší, hlavně přidává stabilitu. Vyžaduje restart a volné místo na systémovém disku. Vypnutí vrátí automatickou správu.",
                Ops = new TweakOp[] { new SmartPagefileOp() }
            }
        };
    }
}

/// <summary>
/// Pevně nastaví stránkovací soubor na systémovém disku podle RAM: počáteční velikost zaručuje stabilitu, maximum rezervu
/// pro špičky. Při malé RAM je soubor větší, při velké (32 GB a více) jen malý, protože ho Windows skoro nepoužívá.
/// </summary>
public sealed class SmartPagefileOp : TweakOp
{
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
