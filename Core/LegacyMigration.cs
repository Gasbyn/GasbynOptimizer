namespace GasbynOptimizer.Core;

/// <summary>Přechod ze tří optimalizací pro Chrome, Brave a Edge na společnou optimalizaci všech prohlížečů.</summary>
internal static class LegacyMigration
{
    public static void Run(TweakService service)
    {
        try
        {
            var legacy = CatalogDebloat.LegacyBrowserTweaks().Where(t => service.HasBackup(t.Id)).ToList();
            if (legacy.Count == 0) return;

            foreach (var tweak in legacy) service.Revert(tweak);

            var merged = Catalog.All().FirstOrDefault(t => t.Id == "debloat-browsers");
            if (merged != null) service.Apply(merged);
            Log.Write("Optimalizace prohlížečů převedena na společnou (" + legacy.Count + " původních).");
        }
        catch (Exception ex) { Log.Write("Převod optimalizací prohlížečů selhal: " + ex.Message); }
    }
}
