using System.Windows;
using GasbynOptimizer.Core;

namespace GasbynOptimizer.UI;

/// <summary>Stav a akce profilů grafiky NVIDIA. Samotná karta je v seznamu optimalizací (NvProfileCard).</summary>
public partial class OptimizerWindow
{
    internal static OptimizerWindow? Current { get; private set; }

    private NvLevel _nvLevel;
    private bool _nvFortniteOn;
    private bool _nvLimitsOn;
    private bool _nvLimitsPartial;
    private bool _nvReady;
    private bool _nvBusy;

    internal NvLevel NvLevelNow => _nvLevel;
    internal bool NvFortniteNow => _nvFortniteOn;
    internal bool NvLimitsNow => _nvLimitsOn;
    internal bool NvLimitsPartial => _nvLimitsPartial;
    internal bool NvAdvanced => _settings.AdvancedMode;
    internal bool NvReady => _nvReady;
    internal bool NvBusy => _nvBusy;

    /// <summary>Změnil se stav profilů (načtení, nastavení, chyba). Karta se podle toho překreslí.</summary>
    internal event Action? NvChanged;

    private async void LoadNvidiaState()
    {
        if (!_profile.HasGpu(GpuVendor.Nvidia)) return;

        try
        {
            var state = await Task.Run(() =>
            {
                var level = NvidiaProfiles.LoadLevel();
                var fortnite = (On: false, Reset: false);
                try { fortnite = NvidiaProfiles.LoadFortnite(); } catch { /* profil Fortnite nemusí v ovladači být */ }
                var limits = (On: false, Partial: false);
                try { limits = NvidiaProfiles.LoadLimits(); } catch (Exception ex) { Log.Write("Limity FPS nešly ověřit: " + ex.Message); }
                return (level, fortnite, limits);
            });
            _nvLimitsOn = state.limits.On;
            _nvLimitsPartial = state.limits.Partial;
            _nvLevel = state.level.Level;
            _nvFortniteOn = state.fortnite.On;
            if (state.level.Reset || state.fortnite.Reset)
                NvNote = L.T("Ovladač NVIDIA mezitím nastavení vrátil (třeba po aktualizaci). Zapni ho znovu.");
            _nvReady = true;
        }
        catch (Exception ex)
        {
            Log.Write("Profily NVIDIA nejsou dostupné: " + ex.Message);
        }

        NvChanged?.Invoke();
    }

    internal async Task SetNvLevelAsync(NvLevel level)
    {
        if (level == _nvLevel || _nvBusy) { NvChanged?.Invoke(); return; }
        if (GuardBusy() || (level != NvLevel.Basic && !await EnsureRestorePointAsync()))
        {
            NvChanged?.Invoke();
            return;
        }

        _nvBusy = true;
        NvChanged?.Invoke();
        ShowBusy("Nastavuji profil grafiky NVIDIA…");
        string? error = null;
        string note = "";
        try
        {
            note = await Task.Run(() => NvidiaProfiles.ApplyLevel(level));
            _nvLevel = level;
        }
        catch (Exception ex)
        {
            Log.Write("Profil NVIDIA selhal: " + ex);
            error = ex.Message;
        }
        finally
        {
            HideBusy();
            _nvBusy = false;
        }

        NvNote = note;
        NvChanged?.Invoke();
        if (error != null)
            AppDialog.Show(this, error, "Profil grafiky NVIDIA", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    internal string NvNote { get; private set; } = "";

    internal async Task ToggleNvFortniteAsync()
    {
        if (_nvBusy || GuardBusy()) { NvChanged?.Invoke(); return; }
        var want = !_nvFortniteOn;
        if (want && !await EnsureRestorePointAsync()) { NvChanged?.Invoke(); return; }

        _nvBusy = true;
        NvChanged?.Invoke();
        ShowBusy("Nastavuji profil Fortnite…");
        string? error = null;
        try
        {
            NvNote = await Task.Run(() => NvidiaProfiles.SetFortnite(want));
            _nvFortniteOn = want;
        }
        catch (Exception ex)
        {
            Log.Write("Profil Fortnite selhal: " + ex);
            error = ex.Message;
        }
        finally
        {
            HideBusy();
            _nvBusy = false;
        }

        NvChanged?.Invoke();
        if (error != null)
            AppDialog.Show(this, error, "Fortnite profil", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    internal async Task ToggleNvLimitsAsync()
    {
        if (_nvBusy || GuardBusy()) { NvChanged?.Invoke(); return; }
        var want = !_nvLimitsOn || _nvLimitsPartial;  // částečné se kliknutím doplní
        if (want && !await EnsureRestorePointAsync()) { NvChanged?.Invoke(); return; }

        _nvBusy = true;
        NvChanged?.Invoke();
        ShowBusy("Nastavuji limity FPS pro programy…");
        string? error = null;
        try
        {
            NvNote = await Task.Run(() => NvidiaProfiles.SetLimits(want));
            _nvLimitsOn = want;
            _nvLimitsPartial = false;
        }
        catch (Exception ex)
        {
            Log.Write("Limity FPS selhaly: " + ex);
            error = ex.Message;
        }
        finally
        {
            HideBusy();
            _nvBusy = false;
        }

        NvChanged?.Invoke();
        if (error != null)
            AppDialog.Show(this, error, "Limit FPS", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
