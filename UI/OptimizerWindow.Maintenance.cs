using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using GasbynOptimizer.Core;

namespace GasbynOptimizer.UI;

/// <summary>Stránka Údržba: úklid, aktualizace a odinstalace aplikací, čištění prohlížečů.</summary>
public partial class OptimizerWindow
{
    private readonly ObservableCollection<InstalledApp> _apps = new();
    private ICollectionView? _appsView;
    private bool _appsLoaded;

    private async void MaintTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton { Tag: string tag }) return;

        MaintClean.Visibility = tag == "clean" ? Visibility.Visible : Visibility.Collapsed;
        MaintUpdate.Visibility = tag == "update" ? Visibility.Visible : Visibility.Collapsed;
        MaintUninstall.Visibility = tag == "uninstall" ? Visibility.Visible : Visibility.Collapsed;
        MaintDebloat.Visibility = tag == "debloat" ? Visibility.Visible : Visibility.Collapsed;

        _pageStartup.Visibility = tag == "startup" ? Visibility.Visible : Visibility.Collapsed;
        if (tag == "startup") LoadStartup();

        if (tag == "uninstall" && !_appsLoaded)
            await LoadAppsAsync();
    }

    private static string Megabytes(long bytes) => (bytes / 1024.0 / 1024.0).ToString("0.#");

    /// <summary>Posledních několik řádků výstupu bez ovládacích znaků a animace průběhu.</summary>
    private static string Tail(string output, int lines = 6)
    {
        var cleaned = output.Replace("\r", "\n")
            .Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 1 && !Regex.IsMatch(l, @"^[-\\|/ ]+$") && !Regex.IsMatch(l, @"^[█▒ ]+"))
            .ToList();
        return string.Join(Environment.NewLine, cleaned.Skip(Math.Max(0, cleaned.Count - lines)));
    }

    // --- mezipaměť aplikací ---------------------------------------------------------------------

    private async void CleanAppCaches_Click(object sender, RoutedEventArgs e)
    {
        if (GuardBusy()) return;
        var answer = AppDialog.Show(this,
            "Vyčistit znovu vytvořitelné cache a starší TEMP/log soubory podporovaných aplikací?\n\n" +
            "Cache starší než 7 dní, dočasné soubory starší než 3 dny, běžné logy starší než 14 dní a crash reporty starší než 30 dní.\n\n" +
            "Pokud aplikace právě běží, její soubory se přeskočí. Nastavení, účty, cookies, hesla, projekty, světy, hry, stažené soubory a zdrojová média se nemažou.\n\nPokračovat?",
            "Vyčistit cache, TEMP a logy", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;

        ShowBusy("Čistím starší cache, TEMP a logy aplikací…");
        CleanResult result;
        try
        {
            result = await Task.Run(() => Maintenance.CleanAppCaches());
        }
        catch (Exception ex)
        {
            HideBusy();
            AppCacheResult.Text = "Čištění se nepodařilo: " + ex.Message;
            return;
        }
        HideBusy();

        var summary = result.Files == 0
            ? "Nebyly nalezeny žádné starší soubory k vyčištění."
            : "Smazáno " + result.Files + " souborů, uvolněno " + Megabytes(result.Bytes) + " MB.";
        if (result.SkippedApps > 0)
            summary += " Přeskočeno " + result.SkippedApps + " aplikací, které právě běžely.";
        AppCacheResult.Text = summary;
    }

    private async void CleanLeftovers_Click(object sender, RoutedEventArgs e)
    {
        if (GuardBusy()) return;
        ShowBusy("Hledám zbytky odinstalovaných aplikací… může to chvíli trvat.");
        var result = await Task.Run(() => Maintenance.CleanLeftovers());
        HideBusy();

        if (result.UninstallEntries == 0 && result.PackageFolders == 0 && result.SetupFiles == 0)
        {
            LeftoversResult.Text = "Nenašel jsem žádné zbytky, vše je v pořádku.";
            return;
        }

        var text = "Odstraněno záznamů v seznamu programů: " + result.UninstallEntries +
                   ", složek aplikací z Obchodu: " + result.PackageFolders + " (uvolněno " + Megabytes(result.Bytes) + " MB).";
        if (result.SetupFiles > 0) text += " Smazáno starých instalačních souborů ve Stažených souborech: " + result.SetupFiles + ".";
        if (result.BackupFile != null) text += " Záloha seznamu programů: " + result.BackupFile;
        LeftoversResult.Text = text;
    }

    // --- aktualizace aplikací -------------------------------------------------------------------

    private async Task CheckUpdatesAsync()
    {
        ShowBusy("Kontroluji aktualizace aplikací (winget)… může to trvat chvíli.");
        var (apps, raw) = await Winget.ListUpgradesAsync();
        HideBusy();

        UpdateList.ItemsSource = null;

        if (!raw.Available)
        {
            UpdateStatus.Text = "Windows Package Manager (winget) na tomto počítači není. Nainstaluj „Instalační program aplikací“ z Microsoft Storu, nebo stáhni winget z https://github.com/microsoft/winget-cli/releases (nepotřebuje Windows Update). Samotné aktualizace aplikací pak fungují i s vypnutým Windows Update.";
            return;
        }

        if (apps == null)
        {
            UpdateStatus.Text = "Výstup wingetu se nepodařilo zpracovat:" + Environment.NewLine + Tail(raw.Output);
            return;
        }

        UpdateList.ItemsSource = apps;
        if (apps.Count > 0) _ = LoadUpdateIconsAsync(apps);
        UpdateStatus.Text = apps.Count == 0
            ? "Winget nenašel žádné aktualizace." + (raw.ExitCode != 0 ? " (kód výstupu " + raw.ExitCode + ")" : "")
            : "Dostupných aktualizací: " + apps.Count;
    }

    /// <summary>Loga aktualizací se berou z nainstalovaných programů stejného jména.</summary>
    private async Task LoadUpdateIconsAsync(IReadOnlyList<UpgradableApp> upgrades)
    {
        try
        {
            var installed = await Task.Run(() => InstalledApps.List(includeStore: false));
            foreach (var upgrade in upgrades)
            {
                var match = installed.FirstOrDefault(a => a.Name.Equals(upgrade.Name, StringComparison.OrdinalIgnoreCase))
                            ?? installed.FirstOrDefault(a => upgrade.Name.Length > 3 &&
                                   (a.Name.Contains(upgrade.Name, StringComparison.OrdinalIgnoreCase) ||
                                    (a.Name.Length > 3 && upgrade.Name.Contains(a.Name, StringComparison.OrdinalIgnoreCase))));
                if (match == null) continue;
                await Dispatcher.InvokeAsync(() => upgrade.Icon = AppIcons.Load(match), System.Windows.Threading.DispatcherPriority.Background);
            }
        }
        catch (Exception ex) { Log.Write("Loga aktualizací se nepodařilo načíst: " + ex.Message); }
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        if (GuardBusy()) return;
        await CheckUpdatesAsync();
    }

    private async void UpdateApp_Click(object sender, RoutedEventArgs e)
    {
        if (GuardBusy()) return;
        if (sender is not FrameworkElement { DataContext: UpgradableApp app }) return;

        ShowBusy("Aktualizuji „" + app.Name + "“…");
        var result = await Winget.UpgradeOneAsync(app.Id, p => Dispatcher.BeginInvoke(new Action(() => SetBusyProgress(p, "Aktualizuji „" + app.Name + "“…"))));
        HideBusy();

        if (!result.Available)
        {
            UpdateStatus.Text = "Winget na tomto počítači není.";
            return;
        }

        var tail = Tail(result.Output, 3);
        await CheckUpdatesAsync();
        UpdateStatus.Text = "„" + app.Name + "“: " + (result.ExitCode == 0 ? "aktualizováno." : "aktualizace skončila s kódem " + result.ExitCode + ".") +
                            (tail.Length > 0 ? Environment.NewLine + tail : "") + Environment.NewLine + UpdateStatus.Text;
    }

    private async void UpdateAll_Click(object sender, RoutedEventArgs e)
    {
        if (GuardBusy()) return;
        var answer = AppDialog.Show(this,
            "Aktualizovat všechny aplikace, které winget zná?\n\nAktualizace běží na pozadí a může trvat několik minut. Některé aplikace se při tom zavřou nebo restartují.",
            "Aktualizace aplikací", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;

        ShowBusy("Aktualizuji všechny aplikace… může to trvat i několik minut.");
        var result = await Winget.UpgradeAllAsync(p => Dispatcher.BeginInvoke(new Action(() => SetBusyProgress(p, "Aktualizuji všechny aplikace…"))));
        HideBusy();

        if (!result.Available)
        {
            UpdateStatus.Text = "Winget na tomto počítači není.";
            return;
        }

        var tail = Tail(result.Output, 4);
        await CheckUpdatesAsync();
        UpdateStatus.Text = (result.ExitCode == 0 ? "Aktualizace dokončena." : "Aktualizace skončila s kódem " + result.ExitCode + ".") +
                            (tail.Length > 0 ? Environment.NewLine + tail : "") + Environment.NewLine + UpdateStatus.Text;
    }

    // --- odinstalace aplikací -------------------------------------------------------------------

    private async Task LoadAppsAsync()
    {
        ShowBusy("Načítám seznam nainstalovaných aplikací…");
        var list = await Task.Run(() => InstalledApps.List());
        HideBusy();

        _apps.Clear();
        NewTracker.Begin("apps");
        foreach (var app in list)
        {
            app.IsNewInstall = NewTracker.Check("apps", app.Name, "") == Badge.New;
            _apps.Add(app);
        }
        NewTracker.Commit("apps");
        _maintFresh = _apps.Count(a => a.IsNewInstall) + _startupFresh;
        UpdateNavBadges();

        if (_appsView == null)
        {
            _appsView = CollectionViewSource.GetDefaultView(_apps);
            _appsView.Filter = AppFilter;
            AppList.ItemsSource = _appsView;
        }

        _appsView.Refresh();
        _appsLoaded = true;
        _ = AppIcons.LoadAllAsync(_apps, Dispatcher);
        var unused = _apps.Count(a => a.IsUnused);
        UninstallStatus.Text = "Nainstalováno " + _apps.Count + " aplikací" + (unused > 0 ? ", z toho " + unused + " nepoužívaných 31 dní a déle." : ".");
    }

    private bool AppFilter(object obj)
    {
        if (obj is not InstalledApp app) return false;
        var text = AppSearchBox.Text?.Trim() ?? "";
        if (text.Length == 0) return true;
        return app.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase) ||
               app.Publisher.Contains(text, StringComparison.CurrentCultureIgnoreCase);
    }

    private void AppSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (AppSearchPlaceholder == null) return;
        AppSearchPlaceholder.Visibility = string.IsNullOrEmpty(AppSearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        _appsView?.Refresh();
    }

    private async void RefreshApps_Click(object sender, RoutedEventArgs e)
    {
        if (GuardBusy()) return;
        await LoadAppsAsync();
    }

    private bool _uninstalling;

    private async void Uninstall_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: InstalledApp app }) return;
        // Dvě odinstalace naráz si překáží (Windows Installer dovolí jen jednu), proto se další klik ignoruje.
        if (GuardBusy()) return;

        var answer = AppDialog.Show(this,
            "Odinstalovat „" + app.Name + "“?\n\nSpustí se odinstalátor této aplikace. Odinstalaci nejde vrátit zpět.",
            "Odinstalace aplikace", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;

        _uninstalling = true;
        bool ok;
        string message;
        try
        {
            ShowBusy("Odinstalovávám „" + app.Name + "“… dokonči případné okno odinstalátoru.");
            (ok, message) = await Task.Run(() => InstalledApps.Uninstall(app));
        }
        finally
        {
            HideBusy();
            _uninstalling = false;
        }

        await LoadAppsAsync();
        UninstallStatus.Foreground = (System.Windows.Media.Brush)FindResource(ok ? "GreenBrush" : "AmberBrush");
        UninstallStatus.Text = ok
            ? "„" + app.Name + "“: " + message
            : "„" + app.Name + "“: " + message;
    }

    // --- prohlížeče -----------------------------------------------------------------------------

    private async void CleanBrowsers_Click(object sender, RoutedEventArgs e)
    {
        if (GuardBusy()) return;
        var running = await Task.Run(() => BrowserCleaner.RunningBrowsers());
        if (running.Count > 0)
        {
            AppDialog.Show(this,
                "Nejdřív zavři tyto prohlížeče: " + string.Join(", ", running) + ".\n\nBěžící prohlížeče mají soubory zamčené a nešly by vyčistit.",
                "Vyčistit prohlížeče", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var answer = AppDialog.Show(this,
            "Smazat mezipaměť a cookies všech prohlížečů?\n\nPo vyčištění se budeš muset znovu přihlásit na všech webech. Hesla, historie a záložky zůstanou.\n\nTuto akci nejde vrátit zpět a nedoporučujeme ji.",
            "Vyčistit prohlížeče (nedoporučeno)", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;

        ShowBusy("Čistím prohlížeče…");
        var result = await Task.Run(() => BrowserCleaner.Clean());
        HideBusy();

        if (!result.Done)
        {
            BrowserResult.Text = "Čištění se neprovedlo, běží: " + string.Join(", ", result.RunningBrowsers) + ".";
            return;
        }

        BrowserResult.Text = result.Cleaned.Count == 0
            ? "Nenašel jsem žádný podporovaný prohlížeč."
            : "Vyčištěno (" + string.Join(", ", result.Cleaned) + "): " + result.Files + " souborů, uvolněno " + Megabytes(result.Bytes) + " MB.";
    }
}
