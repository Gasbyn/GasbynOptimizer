using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GasbynOptimizer.Core;

namespace GasbynOptimizer.UI;

/// <summary>Štítky NOVÉ / UPRAVENO v rozhraní mimo seznam optimalizací (tlačítka, karty, položky v levém panelu).</summary>
internal static class Badges
{
    /// <summary>Nové funkce rozhraní: text tlačítka nebo přepínače → číslo sestavení, ve kterém vznikla. Štítek ukazují jen do dalšího spuštění.</summary>
    private static readonly Dictionary<string, int> Features = new()
    {
        ["Náhled změn"] = 239
    };

    public static Border Pill(Badge badge, string? updatedText = null, double left = 8)
    {
        var isNew = badge == Badge.New;
        return new Border
        {
            Background = new SolidColorBrush(isNew ? Color.FromRgb(0x0F, 0x22, 0x36) : Color.FromRgb(0x0F, 0x2B, 0x2B)),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 1, 6, 1),
            Margin = new Thickness(left, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = L.T(isNew ? "NOVÉ" : (updatedText ?? "UPRAVENO")),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(isNew ? Color.FromRgb(0x5A, 0xB0, 0xFF) : Color.FromRgb(0x3D, 0xD6, 0xC6))
            }
        };
    }

    /// <summary>Malé číslo u položky levého panelu: kolik nových nebo upravených věcí tam je.</summary>
    public static Border Count(int count)
    {
        return new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0x0F, 0x22, 0x36)),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(6, 0, 6, 0),
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed,
            Child = new TextBlock
            {
                Text = count.ToString(),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x5A, 0xB0, 0xFF))
            }
        };
    }

    public static void SetCount(Border pill, int count)
    {
        pill.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (pill.Child is TextBlock t) t.Text = count.ToString();
    }

    /// <summary>Projde okno a přidá štítek NOVÉ tlačítkům, přepínačům a záložkám, které jsou nová funkce.</summary>
    public static void ApplyFeatures(DependencyObject root)
    {
        var fresh = Features.Where(f => NewTracker.IsFeatureNew(f.Value)).Select(f => f.Key).ToHashSet();
        if (fresh.Count == 0) return;
        Walk(root, fresh);
    }

    private static void Walk(DependencyObject node, HashSet<string> fresh)
    {
        if (node is ContentControl { Content: string text } cc && fresh.Contains(text))
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal };
            panel.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            panel.Children.Add(Pill(Badge.New));
            cc.Content = panel;
            return;
        }

        foreach (var child in LogicalTreeHelper.GetChildren(node))
            if (child is DependencyObject d) Walk(d, fresh);
    }
}
