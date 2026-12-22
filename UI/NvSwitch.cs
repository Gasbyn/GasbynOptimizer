using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace GasbynOptimizer.UI;

/// <summary>
/// Velký přepínač o třech polohách: jeden panel s posuvným jezdcem. Polohu jde změnit kliknutím na kteroukoli část
/// nebo tažením jezdce myší, po puštění se jezdec přichytí na nejbližší polohu.
/// </summary>
internal sealed class NvSwitch : Border
{
    private readonly Border _thumb;
    private readonly TranslateTransform _move = new();
    private readonly SolidColorBrush _thumbBrush = new();
    private readonly TextBlock[] _labels;
    private readonly Grid _grid = new();
    private readonly Color[] _colors;
    private readonly Brush _text;
    private readonly Brush _muted;
    private int _index;
    private bool _drag;

    public event Action<int>? Selected;

    public NvSwitch(string[] names, Color[] colors, Brush track, Brush border, Brush text, Brush muted)
    {
        _colors = colors;
        _text = text;
        _muted = muted;

        Background = track;
        BorderBrush = border;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(16);
        Height = 54;
        Padding = new Thickness(3);
        Cursor = Cursors.Hand;
        Focusable = true;
        if (Application.Current.TryFindResource("GasbynFocus") is Style focus) FocusVisualStyle = focus;
        SnapsToDevicePixels = true;

        _thumbBrush.Color = colors[0];
        _thumb = new Border
        {
            Background = _thumbBrush,
            CornerRadius = new CornerRadius(13),
            HorizontalAlignment = HorizontalAlignment.Left,
            RenderTransform = _move,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 0, Opacity = 0.45, Color = colors[0] },
            IsHitTestVisible = false
        };
        Grid.SetColumnSpan(_thumb, names.Length);
        _grid.Children.Add(_thumb);

        _labels = new TextBlock[names.Length];
        for (var i = 0; i < names.Length; i++)
        {
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _labels[i] = new TextBlock
            {
                Text = names[i],
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            Grid.SetColumn(_labels[i], i);
            _grid.Children.Add(_labels[i]);
        }

        Child = _grid;
        _grid.SizeChanged += (_, _) =>
        {
            _thumb.Width = Segment;
            _move.BeginAnimation(TranslateTransform.XProperty, null);
            _move.X = _index * Segment;
        };
        Colorize(0);
        IsEnabledChanged += (_, _) => Opacity = IsEnabled ? 1 : 0.55;
    }

    private double Segment => _grid.ActualWidth <= 0 ? 0 : _grid.ActualWidth / _labels.Length;

    public int Index => _index;

    /// <summary>Nastaví polohu bez vyvolání události (třeba po neúspěchu nebo při načtení stavu).</summary>
    public void SetIndex(int index)
    {
        _index = Math.Clamp(index, 0, _labels.Length - 1);
        Slide(_index);
        Colorize(_index);
    }

    private int IndexAt(double x) => Segment <= 0 ? _index : Math.Clamp((int)(x / Segment), 0, _labels.Length - 1);

    private void Slide(int index)
    {
        var animation = new DoubleAnimation(index * Segment, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        _move.BeginAnimation(TranslateTransform.XProperty, animation);
    }

    private void Colorize(int index)
    {
        for (var i = 0; i < _labels.Length; i++)
            _labels[i].Foreground = i == index ? Brushes.White : _muted;
        _thumbBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(_colors[index], TimeSpan.FromMilliseconds(160)));
        if (_thumb.Effect is System.Windows.Media.Effects.DropShadowEffect shadow) shadow.Color = _colors[index];
    }

    private void Follow(double x)
    {
        var left = Math.Clamp(x - Segment / 2, 0, Segment * (_labels.Length - 1));
        _move.BeginAnimation(TranslateTransform.XProperty, null);
        _move.X = left;
        Colorize(IndexAt(x));
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (!IsEnabled || Segment <= 0) return;
        _drag = true;
        CaptureMouse();
        Follow(e.GetPosition(_grid).X);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_drag) Follow(e.GetPosition(_grid).X);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!_drag) return;
        _drag = false;
        var index = IndexAt(e.GetPosition(_grid).X);
        ReleaseMouseCapture();
        Slide(index);
        Colorize(index);
        if (index == _index) return;
        _index = index;
        Selected?.Invoke(index);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!IsEnabled) return;
        var target = e.Key switch
        {
            Key.Left or Key.Down => _index - 1,
            Key.Right or Key.Up => _index + 1,
            Key.Home => 0,
            Key.End => _labels.Length - 1,
            _ => _index
        };
        if (e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End)) return;
        e.Handled = true;
        target = Math.Clamp(target, 0, _labels.Length - 1);
        if (target == _index) return;
        _index = target;
        Slide(target);
        Colorize(target);
        Selected?.Invoke(target);
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (!_drag) return;
        _drag = false;
        Slide(_index);
        Colorize(_index);
    }

}
