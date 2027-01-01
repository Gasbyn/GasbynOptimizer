using System.Globalization;
using System.Text.RegularExpressions;

namespace GasbynOptimizer.Core;

/// <summary>Jedno zapnutí nebo vrácení optimalizace v minulosti.</summary>
public sealed record TweakChange(DateTime When, string Id, bool Enabled);

/// <summary>Historie změn se čte z log.txt, takže zahrnuje i změny provedené staršími verzemi.</summary>
public static class TweakHistory
{
    private static readonly Regex Line = new(
        @"^(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d)  ([a-z0-9][a-z0-9\-]*) (zapnuto|vráceno do původního stavu)( \(s chybami: \d+\))?\s*$",
        RegexOptions.Compiled);

    public static List<TweakChange> Read()
    {
        var list = new List<TweakChange>();
        try
        {
            if (!File.Exists(AppPaths.LogPath)) return list;
            foreach (var line in File.ReadLines(AppPaths.LogPath))
            {
                var m = Line.Match(line);
                if (m.Success && DateTime.TryParseExact(m.Groups[1].Value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out var when))
                    list.Add(new TweakChange(when, m.Groups[2].Value, m.Groups[3].Value == "zapnuto"));
            }
        }
        catch (Exception ex) { Log.Write("Historii změn se nepodařilo přečíst: " + ex.Message); }
        return list;
    }
}

public sealed record RestorePointInfo(int Number, string Description, DateTime When, string Type);

public static class RestorePoints
{
    /// <summary>Body obnovení Windows od nejnovějšího. Vrací null, když je nejde přečíst (např. vypnutá ochrana systému).</summary>
    public static List<RestorePointInfo>? List()
    {
        try
        {
            using var searcher = new System.Management.ManagementObjectSearcher(@"root\default",
                "SELECT SequenceNumber, Description, CreationTime, RestorePointType FROM SystemRestore");
            var result = new List<RestorePointInfo>();
            foreach (var item in searcher.Get())
            {
                int.TryParse(item["SequenceNumber"]?.ToString(), out var number);
                int.TryParse(item["RestorePointType"]?.ToString(), out var type);
                var when = System.Management.ManagementDateTimeConverter.ToDateTime(item["CreationTime"]?.ToString() ?? "");
                var typeText = type switch
                {
                    0 => "instalace aplikace",
                    1 => "odinstalace aplikace",
                    7 => "bod před obnovením",
                    10 => "instalace ovladače",
                    12 => "změna nastavení",
                    13 => "zrušená operace",
                    16 => "ruční bod",
                    _ => "systémový bod"
                };
                result.Add(new RestorePointInfo(number, item["Description"]?.ToString() ?? "", when, typeText));
            }
            return result.OrderByDescending(p => p.When).ToList();
        }
        catch (Exception ex)
        {
            Log.Write("Body obnovení se nepodařilo načíst: " + ex.Message);
            return null;
        }
    }
}
