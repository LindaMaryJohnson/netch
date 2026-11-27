using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace Netch.App.Controls;

/// <summary>
/// 60 点 RTT 走势条。只负责画，不负责采样：调用方 <see cref="Push"/> 推数，
/// 换皮肤/换主题（ActualThemeChanged）时重取画刷并重绘。
/// </summary>
public sealed partial class Sparkline : UserControl
{
    private const int Capacity = 60;
    private const double DashFloor = 0.92;   // 顶部留一点余量，避免峰值贴边

    private readonly Queue<double> _samples = new();
    private readonly Polyline _line;
    private readonly Ellipse _head;

    private Brush? _lineBrush;
    private Brush? _goodBrush;
    private Brush? _okBrush;
    private Brush? _badBrush;

    public Sparkline()
    {
        InitializeComponent();

        _line = new Polyline
        {
            StrokeThickness = 1.5,
            StrokeLineJoin = PenLineJoin.Round
        };

        _head = new Ellipse { Width = 4, Height = 4, Visibility = Visibility.Collapsed };

        Plot.Children.Add(_line);
        Plot.Children.Add(_head);

        Root.SizeChanged += (_, _) => Redraw();
        ActualThemeChanged += (_, _) =>
        {
            LoadBrushes();
            Redraw();
        };
        LoadBrushes();
    }

    /// <summary>推入一个采样（毫秒）。负值按「失败」记录，画在顶部。</summary>
    public void Push(double milliseconds)
    {
        _samples.Enqueue(milliseconds < 0 ? double.NaN : milliseconds);
        while (_samples.Count > Capacity)
            _samples.Dequeue();
        Redraw();
    }

    public void Clear()
    {
        _samples.Clear();
        Redraw();
    }

    private void LoadBrushes()
    {
        _lineBrush = Lookup("TextFillColorPrimaryBrush");
        _goodBrush = Lookup("SystemFillColorSuccessBrush");
        _okBrush = Lookup("SystemFillColorCautionBrush");
        _badBrush = Lookup("SystemFillColorCriticalBrush");
        _line.Stroke = _lineBrush;
    }

    private static Brush? Lookup(string key) =>
        Application.Current.Resources.TryGetValue(key, out var value) ? value as Brush : null;

    private void Redraw()
    {
        var width = Root.ActualWidth;
        var height = Root.ActualHeight;
        if (width < 8 || height < 4)
            return;

        Plot.Width = width;
        Plot.Height = height;

        var usable = height * DashFloor;
        var values = _samples.Where(v => !double.IsNaN(v)).ToArray();
        var maxMs = Math.Max(120d, Math.Ceiling((values.DefaultIfEmpty(120).Max() * 1.15) / 50) * 50);

        double Y(double ms) => height - Math.Min(ms / maxMs, 1d) * usable;
        double X(int index) => index * (width / (Capacity - 1));

        var points = new PointCollection();
        var offset = Capacity - _samples.Count;
        var index = 0;

        foreach (var sample in _samples)
        {
            if (!double.IsNaN(sample))
                points.Add(new Point(X(offset + index), Y(sample)));
            index++;
        }

        _line.Points = points;

        if (_samples.Count == 0)
        {
            _head.Visibility = Visibility.Collapsed;
            return;
        }

        var last = _samples.Last();
        var headY = double.IsNaN(last) ? height - usable : Y(last);
        Canvas.SetLeft(_head, X(Capacity - 1) - 2);
        Canvas.SetTop(_head, headY - 2);
        _head.Fill = double.IsNaN(last)
            ? _badBrush
            : last < LatencyBars.FastThreshold ? _goodBrush
            : last < LatencyBars.SlowThreshold ? _okBrush
            : _badBrush;
        _head.Visibility = Visibility.Visible;
    }
}
