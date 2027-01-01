using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GasbynOptimizer.Core;

namespace GasbynOptimizer.UI;

/// <summary>Stránka Vrácení změn, ovládání karty Tento počítač a oprava zapnutých nepodporovaných optimalizací.</summary>
public partial class OptimizerWindow
{
    private ScrollViewer _pageRestore = null!;
    private StackPanel _restorePoints = null!;
    private StackPanel _restoreChanges = null!;
    private StackPanel _restoreResets = null!;
    private TextBlock _resetResult = null!;
    private bool _offeringFix;

    private TextBlock Muted(string text, double bottom = 10) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        FontSize = 12.5,
        Foreground = (Brush)FindResource("MutedBrush"),
        Margin = new Thickness(0, 0, 0, bottom)
    };

    private void BuildRestorePage()
    {
        _pageRestore = MakePage("Vrácení změn", out var root);

        var tabs = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        _restorePoints = new StackPanel();
        _restoreChanges = new StackPanel { Visibility = Visibility.Collapsed };
        _restoreResets = new StackPanel { Visibility = Visibility.Collapsed };

        void Show(StackPanel page)
        {
            foreach (var p in new[] { _restorePoints, _restoreChanges, _restoreResets })
                p.Visibility = p == page ? Visibility.Visible : Visibility.Collapsed;
        }

        tabs.Children.Add(MakeChip("Body obnovení", "points", "rtab", true, (_, _) => Show(_restorePoints)));
        tabs.Children.Add(MakeChip("Změny optimalizací", "changes", "rtab", false, (_, _) => Show(_restoreChanges)));
        tabs.Children.Add(MakeChip("Reset", "reset", "rtab", false, (_, _) => Show(_restoreResets)));
        root.Children.Add(tabs);
        root.Children.Add(_restorePoints);
        root.Children.Add(_restoreChanges);
        root.Children.Add(_restoreResets);

        BuildResets();
        ((Panel)PageTweaks.Parent).Children.Insert(((Panel)PageTweaks.Parent).Children.IndexOf(PageTweaks) + 1, _pageRestore);
    }

    private void ShowRestorePage()
    {
        Motion.Page(_pageRestore);
        RenderChanges();
        _ = LoadRestorePointsAsync();
    }

    private async Task LoadRestorePointsAsync()
    {
        _restorePoints.Children.Clear();

        var top = new WrapPanel();
        top.Children.Add(GhostButton("Vytvořit bod obnovení teď", CreateRestorePoint_Click));
        top.Children.Add(GhostButton("Otevřít Obnovení systému", (_, _) => OpenSystemRestore()));
        top.Children.Add(GhostButton("Obnovit seznam", async (_, _) => await LoadRestorePointsAsync()));
        _restorePoints.Children.Add(top);

        var status = Muted("Načítám body obnovení…");
        _restorePoints.Children.Add(status);

        var points = await Task.Run(RestorePoints.List);
        var history = await Task.Run(TweakHistory.Read);

        if (points == null || points.Count == 0)
        {
            status.Text = points == null
                ? "Body obnovení se nepodařilo načíst. Nejspíš je vypnutá Ochrana systému."
                : "Zatím tu není žádný bod obnovení.";
            return;
        }
        status.Text = "Bodů obnovení: " + points.Count + ". U každého vidíš, co se od té doby v optimizeru zapnulo a dá se tady vrátit.";

        foreach (var point in points)
        {
            var card = MakeCard(point.When.ToString("d. M. yyyy  H:mm"),
                (point.Description.Length > 0 ? point.Description : "Bez popisu") + "  ·  " + point.Type + "  ·  č. " + point.Number,
                out var body, 8);

            // Poslední akce po vytvoření bodu je „zapnuto“ a optimalizace je pořád zapnutá.
            var changed = history.Where(h => h.When >= point.When).GroupBy(h => h.Id)
                .Where(g => g.Last().Enabled).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var items = _items.Where(i => changed.Contains(i.Tweak.Id) && !i.IsApplyOnly && (i.IsOn || i.IsPartial)).ToList();

            if (items.Count == 0)
                body.Children.Add(Muted("Od tohoto bodu není v optimizeru co vracet."));
            else
            {
                var names = string.Join("\n", items.Take(8).Select(i => "• " + i.Name));
                if (items.Count > 8) names += "\n… a dalších " + (items.Count - 8);
                body.Children.Add(Muted(names));
            }

            var buttons = new WrapPanel();
            if (items.Count > 0)
                buttons.Children.Add(GhostButton("Vrátit tyto optimalizace (" + items.Count + ")", async (_, _) =>
                {
                    await RevertItemsAsync(items, "Vrátit " + items.Count + " optimalizací do původního stavu?");
                    await LoadRestorePointsAsync();
                }));
            buttons.Children.Add(GhostButton("Obnovit celý Windows k tomuto bodu…", (_, _) =>
            {
                AppDialog.Show(this, "Otevře se Obnovení systému Windows. Vyber bod ze dne " + point.When.ToString("d. M. yyyy H:mm") +
                    " (č. " + point.Number + "). Počítač se při obnovení restartuje.", "Obnovení systému", MessageBoxButton.OK, MessageBoxImage.Information);
                OpenSystemRestore();
            }));
            body.Children.Add(buttons);
            _restorePoints.Children.Add(card);
        }
    }

    private void OpenSystemRestore()
    {
        try { Process.Start(new ProcessStartInfo { FileName = Shell.System32("rstrui.exe"), UseShellExecute = true }); }
        catch (Exception ex)
        {
            AppDialog.Show(this, "Obnovení systému se nepodařilo otevřít: " + ex.Message, "Obnovení systému", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void RenderChanges()
    {
        _restoreChanges.Children.Clear();
        var on = _items.Where(i => !i.IsApplyOnly && !i.IsNvCard && (i.IsOn || i.IsPartial) && _service.HasBackup(i.Tweak.Id)).ToList();
        var history = TweakHistory.Read();
        var last = history.Where(h => h.Enabled).GroupBy(h => h.Id).ToDictionary(g => g.Key, g => g.Last().When, StringComparer.OrdinalIgnoreCase);

        _restoreChanges.Children.Add(Muted(on.Count == 0
            ? "Optimizer teď nemá zapnuté nic, co by šlo vrátit."
            : "Zapnuto optimizerem: " + on.Count + ". Každou můžeš vrátit zvlášť, nebo všechny najednou."));
        var buttons = new WrapPanel();
        buttons.Children.Add(GhostButton("Vrátit všechny", async (_, _) =>
        {
            await RevertItemsAsync(on, "Vrátit všech " + on.Count + " optimalizací do původního stavu?");
            RenderChanges();
        }));
        buttons.Children.Add(GhostButton("Zkontrolovat nepodporované", async (_, _) =>
        {
            await OfferUnsupportedFixAsync(true, true);
            RenderChanges();
        }));
        _restoreChanges.Children.Add(buttons);

        foreach (var item in on.OrderByDescending(i => last.TryGetValue(i.Tweak.Id, out var w) ? w : DateTime.MinValue))
        {
            var when = last.TryGetValue(item.Tweak.Id, out var time) ? "Zapnuto " + time.ToString("d. M. yyyy H:mm") : "Datum zapnutí není známé";
            var card = MakeCard(item.Name, when + "  ·  " + item.Category + (item.IsPartial ? "  ·  jen částečně" : ""), out var body, 8);
            var captured = item;
            body.Children.Add(GhostButton("Vrátit", async (_, _) =>
            {
                await RevertItemsAsync(new List<TweakItem> { captured }, "Vrátit „" + captured.Name + "“ do původního stavu?");
                RenderChanges();
            }));
            _restoreChanges.Children.Add(card);
        }
    }

    private async Task RevertItemsAsync(List<TweakItem> items, string question)
    {
        if (items.Count == 0 || GuardBusy()) return;
        if (AppDialog.Show(this, question, "Vrácení změn", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _toggling = true;
        try
        {
            ShowBusy("Vracím změny…");
            var failed = 0;
            for (var i = 0; i < items.Count; i++)
            {
                BusyText.Text = "Vracím změny… (" + (i + 1) + "/" + items.Count + ")";
                if (!await RunToggleAsync(items[i], false)) failed++;
            }
            HideBusy();
            if (failed > 0)
                AppDialog.Show(this, failed + " změn se nepodařilo vrátit celé. Podrobnosti jsou u položek.", "Vrácení změn",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { _toggling = false; }
    }

    private void BuildResets()
    {
        _resetResult = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Foreground = (Brush)FindResource("GreenBrush") };
        _restoreResets.Children.Add(Muted("Opravy pro situace, kdy se něco pokazí. Reset nejde vrátit zpět, před každým se zeptáme."));
        _restoreResets.Children.Add(_resetResult);

        foreach (var group in Resets.All().GroupBy(a => a.Group))
        {
            _restoreResets.Children.Add(new TextBlock
            {
                Text = group.Key, FontSize = 12, FontWeight = FontWeights.Bold,
                Foreground = (Brush)FindResource("OrangeBrush"), Margin = new Thickness(2, 14, 0, 0)
            });
            foreach (var action in group)
            {
                var card = MakeCard(action.Title, action.Description, out var body, 8);
                var captured = action;
                var result = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Visibility = Visibility.Collapsed };
                body.Children.Add(GhostButton("Spustit", async (_, _) => await RunResetAsync(captured, result)));
                body.Children.Add(result);
                _restoreResets.Children.Add(card);
            }
        }
    }

    private async Task RunResetAsync(ResetAction action, TextBlock output)
    {
        if (GuardBusy()) return;
        if (AppDialog.Show(this, action.Confirm, action.Title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;

        _toggling = true;
        try
        {
            if (!await EnsureRestorePointAsync()) return;
            ShowBusy(action.Title + "…");
            var (ok, message) = await Task.Run(() =>
            {
                try { return action.Run(); }
                catch (Exception ex) { return (false, "Nepodařilo se: " + ex.Message); }
            });
            Log.Write("Reset „" + action.Title + "“: " + message);
            await RescanAsync();
            HideBusy();

            output.Text = message;
            output.Foreground = (Brush)FindResource(ok ? "GreenBrush" : "RedBrush");
            output.Visibility = Visibility.Visible;
            if (ok && action.Restart) RestartBanner.Visibility = Visibility.Visible;
        }
        finally { _toggling = false; }
    }

    /// <summary>Po resetu se znovu zjistí stav všech optimalizací.</summary>
    private async Task RescanAsync()
    {
        var items = _items.ToList();
        var states = await Task.Run(() => _service.ScanAll(items.Select(i => i.Tweak).ToList(), null));
        foreach (var item in items)
            if (states.TryGetValue(item.Tweak.Id, out var state)) item.State = state;
        _view.Refresh();
        UpdateCounts();
    }

    // --- zapnuté nepodporované optimalizace -----------------------------------------------------

    /// <summary>
    /// Bez pokročilého režimu nemají být zapnuté žádné nepodporované optimalizace. Když jsou, nabídne se jejich úprava.
    /// </summary>
    private async Task OfferUnsupportedFixAsync(bool askAgain, bool tellWhenFine = false)
    {
        if (_offeringFix || IsBusyNow()) return;
        if (_settings.AdvancedMode)
        {
            if (tellWhenFine)
                AppDialog.Show(this, "Máš zapnutý pokročilý režim, ve kterém jsou nepodporované optimalizace povolené. Pro kontrolu ho vypni v Nastavení.",
                    "Nepodporované optimalizace", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var turnOff = new List<(TweakItem Item, string Reason)>();
        var switchPlan = new List<TweakItem>();
        foreach (var item in _items.Where(i => !i.IsNvCard))
        {
            var active = item.IsOn || (item.IsPartial && _service.HasBackup(item.Tweak.Id));
            if (!active) continue;

            if (item.IsApplyOnly)
            {
                if (item.IsSupported) continue;
                var right = _items.FirstOrDefault(i => i.IsApplyOnly && i.IsSupported && i.Category == item.Category && i.Tweak.Id.StartsWith("powerplan-"));
                if (right != null) switchPlan.Add(right);
            }
            else if (!item.IsSupported)
                turnOff.Add((item, item.UnsupportedReason ?? ""));
            else if (item.Tweak.Id == "sysmain-all" && _profile.SystemDriveIsSsd == false && _service.HasBackup(item.Tweak.Id))
                turnOff.Add((item, "Na pevném disku (HDD) programy bez SysMain startují pomaleji."));
        }

        if (turnOff.Count == 0 && switchPlan.Count == 0)
        {
            if (tellWhenFine)
                AppDialog.Show(this, "Vše v pořádku, žádná nepodporovaná optimalizace není zapnutá.", "Nepodporované optimalizace",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var signature = string.Join(",", turnOff.Select(t => t.Item.Tweak.Id).Concat(switchPlan.Select(p => p.Tweak.Id)).OrderBy(x => x));
        if (!askAgain && signature == _settings.DismissedUnsupported) return;

        var lines = turnOff.Select(t => "• Vypnout: " + t.Item.Name + "\n   " + t.Reason)
            .Concat(switchPlan.Select(p => "• Nastavit: " + p.Name));

        _offeringFix = true;
        try
        {
            var answer = AppDialog.Show(this,
                "Tyto zapnuté věci nejsou pro tvůj počítač určené:\n\n" + string.Join("\n", lines) +
                "\n\nChceš je teď upravit, aby bylo všechno podporované?",
                "Nepodporované optimalizace", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes)
            {
                _settings.DismissedUnsupported = signature;
                _settings.Save();
                return;
            }

            _toggling = true;
            try
            {
                if (!await EnsureRestorePointAsync()) return;
                ShowBusy("Upravuji optimalizace…");
                var failed = 0;
                foreach (var (item, _) in turnOff)
                    if (!await RunToggleAsync(item, false)) failed++;
                foreach (var plan in switchPlan)
                    if (!await RunToggleAsync(plan, true)) failed++;
                HideBusy();
                AppDialog.Show(this, failed == 0 ? "Hotovo, všechno je v pořádku." : failed + " úprav se nepodařilo. Podrobnosti jsou u položek.",
                    "Nepodporované optimalizace", MessageBoxButton.OK, failed == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
            }
            finally { _toggling = false; }
        }
        finally { _offeringFix = false; }
    }

    // --- karta Tento počítač --------------------------------------------------------------------

    private void BuildHardwareControls()
    {
        if (SystemDetails.Parent is not Panel body) return;

        body.Children.Add(GhostButton("Zkopírovat údaje o počítači", (_, _) =>
        {
            try { Clipboard.SetText(_profile.Details); }
            catch (Exception ex) { Log.Write("Kopírování selhalo: " + ex.Message); }
        }));

        void Choice(string title, string current, (string Label, string Value)[] options, Action<string> save)
        {
            body.Children.Add(Muted(title, 4));
            var row = new WrapPanel();
            foreach (var (label, value) in options)
            {
                var chosen = value;
                row.Children.Add(MakeChip(label, value, "hw-" + title, current == value, (_, _) =>
                {
                    save(chosen);
                    _settings.Save();
                    AppDialog.Show(this, "Uloženo. Podpora optimalizací se přepočítá po restartu aplikace.", "Tento počítač",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }));
            }
            body.Children.Add(row);
        }

        Choice("Systémový disk (změň jen když je rozpoznaný špatně):", _settings.DiskOverride,
            new[] { ("Automaticky", ""), ("HDD", "hdd"), ("SSD", "ssd"), ("NVMe", "nvme") }, v => _settings.DiskOverride = v);
        Choice("Typ počítače:", _settings.TypeOverride,
            new[] { ("Automaticky", ""), ("Stolní PC", "desktop"), ("Notebook", "laptop") }, v => _settings.TypeOverride = v);
    }
}
