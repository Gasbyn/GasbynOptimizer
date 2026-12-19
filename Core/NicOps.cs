namespace GasbynOptimizer.Core;

/// <summary>Položky, které Windows nebo ovladač nedovolí změnit. Zapamatují se, aby optimalizace po použití ukazovala správný stav.</summary>
internal static class SkipStore
{
    private static string PathFor(string key) =>
        Path.Combine(AppPaths.DataDir, "skip-" + new string(key.Where(char.IsLetterOrDigit).ToArray()) + ".txt");

    public static HashSet<string> Load(string key)
    {
        try { return File.Exists(PathFor(key)) ? File.ReadAllLines(PathFor(key)).Where(l => l.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase) : new(StringComparer.OrdinalIgnoreCase); }
        catch { return new(StringComparer.OrdinalIgnoreCase); }
    }

    public static void Add(string key, IEnumerable<string> items)
    {
        try
        {
            var all = Load(key);
            foreach (var i in items) all.Add(i);
            Directory.CreateDirectory(AppPaths.DataDir);
            File.WriteAllLines(PathFor(key), all);
        }
        catch { /* nepodstatné */ }
    }

    public static void Clear(string key)
    {
        try { if (File.Exists(PathFor(key))) File.Delete(PathFor(key)); } catch { /* nepodstatné */ }
    }

    /// <summary>Skript se předává přes standardní vstup powershellu. Spojí řádky do jednoho, aby „else/elseif“ na novém řádku nezpůsobily chybu.</summary>
    public static string Flat(string script) =>
        string.Join(" ", script.Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0));
}

/// <summary>
/// Chytrá optimalizace síťových karet: projde pokročilé vlastnosti každé fyzické karty (kabel i Wi-Fi) a změní jen ty,
/// které na tomhle PC dávají smysl. Notebooky nechají úsporu energie být, slabé procesory nechají moderaci přerušení,
/// kontrolní součty (checksum offload) zůstávají zapnuté, protože odlehčují procesor.
/// </summary>
public sealed class NicSmartOp : TweakOp
{
    public override string Preview(bool enable) => enable
        ? "Síťové karty: vypnout zbytečné úsporné funkce a funkce zvyšující zpoždění (Flow Control, LSO, RSC, EEE, Green Ethernet…), jen kde je ovladač nabízí"
        : "Síťové karty: vrátit původní hodnoty vlastností ovladače";

    public override string Key => "NICSMART";

    private const string PlanScript = @"
$ErrorActionPreference = 'SilentlyContinue';
$laptop = [bool](Get-CimInstance Win32_Battery);
$cores = [Environment]::ProcessorCount;
$power = '^(\*EEE|EEE|AdvancedEEE|EnableGreenEthernet|GreenEthernet|PowerSavingMode|PowerSaveMode|GigaLite|ULPMode|EEELinkAdvertisement|ReduceSpeedOnPowerDown|AutoPowerSaveModeEnabled|uAPSDSupport)$';
$latency = '^(\*FlowControl|\*LsoV2IPv4|\*LsoV2IPv6|\*RscIPv4|\*RscIPv6)$';
foreach ($a in (Get-NetAdapter -Physical)) {
$wifi = $a.PhysicalMediaType -like '*802.11*';
$d = $a.InterfaceDescription;
foreach ($p in (Get-NetAdapterAdvancedProperty -InterfaceDescription $d)) {
$k = $p.RegistryKeyword;
$want = $null;
$numeric = $false;
if ($k -match $latency) { $want = '0' } elseif ($k -eq '*InterruptModeration' -and $cores -ge 6) { $want = '0' } elseif ($k -match $power -and -not $laptop) { $want = '0' } elseif ($k -eq '*WakeOnPattern' -and -not $laptop) { $want = '0' } elseif ($k -eq 'ThroughputBoosterEnabled' -and $wifi) { $want = '1' } elseif ($k -eq '*ReceiveBuffers' -and -not $wifi) { $numeric = $true; $want = '512' };
if ($null -eq $want) { continue };
$cur = [string]$p.RegistryValue[0];
if ($numeric) { if ([int]$p.NumericParameterMaxValue -lt [int]$want -or [int]$p.NumericParameterMinValue -gt [int]$want) { continue }; if ([int]$cur -ge [int]$want) { Write-Output ('M|' + $d + '|' + $k); continue } } elseif (-not ($p.ValidRegistryValues -contains $want)) { continue };
Write-Output ('M|' + $d + '|' + $k);
if ($cur -ne $want) { Write-Output ('P|' + $d + '|' + $k + '|' + $cur + '|' + $want) }
}
}
";

    private static (List<string> Matched, List<string[]> Pending) Plan()
    {
        var result = Shell.RunPowerShell(SkipStore.Flat(PlanScript), 90000);
        var skip = SkipStore.Load("NICSMART");
        var lines = result.Output.Replace("\r", "").Split('\n');
        var matched = lines.Where(l => l.StartsWith("M|", StringComparison.Ordinal)).Select(l => l[2..]).ToList();
        var pending = lines.Where(l => l.StartsWith("P|", StringComparison.Ordinal)).Select(l => l.Split('|'))
            .Where(p => p.Length == 5 && !skip.Contains(p[1] + "|" + p[2])).ToList();
        return (matched, pending);
    }

    public override OpState Detect()
    {
        var (matched, pending) = Plan();
        if (matched.Count == 0) return OpState.Missing;
        return pending.Count == 0 ? OpState.On : OpState.Off;
    }

    private static List<string> Write(IEnumerable<(string Adapter, string Keyword, string Value)> changes)
    {
        var list = changes.ToList();
        var failures = new List<string>();
        if (list.Count == 0) return failures;
        var items = string.Join(",", list.Select(c => "'" + (c.Adapter + "|" + c.Keyword + "|" + c.Value).Replace("'", "''") + "'"));
        var script = SkipStore.Flat(
            "$ErrorActionPreference = 'SilentlyContinue';\n" +
            "$lines = @(" + items + ");\n" +
            "$names = @();\n" +
            "foreach ($l in $lines) { $f = $l.Split('|'); if ($f.Count -ne 3) { continue }; " +
            "try { Set-NetAdapterAdvancedProperty -InterfaceDescription $f[0] -RegistryKeyword $f[1] -RegistryValue $f[2] -NoRestart -ErrorAction Stop } " +
            "catch { Write-Output ('F|' + $f[0] + '|' + $f[1] + '|' + $_.Exception.Message) }; " +
            "if ($names -notcontains $f[0]) { $names += $f[0] } };\n" +
            "foreach ($n in $names) { Restart-NetAdapter -InterfaceDescription $n -Confirm:$false -ErrorAction SilentlyContinue };");
        var r = Shell.RunPowerShell(script, 180000);
        foreach (var line in r.Output.Replace("\r", "").Split('\n'))
            if (line.StartsWith("F|", StringComparison.Ordinal)) failures.Add(line[2..]);
        foreach (var f in failures) Log.Write("Síťová karta: nepodařilo se nastavit " + f);
        return failures;
    }

    public override void Apply(TweakBackup backup)
    {
        var (_, pending) = Plan();
        if (pending.Count == 0) return;

        if (!backup.Entries.ContainsKey(Key))
            backup.Entries[Key] = new OpBackup { Existed = true, Kind = "nic", Data = string.Join("\n", pending.Select(p => p[1] + "|" + p[2] + "|" + p[3])) };

        var failures = Write(pending.Select(p => (p[1], p[2], p[4])));

        // Co ovladač přes všechno odmítl změnit, si zapamatujeme, aby optimalizace ukazovala správný stav.
        var (_, remaining) = Plan();
        if (remaining.Count >= pending.Count)
            throw new InvalidOperationException("Ovladač síťové karty nepřijal žádnou změnu." + (failures.Count > 0 ? " " + string.Join("; ", failures.Take(3)) : ""));
        SkipStore.Add(Key, remaining.Select(p => p[1] + "|" + p[2]));
    }

    public override void Revert(TweakBackup backup)
    {
        SkipStore.Clear(Key);
        if (!backup.Entries.TryGetValue(Key, out var saved) || !saved.Existed || saved.Data.Length == 0) return;
        var items = saved.Data.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Split('|')).Where(p => p.Length == 3).Select(p => (p[0], p[1], p[2]));
        Write(items);
    }
}

/// <summary>
/// Odškrtne „Povolit počítači vypnout toto zařízení kvůli úspoře energie“ (Správce zařízení › Řízení spotřeby)
/// u bezpečných tříd zařízení: síť, USB, Bluetooth, myš, klávesnice a herní ovladače. Úložiště a grafika se nemění.
/// </summary>
public sealed class DevicePowerOp : TweakOp
{
    public override string Preview(bool enable) => enable
        ? "Zařízení (síť, USB, Bluetooth, myš, klávesnice): odškrtnout „Povolit počítači vypnout zařízení kvůli úspoře energie“"
        : "Zařízení: vrátit původní nastavení úspory energie";

    private readonly string _classes;

    public DevicePowerOp(string classes) { _classes = classes; }

    public override string Key => "DEVPWR:" + _classes;

    private string Select =>
        "$ErrorActionPreference = 'SilentlyContinue';\n" +
        "$ids = @(Get-PnpDevice -Class " + _classes + " -PresentOnly | ForEach-Object { $_.InstanceId.ToUpperInvariant() });\n" +
        "$all = @(Get-WmiObject -Namespace root\\wmi -Class MSPower_DeviceEnable | Where-Object { $ids -contains (($_.InstanceName -replace '_\\d+$','').ToUpperInvariant()) });\n";

    private List<(string Name, bool Enabled)> Read()
    {
        var r = Shell.RunPowerShell(SkipStore.Flat(Select + "foreach ($d in $all) { Write-Output ('D|' + $d.InstanceName + '|' + $d.Enable) };"), 90000);
        var skip = SkipStore.Load(Key);
        return r.Output.Replace("\r", "").Split('\n').Where(l => l.StartsWith("D|", StringComparison.Ordinal))
            .Select(l => l.Split('|')).Where(p => p.Length == 3 && !skip.Contains(p[1]))
            .Select(p => (p[1], p[2].Equals("True", StringComparison.OrdinalIgnoreCase))).ToList();
    }

    public override OpState Detect()
    {
        var items = Read();
        if (items.Count == 0) return SkipStore.Load(Key).Count > 0 ? OpState.On : OpState.Missing;
        return items.Any(i => i.Enabled) ? OpState.Off : OpState.On;
    }

    private void Set(IEnumerable<string>? onlyNames, bool value)
    {
        var filter = onlyNames == null ? "$true" : "($names -contains $d.InstanceName)";
        var names = onlyNames == null ? "" : "$names = @(" + string.Join(",", onlyNames.Select(n => "'" + n.Replace("'", "''") + "'")) + ");\n";
        var script = SkipStore.Flat(Select + names +
                     "foreach ($d in $all) { if (" + filter + ") { $d.Enable = $" + (value ? "true" : "false") + "; [void]$d.psbase.Put() } };");
        var r = Shell.RunPowerShell(script, 120000);
        if (r.ExitCode != 0) throw new InvalidOperationException("Řízení spotřeby zařízení se nepodařilo změnit: " + r.Output.Trim());
    }

    public override void Apply(TweakBackup backup)
    {
        var enabled = Read().Where(i => i.Enabled).Select(i => i.Name).ToList();
        if (enabled.Count == 0) return;
        if (!backup.Entries.ContainsKey(Key))
            backup.Entries[Key] = new OpBackup { Existed = true, Kind = "devpwr", Data = string.Join("\n", enabled) };
        Set(null, false);

        // Zařízení, u kterých Windows změnu odmítne (např. některé podřízené HID), se přeskočí, aby stav seděl.
        var remaining = Read().Where(i => i.Enabled).Select(i => i.Name).ToList();
        if (remaining.Count >= enabled.Count)
            Log.Write("Řízení spotřeby (" + _classes + "): Windows hodnotu hned nezměnilo u " + remaining.Count + " zařízení, projeví se po restartu zařízení nebo počítače.");
        SkipStore.Add(Key, remaining);
    }

    public override void Revert(TweakBackup backup)
    {
        SkipStore.Clear(Key);
        if (!backup.Entries.TryGetValue(Key, out var saved) || !saved.Existed || saved.Data.Length == 0) return;
        Set(saved.Data.Split('\n', StringSplitOptions.RemoveEmptyEntries), true);
    }
}
