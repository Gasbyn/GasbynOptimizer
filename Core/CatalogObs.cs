using Microsoft.Win32;

namespace GasbynOptimizer.Core;

/// <summary>OBS Studio: méně sekání při streamu a nahrávání. Priorita procesoru je v „Priorita pro známé aplikace“.</summary>
internal static class CatalogObs
{
    private static string ObsExe => InstalledApps.ObsExe()
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "obs-studio", "bin", "64bit", "obs64.exe");

    private static bool Installed() => InstalledApps.ObsExe() != null;

    public static IReadOnlyList<Tweak> Create() => new List<Tweak>
    {
        new()
        {
            Id = "obs-run-admin", Category = Catalog.CatGaming, InstalledCheck = Installed,
            Name = "OBS Studio: spouštět jako správce",
            Description = "Jako správce si OBS u Windows vyhradí výkon grafické karty, i když hra grafiku vytíží na maximum. Méně sekání a zahozených snímků.",
            Note = "Při spuštění OBS se Windows zeptá na potvrzení. Automatické spouštění OBS se systémem pak nebude fungovat.",
            Ops = new TweakOp[]
            {
                new RegistryOp(false, @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", ObsExe, RegistryValueKind.String, "~ RUNASADMIN", null)
            }
        },
        new()
        {
            Id = "obs-gpu-preference", Category = Catalog.CatGaming, InstalledCheck = Installed,
            Name = "OBS Studio: použít výkonnou grafickou kartu",
            Description = "Řekne Windows, ať OBS běží na výkonné grafice, ne na úsporné integrované. Důležité hlavně u notebooků a počítačů se dvěma grafikami.",
            Note = "Pokud po zapnutí na notebooku zůstane záznam obrazovky černý, vypni to. Projeví se po restartu OBS.",
            Ops = new TweakOp[]
            {
                new RegistryOp(false, @"Software\Microsoft\DirectX\UserGpuPreferences", ObsExe, RegistryValueKind.String, "GpuPreference=2;", null)
            }
        }
    };
}
