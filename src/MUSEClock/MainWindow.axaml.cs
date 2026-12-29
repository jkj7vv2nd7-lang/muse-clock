using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using MUSEClock.Core;

namespace MUSEClock;

/// <summary>
/// 枠なし・透明な丸い時計ウィンドウ。
/// 左ドラッグで移動、右クリックメニューで各種切替。
/// 位置・大きさ・表示モード・重なり順などは JSON 設定に保存し、次回起動で復元する。
/// 重なり順は「最前面／通常／最下層／壁紙側（デスクトップ層）」の4つ。
/// 壁紙側は非公式な仕組みを使うため、失敗したら最下層で代替し、
/// どちらで動いているかをメニューに表示する。
/// </summary>
public partial class MainWindow : Window
{
    private readonly SettingsStore _store = SettingsStore.Default();
    private readonly AppSettings _settings;
    private readonly DispatcherTimer _tickTimer;
    private readonly DispatcherTimer _saveTimer;
    private readonly ChimeScheduler _chime = new(DateTime.Now);
    private DateTime? _animStart;
    private Bitmap? _customBackground;
    private string? _customBackgroundKey;
    private bool _ready;

    private IntPtr _hwnd;
    private IntPtr _desktopWorkerW;
    private bool _desktopActive;
    private int _houseTicks;

    private MenuItem _rotationItem = null!;
    private MenuItem _soundItem = null!;
    private MenuItem _clickThroughItem = null!;
    private MenuItem _autoStartItem = null!;
    private MenuItem _desktopItem = null!;
    private readonly List<(MenuItem Item, DisplayMode Mode)> _modeItems = new();
    private readonly List<(MenuItem Item, double Size)> _sizeItems = new();
    private readonly List<(MenuItem Item, LayerMode Layer)> _layerItems = new();
    private readonly List<(MenuItem Item, string Id)> _voiceItems = new();
    private MenuItem _customSoundItem = null!;
    private MenuItem _clearCustomItem = null!;
    private MenuItem _bgStandardItem = null!;
    private readonly List<(MenuItem Item, string Id)> _bgPatternItems = new();
    private MenuItem _bgPickItem = null!;
    private MenuItem _bgUseItem = null!;

    /// <summary>時報の回転演出の長さ（秒）。</summary>
    private const double SpinSeconds = 1.4;

    /// <summary>
    /// タスクトレイが使えるかどうか（App が設定する）。
    /// クリック透過の復帰手段が無い環境では、透過を有効にしないための安全弁に使う。
    /// </summary>
    public bool TrayReady { get; set; }

    public MainWindow()
    {
        InitializeComponent();

        _settings = _store.Load();

        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowDecorations = WindowDecorations.None;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Background = Brushes.Transparent;
        CanResize = false;
        ShowInTaskbar = true;

        Width = _settings.Size;
        Height = _settings.Size;
        View.Mode = _settings.Mode;
        View.State = ClockEngine.Compute(DateTime.Now);
        ApplyBackground();

        BuildContextMenu();

        // 秒針を滑らかに動かすため、約33ミリ秒ごとに時刻を読み直して描き直す。
        // あわせて時報（正時・30分）の境界チェックと、回転演出の進行もここで行う。
        _tickTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        _tickTimer.Tick += (_, _) => OnTick();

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
        PointerWheelChanged += OnPointerWheel;
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        _hwnd = this.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;

        // 前回の位置が今の画面のどこかに十分見える範囲なら復元する。
        // モニターが外れて見えなくなっていたら、中央（初期位置）のままにする。
        if (_settings.WindowX is int x && _settings.WindowY is int y)
        {
            int phys = (int)Math.Round(Width * RenderScaling);
            if (WindowPlacement.IsSufficientlyVisible(x, y, phys, CurrentAreas()))
                Position = new PixelPoint(x, y);
        }

        ApplyLayer();
        ApplyClickThrough();
        ApplyOpacity();

        // 自動起動は、設定の意図と OS 側の実態（登録パスまで）を起動時にそろえる
        if (_settings.AutoStart && !PlatformIntegration.AutoStartMatchesCurrent())
            PlatformIntegration.SetAutoStart(true);
        else if (!_settings.AutoStart && PlatformIntegration.GetAutoStart())
            PlatformIntegration.SetAutoStart(false);

        Screens.Changed += (_, _) => RescueIfOffScreen();
        _ready = true;
        _tickTimer.Start();
    }

    /// <summary>今つながっているモニターの作業領域の一覧。</summary>
    private List<ScreenArea> CurrentAreas()
        => Screens.All
            .Select(s => new ScreenArea(s.WorkingArea.X, s.WorkingArea.Y, s.WorkingArea.Width, s.WorkingArea.Height))
            .ToList();

    /// <summary>モニターが外れるなどして時計が見えなくなっていたら、主画面の中央へ戻す。</summary>
    private void RescueIfOffScreen()
    {
        if (!_ready || _desktopActive)
            return;
        var areas = CurrentAreas();
        if (areas.Count == 0)
            return;
        int phys = (int)Math.Round(Width * RenderScaling);
        if (WindowPlacement.IsSufficientlyVisible(Position.X, Position.Y, phys, areas))
            return;
        var primary = Screens.Primary ?? Screens.All[0];
        var area = new ScreenArea(primary.WorkingArea.X, primary.WorkingArea.Y, primary.WorkingArea.Width, primary.WorkingArea.Height);
        var (cx, cy) = WindowPlacement.CenteredPosition(area, phys);
        Position = new PixelPoint(cx, cy);
        SaveSettings();
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.ClickCount >= 2 && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            OpenSettings();
            return;
        }
        // 壁紙側にいるときとクリック透過のときはドラッグしない
        if (_desktopActive || _settings.ClickThrough)
            return;
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            BeginMoveDrag(e);
    }

    /// <summary>マウスホイールで大きさを変える（中心がずれないよう位置も補正する）。</summary>
    private void OnPointerWheel(object? sender, PointerWheelEventArgs e)
    {
        if (_desktopActive || _settings.ClickThrough || e.Delta.Y == 0)
            return;
        double old = Width;
        double next = Math.Clamp(old + Math.Sign(e.Delta.Y) * 20, AppSettings.MinSize, AppSettings.MaxSize);
        if (Math.Abs(next - old) < 1)
            return;
        int shift = (int)Math.Round((old - next) / 2 * RenderScaling);
        Width = next;
        Height = next;
        Position = new PixelPoint(Position.X + shift, Position.Y + shift);
        SaveSettings();
        RefreshMenuLabels();
    }

    /// <summary>毎フレームの処理：時刻の更新、時報の発動、回転演出の進行、定期的な見守り。</summary>
    private void OnTick()
    {
        var now = DateTime.Now;
        View.State = ClockEngine.Compute(now);

        _chime.IntervalMinutes = _settings.ChimeIntervalMinutes;
        if (_chime.Check(now) is { } slot)
        {
            if (_settings.ChimeSound)
                PlayChimeSound(slot);
            if (_settings.SpeechEnabled)
                Speech.Speak(SpeechText.For(slot), _settings.SpeechVolume);
            if (_settings.ChimeRotation)
                _animStart = now;
        }

        double rotation = 0;
        if (_animStart is { } start)
        {
            double p = (now - start).TotalSeconds / SpinSeconds;
            if (p >= 1)
                _animStart = null;
            else
                rotation = 360.0 * (1 - Math.Pow(1 - p, 3)); // 最初は速く、終わりはそっと止まる
        }
        View.FaceRotationDeg = rotation;

        // 約3秒に1回の見守り：最下層の維持、デスクトップ層の付け直し、画面外の救出
        if (++_houseTicks >= 90)
        {
            _houseTicks = 0;
            Housekeeping();
        }
    }

    private void Housekeeping()
    {
        switch (_settings.LayerValue)
        {
            case LayerMode.Bottom:
                if (WindowsIntegration.IsWindows)
                    WindowsIntegration.SendToBottom(_hwnd);
                break;
            case LayerMode.Desktop:
                if (_desktopActive && !WindowsIntegration.IsAttachedTo(_hwnd, _desktopWorkerW))
                {
                    // Explorer の再起動などで外れたら、付け直しを試みる
                    _desktopActive = false;
                    TryAttachDesktop();
                }
                else if (!_desktopActive)
                {
                    TryAttachDesktop();
                }
                break;
        }
        RescueIfOffScreen();
    }

    // ---------- 重なり順 ----------

    /// <summary>重なり順を設定して、その場で反映する。</summary>
    public void SetLayer(LayerMode layer)
    {
        _settings.Layer = layer.ToString();
        ApplyLayer();
        SaveSettings();
    }

    private void ApplyLayer()
    {
        var layer = _settings.LayerValue;
        if (layer != LayerMode.Desktop && _desktopActive)
            DetachDesktop();
        Topmost = layer == LayerMode.Topmost;
        if (OperatingSystem.IsMacOS())
        {
            _desktopActive = layer == LayerMode.Desktop
                && PlatformIntegration.MacSetWindowLevel(_hwnd, layer);
            if (layer != LayerMode.Desktop)
                PlatformIntegration.MacSetWindowLevel(_hwnd, layer);
        }
        else
        {
            switch (layer)
            {
                case LayerMode.Bottom:
                    WindowsIntegration.SendToBottom(_hwnd);
                    break;
                case LayerMode.Desktop:
                    if (!_desktopActive)
                        TryAttachDesktop();
                    break;
            }
        }
        RefreshMenuLabels();
    }

    /// <summary>デスクトップ層への付け替え。失敗したら最下層で代替する（状態はメニューに出る）。</summary>
    private void TryAttachDesktop()
    {
        if (!WindowsIntegration.IsWindows || _hwnd == IntPtr.Zero)
        {
            _desktopActive = false;
            return;
        }
        var pos = WindowsIntegration.GetScreenPosition(_hwnd) ?? (Position.X, Position.Y);
        var worker = WindowsIntegration.FindDesktopWorkerW();
        if (worker != IntPtr.Zero && WindowsIntegration.TryAttachToDesktop(_hwnd, worker, pos.X, pos.Y))
        {
            _desktopWorkerW = worker;
            _desktopActive = true;
        }
        else
        {
            _desktopActive = false;
            WindowsIntegration.SendToBottom(_hwnd); // 代替表示
        }
        RefreshMenuLabels();
    }

    private void DetachDesktop()
    {
        WindowsIntegration.DetachFromDesktop(_hwnd);
        _desktopActive = false;
        _desktopWorkerW = IntPtr.Zero;
        // 通常のウィンドウに戻ったら、保存していた位置へ
        if (_settings.WindowX is int x && _settings.WindowY is int y)
            Position = new PixelPoint(x, y);
    }

    /// <summary>いま実際にどう表示されているか（メニュー表示用）。</summary>
    private string LayerStatusText => _settings.LayerValue switch
    {
        LayerMode.Topmost => "最前面",
        LayerMode.Normal => "通常",
        LayerMode.Bottom => PlatformIntegration.BottomLayerSupported
            ? "最下層で表示中"
            : "代替表示（通常）で表示中：最下層はこのOSでは使えません",
        LayerMode.Desktop => _desktopActive
            ? "デスクトップ層で表示中"
            : PlatformIntegration.BottomLayerSupported
                ? "代替表示（最下層）で表示中"
                : "代替表示（通常）で表示中：壁紙側はこのOSでは使えません",
        _ => "",
    };

    // ---------- クリック透過 ----------

    private void ApplyClickThrough()
    {
        bool on = _settings.ClickThrough;
        // 復帰手段（トレイ／メニューバー）が無い環境では、閉じ込め防止のため透過にしない
        if (on && !TrayReady)
            on = false;
        if (on && !PlatformIntegration.ClickThroughSupported)
            on = false;
        PlatformIntegration.SetClickThrough(_hwnd, on);
    }

    /// <summary>タスクトレイから：クリック透過を解除する。</summary>
    public void DisableClickThroughFromTray()
    {
        _settings.ClickThrough = false;
        ApplyClickThrough();
        SaveSettings();
        RefreshMenuLabels();
    }

    /// <summary>トレイメニューから：重なり順を最前面に変えて出す（設定として保存する）。</summary>
    public void ShowFromTray()
    {
        SetLayer(LayerMode.Topmost);
        Activate();
    }

    /// <summary>トレイアイコンのクリック：設定は変えず、一時的に手前に出すだけ。</summary>
    public void ActivateFromTray()
    {
        if (_desktopActive)
        {
            ShowFromTray();
            return;
        }
        Topmost = true;
        Activate();
        // 次の見守りで元の重なり順に戻るよう、少し置いてから反映し直す
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            ApplyLayer();
        };
        timer.Start();
    }

    /// <summary>タスクトレイから：終了する。</summary>
    public void ExitFromTray()
    {
        SaveSettings();
        Close();
    }

    // ---------- 時報の音 ----------

    /// <summary>
    /// 時報の音を鳴らす。正時用／30分用の登録があればそれを、
    /// なければ共通の登録、それも無ければ同梱の標準音。
    /// </summary>
    private void PlayChimeSound(DateTime slot)
    {
        var path = ChimeSounds.Resolve(
            slot, _settings.ChimeSoundPath, _settings.ChimeSoundPathHour, _settings.ChimeSoundPathHalf,
            File.Exists);
        if (path is not null)
            SoundPlayer.PlayWavFile(path);
        else
            SoundPlayer.PlayWavBytes(BundledAssets.Voice(_settings.ChimeVoiceId));
    }

    /// <summary>試し聞き：指定の WAV（null なら、いま選んでいる同梱の候補）を鳴らす。</summary>
    public void PreviewSound(string? path)
    {
        if (path is not null && File.Exists(path))
            SoundPlayer.PlayWavFile(path);
        else
            SoundPlayer.PlayWavBytes(BundledAssets.Voice(_settings.ChimeVoiceId));
    }

    /// <summary>試し聞き：同梱の候補を鳴らす。</summary>
    public void PreviewVoice(string id) => SoundPlayer.PlayWavBytes(BundledAssets.Voice(id));

    /// <summary>読み上げのテスト。</summary>
    public void PreviewSpeech() => Speech.Speak(SpeechText.TestPhrase, _settings.SpeechVolume);

    // ---------- 背景 ----------

    /// <summary>
    /// 設定にしたがって背景を切り替える。
    /// 画像ファイルが指定されていて読み込めればそれを、だめなら標準キャラクターにする。
    /// 元の画像ファイルは参照するだけで、加工も削除もしない。
    /// </summary>
    private void ApplyBackground()
    {
        // 自分の画像を使うときだけ読み込む。同じファイルなら読み直さない
        // （透明度スライダー等のたびに大きな写真をデコードしないため）。
        Bitmap? custom = null;
        var path = _settings.BackgroundSourceValue == BackgroundSource.Custom
            ? _settings.BackgroundImagePath
            : null;
        string? key = null;
        if (path is not null && File.Exists(path))
        {
            var info = new FileInfo(path);
            key = $"{path}|{info.Length}|{info.LastWriteTimeUtc.Ticks}";
            if (key == _customBackgroundKey && _customBackground is not null)
            {
                custom = _customBackground;
            }
            else
            {
                try
                {
                    custom = new Bitmap(path);
                }
                catch
                {
                    custom = null; // 読めない画像なら標準に戻す（設定のパス自体は残す）
                    key = null;
                }
            }
        }

        var old = _customBackground;
        _customBackground = custom;
        _customBackgroundKey = key;
        if (ReferenceEquals(old, custom))
            old = null;

        // 背景（地）とキャラクターは独立：地は種類から、キャラクターは表示オン・オフから決まる
        switch (_settings.BackgroundSourceValue)
        {
            case BackgroundSource.Pattern:
                View.BackgroundBitmap = BundledAssets.Pattern(_settings.BackgroundPatternId);
                View.BackgroundIsStandard = false;
                break;
            case BackgroundSource.Custom when custom is not null:
                View.BackgroundBitmap = custom;
                View.BackgroundIsStandard = false;
                break;
            default: // 標準、または自分の画像が読めないときの代替
                View.BackgroundBitmap = null;
                View.BackgroundIsStandard = true;
                break;
        }
        View.CharacterBitmap = BundledAssets.GirlBitmap;
        View.ShowCharacterImage = _settings.ShowCharacter;
        old?.Dispose();
    }

    /// <summary>画像ファイルを選ぶ（選ばなければ null）。メニューと設定画面で共用。</summary>
    public static async Task<string?> PickImageFile(TopLevel owner)
    {
        try
        {
            var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "背景にする画像を選んでください",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("画像ファイル") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.webp" } },
                },
            });
            return files.Count > 0 && files[0].Path is { IsAbsoluteUri: true } uri ? uri.LocalPath : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>WAV ファイルを選ぶ（選ばなければ null）。メニューと設定画面で共用。</summary>
    public static async Task<string?> PickWavFile(TopLevel owner)
    {
        try
        {
            var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "時報の音にする WAV ファイルを選んでください",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("WAV ファイル") { Patterns = new[] { "*.wav" } },
                },
            });
            return files.Count > 0 && files[0].Path is { IsAbsoluteUri: true } uri ? uri.LocalPath : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>背景にする画像を選ぶ。選んだらすぐ切り替えて保存する。</summary>
    private async void PickBackground()
    {
        if (await PickImageFile(this) is { } path)
        {
            _settings.BackgroundImagePath = path;
            _settings.BackgroundKind = nameof(BackgroundSource.Custom);
            ApplyBackground();
            SaveSettings();
        }
    }

    /// <summary>時報の音にする WAV を選ぶ。選んだら試しに1回鳴らす。</summary>
    private async void PickChimeSound()
    {
        if (await PickWavFile(this) is { } path)
        {
            _settings.ChimeSoundPath = path;
            SaveSettings();
            SoundPlayer.PlayWavFile(path); // 試し聞き
        }
    }

    // ---------- メニュー ----------

    private void BuildContextMenu()
    {
        var menu = new ContextMenu();

        var layerMenu = new MenuItem { Header = "重なり順" };
        foreach (var layer in new[] { LayerMode.Topmost, LayerMode.Normal, LayerMode.Bottom, LayerMode.Desktop })
        {
            var item = new MenuItem();
            item.Click += (_, _) => SetLayer(layer);
            _layerItems.Add((item, layer));
            layerMenu.Items.Add(item);
            if (layer == LayerMode.Desktop)
                _desktopItem = item;
        }
        menu.Items.Add(layerMenu);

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

        _rotationItem = new MenuItem();
        _rotationItem.Click += (_, _) =>
        {
            _settings.ChimeRotation = !_settings.ChimeRotation;
            SaveSettings();
        };
        menu.Items.Add(_rotationItem);

        _soundItem = new MenuItem();
        _soundItem.Click += (_, _) =>
        {
            _settings.ChimeSound = !_settings.ChimeSound;
            SaveSettings();
        };
        menu.Items.Add(_soundItem);
        menu.Items.Add(new Separator());

        var bgMenu = new MenuItem { Header = "背景" };
        _bgStandardItem = new MenuItem { Header = "標準の背景" };
        _bgStandardItem.Click += (_, _) =>
        {
            _settings.BackgroundKind = nameof(BackgroundSource.Standard);
            ApplyBackground();
            SaveSettings();
            RefreshMenuLabels();
        };
        bgMenu.Items.Add(_bgStandardItem);
        foreach (var (pid, _) in BackgroundPatterns.All)
        {
            var item = new MenuItem();
            item.Click += (_, _) =>
            {
                _settings.BackgroundKind = nameof(BackgroundSource.Pattern);
                _settings.BackgroundPatternId = pid;
                ApplyBackground();
                SaveSettings();
                RefreshMenuLabels();
            };
            _bgPatternItems.Add((item, pid));
            bgMenu.Items.Add(item);
        }
        bgMenu.Items.Add(new Separator());
        _bgPickItem = new MenuItem();
        _bgPickItem.Click += (_, _) => PickBackground();
        bgMenu.Items.Add(_bgPickItem);
        _bgUseItem = new MenuItem();
        _bgUseItem.Click += (_, _) =>
        {
            _settings.BackgroundKind = nameof(BackgroundSource.Custom);
            ApplyBackground();
            SaveSettings();
            RefreshMenuLabels();
        };
        bgMenu.Items.Add(_bgUseItem);
        menu.Items.Add(bgMenu);

        var voiceMenu = new MenuItem { Header = "時報の音" };
        foreach (var (id, _) in ChimeVoices.All)
        {
            var item = new MenuItem();
            item.Click += (_, _) =>
            {
                _settings.ChimeVoiceId = id;
                SaveSettings();
                PreviewVoice(id); // 選んだら試しに1回鳴らす
                RefreshMenuLabels();
            };
            _voiceItems.Add((item, id));
            voiceMenu.Items.Add(item);
        }
        voiceMenu.Items.Add(new Separator());
        _customSoundItem = new MenuItem();
        _customSoundItem.Click += (_, _) => PickChimeSound();
        voiceMenu.Items.Add(_customSoundItem);
        _clearCustomItem = new MenuItem { Header = "自分の音をすべてやめる" };
        _clearCustomItem.Click += (_, _) =>
        {
            _settings.ChimeSoundPath = null;
            _settings.ChimeSoundPathHour = null;
            _settings.ChimeSoundPathHalf = null;
            SaveSettings();
            RefreshMenuLabels();
        };
        voiceMenu.Items.Add(_clearCustomItem);
        menu.Items.Add(voiceMenu);
        menu.Items.Add(new Separator());

        _clickThroughItem = new MenuItem();
        _clickThroughItem.Click += (_, _) =>
        {
            _settings.ClickThrough = !_settings.ClickThrough;
            ApplyClickThrough();
            SaveSettings();
            RefreshMenuLabels();
        };
        menu.Items.Add(_clickThroughItem);

        _autoStartItem = new MenuItem();
        _autoStartItem.Click += (_, _) =>
        {
            _settings.AutoStart = !_settings.AutoStart;
            PlatformIntegration.SetAutoStart(_settings.AutoStart);
            SaveSettings();
            RefreshMenuLabels();
        };
        menu.Items.Add(_autoStartItem);
        menu.Items.Add(new Separator());

        var settingsItem = new MenuItem { Header = "設定…" };
        settingsItem.Click += (_, _) => OpenSettings();
        menu.Items.Add(settingsItem);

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

    /// <summary>メニューの見出しに現在の状態（オン／オフ、選択中、表示の実態）を反映する。</summary>
    private void RefreshMenuLabels()
    {
        var layerLabels = new Dictionary<LayerMode, string>
        {
            [LayerMode.Topmost] = "最前面",
            [LayerMode.Normal] = "通常",
            [LayerMode.Bottom] = "最下層",
            [LayerMode.Desktop] = "壁紙側",
        };
        foreach (var (item, layer) in _layerItems)
        {
            string label = layerLabels[layer];
            if (layer == LayerMode.Desktop && _settings.LayerValue == LayerMode.Desktop)
                label = $"壁紙側（{LayerStatusText}）";
            item.Header = (_settings.LayerValue == layer ? "✓ " : "") + label;
        }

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
        _rotationItem.Header = _settings.ChimeRotation ? "✓ 時報で回転" : "時報で回転";
        _soundItem.Header = _settings.ChimeSound ? "✓ 時報で音" : "時報で音";
        // 時報の音：自分の音が登録されているときはそちらが有効（候補には印を付けない）
        foreach (var (item, id) in _voiceItems)
            item.Header = (_settings.ChimeSoundPath is null && _settings.ChimeVoiceId == id ? "✓ " : "") + ChimeVoices.NameOf(id);
        _customSoundItem.Header = _settings.ChimeSoundPath is { } customPath
            ? $"✓ 自分の音：{Path.GetFileName(customPath)}"
            : "自分の音を選ぶ…（WAV）";
        _clearCustomItem.IsVisible = _settings.ChimeSoundPath is not null
            || _settings.ChimeSoundPathHour is not null
            || _settings.ChimeSoundPathHalf is not null;
        // 背景：いま有効な出どころに ✓ を付ける
        var bgKind = _settings.BackgroundSourceValue;
        _bgStandardItem.Header = (bgKind == BackgroundSource.Standard ? "✓ " : "") + "標準の背景";
        foreach (var (item, pid) in _bgPatternItems)
            item.Header = (bgKind == BackgroundSource.Pattern && _settings.BackgroundPatternId == pid ? "✓ " : "")
                          + BackgroundPatterns.NameOf(pid);
        _bgPickItem.Header = (bgKind == BackgroundSource.Custom ? "✓ " : "")
            + (_settings.BackgroundImagePath is { } bgPath
                ? $"自分の画像を選ぶ…（{Path.GetFileName(bgPath)}）"
                : "自分の画像を選ぶ…");
        _bgUseItem.Header = _settings.BackgroundImagePath is { } usePath
            ? $"自分の画像に戻る（{Path.GetFileName(usePath)}）"
            : "自分の画像に戻る";
        _bgUseItem.IsVisible = _settings.BackgroundImagePath is not null && bgKind != BackgroundSource.Custom;
        _clickThroughItem.Header = PlatformIntegration.ClickThroughSupported
            ? (_settings.ClickThrough ? "✓ クリック透過" : "クリック透過")
            : "クリック透過（このOSでは使えません）";
        _clickThroughItem.IsEnabled = PlatformIntegration.ClickThroughSupported;
        _autoStartItem.Header = _settings.AutoStart
            ? $"✓ {PlatformIntegration.OsName}起動時に自動起動"
            : $"{PlatformIntegration.OsName}起動時に自動起動";
        foreach (var (item, layer) in _layerItems)
        {
            if (layer is LayerMode.Bottom or LayerMode.Desktop)
                item.IsEnabled = PlatformIntegration.BottomLayerSupported;
        }
    }

    /// <summary>検証用（--smoketest）：表示モードを外から切り替える。</summary>
    public void SetModeForTest(DisplayMode mode) => View.Mode = mode;

    // ---------- 設定画面との連携 ----------

    /// <summary>設定そのもの（設定画面と共有する）。</summary>
    public AppSettings Settings => _settings;

    /// <summary>いま実際にどう表示されているか（設定画面の表示用）。</summary>
    public string CurrentLayerStatus => LayerStatusText;

    /// <summary>不透明度を設定から反映する。</summary>
    private void ApplyOpacity() => Opacity = _settings.OpacityPercent / 100.0;

    /// <summary>設定の内容を、時計の見た目と動きへまとめて反映して保存する。</summary>
    public void ApplyAllFromSettings()
    {
        Width = _settings.Size;
        Height = _settings.Size;
        View.Mode = _settings.Mode;
        ApplyLayer();
        ApplyOpacity();
        ApplyClickThrough();
        ApplyBackground();
        PlatformIntegration.SetAutoStart(_settings.AutoStart);
        SaveSettings();
        RefreshMenuLabels();
    }

    /// <summary>時計を主画面の中央へ戻す。</summary>
    public void CenterWindow()
    {
        var areas = CurrentAreas();
        if (areas.Count == 0)
            return;
        var primary = Screens.Primary ?? Screens.All[0];
        var area = new ScreenArea(primary.WorkingArea.X, primary.WorkingArea.Y, primary.WorkingArea.Width, primary.WorkingArea.Height);
        int phys = (int)Math.Round(Width * RenderScaling);
        var (cx, cy) = WindowPlacement.CenteredPosition(area, phys);
        Position = new PixelPoint(cx, cy);
        SaveSettings();
    }

    /// <summary>設定を初期状態に戻して反映する。</summary>
    public void ResetToDefaults()
    {
        var fresh = new AppSettings();
        foreach (var p in typeof(AppSettings).GetProperties())
        {
            if (p.CanRead && p.CanWrite)
                p.SetValue(_settings, p.GetValue(fresh));
        }
        ApplyAllFromSettings();
        CenterWindow();
    }

    /// <summary>読み込んだ設定をいまの設定へ移して反映する（設定の読み込み用）。</summary>
    public void ImportSettings(AppSettings imported)
    {
        foreach (var p in typeof(AppSettings).GetProperties())
        {
            if (p.CanRead && p.CanWrite)
                p.SetValue(_settings, p.GetValue(imported));
        }
        ApplyAllFromSettings();
        RescueIfOffScreen();
    }

    private SettingsWindow? _settingsWindow;

    /// <summary>設定画面を開く（開いていれば手前に出す）。閉じても時計は動き続ける。</summary>
    /// <summary>撮影用：右クリックメニューを時計の右側に開く。</summary>
    public void OpenMenuForShot()
    {
        if (View.ContextMenu is { } menu)
        {
            menu.Placement = PlacementMode.Right;
            menu.Open(View);
        }
    }

    /// <summary>撮影用：開いている設定画面を指定量スクロールする。</summary>
    public void ScrollSettingsForShot(double y) => _settingsWindow?.ScrollForShot(y);

    public void OpenSettings()
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(this);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
        }
        else
        {
            _settingsWindow.Activate();
        }
    }

    private void SaveSettings()
    {
        if (!_ready)
            return;
        // デスクトップ層にいるときは、Avalonia の Position が親基準になるため、画面座標で保存する
        var pos = _desktopActive
            ? WindowsIntegration.GetScreenPosition(_hwnd) ?? (Position.X, Position.Y)
            : (Position.X, Position.Y);
        _settings.WindowX = pos.X;
        _settings.WindowY = pos.Y;
        _settings.Size = Width;
        _settings.Topmost = Topmost;
        _settings.DisplayMode = View.Mode.ToString();
        _store.Save(_settings);
        _settingsWindow?.RefreshStates();
    }
}
