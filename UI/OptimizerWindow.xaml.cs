using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Interop;
using GasbynOptimizer.Core;

namespace GasbynOptimizer.UI;

public partial class OptimizerWindow : Window
{
    private sealed record Outcome(ToggleResult Result, TweakState State);

    private readonly TweakService _service;
    private readonly ObservableCollection<TweakItem> _items = new();
    private readonly ICollectionView _view;
    private readonly ICollectionView _debloatView;
    private readonly AppSettings _settings = AppSettings.Load();

    /// <summary>Sdílené nastavení (aby okna nepřepisovala změny jedno druhému).</summary>
    internal AppSettings Settings => _settings;
    private readonly SystemProfile _profile;

    private bool _restorePointDone;
    private string _filter = "all";
    private SearchIndex.Query _query = new("");
    private bool _grouped = true;

    // Animace vjezdu karet: po změně seznamu (hledání, filtr, kategorie) karty naběhnou jedna po druhé.
    private bool _animateNext;
    private int _enterIndex;

    public OptimizerWindow(TweakService service, IReadOnlyList<Tweak> tweaks, Dictionary<string, TweakState> states, SystemProfile profile)
    {
        InitializeComponent();

        // Ovládání klávesnicí: Tab a Shift+Tab procházejí prvky, šipky se pohybují mezi nimi a mezi položkami levého panelu.
        PreviewKeyDown += OnWindowPreviewKeyDown;
        PreviewKeyUp += (_, _) => _arrowKeyDown = false;
        AddHandler(System.Windows.Controls.Primitives.ToggleButton.CheckedEvent, new RoutedEventHandler(OnRadioChecked));

        _service = service;
        _profile = profile;
        Current = this;

        var ordered = tweaks.OrderBy(t =>
        {
            var index = Array.IndexOf(Catalog.CategoryOrder, t.Category);
            return index < 0 ? int.MaxValue : index;
        });

        var orderedList = ordered.ToList();

        // Chytrý detektor: k ručně doporučeným optimalizacím přidá ty, které se hodí právě na tento počítač.
        var smart = new Dictionary<string, Advice>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var inputs = orderedList.Select(t => new AdvisorInput(
                t, states.TryGetValue(t.Id, out var st) ? st : TweakState.Off,
                service.UnsupportedReason(t, profile) == null, service.IsRecommended(t, profile)));
            foreach (var advice in Advisor.Recommend(inputs, profile, _settings.AdvancedMode, 60))
                smart[advice.Tweak.Id] = advice;
        }
        catch (Exception ex) { Log.Write("Chytrý detektor selhal: " + ex.Message); }

        NewTracker.Load(_settings.LastSeenVersion);
        NewTracker.Begin("tweak");

        foreach (var tweak in orderedList)
        {
            // Otisk se počítá z pevných údajů optimalizace (ne z textu doplněného podle tohoto PC), změna otisku = UPRAVENO.
            var badge = NewTracker.Check("tweak", tweak.Id, NewTracker.Hash(tweak.Name, tweak.Description, tweak.Note, tweak.Detail,
                tweak.Category, tweak.Rev.ToString(), string.Join("|", tweak.Ops.Select(o => o.Key))));
            var state = states.TryGetValue(tweak.Id, out var known) ? known : TweakState.Off;
            var reason = service.UnsupportedReason(tweak, profile);
            var recommended = service.IsRecommended(tweak, profile);
            if (!recommended && smart.TryGetValue(tweak.Id, out var smartAdvice))
            {
                recommended = true;
                tweak.Detail = (tweak.Detail.Length > 0 ? tweak.Detail + "\n\n" : "") + "Doporučeno pro tento počítač: " + smartAdvice.ReasonText;
            }
            var added = new TweakItem(tweak, state, reason, recommended, _settings.AdvancedMode);
            added.SetBadge(badge);
            _items.Add(added);
        }
        NewTracker.Commit("tweak");

        _view = CollectionViewSource.GetDefaultView(_items);
        _view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(TweakItem.Category)));
        _view.Filter = FilterItem;
        _animateNext = true;
        Loaded += (_, _) => Dispatcher.BeginInvoke(new Action(() => _animateNext = false), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        TweakList.ItemsSource = _view;

        // Odinstalace předinstalovaných aplikací jsou v Údržbě, v optimalizacích zůstávají jen skutečné optimalizace.
        _debloatView = new CollectionViewSource { Source = _items }.View;
        _debloatView.Filter = o => o is TweakItem t && t.Category == Catalog.NewApps && (_settings.AdvancedMode || t.IsAvailable) && (t.IsSupported || _settings.AdvancedMode);
        DebloatList.ItemsSource = _debloatView;

        var version = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText.Text = version == null
            ? ""
            : version.Build == 1 && version.Revision > 0
                ? "Verze " + version.Major + "." + version.Minor + ".b" + version.Build + "." + version.Revision
                : "Verze " + version.Major + "." + version.Minor + "." + Math.Max(version.Build, 0) + "." + Math.Max(version.Revision, 0);
        BuildNav();
        UpdateNavBadges();
        AutoRestoreCheck.IsChecked = _settings.AutoRestorePoint;
        AdvancedCheck.IsChecked = _settings.AdvancedMode;
        SyncAdvancedFilters(true);
        ShowUpdateLogCheck.IsChecked = _settings.ShowUpdateLog;
        DetailedLogCheck.IsChecked = _settings.DetailedUpdateLog;
        SystemText.Text = profile.Summary;
        SystemDetails.Text = BuildSystemDetails(profile);

        UpdateCounts();
        BuildExtras();
        LoadNvidiaState();
        Badges.ApplyFeatures(this);
        UpdateNavBadges();
        L.Apply(this);
        SourceInitialized += (_, _) => { WindowPlacement.Restore(this, _settings); EnableDarkTitleBar(); };
        Closing += (_, _) => WindowPlacement.Save(this, _settings);
        StateChanged += (_, _) => UpdateWindowState();
        WindowRoot.SizeChanged += (_, _) => ClipRoot();
    }

    /// <summary>Ořízne obsah do zaoblených rohů okna.</summary>
    private void ClipRoot()
    {
        var radius = WindowState == WindowState.Maximized ? 0 : WindowRoot.CornerRadius.TopLeft;
        WindowRoot.Clip = new System.Windows.Media.RectangleGeometry(
            new Rect(0, 0, WindowRoot.ActualWidth, WindowRoot.ActualHeight), radius, radius);
    }

    // --- vlastní horní lišta ------------------------------------------------------------------

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void UpdateWindowState()
    {
        var maximized = WindowState == WindowState.Maximized;
        MaxIcon.Visibility = maximized ? Visibility.Collapsed : Visibility.Visible;
        RestoreIcon.Visibility = maximized ? Visibility.Visible : Visibility.Collapsed;

        // Okno bez systémového rámu po maximalizaci přesahuje obrazovku o šířku rámu, proto ho odsadíme.
        WindowRoot.Margin = maximized ? SystemParameters.WindowResizeBorderThickness : new Thickness(0);
        WindowRoot.CornerRadius = new CornerRadius(maximized ? 0 : 14);
        ClipRoot();
    }

    // --- tmavý titulek okna -------------------------------------------------------------------

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private void EnableDarkTitleBar()
    {
        try
        {
            var handle = new WindowInteropHelper(this).Handle;
            var on = 1;
            DwmSetWindowAttribute(handle, 20, ref on, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE
        }
        catch
        {
            // Starší Windows tuto funkci nemají, titulek zůstane světlý.
        }
    }

    // --- navigace a filtry --------------------------------------------------------------------

    private static StackPanel NavContent(string text, string tag)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        var icon = Icons.Create<RadioButton>(Icons.ForCategory(tag), 18);
        icon.Margin = new Thickness(0, 0, 12, 0);
        icon.VerticalAlignment = VerticalAlignment.Center;
        panel.Children.Add(icon);
        panel.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        var count = Badges.Count(0);
        panel.Children.Add(count);
        NavCounts[tag] = count;
        return panel;
    }

    private static readonly Dictionary<string, Border> NavCounts = new();

    /// <summary>Čísla u položek levého panelu: kolik je tam nových nebo upravených věcí od posledního spuštění.</summary>
    private void UpdateNavBadges()
    {
        foreach (var (tag, pill) in NavCounts)
        {
            if (tag.StartsWith('#')) continue;
            var count = _items.Count(i => i.IsFresh && i.Category != Catalog.NewApps && (tag.Length == 0 || i.Category == tag));
            Badges.SetCount(pill, count);
        }
        if (NavCounts.TryGetValue("#maint", out var maint))
            Badges.SetCount(maint, _maintFresh + _items.Count(i => i.IsFresh && i.Category == Catalog.NewApps));
    }

    private int _maintFresh;

    private RadioButton AddNav(string text, string tag, bool selected)
    {
        var button = new RadioButton
        {
            Content = NavContent(text, tag),
            Tag = tag,
            GroupName = "nav",
            IsChecked = selected,
            Style = (Style)FindResource("NavButton")
        };
        button.Click += Nav_Click;
        NavPanel.Children.Add(button);
        return button;
    }

    // Levé menu je záměrně krátké. Ostatní kategorie (soukromí, aktualizace, internet atd.)
    // se zobrazují jen v položce „Všechny optimalizace“, kde jsou seskupené pod nadpisy.
    private static readonly (string Name, string[] Categories)[] NavGroups =
        Catalog.CategoryOrder.Where(c => c != Catalog.NewApps).Select(c => (c, new[] { c })).ToArray();

    private string[] _categories = Array.Empty<string>();
    private bool _showUnsupported;
    private bool _showUnavailable;

    private void ShowUnsupported_Click(object sender, RoutedEventArgs e)
    {
        _showUnsupported = ShowUnsupportedCheck.IsChecked == true;
        RefreshList();
    }

    private void PreviewChanges_Click(object sender, RoutedEventArgs e)
    {
        _settings.PreviewChanges = PreviewChangesCheck.IsChecked == true;
        _settings.Save();
    }

    private void ShowUnavailable_Click(object sender, RoutedEventArgs e)
    {
        _showUnavailable = ShowUnavailableCheck.IsChecked == true;
        RefreshList();
    }

    /// <summary>Filtry „nepodporované“ a „nedostupné“ jsou jen v pokročilém režimu a po jeho zapnutí jsou zapnuté.</summary>
    private void SyncAdvancedFilters(bool turnOn)
    {
        var advanced = _settings.AdvancedMode;
        ShowUnsupportedCheck.Visibility = advanced ? Visibility.Visible : Visibility.Collapsed;
        ShowUnavailableCheck.Visibility = advanced ? Visibility.Visible : Visibility.Collapsed;
        PreviewChangesCheck.Visibility = advanced ? Visibility.Visible : Visibility.Collapsed;
        PreviewChangesCheck.IsChecked = _settings.PreviewChanges;
        if (!advanced)
        {
            _showUnsupported = false;
            _showUnavailable = false;
        }
        else if (turnOn)
        {
            _showUnsupported = true;
            _showUnavailable = true;
        }
        ShowUnsupportedCheck.IsChecked = _showUnsupported;
        ShowUnavailableCheck.IsChecked = _showUnavailable;
        NvChanged?.Invoke();
    }

    private void BuildNav()
    {
        AddNav("Všechny optimalizace", "", true);

        foreach (var (name, _) in NavGroups)
            AddNav(name, name, false);

        NavPanel.Children.Add(new Border { Height = 1, Background = (System.Windows.Media.Brush)FindResource("BorderBrush"), Margin = new Thickness(8, 10, 8, 10) });

        var fps = AddNav("Performance Tester (brzy)", "#fps", false);
        fps.IsEnabled = false;
        AddNav("Údržba", "#maint", false);
        AddNav("Nastavení", "#settings", false);
    }

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton { Tag: string tag }) return;

        PageTweaks.Visibility = tag.StartsWith('#') ? Visibility.Collapsed : Visibility.Visible;
        PageMaintenance.Visibility = tag == "#maint" ? Visibility.Visible : Visibility.Collapsed;
        PageSettings.Visibility = tag == "#settings" ? Visibility.Visible : Visibility.Collapsed;
        if (tag == "#maint") Motion.Page(PageMaintenance);
        if (tag == "#settings") Motion.Page(PageSettings);
        if (tag.StartsWith('#')) return;

        _categories = NavGroups.FirstOrDefault(g => g.Name == tag).Categories ?? Array.Empty<string>();
        PageTitle.Text = tag.Length == 0 ? "Všechny optimalizace" : tag;
        RefreshList();
        Motion.Blink(PageTitle);
    }

    private static string BuildSystemDetails(SystemProfile p)
    {
        var lines = new List<string>
        {
            "Windows:  " + p.WindowsName + " (build " + p.Build + ")",
            "Procesor:  " + (p.CpuName.Length > 0 ? p.CpuName : "nezjištěno") +
                (p.Cores > 0 ? "  (" + p.Cores + " jader, " + p.Threads + " vláken)" : ""),
            "Grafika:  " + p.GpuText,
            "Základní deska:  " + p.BoardText + (p.BoardRevision.Length > 0 ? "  (rev. " + p.BoardRevision + ")" : ""),
            "Typ počítače:  " + p.TypeText,
            "Systémový disk:  " + p.DriveText
        };
        if (p.RamGb > 0) lines.Add("Paměť:  " + p.RamGb + " GB" + (p.RamType.Length > 0 || p.RamSpeedMhz > 0 ? "  (" + p.RamText + ")" : ""));
        lines.Add("Secure Boot:  " + p.SecureBootText);
        lines.Add("Virtualizace (VT-x/AMD-V):  " + p.VirtualizationText);
        return string.Join(Environment.NewLine, lines);
    }

    private void Filter_Click(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string tag })
        {
            _filter = tag;
            RefreshList();
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (SearchPlaceholder == null) return;
        SearchPlaceholder.Visibility = string.IsNullOrEmpty(SearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        _query = new SearchIndex.Query(SearchBox.Text);
        RefreshList();
    }

    /// <summary>Znovu sestaví seznam (filtr, hledání, kategorie) a spustí plynulý vjezd karet.</summary>
    private void RefreshList()
    {
        var searching = !_query.IsEmpty;
        using (_view.DeferRefresh())
        {
            // Při hledání se výsledky řadí podle relevance (bez rozdělení do kategorií), jinak jsou seskupené.
            if (searching == _grouped)
            {
                _view.GroupDescriptions.Clear();
                _view.SortDescriptions.Clear();
                if (searching)
                    _view.SortDescriptions.Add(new System.ComponentModel.SortDescription(nameof(TweakItem.SearchScore), System.ComponentModel.ListSortDirection.Descending));
                else
                    _view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(TweakItem.Category)));
                _grouped = !searching;
            }
        }

        _animateNext = true;
        _enterIndex = 0;
        _view.Refresh();
        UpdateNoResults();
        Dispatcher.BeginInvoke(new Action(() => _animateNext = false), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    private string? _suggestion;

    private void UpdateNoResults()
    {
        var empty = _view.IsEmpty;
        NoResults.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        TweakList.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        if (!empty) return;

        var text = SearchBox.Text.Trim();
        if (text.Length == 0)
        {
            NoResultsText.Text = "V této kategorii a filtru nic není.";
            NoResultsSuggest.Text = "";
            _suggestion = null;
            return;
        }

        NoResultsText.Text = "Nic jsem nenašel pro „" + text + "“.";
        _suggestion = SearchIndex.Suggest(_items.Select(i => i.SearchDoc), text);
        NoResultsSuggest.Text = _suggestion == null ? "Zkus jiné slovo, třeba název kategorie nebo anglický výraz." : "Mysleli jste „" + _suggestion + "“?";
        NoResultsSuggest.Cursor = _suggestion == null ? System.Windows.Input.Cursors.Arrow : System.Windows.Input.Cursors.Hand;
    }

    private void Detail_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: TweakItem item }) item.IsDetailOpen = !item.IsDetailOpen;
    }

    private void Suggest_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_suggestion == null) return;
        SearchBox.Text = _suggestion;
        SearchBox.CaretIndex = SearchBox.Text.Length;
    }

    /// <summary>Krátké „cuknutí“ karty při kliknutí a po změně stavu.</summary>
    private void PopCard(TweakItem item)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (TweakList.ItemContainerGenerator.ContainerFromItem(item) is FrameworkElement card) Motion.Pop(card);
        }), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private bool _arrowKeyDown;

    private void OnWindowPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        var key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
        var ctrl = (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0;

        if (ctrl && key == System.Windows.Input.Key.F)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
            return;
        }

        _arrowKeyDown = key is System.Windows.Input.Key.Left or System.Windows.Input.Key.Right
            or System.Windows.Input.Key.Up or System.Windows.Input.Key.Down;

        // Šipky ve vyhledávání patří textu, ostatní prvky se pohybují po sobě.
        if (key == System.Windows.Input.Key.Escape && SearchBox.IsKeyboardFocused && !string.IsNullOrEmpty(SearchBox.Text))
        {
            SearchBox.Clear();
            e.Handled = true;
        }
    }

    /// <summary>Přepínač přepnutý šipkou (kategorie vlevo, filtry) vyvolá stejnou akci jako kliknutí myší.</summary>
    private void OnRadioChecked(object sender, RoutedEventArgs e)
    {
        if (!_arrowKeyDown || e.OriginalSource is not System.Windows.Controls.RadioButton radio) return;
        radio.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, radio));
    }

    private void Card_Loaded(object sender, RoutedEventArgs e)
    {
        if (!_animateNext || sender is not FrameworkElement element) return;
        if (_enterIndex >= 16) return;
        Motion.Enter(element, _enterIndex++);
    }

    private bool FilterItem(object obj)
    {
        if (obj is not TweakItem item) return false;

        if (item.Category == Catalog.NewApps) return false;

        if (_categories.Length > 0 && Array.IndexOf(_categories, item.Category) < 0) return false;

        // Nepodporované a nedostupné optimalizace (nemají na tomto PC co měnit) se ukazují jen v pokročilém režimu a podle filtrů nad seznamem.
        if (!item.IsSupported && !(_settings.AdvancedMode && _showUnsupported)) return false;
        if (!item.IsAvailable && !(_settings.AdvancedMode && _showUnavailable)) return false;

        switch (_filter)
        {
            case "on" when !item.IsOn: return false;
            case "off" when item.IsOn: return false;
            case "rec" when !item.IsRecommended: return false;
            case "new" when !item.IsFresh: return false;
            case "exp" when !item.IsExperimental: return false;
        }

        if (_query.IsEmpty) { item.SearchScore = 0; return true; }

        item.SearchScore = SearchIndex.Score(item.SearchDoc, _query);
        return item.SearchScore > 0;
    }

    private void UpdateCounts()
    {
        var shown = _items.Where(i => i.Category != Catalog.NewApps).ToList();
        var available = shown.Count(i => i.IsAvailable && i.IsSupported && !i.IsApplyOnly);
        var on = shown.Count(i => i.IsOn && i.IsSupported && !i.IsApplyOnly);
        var unsupported = shown.Count(i => !i.IsSupported);
        _debloatView.Refresh();

        CountText.Text = "Zapnuto " + on + " z " + available + " dostupných optimalizací" +
                         (unsupported > 0 ? "  ·  " + unsupported + " nepodporovaných" : "");
    }

    private bool _toggling;

    /// <summary>Vrátí true (a řekne to uživateli), pokud právě běží jiná akce. Dvě akce naráz si překážejí a končí chybou.</summary>
    private bool GuardBusy()
    {
        if (!IsBusyNow()) return false;
        AppDialog.Show(this,
            L.English ? "Please wait until the previous action finishes." : "Počkej, až doběhne předchozí akce (optimalizace, odinstalace nebo úklid). Pak to můžeš spustit.",
            "Gasbyn Optimizer", MessageBoxButton.OK, MessageBoxImage.Information);
        return true;
    }

    // --- čekací překrytí ----------------------------------------------------------------------

    private void ShowBusy(string text)
    {
        BusyText.Text = text;
        Icons.Spin(BusySpinner, true);
        BusyOverlay.Opacity = 0;
        BusyOverlay.Visibility = Visibility.Visible;
        BusyOverlay.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
        Motion.Indeterminate(BusyTrack, BusyFill, true);
        // Okno se musí stihnout vykreslit dřív, než začne těžká práce, jinak animace začne se zpožděním.
        Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Render);
    }

    /// <summary>Určité procento postupu v čekacím okně (stahování, aktualizace).</summary>
    private void SetBusyProgress(int percent, string text)
    {
        BusyText.Text = text + " " + percent + " %";
        Motion.Indeterminate(BusyTrack, BusyFill, false);
        BusyFill.Opacity = 1;
        BusyFill.Width = Math.Max(6, BusyTrack.ActualWidth * Math.Clamp(percent, 0, 100) / 100.0);
    }

    private void HideBusy()
    {
        Icons.Spin(BusySpinner, false);
        Motion.Indeterminate(BusyTrack, BusyFill, false);
        BusyOverlay.BeginAnimation(OpacityProperty, null);
        BusyOverlay.Visibility = Visibility.Collapsed;
    }

    // --- změny optimalizací -------------------------------------------------------------------

    private async Task<bool> EnsureRestorePointAsync()
    {
        if (_restorePointDone || !_settings.AutoRestorePoint) return true;

        ShowBusy("Vytvářím bod obnovení systému… může to trvat až minutu.");
        var (ok, message) = await Task.Run(() => RestorePoint.Create());
        HideBusy();

        if (ok)
        {
            _restorePointDone = true;
            return true;
        }

        var answer = AppDialog.Show(this,
            "Bod obnovení se nepodařilo vytvořit:\n" + message + "\n\nChceš přesto pokračovat bez něj?",
            "Gasbyn Optimizer", MessageBoxButton.YesNo, MessageBoxImage.Warning);

        if (answer != MessageBoxResult.Yes) return false;

        _restorePointDone = true; // nebudeme se ptát při každé další změně
        return true;
    }

    private async Task<bool> RunToggleAsync(TweakItem item, bool enable)
    {
        if (enable && !await EnsureRestorePointAsync()) return false;

        item.IsBusy = true;
        item.SetStatus(enable ? "Zapínám…" : "Vracím…", false);

        Outcome outcome;
        try
        {
            outcome = await Task.Run(() =>
            {
                var result = enable ? _service.Apply(item.Tweak) : _service.Revert(item.Tweak);
                return new Outcome(result, _service.Scan(item.Tweak));
            });
        }
        catch (Exception ex)
        {
            Log.Write("Změna selhala (" + item.Tweak.Id + "): " + ex);
            outcome = new Outcome(new ToggleResult(false, ex.Message, false), item.State);
        }

        item.State = outcome.State;
        item.SetStatus(outcome.Result.Message, !outcome.Result.Success);
        item.IsBusy = false;

        // U plánů napájení je aktivní vždy jen jeden, ostatní se musí překreslit.
        if (item.IsApplyOnly)
        {
            foreach (var other in _items.Where(i => i.IsApplyOnly && !ReferenceEquals(i, item)).ToList())
            {
                var captured = other;
                captured.State = await Task.Run(() => _service.Scan(captured.Tweak));
            }
        }

        if (outcome.Result.Success && outcome.Result.RestartNeeded)
            RestartBanner.Visibility = Visibility.Visible;

        _view.Refresh();
        UpdateCounts();
        PopCard(item);
        return outcome.Result.Success;
    }

    private async void Toggle_Click(object sender, RoutedEventArgs e)
    {
        if (GuardBusy()) return;
        _toggling = true;
        try
        {
            if (sender is not FrameworkElement { DataContext: TweakItem item } || !item.CanToggle) return;

            var enable = !item.IsOn;
            PopCard(item);

            // Částečně zapnutá optimalizace: zeptáme se, jestli ji dokončit (zapnout), nebo vypnout.
            if (item.IsPartial && item.IsAvailable)
            {
                var pick = AppDialog.Choose(this,
                    "Tahle optimalizace je zapnutá jen částečně (část změn Windows nebo jiný program vrátil).\n\nChceš ji zapnout celou, nebo vypnout?",
                    item.Name, "Zapnout", "Vypnout");
                if (pick == MessageBoxResult.Cancel) return;
                enable = pick == MessageBoxResult.Yes;
            }

            // Pokročilý režim dovolí kliknout i na optimalizaci, která na tomto PC nemá co měnit. Není co provést.
            if (!item.IsAvailable)
            {
                item.SetStatus(TweakItem.NothingToChange, true);
                return;
            }

            if (enable && !item.IsSupported)
            {
                var answer = AppDialog.Show(this,
                    "Optimalizace „" + item.Name + "“ není podporovaná na tomto počítači.\n\n" + item.UnsupportedReason +
                    "\n\nZapnutí může být zbytečné nebo způsobit potíže. Chceš ji přesto zapnout?",
                    "Nepodporovaná optimalizace", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                if (answer != MessageBoxResult.Yes) return;
            }

            if (enable && item.Tweak.Confirm is { } confirm)
            {
                var sure = AppDialog.Show(this, confirm, item.Name, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                if (sure != MessageBoxResult.Yes) return;
            }

            // Přepnutí, které změní i jiné optimalizace, se musí potvrdit.
            if (!await ConfirmOverlapAsync(item, enable)) return;

            // Pokročilý režim: ukázat, co přesně se změní, a nechat potvrdit.
            if (_settings.AdvancedMode && _settings.PreviewChanges && !ConfirmPreview(item, enable)) return;

            // Uživatel si optimalizaci všiml a použil ji, štítek NOVÉ už nepotřebuje.
            item.SetBadge(Badge.None);
            UpdateNavBadges();

            // Zapnuto -> vrátit původní stav. Vypnuto nebo částečně -> zapnout celé.
            await RunToggleAsync(item, enable);
        }
        finally { _toggling = false; }
    }

    /// <summary>Náhled změn před použitím. Když se náhled nepodaří sestavit, nic nebrání a pokračuje se bez něj.</summary>
    private bool ConfirmPreview(TweakItem item, bool enable)
    {
        try
        {
            var lines = new List<string>();
            // U stavu „Částečně“ se ukážou jen kroky, které nejsou nastavené (je vidět, co Windows vrátil).
            var onlyMissing = enable && item.IsPartial;
            foreach (var op in item.Tweak.Ops)
            {
                try
                {
                    if (onlyMissing && op.Detect() != OpState.Off) continue;

                    foreach (var line in op.Preview(enable).Split('\n', StringSplitOptions.RemoveEmptyEntries))
                        if (!lines.Contains(line)) lines.Add(line);
                }
                catch { /* jedna operace bez náhledu nevadí */ }
            }
            if (lines.Count == 0) return true;

            const int max = 12;
            var shown = lines.Take(max).Select(l => "• " + l).ToList();
            if (lines.Count > max) shown.Add("… a dalších " + (lines.Count - max) + " změn");

            var text = (onlyMissing ? "Tyto kroky teď nejsou nastavené a zapnutím se provedou:" : enable ? "Zapnutím se provedou tyto změny:" : "Vypnutím se vrátí tyto změny:") + "\n\n" +
                       string.Join("\n", shown) + "\n\nChceš pokračovat?";
            return AppDialog.Show(this, text, item.Name, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes) == MessageBoxResult.Yes;
        }
        catch { return true; }
    }

    private async void ApplyRecommended_Click(object sender, RoutedEventArgs e)
    {
        if (GuardBusy()) return;
        _toggling = true;
        try
        {
            var targets = _items.Where(i => i.Category != Catalog.NewApps && i.IsRecommended && i.IsSupported && i.IsAvailable && !i.IsOn && !i.IsApplyOnly).ToList();
            if (targets.Count == 0)
            {
                AppDialog.Show(this, "Všechny doporučené optimalizace jsou už zapnuté.", "Gasbyn Optimizer",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirm = AppDialog.Show(this,
                "Zapnout " + targets.Count + " doporučených optimalizací?\nKaždou z nich můžeš později vypnout a vrátit původní stav.",
                "Gasbyn Optimizer", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            if (!await EnsureRestorePointAsync()) return;

            ShowBusy("Zapínám doporučené optimalizace…");
            var failed = 0;
            for (var i = 0; i < targets.Count; i++)
            {
                BusyText.Text = "Zapínám doporučené optimalizace… (" + (i + 1) + "/" + targets.Count + ")";
                if (!await RunToggleAsync(targets[i], true)) failed++;
            }
            HideBusy();

            if (failed > 0)
            {
                AppDialog.Show(this,
                    failed + " optimalizací se nepodařilo zapnout celé. Podrobnosti jsou u jednotlivých položek.",
                    "Gasbyn Optimizer", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        finally { _toggling = false; }
    }

    private async void RevertAll_Click(object sender, RoutedEventArgs e)
    {
        if (GuardBusy()) return;
        _toggling = true;
        try
        {
            var targets = _items.Where(i => i.Category != Catalog.NewApps && (i.IsOn || i.IsPartial) && !i.IsApplyOnly).ToList();
            if (targets.Count == 0)
            {
                AppDialog.Show(this, "Žádná optimalizace není zapnutá.", "Gasbyn Optimizer",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirm = AppDialog.Show(this,
                "Vrátit " + targets.Count + " optimalizací do původního stavu?",
                "Gasbyn Optimizer", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            ShowBusy("Vracím optimalizace do původního stavu…");
            for (var i = 0; i < targets.Count; i++)
            {
                BusyText.Text = "Vracím optimalizace do původního stavu… (" + (i + 1) + "/" + targets.Count + ")";
                await RunToggleAsync(targets[i], false);
            }
            HideBusy();
        }
        finally { _toggling = false; }
    }

    private void Restart_Click(object sender, RoutedEventArgs e)
    {
        var confirm = AppDialog.Show(this,
            "Počítač se restartuje za 10 sekund. Ulož si práci.\n\nRestartovat?",
            "Gasbyn Optimizer", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = Shell.System32("shutdown.exe"),
                Arguments = "/r /t 10 /c \"Gasbyn Optimizer: restart pro dokončení změn\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }
        catch (Exception ex)
        {
            AppDialog.Show(this, "Restart se nepodařilo spustit: " + ex.Message, "Gasbyn Optimizer",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void RestartToBios_Click(object sender, RoutedEventArgs e)
    {
        var confirm = AppDialog.Show(this,
            "Počítač se restartuje rovnou do nastavení BIOSu / UEFI. Ulož si práci.\n\nRestartovat?",
            "Gasbyn Optimizer", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = Shell.System32("shutdown.exe"),
                Arguments = "/r /fw /t 0",
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }
        catch (Exception ex)
        {
            AppDialog.Show(this, "Pouze počítače s UEFI podporují restart přímo do BIOSu. Chyba: " + ex.Message, "Gasbyn Optimizer",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // --- nastavení a údržba -------------------------------------------------------------------

    private void Advanced_Click(object sender, RoutedEventArgs e)
    {
        _settings.AdvancedMode = AdvancedCheck.IsChecked == true;
        _settings.Save();
        SyncAdvancedFilters(_settings.AdvancedMode);

        foreach (var item in _items)
            item.SetAdvanced(_settings.AdvancedMode);

        _view.Refresh();
        UpdateCounts();
    }

    private void ShowUpdateLog_Click(object sender, RoutedEventArgs e)
    {
        _settings.ShowUpdateLog = ShowUpdateLogCheck.IsChecked == true;
        _settings.Save();
    }

    private void DetailedLog_Click(object sender, RoutedEventArgs e)
    {
        _settings.DetailedUpdateLog = DetailedLogCheck.IsChecked == true;
        _settings.Save();
    }

    private void OpenUpdateLog_Click(object sender, RoutedEventArgs e)
    {
        new UpdateLogWindow(_settings, UpdateLogWindow.CurrentVersion()) { Owner = this }.ShowDialog();
        ShowUpdateLogCheck.IsChecked = _settings.ShowUpdateLog;
    }

    internal void SyncUpdateLogSettings() => ShowUpdateLogCheck.IsChecked = _settings.ShowUpdateLog;

    private void AutoRestore_Click(object sender, RoutedEventArgs e)
    {
        _settings.AutoRestorePoint = AutoRestoreCheck.IsChecked == true;
        _settings.Save();
    }

    private async void CreateRestorePoint_Click(object sender, RoutedEventArgs e)
    {
        if (GuardBusy()) return;
        ShowBusy("Vytvářím bod obnovení systému… může to trvat až minutu.");
        var (ok, message) = await Task.Run(() => RestorePoint.Create());
        HideBusy();

        if (ok) _restorePointDone = true;

        AppDialog.Show(this, message, "Gasbyn Optimizer", MessageBoxButton.OK,
            ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void ShowTerms_Click(object sender, RoutedEventArgs e) => new TermsWindow(false) { Owner = this }.ShowDialog();

    private void DiscordServer_Click(object sender, RoutedEventArgs e) => SupportLinks.Open(SupportLinks.Server);

    private void DiscordChat_Click(object sender, RoutedEventArgs e) => SupportLinks.Open(SupportLinks.Chat);

    private void DiscordRatings_Click(object sender, RoutedEventArgs e) => SupportLinks.Open(SupportLinks.Ratings);

    private void DiscordChanges_Click(object sender, RoutedEventArgs e) => SupportLinks.Open(SupportLinks.Changes);

    private async void CleanTemp_Click(object sender, RoutedEventArgs e)
    {
        if (GuardBusy()) return;
        ShowBusy("Čistím dočasné a systémové soubory…");
        var (bytes, files) = await Task.Run(() => Maintenance.CleanTemp());
        HideBusy();

        MaintenanceResult.Text = "Smazáno " + files + " souborů, uvolněno " + (bytes / 1024 / 1024) + " MB.";
    }

    private async void DeepClean_Click(object sender, RoutedEventArgs e)
    {
        if (GuardBusy()) return;
        var components = DeepComponents.IsChecked == true;
        var drivers = DeepDrivers.IsChecked == true;
        var languages = DeepLanguages.IsChecked == true;
        if (!components && !drivers && !languages)
        {
            DeepResult.Text = "Vyber aspoň jednu položku.";
            return;
        }

        if (languages)
        {
            var answer = AppDialog.Show(this,
                "Odebrat jazykové balíčky, které nepoužíváš?\n\nOdeberou se jen jazyky mimo tvůj seznam jazyků a jazyka systému. Vrátit je jde jen znovu přidáním v nastavení Windows.",
                "Jazykové prostředky", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (answer != MessageBoxResult.Yes) return;
        }

        ShowBusy("Čistím disk… úklid součástí Windows může trvat i několik minut.");
        var result = await Task.Run(() => Maintenance.DeepClean(components, drivers, languages));
        HideBusy();

        DeepResult.Text = "Hotovo (" + result.Summary + "). Uvolněno přibližně " + (result.Bytes / 1024 / 1024) + " MB.";
        Motion.Pop(DeepResult);
    }

    private async void FlushDns_Click(object sender, RoutedEventArgs e)
    {
        if (GuardBusy()) return;
        var ok = await Task.Run(() => Maintenance.FlushDns());
        MaintenanceResult.Text = ok ? "Mezipaměť DNS byla vyprázdněna." : "Mezipaměť DNS se nepodařilo vyprázdnit.";
    }

    private void OpenData_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            AppPaths.EnsureDataDir();
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = "\"" + AppPaths.DataDir + "\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            AppDialog.Show(this, "Složku se nepodařilo otevřít: " + ex.Message, "Gasbyn Optimizer",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
