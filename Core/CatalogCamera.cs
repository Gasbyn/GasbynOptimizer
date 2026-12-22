namespace GasbynOptimizer.Core;

/// <summary>Kamera: úplné vypnutí podpory kamer (služby, zásada i přístup aplikací).</summary>
internal static class CatalogCamera
{
    private const string Consent = @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam";

    public static IReadOnlyList<Tweak> Create()
    {
        return new List<Tweak>
        {
            new()
            {
                Id = "camera-support-off", Category = Catalog.CatServices, Experimental = true, RequiresRestart = true,
                Name = "Kamera: vypnout podporu kamer",
                Description = "Vypne službu sdílení kamery (Windows Camera Frame Server) zakáže kamery ve Windows i přístup aplikací ke kameře. Méně procesů na pozadí a žádný přístup ke kameře.",
                Note = "Experimentální: kamera přestane fungovat ve všech programech (Discord, Zoom, OBS, Teams). Vyžaduje restart.",
                Ops = new TweakOp[]
                {
                    Catalog.Service("FrameServer", "demand"),
                    Catalog.Service("FrameServerMonitor", "demand"),
                    Catalog.Hklm(@"SOFTWARE\Policies\Microsoft\Camera", "AllowCamera", 0, null),
                    Catalog.HklmStr(Consent, "Value", "Deny", "Allow"),
                    Catalog.HkcuStr(Consent, "Value", "Deny", "Allow")
                }
            }
        };
    }
}
