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

namespace Netch.App.Pages;

/// <summary>实时连接表的一行。</summary>
public sealed class ConnRow
{
    public string Process { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public string Speed { get; set; } = string.Empty;
    public string Latency { get; set; } = string.Empty;
}

/// <summary>「场景」列表的一行，颜色随是否选中变化。</summary>
public sealed class SceneRow
{
    public string Name { get; set; } = string.Empty;
    public Brush Dot { get; set; } = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
    public Brush Ink { get; set; } = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
}

/// <summary>
/// 概览页：三栏控制台——左「延迟环 + 场景」、中「实时连接」、右「节点 + 走势」。
/// 所有元素直接赋值刷新，1 秒一次。
/// </summary>
public sealed partial class OverviewPage : Page
{
    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(1);
    private const double RingSize = 172;
    private const double RingThickness = 7;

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

        RefreshState();
        RefreshConnections();
        RefreshNode();
        DrawSpark();
    }

    // ---------------- 状态与读数 ----------------
    private void RefreshState()
    {
        var running = Session.IsRunning;
        var busy = Session.IsBusy;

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

        ClockText.Text = $"最近更新 {DateTime.Now:HH:mm:ss} · 场景 {(Session.ActiveScene?.Name ?? "未选择")}";
        SceneNameText.Text = Session.ActiveScene?.Name ?? "未选择";

        UpRateText.Text = RateText(Session.UploadBytesPerSecond);
        DownRateText.Text = RateText(Session.BytesPerSecond);
        UptimeText.Text = running ? Format.Elapsed(Session.Elapsed) : "—";

        // 延迟：数字用墨色，环用质量色
        if (Session.LatencyTesting)
        {
            LatencyValue.Text = "…";
            LatencyValue.Foreground = Res("TextFillColorPrimaryBrush");
            RingPath.Data = null;
        }
        else if (Session.Latency is { } ms)
        {
            LatencyValue.Text = ms.ToString();
            LatencyValue.Foreground = Res("TextFillColorPrimaryBrush");
            DrawRing(ms);
        }
        else
        {
            LatencyValue.Text = "—";
            LatencyValue.Foreground = Res("TextFillColorTertiaryBrush");
            RingPath.Data = null;
        }

        PowerText.Text = running ? "停止加速" : busy ? "切换中" : "开始加速";
        PowerIcon.Glyph = running ? "\uE71A" : "\uE768";
        PowerButton.Style = (Style)Application.Current.Resources[
            running ? "AccentButtonStyle" : "DefaultButtonStyle"];
        PowerButton.IsEnabled = !busy;
    }

    /// <summary>把延迟映射成环的扫过角度：越低越满。</summary>
    private void DrawRing(int ms)
    {
        var fraction = Math.Clamp(1 - Math.Min(ms, 300) / 300.0, 0.03, 1);
        var radius = (RingSize - RingThickness) / 2;
        var center = RingSize / 2;

        var start = -90.0;
        var sweep = 360 * fraction;
        var end = start + sweep;

        var figure = new PathFigure { StartPoint = OnCircle(center, radius, start), IsClosed = false };
        figure.Segments.Add(new ArcSegment
        {
            Point = OnCircle(center, radius, end),
            Size = new Size(radius, radius),
            IsLargeArc = sweep > 180,
            SweepDirection = SweepDirection.Clockwise
        });

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        RingPath.Data = geometry;

        RingPath.Stroke = ms < 80
            ? Res("SystemFillColorSuccessBrush")
            : ms < 150 ? Res("SystemFillColorCautionBrush") : Res("SystemFillColorCriticalBrush");
    }

    private static Point OnCircle(double center, double radius, double degrees)
    {
        var rad = degrees * Math.PI / 180;
        return new Point(center + radius * Math.Cos(rad), center + radius * Math.Sin(rad));
    }

    private static string RateText(ulong bytesPerSecond)
    {
        var value = (double)bytesPerSecond;
        if (value < 1024)
            return $"{value:0} B/s";
        if (value < 1024 * 1024)
            return $"{value / 1024:0.#} K/s";
        return $"{value / 1024 / 1024:0.#} M/s";
    }

    private static string BytesText(ulong bytes)
    {
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        var value = (double)bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        return $"{value:0.#} {units[unit]}";
    }

    // ---------------- 连接 ----------------
    private void RefreshConnections()
    {
        var active = ConnectionTrackerService.Instance.ActiveConnections;
        var rows = active
            .OrderByDescending(c => c.DownSpeedBps)
            .Take(14)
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
        ConnSubText.Text = $"{active.Count} 条";
        ConnFooterText.Text = rows.Length == 0 ? "暂无活跃连接" : $"显示前 {rows.Length} 条 · 按下行排序";
        ConnCountText.Text = active.Count.ToString();
    }

    // ---------------- 节点 ----------------
    private void RefreshNode()
    {
        var server = Session.ActiveScene is { } scene ? SceneService.FindServer(scene) : null;

        NodeNameText.Text = server == null
            ? "未选择节点"
            : string.IsNullOrWhiteSpace(server.Remarks) ? server.Address : server.Remarks;
        NodeAddressText.Text = server == null ? "—" : $"{server.Address}:{server.Port}";
        ProtoText.Text = server?.ConfigType.ToString() ?? "—";

        var modes = Session.ActiveScene is { } s ? SceneService.FindModes(s) : null;
        ModeBadgeText.Text = modes == null || modes.Count == 0
            ? "—"
            : Format.ModeTypesSummary(modes, longName: false);

        TotalText.Text = BytesText(Session.TotalBytes);
        NatText.Text = Session.NatTesting ? "…" : Format.Nat(Session.NatResult);
    }

    // ---------------- 走势 ----------------
    private void DrawSpark()
    {
        var history = Session.RateHistory;
        var width = SparkHost.ActualWidth;
        var height = SparkHost.ActualHeight;
        if (history.Count < 2 || width < 8 || height < 8)
        {
            RateLine.Points = new PointCollection();
            SparkCaption.Text = "近 60 秒 · 等待数据";
            return;
        }

        var values = history.ToArray();
        var max = values.Max();
        if (max <= 0)
        {
            RateLine.Points = new PointCollection();
            SparkCaption.Text = "近 60 秒 · 无流量";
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
        SparkCaption.Text = $"近 60 秒 · 峰值 {RateText((ulong)max)}";
    }

    // ---------------- 场景 ----------------
    private void RebuildScenes()
    {
        _scenes.Clear();
        _scenes.AddRange(SceneService.Scenes);

        SceneList.Items.Clear();
        foreach (var scene in _scenes)
        {
            var active = ReferenceEquals(scene, Session.ActiveScene);
            SceneList.Items.Add(new SceneRow
            {
                Name = scene.Name,
                Dot = active ? Res("AccentFillColorDefaultBrush") : Res("TextFillColorTertiaryBrush"),
                Ink = active ? Res("AccentTextFillColorPrimaryBrush") : Res("TextFillColorSecondaryBrush")
            });
        }
    }

    private async void SceneList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not SceneRow row)
            return;
        var scene = _scenes.FirstOrDefault(s => s.Name == row.Name);
        if (scene == null)
            return;
        await Session.ToggleAsync(scene);
        RebuildScenes();
    }

    // ---------------- 交互 ----------------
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

    private void Nodes_Click(object sender, RoutedEventArgs e) => App.MainWindow?.Navigate("Nodes");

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
