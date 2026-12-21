using System.Windows;
using System.Windows.Controls;
using GasbynOptimizer.Core;

namespace GasbynOptimizer.UI;

public partial class OptimizerWindow
{
    private readonly Dictionary<NvLevel, RadioButton> _nvLevels = new();
    private Button? _nvFortnite;
    private TextBlock? _nvStatus;
    private NvLevel _nvLevel;
    private bool _nvFortniteOn;
    private bool _nvReady;

    private static string NvLevelText(NvLevel level) => level switch
    {
        NvLevel.Moderated => "Moderated: vyvážené. Nižší zpoždění a lepší plynulost bez ztráty kvality (ultra low latency, AF 16x, rBAR, Ansel vypnutý).",
        NvLevel.Maximum => "Maximum: nejvyšší výkon a nejnižší zpoždění na úkor kvality (Ultra latence, V-Sync vypnutý, maximální výkon GPU, neomezená shader cache).",
        _ => "Základní: výchozí nastavení ovladače NVIDIA."
    };

    /// <summary>Karta s profily ovladače NVIDIA: přepínač Základní / Moderated / Maximum a profil pro Fortnite.</summary>
    private async void BuildNvidiaCard()
    {
        if (!_profile.HasGpu(GpuVendor.Nvidia)) return;

        (bool Ok, NvLevel Level, bool Fortnite) state;
        try
        {
            state = await Task.Run(() =>
            {
                var level = NvidiaProfiles.DetectLevel();
                var fortnite = false;
                try { fortnite = NvidiaProfiles.IsFortniteOn(); } catch { /* profil Fortnite nemusí v ovladači být */ }
                return (true, level, fortnite);
            });
        }
        catch (Exception ex)
        {
            Log.Write("Profily NVIDIA nejsou dostupné: " + ex.Message);
            return;
        }

        _nvLevel = state.Level;
        _nvFortniteOn = state.Fortnite;

        var body = new StackPanel();
        var title = new StackPanel { Orientation = Orientation.Horizontal };
        title.Children.Add(new TextBlock { Text = "Profil grafiky NVIDIA", Style = (Style)FindResource("SectionTitle") });
        if (NewTracker.IsFeatureNew(240)) title.Children.Add(Badges.Pill(Badge.New));
        body.Children.Add(title);
        body.Children.Add(new TextBlock
        {
            Text = "Nastaví ovladač NVIDIA stejně jako NVIDIA Profile Inspector. Původní hodnoty se zálohují, Základní je vrátí.",
            Style = (Style)FindResource("SectionText")
        });

        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 10) };
        foreach (var (level, text) in new[] { (NvLevel.Basic, "Základní"), (NvLevel.Moderated, "Moderated"), (NvLevel.Maximum, "Maximum") })
        {
            var radio = new RadioButton
            {
                Style = (Style)FindResource("ChipButton"),
                Content = text,
                GroupName = "nvlevel",
                IsChecked = level == _nvLevel,
                Margin = new Thickness(0, 0, 6, 0)
            };
            var captured = level;
            radio.Click += async (_, _) => await SetNvLevelAsync(captured);
            _nvLevels[level] = radio;
            row.Children.Add(radio);
        }
        body.Children.Add(row);

        _nvFortnite = new Button { HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(16, 7, 16, 7) };
        _nvFortnite.Click += async (_, _) => await ToggleNvFortniteAsync();
        UpdateNvFortniteButton();
        body.Children.Add(_nvFortnite);

        _nvStatus = new TextBlock
        {
            Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush"),
            FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0),
            Text = NvLevelText(_nvLevel)
        };
        body.Children.Add(_nvStatus);

        NvHost.Children.Add(new Border
        {
            Background = (System.Windows.Media.Brush)FindResource("PanelBrush"),
            BorderBrush = (System.Windows.Media.Brush)FindResource("BorderBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(20),
            Margin = new Thickness(0, 0, 0, 12),
            Child = body
        });
        L.Apply(NvHost);
        _nvReady = true;
        UpdateNvVisibility();
    }

    private void UpdateNvVisibility()
    {
        NvHost.Visibility = _nvReady && _query.IsEmpty && (_categories.Length == 0 || _categories.Contains(Catalog.NewPerformance))
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void UpdateNvFortniteButton()
    {
        if (_nvFortnite == null) return;
        _nvFortnite.Style = (Style)FindResource(_nvFortniteOn ? "PrimaryButton" : "GhostButton");
        _nvFortnite.Content = L.T(_nvFortniteOn ? "Fortnite profil: ZAPNUTO" : "Fortnite profil: VYPNUTO");
    }

    private async Task SetNvLevelAsync(NvLevel level)
    {
        if (level == _nvLevel) return;
        if (GuardBusy() || (level != NvLevel.Basic && !await EnsureRestorePointAsync()))
        {
            _nvLevels[_nvLevel].IsChecked = true;
            return;
        }

        ShowBusy("Nastavuji profil grafiky NVIDIA…");
        try
        {
            var note = await Task.Run(() => NvidiaProfiles.ApplyLevel(level));
            _nvLevel = level;
            if (_nvStatus != null) _nvStatus.Text = L.T(NvLevelText(level)) + (note.Length > 0 ? "\n" + note : "");
        }
        catch (Exception ex)
        {
            Log.Write("Profil NVIDIA selhal: " + ex);
            _nvLevels[_nvLevel].IsChecked = true;
            HideBusy();
            AppDialog.Show(this, ex.Message, "Profil grafiky NVIDIA", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { HideBusy(); }
    }

    private async Task ToggleNvFortniteAsync()
    {
        if (GuardBusy()) return;
        var want = !_nvFortniteOn;
        if (want && !await EnsureRestorePointAsync()) return;

        ShowBusy("Nastavuji profil Fortnite…");
        try
        {
            var note = await Task.Run(() => NvidiaProfiles.SetFortnite(want));
            _nvFortniteOn = want;
            UpdateNvFortniteButton();
            if (_nvStatus != null && note.Length > 0) _nvStatus.Text = note;
        }
        catch (Exception ex)
        {
            Log.Write("Profil Fortnite selhal: " + ex);
            HideBusy();
            AppDialog.Show(this, ex.Message, "Fortnite profil", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { HideBusy(); }
    }
}
