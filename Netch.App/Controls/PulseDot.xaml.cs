using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace Netch.App.Controls;

/// <summary>
/// 品牌呼吸点：加速进行中时贴在场景卡片与托盘状态位旁边。
/// 动画在 Loaded 时启动、Unloaded 时停止，避免隐藏到托盘后继续占用合成线程。
/// </summary>
public sealed partial class PulseDot : UserControl
{
    public static readonly DependencyProperty DotBrushProperty = DependencyProperty.Register(
        nameof(DotBrush), typeof(Brush), typeof(PulseDot), new PropertyMetadata(null));

    private Storyboard? _storyboard;

    public PulseDot()
    {
        InitializeComponent();
        if (DotBrush is null &&
            Application.Current.Resources.TryGetValue("AccentFillColorDefaultBrush", out var brush))
            DotBrush = brush as Brush;
        Loaded += (_, _) => Start();
        Unloaded += (_, _) => Stop();
    }

    /// <summary>点与光晕的颜色；默认取当前皮肤的强调色。</summary>
    public Brush? DotBrush
    {
        get => (Brush?)GetValue(DotBrushProperty);
        set => SetValue(DotBrushProperty, value);
    }

    private void Start()
    {
        if (_storyboard is not null)
            return;

        var duration = new Duration(TimeSpan.FromMilliseconds(2400));
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        var fade = new DoubleAnimation
        {
            From = 0.32,
            To = 0.0,
            Duration = duration,
            EnableDependentAnimation = true
        };
        Storyboard.SetTarget(fade, Halo);
        Storyboard.SetTargetProperty(fade, "Opacity");

        var scaleX = new DoubleAnimation
        {
            From = 0.55,
            To = 1.0,
            Duration = duration,
            EasingFunction = ease,
            EnableDependentAnimation = true
        };
        Storyboard.SetTarget(scaleX, HaloScale);
        Storyboard.SetTargetProperty(scaleX, "ScaleX");

        var scaleY = new DoubleAnimation
        {
            From = 0.55,
            To = 1.0,
            Duration = duration,
            EasingFunction = ease,
            EnableDependentAnimation = true
        };
        Storyboard.SetTarget(scaleY, HaloScale);
        Storyboard.SetTargetProperty(scaleY, "ScaleY");

        _storyboard = new Storyboard { RepeatBehavior = RepeatBehavior.Forever };
        _storyboard.Children.Add(fade);
        _storyboard.Children.Add(scaleX);
        _storyboard.Children.Add(scaleY);
        _storyboard.Begin();
    }

    private void Stop()
    {
        _storyboard?.Stop();
        _storyboard = null;
    }
}
