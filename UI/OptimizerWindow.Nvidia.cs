using System.Windows;
using System.Windows.Controls;
using GasbynOptimizer.Core;

namespace GasbynOptimizer.UI;

public partial class OptimizerWindow
{
    private NvSwitch? _nvSwitch;
    private Button? _nvFortnite;
    private TextBlock? _nvStatus;
    private readonly List<Border[]> _nvPips = new();
    private NvLevel _nvLevel;
    private bool _nvFortniteOn;
    private bool _nvReady;

    private static readonly System.Windows.Media.Color[] NvColors =
    {
        System.Windows.Media.Color.FromRgb(0x4A, 0x5A, 0x72),
        System.Windows.Media.Color.FromRgb(0x2E, 0x9E, 0x6B),
        System.Windows.Media.Color.FromRgb(0xE8, 0x64, 0x1C)
    };

    // Orientační hodnocení (z 5): výkon, nízké zpoždění, kvalita obrazu.
    private static readonly int[][] NvMeters =
    {
        new[] { 2, 2, 5 },
        new[] { 3, 4, 5 },
        new[] { 5, 5, 3 }
    };

    private static string NvLevelText(NvLevel level) => level switch
    {
        NvLevel.Moderated => "Moderated: vyvážené. Nižší zpoždění a lepší plynulost bez ztráty kvality (Ultra Low Latency, AF 16x, rBAR, Ansel vypnutý).",
        NvLevel.Maximum => "Maximum: nejvyšší výkon a nejnižší zpoždění na úkor kvality (Ultra latence, V-Sync vypnutý, maximální výkon GPU, neomezená shader cache).",
        _ => "Základní: výchozí nastavení ovladače NVIDIA."
    };

    private Grid NvMeterRow(string label, int row)
    {
        var grid = new Grid { Margin = new Thickness(0, row == 0 ? 0 : 6, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(new TextBlock { Text = label, FontSize = 12.5, Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush"), VerticalAlignment = VerticalAlignment.Center });

        var pips = new StackPanel { Orientation = Orientation.Horizontal };
        var set = new Border[5];
        for (var i = 0; i < 5; i++)
        {
            set[i] = new Border { Width = 34, Height = 7, CornerRadius = new CornerRadius(3.5), Margin = new Thickness(0, 0, 5, 0) };
            pips.Children.Add(set[i]);
        }
        Grid.SetColumn(pips, 1);
        grid.Children.Add(pips);
        _nvPips.Add(set);
        return grid;
    }

    private void UpdateNvMeters(NvLevel level)
    {
        var empty = (System.Windows.Media.Brush)FindResource("BorderBrush");
        var fill = new System.Windows.Media.SolidColorBrush(NvColors[(int)level]);
        for (var row = 0; row < _nvPips.Count; row++)
            for (var i = 0; i < 5; i++)
                _nvPips[row][i].Background = i < NvMeters[(int)level][row] ? fill : empty;
    }

    /// <summary>Karta s profily ovladače NVIDIA: velký přepínač Základní / Moderated / Maximum a profil pro Fortnite.</summary>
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

        var muted = (System.Windows.Media.Brush)FindResource("MutedBrush");
        var text = (System.Windows.Media.Brush)FindResource("TextBrush");
        var body = new StackPanel();

        // Hlavička
        var title = new StackPanel { Orientation = Orientation.Horizontal };
        title.Children.Add(new TextBlock { Text = "Profil grafiky NVIDIA", Style = (Style)FindResource("SectionTitle") });
        if (NewTracker.IsFeatureNew(240)) title.Children.Add(Badges.Pill(Badge.New));
        body.Children.Add(title);
        body.Children.Add(new TextBlock
        {
            Text = "Nastaví ovladač stejně jako NVIDIA Profile Inspector. Táhni jezdec nebo klikni na úroveň. Původní hodnoty se zálohují a Základní je vrátí.",
            Style = (Style)FindResource("SectionText")
        });

        // Velký přepínač
        _nvSwitch = new NvSwitch(new[] { "Základní", "Moderated", "Maximum" }, NvColors,
            (System.Windows.Media.Brush)FindResource("Panel2Brush"), (System.Windows.Media.Brush)FindResource("BorderBrush"), text, muted)
        {
            Margin = new Thickness(0, 6, 0, 16)
        };
        _nvSwitch.Selected += async index => await SetNvLevelAsync((NvLevel)index);
        _nvSwitch.Loaded += (_, _) => _nvSwitch.SetIndex((int)_nvLevel);
        body.Children.Add(_nvSwitch);

        // Orientační hodnocení úrovně
        var meters = new StackPanel { Margin = new Thickness(2, 0, 0, 0) };
        meters.Children.Add(NvMeterRow("Výkon", 0));
        meters.Children.Add(NvMeterRow("Nízké zpoždění", 1));
        meters.Children.Add(NvMeterRow("Kvalita obrazu", 2));
        body.Children.Add(meters);
        UpdateNvMeters(_nvLevel);

        _nvStatus = new TextBlock { Foreground = muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 12, 0, 0), Text = NvLevelText(_nvLevel) };
        body.Children.Add(_nvStatus);

        // Oddělovač a profil pro Fortnite
        body.Children.Add(new Border { Height = 1, Background = (System.Windows.Media.Brush)FindResource("BorderBrush"), Margin = new Thickness(0, 16, 0, 14) });

        var fortnite = new Grid();
        fortnite.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fortnite.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = new StackPanel { Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(new TextBlock { Text = "Fortnite profil", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = text });
        left.Children.Add(new TextBlock
        {
            Text = "Samostatné nastavení jen pro Fortnite: maximální výkon GPU, neomezená shader cache, V-Sync vypnutý, nižší zpoždění. Funguje nad zvolenou úrovní.",
            Foreground = muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0)
        });
        fortnite.Children.Add(left);
        _nvFortnite = new Button { VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(18, 8, 18, 8), MinWidth = 120 };
        _nvFortnite.Click += async (_, _) => await ToggleNvFortniteAsync();
        Grid.SetColumn(_nvFortnite, 1);
        fortnite.Children.Add(_nvFortnite);
        UpdateNvFortniteButton();
        body.Children.Add(fortnite);

        NvHost.Children.Add(new Border
        {
            Background = (System.Windows.Media.Brush)FindResource("PanelBrush"),
            BorderBrush = (System.Windows.Media.Brush)FindResource("BorderBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(22, 20, 22, 20),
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
        _nvFortnite.Content = L.T(_nvFortniteOn ? "ZAPNUTO" : "VYPNUTO");
    }

    private async Task SetNvLevelAsync(NvLevel level)
    {
        if (level == _nvLevel) return;
        if (GuardBusy() || (level != NvLevel.Basic && !await EnsureRestorePointAsync()))
        {
            _nvSwitch?.SetIndex((int)_nvLevel);
            return;
        }
        if (_nvSwitch != null) _nvSwitch.IsEnabled = false;

        ShowBusy("Nastavuji profil grafiky NVIDIA…");
        try
        {
            var note = await Task.Run(() => NvidiaProfiles.ApplyLevel(level));
            _nvLevel = level;
            UpdateNvMeters(level);
            if (_nvStatus != null) _nvStatus.Text = L.T(NvLevelText(level)) + (note.Length > 0 ? "\n" + note : "");
        }
        catch (Exception ex)
        {
            Log.Write("Profil NVIDIA selhal: " + ex);
            _nvSwitch?.SetIndex((int)_nvLevel);
            HideBusy();
            AppDialog.Show(this, ex.Message, "Profil grafiky NVIDIA", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            HideBusy();
            if (_nvSwitch != null) _nvSwitch.IsEnabled = true;
        }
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
