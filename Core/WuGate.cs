using Microsoft.Win32;

namespace GasbynOptimizer.Core;

/// <summary>
/// Dočasně zprovozní Windows Update pro aktualizátor ovladačů, i když ho uživatel vypnul (zakázané služby, zásada
/// „Nezahrnovat ovladače“). Po skončení vrátí všechno do původního stavu. Záznam o změně se ukládá na disk, takže
/// když aplikace uprostřed spadne, vrátí se stav při dalším spuštění.
/// </summary>
public sealed class WuGate : IDisposable
{
    private static readonly string[] Services = { "wuauserv", "bits", "cryptsvc", "trustedinstaller" };
    private const string PolicyKey = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";

    private static string MarkerPath => Path.Combine(AppPaths.DataDir, "wu-restore.txt");

    private readonly List<string> _lines = new();
    private bool _disposed;

    private WuGate() { }

    public static WuGate Open()
    {
        var gate = new WuGate();
        try
        {
            AppPaths.EnsureDataDir();
            // Nejdřív se zapíše, co se bude měnit. Teprve potom se mění.
            foreach (var name in Services)
            {
                var (start, _) = ReadStart(name);
                // Služba je vypnutá pouze tehdy, když má Start=4. Při obnově použijeme
                // platnou hodnotu SCM "disabled"; "delayed-auto" není platný parametr sc config.
                if (start == 4) gate._lines.Add("svc|" + name + "|disabled");
            }
            using (var key = Registry.LocalMachine.OpenSubKey(PolicyKey, false))
                if (key?.GetValue("ExcludeWUDriversInQualityUpdate") is int v && v == 1) gate._lines.Add("pol|ExcludeWUDriversInQualityUpdate|1");

            if (gate._lines.Count == 0) return gate;
            File.WriteAllLines(MarkerPath, gate._lines);
            Log.Write("Windows Update je pro ovladače dočasně zprovozněn: " + string.Join(", ", gate._lines));

            foreach (var line in gate._lines)
            {
                var p = line.Split('|');
                if (p[0] == "svc")
                {
                    Shell.Run(Shell.System32("sc.exe"), "config \"" + p[1] + "\" start= demand", 30000);
                    Shell.Run(Shell.System32("sc.exe"), "start \"" + p[1] + "\"", 30000);
                }
                else if (p[0] == "pol")
                {
                    using var key = Registry.LocalMachine.OpenSubKey(PolicyKey, true);
                    key?.DeleteValue(p[1], false);
                }
            }
        }
        catch (Exception ex) { Log.Write("Zprovoznění Windows Update selhalo: " + ex.Message); }
        return gate;
    }

    /// <summary>Po havárii při předchozím spuštění vrátí služby a zásadu do původního stavu.</summary>
    public static void RecoverIfNeeded()
    {
        try
        {
            if (!File.Exists(MarkerPath)) return;
            Restore(File.ReadAllLines(MarkerPath));
            File.Delete(MarkerPath);
            Log.Write("Obnoven původní stav Windows Update po předchozím přerušení.");
        }
        catch (Exception ex) { Log.Write("Obnovení stavu Windows Update selhalo: " + ex.Message); }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_lines.Count == 0) return;
        try
        {
            Restore(_lines);
            if (File.Exists(MarkerPath)) File.Delete(MarkerPath);
        }
        catch (Exception ex) { Log.Write("Vrácení stavu Windows Update selhalo: " + ex.Message); }
    }

    private static void Restore(IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            var p = line.Split('|');
            if (p.Length < 3) continue;
            if (p[0] == "svc")
            {
                Shell.Run(Shell.System32("sc.exe"), "stop \"" + p[1] + "\"", 30000);
                Shell.Run(Shell.System32("sc.exe"), "config \"" + p[1] + "\" start= " + p[2], 30000);
            }
            else if (p[0] == "pol")
            {
                using var key = Registry.LocalMachine.CreateSubKey(PolicyKey, true);
                key?.SetValue(p[1], 1, RegistryValueKind.DWord);
            }
        }
    }

    private static (int? Start, bool Delayed) ReadStart(string name)
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + name, false);
        if (key == null) return (null, false);
        return (key.GetValue("Start") as int?, key.GetValue("DelayedAutostart") is int d && d == 1);
    }
}
