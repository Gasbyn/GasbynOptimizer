using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GasbynOptimizer.Core;

public enum Badge { None, New, Updated }

/// <summary>
/// Chytrý štítek NOVÉ / UPRAVENO. Při spuštění se porovná aktuální stav (optimalizace, aplikace, spouštěné položky, ovladače)
/// s tím, co aplikace viděla naposledy, a štítek dostane jen to, co je od posledního spuštění nové nebo se změnilo.
/// U nové funkce v rozhraní se štítek řídí číslem verze, ve které vznikla.
/// </summary>
public static class NewTracker
{
    private sealed class SeenFile
    {
        public int Rev { get; set; }
        public Dictionary<string, Dictionary<string, string>> Scopes { get; set; } = new();
    }

    private static readonly object Gate = new();
    private static SeenFile _file = new();
    private static Dictionary<string, Dictionary<string, string>> _prev = new();
    private static readonly Dictionary<string, Dictionary<string, string>> Cur = new();

    /// <summary>Číslo sestavení (poslední část verze) při předchozím spuštění, 0 = neznámé.</summary>
    public static int PreviousRev { get; private set; }

    public static int CurrentRev => Assembly.GetExecutingAssembly().GetName().Version?.Revision ?? 0;

    private static string FilePath => System.IO.Path.Combine(AppPaths.DataDir, "seen.json");

    public static void Load(string? lastSeenVersion)
    {
        lock (Gate)
        {
            try
            {
                if (File.Exists(FilePath))
                    _file = JsonSerializer.Deserialize<SeenFile>(File.ReadAllText(FilePath)) ?? new SeenFile();
            }
            catch (Exception ex) { Log.Write("Načtení seen.json selhalo: " + ex.Message); _file = new SeenFile(); }

            PreviousRev = _file.Rev;
            if (PreviousRev == 0 && !string.IsNullOrEmpty(lastSeenVersion) &&
                int.TryParse(lastSeenVersion.Split('.').Last(), out var parsed))
                PreviousRev = parsed;

            _prev = _file.Scopes.ToDictionary(p => p.Key, p => new Dictionary<string, string>(p.Value));
        }
    }

    public static string Hash(params string?[] parts)
    {
        var bytes = SHA1.HashData(Encoding.UTF8.GetBytes(string.Join("\u001f", parts.Select(p => p ?? ""))));
        return Convert.ToHexString(bytes, 0, 6);
    }

    /// <summary>Začátek načítání jednoho seznamu (smaže se jeho aktuální stav, předchozí zůstává pro porovnání).</summary>
    public static void Begin(string scope)
    {
        lock (Gate) Cur[scope] = new Dictionary<string, string>();
    }

    /// <summary>Porovná položku s tím, co se vidělo při minulém spuštění. Bez předchozího stavu (první spuštění) štítek nikdy nedává.</summary>
    public static Badge Check(string scope, string id, string fingerprint)
    {
        lock (Gate)
        {
            if (!Cur.TryGetValue(scope, out var cur)) Cur[scope] = cur = new Dictionary<string, string>();
            cur[id] = fingerprint;

            if (!_prev.TryGetValue(scope, out var prev)) return Badge.None;
            if (!prev.TryGetValue(id, out var old)) return Badge.New;
            return old == fingerprint ? Badge.None : Badge.Updated;
        }
    }

    /// <summary>Uloží aktuální stav seznamu jako „viděno“, příští spuštění bude porovnávat s ním.</summary>
    public static void Commit(string scope)
    {
        lock (Gate)
        {
            try
            {
                if (Cur.TryGetValue(scope, out var cur)) _file.Scopes[scope] = new Dictionary<string, string>(cur);
                _file.Rev = CurrentRev;
                AppPaths.EnsureDataDir();
                var temp = FilePath + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(_file), new UTF8Encoding(false));
                File.Move(temp, FilePath, true);
            }
            catch (Exception ex) { Log.Write("Uložení seen.json selhalo: " + ex.Message); }
        }
    }

    /// <summary>Nová funkce rozhraní: vznikla v sestavení novějším, než jaké uživatel měl naposledy spuštěné.</summary>
    public static bool IsFeatureNew(int rev) => PreviousRev > 0 && rev > PreviousRev && rev <= CurrentRev;
}
