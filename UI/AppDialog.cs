using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using GasbynOptimizer.Core;

namespace GasbynOptimizer.UI;

/// <summary>Vyskakovací okno ve stylu Gasbyn Optimizeru (náhrada systémového MessageBoxu). Tlačítka Ano/Ne se přeloží podle jazyka.</summary>
public sealed class AppDialog : Window
{
    private MessageBoxResult _result = MessageBoxResult.Cancel;

    static AppDialog()
    {
        L.Add(new Dictionary<string, string> { ["Ano"] = "Yes", ["Ne"] = "No", ["Zrušit"] = "Cancel", ["Zapnout"] = "Turn on", ["Vypnout"] = "Turn off" });
    }

    private static Brush B(string key) => (Brush)Application.Current.FindResource(key);

    private AppDialog(string text, string title, MessageBoxImage icon, (string Label, MessageBoxResult Result, bool Primary)[] buttons, MessageBoxResult cancelResult)
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Height;
        Width = 500;
        MaxHeight = 640;
        FontFamily = new FontFamily("Segoe UI");

        var (glyph, accent) = icon switch
        {
            MessageBoxImage.Warning => ("!", "AmberBrush"),
            MessageBoxImage.Error => ("✕", "RedBrush"),
            MessageBoxImage.Question => ("?", "OrangeBrush"),
            _ => ("i", "OrangeBrush")
        };

        var badge = new Border
        {
            Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = B("OrangeSoftBrush"),
            VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 14, 0),
            Child = new TextBlock { Text = glyph, FontSize = 18, FontWeight = FontWeights.Bold, Foreground = B(accent), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
        };

        var texts = new StackPanel();
        texts.Children.Add(new TextBlock { Text = L.T(title), FontSize = 16, FontWeight = FontWeights.Bold, Foreground = B("TextBrush"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        texts.Children.Add(new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 420,
            Content = new TextBlock { Text = L.T(text), FontSize = 13.5, Foreground = B("MutedBrush"), TextWrapping = TextWrapping.Wrap, LineHeight = 20 }
        });

        var head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(texts, 1);
        head.Children.Add(badge);
        head.Children.Add(texts);

        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
        foreach (var (label, result, primary) in buttons)
        {
            var captured = result;
            var button = new Button
            {
                Content = L.T(label), MinWidth = 96, Margin = new Thickness(10, 0, 0, 0),
                Style = (Style)Application.Current.FindResource(primary ? "PrimaryButton" : "GhostButton"),
                IsDefault = primary
            };
            button.Click += (_, _) => { _result = captured; DialogResult = true; };
            row.Children.Add(button);
        }

        var stack = new StackPanel();
        stack.Children.Add(head);
        stack.Children.Add(row);

        Content = new Border
        {
            Margin = new Thickness(14),
            Padding = new Thickness(24, 22, 24, 20),
            CornerRadius = new CornerRadius(16),
            Background = B("PanelBrush"),
            BorderBrush = B("BorderBrush"),
            BorderThickness = new Thickness(1),
            Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 4, Opacity = 0.55, Color = Colors.Black },
            Child = stack
        };

        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch { /* ignorováno */ } };
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            _result = cancelResult;
            DialogResult = true;
        };
    }

    private static MessageBoxResult Open(Window? owner, AppDialog dialog)
    {
        if (owner is { IsVisible: true }) { dialog.Owner = owner; dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner; }
        else dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        dialog.ShowDialog();
        return dialog._result;
    }

    public static MessageBoxResult Show(Window? owner, string text, string title, MessageBoxButton buttons = MessageBoxButton.OK,
        MessageBoxImage icon = MessageBoxImage.Information, MessageBoxResult defaultResult = MessageBoxResult.None)
    {
        try
        {
            var set = buttons switch
            {
                MessageBoxButton.YesNo => new[] { ("Ne", MessageBoxResult.No, defaultResult == MessageBoxResult.No), ("Ano", MessageBoxResult.Yes, defaultResult != MessageBoxResult.No) },
                MessageBoxButton.YesNoCancel => new[] { ("Zrušit", MessageBoxResult.Cancel, false), ("Ne", MessageBoxResult.No, defaultResult == MessageBoxResult.No), ("Ano", MessageBoxResult.Yes, defaultResult != MessageBoxResult.No) },
                MessageBoxButton.OKCancel => new[] { ("Zrušit", MessageBoxResult.Cancel, false), ("OK", MessageBoxResult.OK, true) },
                _ => new[] { ("OK", MessageBoxResult.OK, true) }
            };
            var cancel = buttons switch { MessageBoxButton.YesNo => MessageBoxResult.No, MessageBoxButton.OK => MessageBoxResult.OK, _ => MessageBoxResult.Cancel };
            return Open(owner, new AppDialog(text, title, icon, set, cancel));
        }
        catch (Exception ex)
        {
            Log.Write("Vlastní okno se nepodařilo zobrazit: " + ex.Message);
            return owner != null ? MessageBox.Show(owner, text, title, buttons, icon, defaultResult) : MessageBox.Show(text, title, buttons, icon, defaultResult);
        }
    }

    public static MessageBoxResult Show(string text, string title, MessageBoxButton buttons = MessageBoxButton.OK, MessageBoxImage icon = MessageBoxImage.Information) =>
        Show(null, text, title, buttons, icon);

    /// <summary>Dvě volby pojmenované slovy (např. Zapnout / Vypnout) a Zrušit. Vrací Yes = první, No = druhá, Cancel = zrušeno.</summary>
    public static MessageBoxResult Choose(Window? owner, string text, string title, string first, string second, MessageBoxImage icon = MessageBoxImage.Question)
    {
        try
        {
            return Open(owner, new AppDialog(text, title, icon, new[]
            {
                ("Zrušit", MessageBoxResult.Cancel, false), (second, MessageBoxResult.No, false), (first, MessageBoxResult.Yes, true)
            }, MessageBoxResult.Cancel));
        }
        catch (Exception ex)
        {
            Log.Write("Vlastní okno se nepodařilo zobrazit: " + ex.Message);
            return MessageBoxResult.Cancel;
        }
    }
}
