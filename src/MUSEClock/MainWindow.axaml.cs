using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using MUSEClock.Core;

namespace MUSEClock;

/// <summary>
/// 枠なし・透明な丸い時計ウィンドウ。
/// 左ドラッグで移動、右クリックメニュー（最前面の切替・表示モード・大きさ・終了）。
/// 位置・大きさ・最前面・表示モードは JSON 設定に保存し、次回起動で復元する。
/// </summary>
public partial class MainWindow : Window
{
    private readonly SettingsStore _store = SettingsStore.Default();
    private readonly AppSettings _settings;
    private readonly DispatcherTimer _tickTimer;
    private readonly DispatcherTimer _saveTimer;
    private bool _ready;

    private MenuItem _topmostItem = null!;
    private readonly List<(MenuItem Item, DisplayMode Mode)> _modeItems = new();
    private readonly List<(MenuItem Item, double Size)> _sizeItems = new();

    public MainWindow()
    {
        InitializeComponent();

        _settings = _store.Load();

        WindowDecorations = WindowDecorations.None;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Background = Brushes.Transparent;
        CanResize = false;
        ShowInTaskbar = true;

        Width = _settings.Size;
        Height = _settings.Size;
        Topmost = _settings.Topmost;
        View.Mode = _settings.Mode;
        View.State = ClockEngine.Compute(DateTime.Now);

        BuildContextMenu();

        // 秒針を滑らかに動かすため、約33ミリ秒ごとに時刻を読み直して描き直す。
        _tickTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        _tickTimer.Tick += (_, _) => View.State = ClockEngine.Compute(DateTime.Now);

        // ドラッグ中は位置変更が連続するので、止まってから少し待って保存する。
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            SaveSettings();
        };

        Opened += OnOpened;
        PositionChanged += (_, _) =>
        {
            if (!_ready)
                return;
            _saveTimer.Stop();
            _saveTimer.Start();
        };
        Closing += (_, _) => SaveSettings();
        PointerPressed += OnPointerPressed;
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        // 前回の位置が今の画面のどこかに見える範囲なら復元する。見えない場合は中央のまま。
        if (_settings.WindowX is int x && _settings.WindowY is int y)
        {
            var probe = new PixelPoint(x + 20, y + 20);
            bool onScreen = Screens.All.Any(s => s.WorkingArea.Contains(probe));
            if (onScreen)
                Position = new PixelPoint(x, y);
        }
        _ready = true;
        _tickTimer.Start();
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            BeginMoveDrag(e);
    }

    private void BuildContextMenu()
    {
        var menu = new ContextMenu();

        _topmostItem = new MenuItem();
        _topmostItem.Click += (_, _) =>
        {
            Topmost = !Topmost;
            SaveSettings();
        };
        menu.Items.Add(_topmostItem);
        menu.Items.Add(new Separator());

        var modeMenu = new MenuItem { Header = "表示モード" };
        foreach (var mode in new[] { DisplayMode.AnalogDigital, DisplayMode.AnalogOnly, DisplayMode.DigitalOnly })
        {
            var item = new MenuItem();
            item.Click += (_, _) =>
            {
                View.Mode = mode;
                SaveSettings();
            };
            _modeItems.Add((item, mode));
            modeMenu.Items.Add(item);
        }
        menu.Items.Add(modeMenu);

        var sizeMenu = new MenuItem { Header = "大きさ" };
        foreach (var size in new[] { 240.0, 320.0, 420.0 })
        {
            var item = new MenuItem();
            item.Click += (_, _) =>
            {
                Width = size;
                Height = size;
                SaveSettings();
            };
            _sizeItems.Add((item, size));
            sizeMenu.Items.Add(item);
        }
        menu.Items.Add(sizeMenu);

        menu.Items.Add(new Separator());
        var exitItem = new MenuItem { Header = "終了" };
        exitItem.Click += (_, _) =>
        {
            SaveSettings();
            Close();
        };
        menu.Items.Add(exitItem);

        menu.Opening += (_, _) => RefreshMenuLabels();
        RefreshMenuLabels();
        View.ContextMenu = menu;
    }

    /// <summary>メニューの見出しに現在の状態（オン／オフ、選択中）を反映する。</summary>
    private void RefreshMenuLabels()
    {
        _topmostItem.Header = Topmost ? "✓ 常に最前面" : "常に最前面";
        var modeLabels = new Dictionary<DisplayMode, string>
        {
            [DisplayMode.AnalogDigital] = "アナログ＋デジタル",
            [DisplayMode.AnalogOnly] = "アナログのみ",
            [DisplayMode.DigitalOnly] = "デジタルのみ",
        };
        foreach (var (item, mode) in _modeItems)
            item.Header = (View.Mode == mode ? "✓ " : "") + modeLabels[mode];
        var sizeLabels = new Dictionary<double, string> { [240.0] = "小（240）", [320.0] = "中（320）", [420.0] = "大（420）" };
        foreach (var (item, size) in _sizeItems)
            item.Header = (Math.Abs(Width - size) < 1 ? "✓ " : "") + sizeLabels[size];
    }

    /// <summary>検証用（--smoketest）：表示モードを外から切り替える。</summary>
    public void SetModeForTest(DisplayMode mode) => View.Mode = mode;

    private void SaveSettings()
    {
        if (!_ready)
            return;
        _settings.WindowX = Position.X;
        _settings.WindowY = Position.Y;
        _settings.Size = Width;
        _settings.Topmost = Topmost;
        _settings.DisplayMode = View.Mode.ToString();
        _store.Save(_settings);
    }
}
