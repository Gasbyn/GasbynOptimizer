using System.Windows;
using GasbynOptimizer.Core;

namespace GasbynOptimizer.UI;

public partial class OptimizerWindow
{
    /// <summary>
    /// Některé optimalizace mají společné kroky (např. „Vypnout Windows Update úplně“ a „Windows Update jen ručně“).
    /// Když by přepnutí změnilo i stav jiných, zeptáme se předem a vyjmenujeme je.
    /// </summary>
    private async Task<bool> ConfirmOverlapAsync(TweakItem item, bool enable)
    {
        var others = _items.Where(i => !ReferenceEquals(i, item) && !i.IsApplyOnly && i.IsAvailable)
            .Select(i => i.Tweak).ToList();
        var affected = await Task.Run(() => FindAffected(item.Tweak, others, enable));
        if (affected.Count == 0) return true;

        const int max = 10;
        var list = string.Join("\n", affected.Take(max).Select(a => "• " + a));
        if (affected.Count > max) list += "\n… a další (" + (affected.Count - max) + ")";

        var text = (enable ? "Zapnutím" : "Vypnutím") + " „" + item.Name + "“ se změní i tyto optimalizace, protože mají společné kroky:\n\n" +
                   list + "\n\nChceš pokračovat?";
        return AppDialog.Show(this, text, item.Name, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes) == MessageBoxResult.Yes;
    }

    private static List<string> FindAffected(Tweak tweak, IReadOnlyList<Tweak> others, bool enable)
    {
        var mine = new Dictionary<string, TweakOp>(StringComparer.OrdinalIgnoreCase);
        foreach (var op in tweak.Ops) mine.TryAdd(op.Key, op);

        var result = new List<string>();
        foreach (var other in others)
        {
            if (!other.Ops.Any(o => mine.ContainsKey(o.Key))) continue;
            try
            {
                int onBefore = 0, onAfter = 0, total = 0;
                var changes = false;
                foreach (var op in other.Ops)
                {
                    var state = op.Detect();
                    if (state == OpState.Missing) continue;
                    var before = state == OpState.On;
                    var after = before;

                    if (mine.TryGetValue(op.Key, out var my))
                    {
                        // Vypnutí vrací společný krok. Zapnutí ho nastaví; pokud ho druhá optimalizace
                        // má nastavený jinak než tahle, o své nastavení přijde.
                        if (!enable) after = false;
                        else if (my.Detect() == OpState.Off) after = !before;
                    }

                    total++;
                    if (before) onBefore++;
                    if (after) onAfter++;
                    if (before != after) changes = true;
                }

                if (!changes) continue;
                var outcome = onAfter == total ? "zapne se" : onAfter == 0 ? "vypne se" : "bude zapnutá jen částečně";
                result.Add(other.Name + " – " + outcome);
            }
            catch (Exception ex)
            {
                Log.Write("Kontrola společných kroků selhala (" + other.Id + "): " + ex.Message);
            }
        }
        return result;
    }
}
