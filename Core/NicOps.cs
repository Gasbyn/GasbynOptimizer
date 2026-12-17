namespace GasbynOptimizer.Core;

/// <summary>
/// Chytrá optimalizace síťových karet: projde pokročilé vlastnosti každé fyzické karty (kabel i Wi-Fi) a změní jen ty,
/// které na tomhle PC dávají smysl. Notebooky nechají úsporu energie být, slabé procesory nechají moderaci přerušení,
/// kontrolní součty (checksum offload) zůstávají zapnuté, protože odlehčují procesor.
/// </summary>
public sealed class NicSmartOp : TweakOp
{
    public override string Key => "NICSMART";

    private const string PlanScript = @"
$ErrorActionPreference = 'SilentlyContinue'
$laptop = [bool](Get-CimInstance Win32_Battery)
$cores = [Environment]::ProcessorCount
$power = '^(\*EEE|EEE|AdvancedEEE|EnableGreenEthernet|GreenEthernet|PowerSavingMode|PowerSaveMode|GigaLite|ULPMode|EEELinkAdvertisement|ReduceSpeedOnPowerDown|AutoPowerSaveModeEnabled|uAPSDSupport)$'
$latency = '^(\*FlowControl|\*LsoV2IPv4|\*LsoV2IPv6|\*RscIPv4|\*RscIPv6)$'
foreach ($a in (Get-NetAdapter -Physical)) {
  $wifi = $a.PhysicalMediaType -like '*802.11*'
  foreach ($p in (Get-NetAdapterAdvancedProperty -Name $a.Name)) {
    $k = $p.RegistryKeyword
    $want = $null
    $numeric = $false
    if ($k -match $latency) { $want = '0' }
    elseif ($k -eq '*InterruptModeration' -and $cores -ge 6) { $want = '0' }
    elseif ($k -match $power -and -not $laptop) { $want = '0' }
    elseif ($k -eq '*WakeOnPattern' -and -not $laptop) { $want = '0' }
    elseif ($k -eq 'ThroughputBoosterEnabled' -and $wifi) { $want = '1' }
    elseif ($k -eq '*ReceiveBuffers' -and -not $wifi) { $numeric = $true; $want = '512' }
    if ($null -eq $want) { continue }
    $cur = [string]$p.RegistryValue[0]
    if ($numeric) {
      if ([int]$p.NumericParameterMaxValue -lt [int]$want -or [int]$p.NumericParameterMinValue -gt [int]$want) { continue }
      if ([int]$cur -ge [int]$want) { Write-Output ('M|' + $a.Name + '|' + $k); continue }
    } elseif (-not ($p.ValidRegistryValues -contains $want)) { continue }
    Write-Output ('M|' + $a.Name + '|' + $k)
    if ($cur -ne $want) { Write-Output ('P|' + $a.Name + '|' + $k + '|' + $cur + '|' + $want) }
  }
}
";

    private static (int Matched, List<string[]> Pending) Plan()
    {
        var result = Shell.RunPowerShell(PlanScript, 90000);
        var lines = result.Output.Replace("\r", "").Split('\n');
        var matched = lines.Count(l => l.StartsWith("M|", StringComparison.Ordinal));
        var pending = lines.Where(l => l.StartsWith("P|", StringComparison.Ordinal)).Select(l => l.Split('|')).Where(p => p.Length == 5).ToList();
        return (matched, pending);
    }

    public override OpState Detect()
    {
        var (matched, pending) = Plan();
        if (matched == 0) return OpState.Missing;
        return pending.Count == 0 ? OpState.On : OpState.Off;
    }

    private static void Write(IEnumerable<(string Adapter, string Keyword, string Value)> changes)
    {
        var list = changes.ToList();
        if (list.Count == 0) return;
        var body = string.Join("\n", list.Select(c => c.Adapter.Replace("'", "''") + "|" + c.Keyword + "|" + c.Value));
        var script = "$ErrorActionPreference = 'SilentlyContinue'\n$lines = @'\n" + body + "\n'@ -split \"`n\"\n" +
                     "$names = @()\n" +
                     "foreach ($l in $lines) { $f = $l.Trim().Split('|'); if ($f.Count -ne 3) { continue }\n" +
                     "  Set-NetAdapterAdvancedProperty -Name $f[0] -RegistryKeyword $f[1] -RegistryValue $f[2] -NoRestart\n" +
                     "  if ($names -notcontains $f[0]) { $names += $f[0] } }\n" +
                     "foreach ($n in $names) { Restart-NetAdapter -Name $n -Confirm:$false }";
        var r = Shell.RunPowerShell(script, 180000);
        if (r.ExitCode != 0) throw new InvalidOperationException("Nastavení síťové karty se nepodařilo změnit: " + r.Output.Trim());
    }

    public override void Apply(TweakBackup backup)
    {
        var (_, pending) = Plan();
        if (pending.Count == 0) return;

        if (!backup.Entries.ContainsKey(Key))
            backup.Entries[Key] = new OpBackup { Existed = true, Kind = "nic", Data = string.Join("\n", pending.Select(p => p[1] + "|" + p[2] + "|" + p[3])) };

        Write(pending.Select(p => (p[1], p[2], p[4])));
    }

    public override void Revert(TweakBackup backup)
    {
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
    private readonly string _classes;

    public DevicePowerOp(string classes) { _classes = classes; }

    public override string Key => "DEVPWR:" + _classes;

    private string Select =>
        "$ErrorActionPreference = 'SilentlyContinue'\n" +
        "$ids = @(Get-PnpDevice -Class " + _classes + " -PresentOnly | ForEach-Object { $_.InstanceId.ToUpperInvariant() })\n" +
        "$all = @(Get-WmiObject -Namespace root\\wmi -Class MSPower_DeviceEnable | Where-Object { $ids -contains (($_.InstanceName -replace '_\\d+$','').ToUpperInvariant()) })\n";

    private List<(string Name, bool Enabled)> Read()
    {
        var r = Shell.RunPowerShell(Select + "foreach ($d in $all) { Write-Output ('D|' + $d.InstanceName + '|' + $d.Enable) }", 90000);
        return r.Output.Replace("\r", "").Split('\n').Where(l => l.StartsWith("D|", StringComparison.Ordinal))
            .Select(l => l.Split('|')).Where(p => p.Length == 3)
            .Select(p => (p[1], p[2].Equals("True", StringComparison.OrdinalIgnoreCase))).ToList();
    }

    public override OpState Detect()
    {
        var items = Read();
        if (items.Count == 0) return OpState.Missing;
        return items.Any(i => i.Enabled) ? OpState.Off : OpState.On;
    }

    private void Set(IEnumerable<string>? onlyNames, bool value)
    {
        var filter = onlyNames == null ? "$true" : "($names -contains $d.InstanceName)";
        var names = onlyNames == null ? "" : "$names = @'\n" + string.Join("\n", onlyNames.Select(n => n.Replace("'", "''"))) + "\n'@ -split \"`n\" | ForEach-Object { $_.Trim() }\n";
        var script = Select + names +
                     "foreach ($d in $all) { if (" + filter + ") { $d.Enable = $" + (value ? "true" : "false") + "; [void]$d.psbase.Put() } }";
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
    }

    public override void Revert(TweakBackup backup)
    {
        if (!backup.Entries.TryGetValue(Key, out var saved) || !saved.Existed || saved.Data.Length == 0) return;
        Set(saved.Data.Split('\n', StringSplitOptions.RemoveEmptyEntries), true);
    }
}
