using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GasbynOptimizer.Core;

namespace GasbynOptimizer.UI;

/// <summary>Karta „Profil grafiky NVIDIA“ uvnitř seznamu optimalizací: velký přepínač úrovní a profil pro Fortnite.</summary>
internal sealed class NvProfileCard : Border
{
    private static readonly Color[] LevelColors =
    {
        Color.FromRgb(0x4A, 0x5A, 0x72),
        Color.FromRgb(0x2E, 0x9E, 0x6B),
        Color.FromRgb(0xE8, 0x64, 0x1C)
    };

    // Orientační hodnocení z 5: výkon, nízké zpoždění, kvalita obrazu.
    private static readonly int[][] Meters = { new[] { 2, 2, 5 }, new[] { 3, 4, 5 }, new[] { 5, 5, 3 } };

    private NvSwitch? _switch;
    private Tile? _fortnite;
    private Tile? _limits;
    private TextBlock? _status;
    private readonly List<Border[]> _pips = new();

    public NvProfileCard()
    {
        Loaded += (_, _) =>
        {
            if (OptimizerWindow.Current is { } window) window.NvChanged += Refresh;
            Refresh();
        };
        Unloaded += (_, _) =>
        {
            if (OptimizerWindow.Current is { } window) window.NvChanged -= Refresh;
        };
    }

    private Brush Res(string key) => (Brush)(TryFindResource(key) ?? Brushes.Gray);

    private static string LevelText(NvLevel level) => level switch
    {
        NvLevel.Moderated => "Moderated: vyvážené. Nižší zpoždění a lepší plynulost bez ztráty kvality (Ultra Low Latency, AF 16x, rBAR, Ansel vypnutý).",
        NvLevel.Maximum => "Maximum: nejvyšší výkon a nejnižší zpoždění na úkor kvality (Ultra latence, V-Sync vypnutý, maximální výkon GPU, neomezená shader cache).",
        _ => "Základní: výchozí nastavení ovladače NVIDIA."
    };

    private void Refresh()
    {
        var window = OptimizerWindow.Current;
        if (window == null) return;

        if (!window.NvReady)
        {
            Child = null;
            Background = null;
            return;
        }

        if (_switch == null) Build();

        _switch!.IsEnabled = !window.NvBusy;
        if (_switch.Index != (int)window.NvLevelNow) _switch.SetIndex((int)window.NvLevelNow);
        UpdateMeters(window.NvLevelNow);
        _status!.Text = L.T(LevelText(window.NvLevelNow)) + (window.NvNote.Length > 0 ? "\n" + window.NvNote : "");
        _fortnite!.Show(window.NvFortniteNow, !window.NvBusy, Res);
        _limits!.Show(window.NvLimitsNow, !window.NvBusy, Res, window.NvLimitsPartial);
        // Celý seznam programů je jen v pokročilém režimu.
        _limits.Description.Text = L.T(LimitsText) + (window.NvAdvanced ? "\n\n" + L.T("Nastavuje: ") + NvidiaProfiles.LimitedNames : "");
    }

    private const string LimitsText = "Chat, launchery, prohlížeče a další programy nevykreslují rychleji, než potřebují. Hry se nemění. Projeví se po restartu daného programu.";

    private sealed class Tile
    {
        public required TextBlock Description { get; init; }
        public required Border Box { get; init; }
        public required Button Switch { get; init; }
        public required TextBlock State { get; init; }
        public ToggleState Toggle { get; } = new();

        public void Show(bool on, bool enabled, Func<string, Brush> res, bool partial = false)
        {
            Switch.IsEnabled = enabled;
            Toggle.IsPartial = partial;
            Toggle.IsOn = on && !partial;
            Box.BorderBrush = res(on ? "OrangeBrush" : "BorderBrush");
            Box.Background = res(on ? "OrangeSoftBrush" : "Panel2Brush");
            State.Text = L.T(partial ? "◐ Částečně · přibyly programy, klikni pro doplnění" : on ? "● Aktivní" : "Neaktivní · klikni pro zapnutí");
            State.Foreground = res(on ? "OrangeBrush" : "MutedBrush");
        }
    }

    /// <summary>Klikací dlaždice s nadpisem, popisem, stavem a přepínačem.</summary>
    private Tile BuildTile(string title, string description, Func<OptimizerWindow, Task> toggle)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
        left.Children.Add(new TextBlock { Text = L.T(title), FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = Res("TextBrush") });
        var about = new TextBlock
        {
            Text = description, Foreground = Res("MutedBrush"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0)
        };
        left.Children.Add(about);
        var state = new TextBlock { FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 7, 0, 0) };
        left.Children.Add(state);
        row.Children.Add(left);

        var button = new Button { Style = (Style)FindResource("SwitchButton"), VerticalAlignment = VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(button, title);
        Grid.SetColumn(button, 1);
        row.Children.Add(button);

        // Klikací je celá dlaždice, nejen přepínač.
        var box = new Border
        {
            Child = row, Cursor = System.Windows.Input.Cursors.Hand, CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1), Padding = new Thickness(16, 13, 18, 13), Margin = new Thickness(0, 16, 0, 0)
        };
        var tile = new Tile { Box = box, Switch = button, State = state, Description = about };
        button.DataContext = tile.Toggle;

        async Task Run()
        {
            if (OptimizerWindow.Current is { } window) await toggle(window);
        }
        button.Click += async (_, _) => await Run();
        box.MouseLeftButtonUp += async (_, e) =>
        {
            e.Handled = true;
            await Run();
        };
        return tile;
    }

    /// <summary>Stav pro vzhled přepínače (styl SwitchButton čte IsOn a IsPartial).</summary>
    private sealed class ToggleState : System.ComponentModel.INotifyPropertyChanged
    {
        private bool _isOn;
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        private bool _isPartial;
        public bool IsPartial
        {
            get => _isPartial;
            set
            {
                if (_isPartial == value) return;
                _isPartial = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(IsPartial)));
            }
        }
        public bool IsOn
        {
            get => _isOn;
            set
            {
                if (_isOn == value) return;
                _isOn = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(IsOn)));
            }
        }
    }

    private void UpdateMeters(NvLevel level)
    {
        var empty = Res("BorderBrush");
        var fill = new SolidColorBrush(LevelColors[(int)level]);
        for (var row = 0; row < _pips.Count; row++)
            for (var i = 0; i < 5; i++)
                _pips[row][i].Background = i < Meters[(int)level][row] ? fill : empty;
    }

    private Grid MeterRow(string label, int row)
    {
        var grid = new Grid { Margin = new Thickness(0, row == 0 ? 0 : 6, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(new TextBlock { Text = L.T(label), FontSize = 12.5, Foreground = Res("MutedBrush"), VerticalAlignment = VerticalAlignment.Center });

        var pips = new StackPanel { Orientation = Orientation.Horizontal };
        var set = new Border[5];
        for (var i = 0; i < 5; i++)
        {
            set[i] = new Border { Width = 34, Height = 7, CornerRadius = new CornerRadius(3.5), Margin = new Thickness(0, 0, 5, 0) };
            pips.Children.Add(set[i]);
        }
        Grid.SetColumn(pips, 1);
        grid.Children.Add(pips);
        _pips.Add(set);
        return grid;
    }

    private void Build()
    {
        var muted = Res("MutedBrush");
        var text = Res("TextBrush");
        var body = new StackPanel();

        var title = new StackPanel { Orientation = Orientation.Horizontal };
        title.Children.Add(new TextBlock { Text = L.T("Profil grafiky NVIDIA"), FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = text });
        if (NewTracker.IsFeatureNew(242)) title.Children.Add(Badges.Pill(Badge.New));
        body.Children.Add(title);
        body.Children.Add(new TextBlock
        {
            Text = L.T("Nastaví ovladač stejně jako NVIDIA Profile Inspector. Táhni jezdec, klikni na úroveň nebo použij šipky. Původní hodnoty se zálohují a Základní je vrátí."),
            Foreground = muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0)
        });

        _switch = new NvSwitch(new[] { L.T("Základní"), "Moderated", "Maximum" }, LevelColors, Res("Panel2Brush"), Res("BorderBrush"), text, muted)
        {
            Margin = new Thickness(0, 12, 0, 16)
        };
        _switch.Selected += async index =>
        {
            if (OptimizerWindow.Current is { } window) await window.SetNvLevelAsync((NvLevel)index);
        };
        body.Children.Add(_switch);

        var meters = new StackPanel { Margin = new Thickness(2, 0, 0, 0) };
        meters.Children.Add(MeterRow("Výkon", 0));
        meters.Children.Add(MeterRow("Nízké zpoždění", 1));
        meters.Children.Add(MeterRow("Kvalita obrazu", 2));
        body.Children.Add(meters);

        _status = new TextBlock { Foreground = muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 12, 0, 0) };
        body.Children.Add(_status);

        _fortnite = BuildTile("Fortnite profil",
            L.T("Doplněk jen pro Fortnite nad zvolenou úrovní: maximální výkon GPU, neomezená shader cache, V-Sync vypnutý, nižší zpoždění."),
            window => window.ToggleNvFortniteAsync());
        body.Children.Add(_fortnite.Box);

        _limits = BuildTile("Limit FPS pro programy na pozadí", L.T(LimitsText), window => window.ToggleNvLimitsAsync());
        body.Children.Add(_limits.Box);

        Background = Res("PanelBrush");
        BorderBrush = Res("BorderBrush");
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(10);
        Padding = new Thickness(22, 20, 22, 20);
        Margin = new Thickness(0, 0, 0, 8);
        Child = body;
    }
}
