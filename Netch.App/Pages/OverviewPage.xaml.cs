using System.Collections.ObjectModel;
using Microsoft.UI.Dispatching;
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
    public string Process { get; init; } = string.Empty;
    public string Target { get; init; } = string.Empty;
    public string Speed { get; init; } = string.Empty;
    public string Action { get; init; } = string.Empty;
}

/// <summary>右侧「全部场景」列表的一行。</summary>
public sealed class SceneRow
{
    public string Name { get; init; } = string.Empty;
    public string Glyph { get; init; } = "\uF0E2";
    public string Note { get; init; } = string.Empty;
}

/// <summary>
/// 概览页：按「代理服务 / 上传下载 / 场景切换 / 节点·配置·诊断 / 实时连接」的卡片网格重建。
/// 所有绑定属性靠 1 秒一次的 <see cref="Bindings.Update"/> 刷新，不依赖 INPC。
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

    // ---------------- 绑定属性 ----------------
    private Session Session => Session.Current;

    public string ClockText => "更新于 " + DateTime.Now.ToString("HH:mm:ss");

    public string PowerText => i18N.Translate(Session.IsRunning ? "Stop" : "Start");

    public Style PowerStyle => (Style)Application.Current.Resources[Session.State is State.Started or State.Starting
        ? "AccentButtonStyle" : "DefaultButtonStyle"];

    public string StateText => Session.IsRunning ? "运行中" : Session.IsBusy ? "切换中" : "未连接";

    public string SceneName => Session.ActiveScene?.Name ?? i18N.Translate("Not connected");

    public string SublineText => Session.ActiveScene is { } scene
        ? string.Join(" · ", ModeText, NodeText)
        : i18N.Translate("Click a scene to connect");

    public string UptimeText => Session.IsRunning ? Format.Elapsed(Session.Elapsed) : "—";

    public string NodeText
    {
        get
        {
            var server = Session.ActiveScene is { } scene ? SceneService.FindServer(scene) : null;
            if (server == null)
                return "—";
            var name = string.IsNullOrWhiteSpace(server.Remarks) ? server.Address : server.Remarks;
            return $"{name}";
        }
    }

    public string NodeSubText
    {
        get
        {
            var server = Session.ActiveScene is { } scene ? SceneService.FindServer(scene) : null;
            return server == null ? "尚未选择节点" : $"{server.Address}:{server.Port}";
        }
    }

    public string ModeText
    {
        get
        {
            if (Session.ActiveScene is not { } scene)
                return "—";
            var modes = SceneService.FindModes(scene);
            return modes.Count == 0 ? "—" : Format.ModeTypesSummary(modes, longName: modes.Count == 1);
        }
    }

    public string UpText => Format.Rate(Session.UploadBytesPerSecond);
    public string DownText => Format.Rate(Session.BytesPerSecond);
    public string UpTotalText => "实时 · 每秒刷新";
    public string DownTotalText => "累计 " + BytesText(Session.TotalBytes);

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

    public string SceneCountText => SceneService.Scenes.Count.ToString();
    public string NodeCountText => Global.Settings.Server.Count.ToString();

    public string ModeCountText
    {
        get
        {
            try
            {
                return Directory.GetFiles(ModeService.Instance.ModeDirectoryFullName, "*.txt").Length.ToString();
            }
            catch
            {
                return "—";
            }
        }
    }

    public string LatencyText => Session.LatencyTesting ? "…" : Session.Latency is { } ms ? $"{ms} ms" : "超时";

    public string NatText => Session.NatTesting ? "…" : Format.Nat(Session.NatResult);

    public string ConnCountText => Conns.Count.ToString();

    public Visibility EmptyConnVisibility => Conns.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

    public string FooterText => $"内核 {StateText} · {ModeText}";

    public string TrafficText => $"↑ {UpText}   ↓ {DownText}";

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
        RefreshConnections();
        DrawRate();
        Bindings.Update();
    }

    private void RebuildScenes()
    {
        _scenes.Clear();
        _scenes.AddRange(SceneService.Scenes);

        SceneStrip.Children.Clear();
        foreach (var scene in _scenes)
        {
            var button = new Button
            {
                Tag = scene,
                Content = new TextBlock
                {
                    Text = scene.Name,
                    FontSize = 13,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
                },
                Padding = new Thickness(16, 0, 16, 0),
                Height = 36,
                CornerRadius = new CornerRadius(18),
                Margin = new Thickness(0, 0, 0, 0)
            };
            button.Click += SceneButton_Click;
            SceneStrip.Children.Add(button);
        }

        SceneList.Items.Clear();
        foreach (var scene in _scenes)
        {
            SceneList.Items.Add(new SceneRow
            {
                Name = scene.Name,
                Glyph = SceneIcon.ToGlyph(scene.Icon),
                Note = string.Empty
            });
        }
    }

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
                Action = c.IsDirect ? "直连" : "代理"
            })
            .ToArray();

        Conns.Clear();
        foreach (var row in rows)
            Conns.Add(row);
    }

    private void DrawRate()
    {
        var history = Session.RateHistory;
        if (history.Count < 2)
        {
            RateLine.Points = new PointCollection();
            return;
        }

        var values = history.ToArray();
        var max = values.Max();
        var width = RateLine.ActualWidth;
        var height = RateLine.ActualHeight;
        if (width < 4 || height < 4 || max <= 0)
        {
            RateLine.Points = new PointCollection();
            return;
        }

        var points = new PointCollection();
        for (var i = 0; i < values.Length; i++)
        {
            var x = i * width / (values.Length - 1);
            var y = height - values[i] / max * (height - 4) - 2;
            points.Add(new Point(x, y));
        }
        RateLine.Points = points;
    }

    private async void SceneButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Scene scene })
            await Session.ToggleAsync(scene);
    }

    private async void Power_Click(object sender, RoutedEventArgs e)
    {
        if (Session.IsRunning)
            await Session.StopAsync();
        else if (Session.ActiveScene is { } scene)
            await Session.StartAsync(scene);
    }

    private async void Latency_Click(object sender, RoutedEventArgs e) => await Session.RetestLatencyAsync();

    private async void Nat_Click(object sender, RoutedEventArgs e) => await Session.RetestNatAsync();

    private void Nodes_Click(object sender, RoutedEventArgs e) => App.MainWindow?.Navigate("Nodes");

    private void Scenes_Click(object sender, RoutedEventArgs e) => App.MainWindow?.Navigate("Scenes");
}
