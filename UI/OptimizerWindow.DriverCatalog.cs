using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GasbynOptimizer.Core;

namespace GasbynOptimizer.UI;

/// <summary>Nejnovější ovladače z katalogu Microsoftu: funguje i s vypnutým Windows Update, s ukazatelem stahování.</summary>
public partial class OptimizerWindow
{
    private StackPanel _catalogList = null!;
    private TextBlock _catalogStatus = null!;
    private StackPanel _wuOffer = null!;
    private Dictionary<string, string> _newerByName = new();

    private UIElement BuildCatalogDriversCard()
    {
        var card = MakeCard("Nejnovější ovladače",
            "Hledá novější ovladače nejdřív na webu výrobce (NVIDIA), pak v katalogu Microsoftu, kam svoje ovladače nahrávají AMD, Intel, Realtek a další. Funguje i s vypnutým Windows Update. Před instalací se vytvoří bod obnovení.",
            out var body, 0);

        var buttons = new WrapPanel();
        buttons.Children.Add(GhostButton("Vyhledat nejnovější ovladače", async (_, _) => await SearchCatalogDriversAsync()));
        body.Children.Add(buttons);

        _wuOffer = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 10, 0, 0) };
        _wuOffer.Children.Add(new TextBlock { Text = "Chcete zkusit najít ovladače přes Windows Update?", FontSize = 12.5, Foreground = (Brush)FindResource("TextBrush"), Margin = new Thickness(0, 0, 0, 8) });
        _wuOffer.Children.Add(GhostButton("Zkusit přes Windows Update", async (_, _) =>
        {
            _wuOffer.Visibility = Visibility.Collapsed;
            _wuCard.Visibility = Visibility.Visible;
            _driverList.Visibility = Visibility.Visible;
            await SearchDriversAsync();
        }));
        body.Children.Add(_wuOffer);

        _catalogStatus = new TextBlock { Foreground = (Brush)FindResource("GreenBrush"), FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
        body.Children.Add(_catalogStatus);
        _catalogList = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        body.Children.Add(_catalogList);

        return card;
    }

    private async Task SearchCatalogDriversAsync()
    {
        if (GuardBusy()) return;
        ShowBusy("Načítám nainstalované ovladače…");
        List<CatalogDriver> found;
        try
        {
            var installed = await Task.Run(DriverInventory.List);
            _installedCache = installed;
            var status = new Progress<string>(t => BusyText.Text = t);
            found = await DriverCatalog.FindUpdatesAsync(installed, status, CancellationToken.None);
        }
        catch (Exception ex)
        {
            HideBusy();
            Log.Write("Hledání ovladačů v katalogu selhalo: " + ex.Message);
            _catalogStatus.Foreground = (Brush)FindResource("AmberBrush");
            _catalogStatus.Text = "Ovladače se nepodařilo vyhledat (zkontroluj připojení k internetu).";
            _wuOffer.Visibility = Visibility.Visible;
            L.Apply(_wuOffer);
            return;
        }
        HideBusy();

        _catalogList.Children.Clear();
        _catalogStatus.Foreground = (Brush)FindResource("GreenBrush");
        _catalogStatus.Text = found.Count == 0
            ? "U výrobců ani v katalogu Microsoftu jsem nenašel žádné novější ovladače."
            : "Nalezeno novějších ovladačů: " + found.Count + ". Doporučené (grafika a síť) jsou nahoře.";
        _wuOffer.Visibility = found.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _newerByName = found.GroupBy(f => f.DeviceName).ToDictionary(g => g.Key, g => g.First().NewVersion);
        if (_installedCache != null) RenderInstalled(_installedCache);
        L.Apply(_wuOffer);

        foreach (var driver in found) _catalogList.Children.Add(BuildCatalogRow(driver));
        L.Apply(_catalogList);
    }

    private UIElement BuildCatalogRow(CatalogDriver driver)
    {
        var row = MakeCard((driver.IsRecommended ? "Doporučeno · " : "") + driver.DeviceName, "", out var body, 6);
        body.Children.Add(new TextBlock { Text = driver.Title, FontSize = 12, Foreground = (Brush)FindResource("MutedBrush"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) });
        body.Children.Add(new TextBlock { Text = driver.VersionChange + (driver.Size.Length > 0 ? "  ·  " + driver.Size : ""), FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = (Brush)FindResource("OrangeBrush"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });

        if (_settings.AdvancedMode)
            body.Children.Add(new TextBlock { Text = "Zdroj: " + driver.Source, FontSize = 11.5, Foreground = (Brush)FindResource("MutedBrush"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });

        var bar = new ProgressBar { Style = (Style)FindResource("AppProgress"), Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 0, 6) };
        var state = new TextBlock { FontSize = 12.5, Foreground = (Brush)FindResource("GreenBrush"), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 0, 8) };
        var buttons = new WrapPanel();
        var download = new Button { Style = (Style)FindResource("PrimaryButton"), Content = "Stáhnout", Margin = new Thickness(0, 0, 8, 0) };
        var restart = new Button { Style = (Style)FindResource("GhostButton"), Content = "Restartovat počítač", Visibility = Visibility.Collapsed };
        restart.Click += (_, _) => RestartForDriver();
        download.Click += async (_, _) => await DownloadCatalogDriverAsync(driver, download, restart, bar, state);
        buttons.Children.Add(download);
        buttons.Children.Add(restart);

        body.Children.Add(bar);
        body.Children.Add(state);
        body.Children.Add(buttons);
        return row;
    }

    private async Task DownloadCatalogDriverAsync(CatalogDriver driver, Button download, Button restart, ProgressBar bar, TextBlock state)
    {
        if (GuardBusy()) return;
        if (!await EnsureRestorePointAsync()) return;

        _toggling = true;
        download.IsEnabled = false;
        bar.Visibility = Visibility.Visible;
        state.Visibility = Visibility.Visible;
        state.Foreground = (Brush)FindResource("GreenBrush");
        bar.Value = 0;

        var dir = System.IO.Path.Combine(AppPaths.DataDir, "Drivers", driver.UpdateId);
        try
        {
            state.Text = "Získávám odkaz ke stažení…";
            var url = driver.DirectUrl.Length > 0 ? driver.DirectUrl : await DriverCatalog.GetDownloadUrlAsync(driver.UpdateId, CancellationToken.None);
            if (url == null) throw new InvalidOperationException("Katalog nevrátil odkaz ke stažení.");

            System.IO.Directory.CreateDirectory(dir);
            var cab = System.IO.Path.Combine(dir, "driver" + (driver.DirectUrl.Length > 0 ? ".exe" : System.IO.Path.GetExtension(new Uri(url).AbsolutePath) is { Length: > 0 } ext ? ext : ".cab"));
            var progress = new Progress<double>(f =>
            {
                bar.Value = f * 100;
                state.Text = "Stahuji… " + (int)(f * 100) + " %";
            });
            await DriverCatalog.DownloadAsync(url, cab, progress, CancellationToken.None);

            bar.Value = 100;
            state.Text = "Ověřuji a instaluji ovladač… nevypínej počítač.";
            var outcome = await Task.Run(() => driver.DirectUrl.Length > 0
                ? DriverCatalog.InstallExe(cab, driver.Signer, driver.SilentArgs)
                : DriverCatalog.Install(cab, System.IO.Path.Combine(dir, "x")));

            if (outcome.Ok)
            {
                state.Text = "Nainstalováno." + (outcome.RebootRequired ? " Pro dokončení je potřeba restart." : "");
                download.Content = "Hotovo";
                if (outcome.RebootRequired) restart.Visibility = Visibility.Visible;
            }
            else
            {
                state.Foreground = (Brush)FindResource("AmberBrush");
                state.Text = outcome.Message;
                download.IsEnabled = true;
            }
        }
        catch (Exception ex)
        {
            Log.Write("Stažení ovladače selhalo: " + ex.Message);
            state.Foreground = (Brush)FindResource("AmberBrush");
            state.Text = "Stažení nebo instalace selhala: " + ex.Message;
            download.IsEnabled = true;
        }
        finally
        {
            _toggling = false;
            try { if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true); } catch { /* smaže se příště */ }
        }
    }

    private void RestartForDriver()
    {
        var answer = MessageBox.Show(this, "Restartovat počítač teď? Ulož si práci.", "Dokončení instalace ovladače",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = Shell.System32("shutdown.exe"), Arguments = "/r /t 10", UseShellExecute = false, CreateNoWindow = true }); }
        catch (Exception ex) { Log.Write("Restart se nepodařil: " + ex.Message); }
    }
}
