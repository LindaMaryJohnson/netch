using Microsoft.UI.Xaml;

namespace Netch.App.Services;

/// <summary>可选皮肤。</summary>
public enum AppSkin
{
    /// <summary>原厂 Fluent：跟随系统强调色。</summary>
    Base,

    /// <summary>Pulse：信号青。</summary>
    Pulse,

    /// <summary>FlClash：Material 3。</summary>
    FlClash,

    /// <summary>Gauge：冷石墨 + 铜。</summary>
    Gauge
}

/// <summary>
/// 运行中换肤。这是**可选**组件：
/// App.xaml 已经静态合并了 PaletteGauge + GaugeStyles，不引用本文件也能编译、能跑。
/// 只有当你想在设置页里切皮肤时才需要它——它会往 MergedDictionaries 末尾再追加一份调色板。
///
/// 注意：ThemeResource 不会对已实例化的控件重新求值，所以 Apply 之后要重启进程才完全生效
/// （<see cref="RestartRequired"/> 会变 true）。
/// 本文件刻意不依赖 Setting 模型与 MainWindow，所以复制进来就能编译。
/// </summary>
public static class ThemeService
{
    private const string BaseSkinUri = "ms-appx:///Themes/PaletteBase.xaml";
    private const string PulseSkinUri = "ms-appx:///Themes/PalettePulse.xaml";
    private const string FlClashSkinUri = "ms-appx:///Themes/PaletteFlClash.xaml";
    private const string GaugeSkinUri = "ms-appx:///Themes/PaletteGauge.xaml";

    private static ResourceDictionary? _palette;

    /// <summary>当前进程实际加载的皮肤。</summary>
    public static AppSkin Current { get; private set; } = AppSkin.Gauge;

    /// <summary>换过皮肤、需要重启才能完全生效。</summary>
    public static bool RestartRequired { get; private set; }

    private static string UriOf(AppSkin skin) => skin switch
    {
        AppSkin.Base => BaseSkinUri,
        AppSkin.Pulse => PulseSkinUri,
        AppSkin.FlClash => FlClashSkinUri,
        _ => GaugeSkinUri
    };

    /// <summary>切到指定皮肤。同皮肤重复调用是空操作。</summary>
    public static void Apply(AppSkin skin)
    {
        if (skin == Current)
            return;

        var merged = Application.Current.Resources.MergedDictionaries;

        if (_palette is not null)
            merged.Remove(_palette);

        _palette = new ResourceDictionary { Source = new Uri(UriOf(skin)) };
        merged.Add(_palette);          // 末尾追加 → 压过 App.xaml 里静态合并的那一份

        Current = skin;
        RestartRequired = true;
    }

    // 想做持久化，就在 Setting 里加一个字段自己读写，本文件不依赖它，保证「复制进来就能编译」：
    //   Global.Settings.Skin = skin;
}
