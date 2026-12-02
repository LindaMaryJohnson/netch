using System.Collections.ObjectModel;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Netch.App.Helpers;
using Netch.App.Services;
using Netch.Enums;
using Netch.Models;
using Netch.Services;
using Netch.Utils;
using Windows.Foundation;
using Windows.UI;

namespace Netch.App.Pages;

/// <summary>实时连接表的一行。</summary>
public sealed class ConnRow
{
    public string Process { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public string Speed { get; set; } = string.Empty;
    public string Latency { get; set; } = string.Empty;
}

/// <summary>「全部场景」列表的一行。</summary>
public sealed class SceneRow
{
    public string Name { get; set; } = string.Empty;
    public string Glyph { get; set; } = "\uF0E2";
}

/// <summary>
/// 概览页：链路卡（状态 / 延迟 / 速率 / 主按钮）+ 场景条 + 实时连接 + 诊断。
/// 所有元素直接赋值刷新，不依赖绑定通知；1 秒一次。
/// </summary>
public sealed partial class OverviewPage : Page
{
    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(1);
    private readonly DispatcherQueueTimer _timer;
    private readonly List<Scene> _scenes = new();

    public ObservableCollection<ConnRow> Conns { get; } = new();

    public OverviewPage()
    {
        InitializeComponent();
        _timer = DispatcherQueue.CreateTimer();
        _timer.Interval = Tick;
        _timer.Tick += (_, _) => Refresh();
    }

    private static Session Session => Session.Current;

    // ---------------- 生命周期 ----------------
    private void Overview_Loaded(object sender, RoutedEventArgs e)
    {
        RebuildScenes();
        Refresh();
        _timer.Start();
    }

    private void Overview_Unloaded(object sender, RoutedEventArgs e) => _timer.Stop();

    private void Refresh()
    {
        if (SceneService.Scenes.Count != _scenes.Count)
            RebuildScenes();

        RefreshHead();
        RefreshConnections();
        RefreshDiagnostics();
        DrawRate();
    }

    // ---------------- 页头与链路卡 ----------------
    private void RefreshHead()
    {
        var running = Session.IsRunning;
        var busy = Session.IsBusy;

        ClockText.Text = "最近更新 " + DateTime.Now.ToString("HH:mm:ss") + " · " + (running ? "加速中" : "未连接");

        StateText.Text = running ? "加速中" : busy ? "切换中" : "未连接";
        if (running)
        {
            StatePill.Background = Res("SystemFillColorSuccessBackgroundBrush");
            StateDot.Fill = Res("SystemFillColorSuccessBrush");
            StateText.Foreground = Res("SystemFillColorSuccessBrush");
        }
        else if (busy)
        {
            StatePill.Background = Res("SystemFillColorCautionBackgroundBrush");
            StateDot.Fill = Res("SystemFillColorCautionBrush");
            StateText.Foreground = Res("SystemFillColorCautionBrush");
        }
        else
        {
            StatePill.Background = Res("SubtleFillColorSecondaryBrush");
            StateDot.Fill = Res("TextFillColorTertiaryBrush");
            StateText.Foreground = Res("TextFillColorSecondaryBrush");
        }

        SceneNameText.Text = Session.ActiveScene?.Name ?? "未选择场景";
        SublineText.Text = Session.ActiveScene is { } scene
            ? $"{ModeText(scene)} · {NodeText(scene)}"
            : "在下方选一个场景，或按 1–5 快速切换";

        UptimeText.Text = running ? "已运行 " + Format.Elapsed(Session.Elapsed) : "已运行 —";
        TrafficText.Text = $"↑ {Format.Rate(Session.UploadBytesPerSecond)}   ↓ {Format.Rate(Session.BytesPerSecond)}";

        UpRateText.Text = RateNumber(Session.UploadBytesPerSecond);
        DownRateText.Text = RateNumber(Session.BytesPerSecond);

        // 延迟
        var ms = Session.Latency;
        if (Session.LatencyTesting)
        {
            LatencyValue.Text = "…";
            LatencyValue.Foreground = Res("TextFillColorPrimaryBrush");
            PaintBars(0, "TextFillColorTertiaryBrush");
        }
        else if (ms is { } value)
        {
            LatencyValue.Text = value.ToString();
            var quality = value < 80 ? "good" : value < 150 ? "warn" : "bad";
            LatencyValue.Foreground = Res(quality switch
            {
                "good" => "SystemFillColorSuccessBrush",
                "warn" => "SystemFillColorCautionBrush",
                _ => "SystemFillColorCriticalBrush"
            });
            PaintBars(quality == "good" ? 3 : quality == "warn" ? 2 : 1, quality switch
            {
                "good" => "SystemFillColorSuccessBrush",
                "warn" => "SystemFillColorCautionBrush",
                _ => "SystemFillColorCriticalBrush"
            });
        }
        else
        {
            LatencyValue.Text = "—";
            LatencyValue.Foreground = Res("TextFillColorTertiaryBrush");
            PaintBars(0, "TextFillColorTertiaryBrush");
        }

        // 主按钮
        PowerText.Text = running ? "停止加速" : busy ? "切换中" : "开始加速";
        PowerIcon.Glyph = running ? "\uE71A" : "\uE768";
        PowerButton.Style = (Style)Application.Current.Resources[
            running ? "AccentButtonStyle" : "DefaultButtonStyle"];
        PowerButton.IsEnabled = !busy;
    }

    private void PaintBars(int filled, string key)
    {
        var brush = Res(key);
        Bar1.Background = brush;
        Bar2.Background = brush;
        Bar3.Background = brush;
        Bar1.Opacity = filled >= 1 ? 1 : 0.25;
        Bar2.Opacity = filled >= 2 ? 1 : 0.25;
        Bar3.Opacity = filled >= 3 ? 1 : 0.25;
    }

    private static string ModeText(Scene scene)
    {
        var modes = SceneService.FindModes(scene);
        return modes.Count == 0 ? "—" : Format.ModeTypesSummary(modes, longName: modes.Count == 1);
    }

    private static string NodeText(Scene scene)
    {
        var server = SceneService.FindServer(scene);
        if (server == null)
            return "未选节点";
        return string.IsNullOrWhiteSpace(server.Remarks) ? server.Address : server.Remarks;
    }

    private static string RateNumber(ulong bytesPerSecond)
    {
        var value = (double)bytesPerSecond;
        if (value < 1024)
            return value.ToString("0");
        if (value < 1024 * 1024)
            return (value / 1024).ToString("0.0");
        return (value / 1024 / 1024).ToString("0.0");
    }

    // ---------------- 连接 ----------------
    private void RefreshConnections()
    {
        var active = ConnectionTrackerService.Instance.ActiveConnections;
        var rows = active
            .OrderByDescending(c => c.DownSpeedBps)
            .Take(12)
            .Select(c => new ConnRow
            {
                Process = c.ProcessName,
                Target = $"{c.RemoteIp}:{c.RemotePort}",
                Speed = Format.Rate(c.DownSpeedBps),
                Latency = "—"
            })
            .ToArray();

        Conns.Clear();
        foreach (var row in rows)
            Conns.Add(row);

        EmptyConnText.Visibility = rows.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        ConnSubText.Text = rows.Length == 0 ? "暂无活跃连接" : $"{active.Count} 条活跃 · 显示前 {rows.Length} 条";
        ConnFooterText.Text = rows.Length == 0 ? "启动加速后这里会显示进程级连接" : $"共 {active.Count} 条，按下行速率排序";
        DiagConn.Text = active.Count.ToString();
    }

    private void RefreshDiagnostics()
    {
        DiagLatency.Text = Session.LatencyTesting
            ? "…"
            : Session.Latency is { } ms ? $"{ms} ms" : "—";
        DiagNat.Text = Session.NatTesting ? "…" : Format.Nat(Session.NatResult);
    }

    private void DrawRate()
    {
        var history = Session.RateHistory;
        var width = SparkHost.ActualWidth;
        var height = SparkHost.ActualHeight;
        if (history.Count < 2 || width < 8 || height < 8)
        {
            RateLine.Points = new PointCollection();
            return;
        }

        var values = history.ToArray();
        var max = values.Max();
        if (max <= 0)
        {
            RateLine.Points = new PointCollection();
            return;
        }

        RateLine.Width = width;
        RateLine.Height = height;
        var points = new PointCollection();
        for (var i = 0; i < values.Length; i++)
        {
            var x = i * (width - 2) / (values.Length - 1);
            var y = height - 2 - values[i] / max * (height - 6);
            points.Add(new Point(x, y));
        }
        RateLine.Points = points;
    }

    // ---------------- 场景条 ----------------
    private void RebuildScenes()
    {
        _scenes.Clear();
        _scenes.AddRange(SceneService.Scenes);

        SceneStrip.Children.Clear();
        SceneList.Items.Clear();

        foreach (var scene in _scenes)
        {
            var name = new TextBlock
            {
                Text = scene.Name,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            var sub = new TextBlock
            {
                Text = NodeText(scene),
                FontSize = 11,
                Margin = new Thickness(0, 1, 0, 0),
                Foreground = Res("TextFillColorTertiaryBrush"),
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            var content = new StackPanel();
            content.Children.Add(name);
            content.Children.Add(sub);

            var button = new Button
            {
                Tag = scene,
                Content = content,
                Style = (Style)Resources["SceneChip"],
                MinWidth = 148,
                MaxWidth = 220
            };

            var isActive = ReferenceEquals(scene, Session.ActiveScene);
            if (isActive)
            {
                button.Background = Res("NetchSelectedFill");
                button.BorderBrush = Res("AccentFillColorDefaultBrush");
                name.Foreground = Res("AccentTextFillColorPrimaryBrush");
            }

            button.Click += SceneButton_Click;
            SceneStrip.Children.Add(button);

            SceneList.Items.Add(new SceneRow
            {
                Name = scene.Name,
                Glyph = SceneIcon.ToGlyph(scene.Icon)
            });
        }
    }

    // ---------------- 交互 ----------------
    private async void SceneButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Scene scene })
        {
            await Session.ToggleAsync(scene);
            RebuildScenes();
        }
    }

    private async void Power_Click(object sender, RoutedEventArgs e)
    {
        if (Session.IsRunning)
            await Session.StopAsync();
        else if (Session.ActiveScene is { } scene)
            await Session.StartAsync(scene);
        else
            App.MainWindow?.Navigate("Scenes");
    }

    private async void Latency_Click(object sender, RoutedEventArgs e) => await Session.RetestLatencyAsync();

    private void Scenes_Click(object sender, RoutedEventArgs e) => App.MainWindow?.Navigate("Scenes");

    private void Connections_Click(object sender, RoutedEventArgs e) => App.MainWindow?.Navigate("Connections");

    // ---------------- 资源 ----------------
    private static Brush Res(string key)
    {
        try
        {
            if (Application.Current.Resources[key] is Brush brush)
                return brush;
        }
        catch
        {
            // 键缺失时退回透明，避免整页崩掉
        }
        return new SolidColorBrush(Microsoft.UI.Colors.Transparent);
    }
}
