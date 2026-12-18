using System.Text.RegularExpressions;

namespace GasbynOptimizer.Core;

public sealed record InstalledDriver(string Name, string Manufacturer, string Class, string Version, string Date, string HardwareId)
{
    public DateTime? DateValue => DateTime.TryParse(Date, System.Globalization.CultureInfo.InvariantCulture,
        System.Globalization.DateTimeStyles.None, out var d) ? d : null;

    public int AgeYears => DateValue is { } d ? (int)((DateTime.Now - d).TotalDays / 365.25) : 0;

    /// <summary>Nižší číslo = důležitější (grafika, síť, zvuk, čipová sada).</summary>
    public int Priority => Class.ToUpperInvariant() switch
    {
        "DISPLAY" => 0,
        "NET" => 1,
        "MEDIA" => 2,
        "BLUETOOTH" => 3,
        "SYSTEM" => 4,
        "USB" => 5,
        "HDC" or "SCSIADAPTER" => 6,
        _ => 9
    };
}

/// <summary>Seznam nainstalovaných ovladačů z Windows (bez Windows Update a bez internetu).</summary>
public static class DriverInventory
{
    public static List<InstalledDriver> List()
    {
        const string script = @"
$ErrorActionPreference = 'SilentlyContinue'
Get-CimInstance Win32_PnPSignedDriver | Where-Object { $_.DeviceName -and $_.DriverVersion } | ForEach-Object {
    $d = ''
    try { $d = ([datetime]$_.DriverDate).ToString('yyyy-MM-dd') } catch { }
    'INS|' + $_.DeviceName + '|' + $_.Manufacturer + '|' + $_.DeviceClass + '|' + $_.DriverVersion + '|' + $d + '|' + $_.HardWareID
}
'END'";
        var result = Shell.RunPowerShell(script, 120000);
        var list = new List<InstalledDriver>();
        foreach (var raw in result.Output.Replace("\r", "").Split('\n'))
        {
            var line = raw.Trim();
            if (!line.StartsWith("INS|", StringComparison.Ordinal)) continue;
            var p = line.Split('|');
            if (p.Length < 7) continue;
            list.Add(new InstalledDriver(p[1], p[2], p[3], p[4], p[5], p[6]));
        }
        return list;
    }

    private static readonly Regex VersionRegex = new(@"\d+(\.\d+){2,}", RegexOptions.Compiled);

    /// <summary>Verze, kterou obsahuje název ovladače z Windows Update (např. „NVIDIA - Display - 31.0.15.5222“).</summary>
    public static string VersionFromTitle(string title) => VersionRegex.Match(title).Value;
}
