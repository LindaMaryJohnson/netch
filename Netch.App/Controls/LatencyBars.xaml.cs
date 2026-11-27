using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Netch.App.Controls;

/// <summary>
/// 延迟符号：三格信号条。<see cref="Delay"/> 为 -1 表示未知/超时。
/// 形状承载量级，颜色承载好坏，两条通道同时编码，色觉障碍下仍可读。
/// </summary>
public sealed partial class LatencyBars : UserControl
{
    /// <summary>低于该值显示满格（绿）。</summary>
    public const int FastThreshold = 80;

    /// <summary>低于该值显示两格（黄），之上显示一格（红）。</summary>
    public const int SlowThreshold = 150;

    public static readonly DependencyProperty DelayProperty = DependencyProperty.Register(
        nameof(Delay), typeof(int), typeof(LatencyBars), new PropertyMetadata(-1, OnDelayChanged));

    public LatencyBars()
    {
        InitializeComponent();
        ActualThemeChanged += (_, _) => Update();
        Update();
    }

    /// <summary>毫秒；-1 表示尚未测速或超时。</summary>
    public int Delay
    {
        get => (int)GetValue(DelayProperty);
        set => SetValue(DelayProperty, value);
    }

    private static void OnDelayChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((LatencyBars)d).Update();

    private void Update()
    {
        var (key, filled) = Delay switch
        {
            < 0 => ("TextFillColorTertiaryBrush", 0),
            < FastThreshold => ("SystemFillColorSuccessBrush", 3),
            < SlowThreshold => ("SystemFillColorCautionBrush", 2),
            _ => ("SystemFillColorCriticalBrush", 1)
        };

        var brush = Lookup(key);
        var muted = Lookup("TextFillColorTertiaryBrush");

        Bar1.Fill = filled >= 1 ? brush : muted;
        Bar2.Fill = filled >= 2 ? brush : muted;
        Bar3.Fill = filled >= 3 ? brush : muted;

        Bar1.Opacity = filled >= 1 ? 1 : 0.22;
        Bar2.Opacity = filled >= 2 ? 1 : 0.22;
        Bar3.Opacity = filled >= 3 ? 1 : 0.22;
    }

    private static Brush? Lookup(string key) =>
        Application.Current.Resources.TryGetValue(key, out var value) ? value as Brush : null;
}
