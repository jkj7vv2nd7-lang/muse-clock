using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using MUSEClock.Core;

namespace MUSEClock;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (Program.Render is { } request)
        {
            RenderToFile(request);
        }
        else if (Program.SettingsRenderPath is { } settingsOut
            && ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktopSettings)
        {
            // 検証用：設定画面を PNG に描き出して終了する
            var owner = new MainWindow();
            var settings = new SettingsWindow(owner);
            desktopSettings.MainWindow = settings;
            settings.Opened += async (_, _) =>
            {
                await Task.Delay(400);
                int w = (int)Math.Ceiling(settings.Width * settings.RenderScaling);
                int h = (int)Math.Ceiling(settings.Height * settings.RenderScaling);
                var bitmap = new RenderTargetBitmap(new PixelSize(w, h));
                bitmap.Render(settings);
                bitmap.Save(settingsOut);
                Console.WriteLine($"rendered-settings: {settingsOut}");
                desktopSettings.Shutdown();
            };
        }
        else if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            desktop.MainWindow = window;
            // 設定画面を開いたまま時計を終了しても、アプリが残らないようにする
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
            SetupTray(window);
            if (Program.SmokeTest)
                RunSmokeTest(window);
            if (Program.ShotMode is { } shotMode)
                RunShot(window, desktop, shotMode);
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// タスクトレイのアイコンを用意する。クリック透過にしたときの復帰手段が本命。
    /// トレイが使えない環境では静かに諦める（その場合、ウィンドウ側の安全弁で透過にしない）。
    /// </summary>
    private void SetupTray(MainWindow window)
    {
        try
        {
            var stream = AssetLoader.Open(new Uri("avares://MUSEClock/Assets/muse-face.png"));
            var menu = new NativeMenu();

            var showItem = new NativeMenuItem("時計を最前面に出す");
            showItem.Click += (_, _) => window.ShowFromTray();
            menu.Items.Add(showItem);

            var throughItem = new NativeMenuItem("クリック透過を解除");
            throughItem.Click += (_, _) => window.DisableClickThroughFromTray();
            menu.Items.Add(throughItem);

            var settingsItem = new NativeMenuItem("設定を開く");
            settingsItem.Click += (_, _) => window.OpenSettings();
            menu.Items.Add(settingsItem);

            menu.Items.Add(new NativeMenuItemSeparator());

            var exitItem = new NativeMenuItem("終了");
            exitItem.Click += (_, _) => window.ExitFromTray();
            menu.Items.Add(exitItem);

            var tray = new TrayIcon
            {
                Icon = new WindowIcon(stream),
                ToolTipText = "MUSE Clock",
                Menu = menu,
            };
            tray.Clicked += (_, _) => window.ActivateFromTray();
            TrayIcon.SetIcons(this, new TrayIcons { tray });
            window.TrayReady = true;
        }
        catch
        {
            window.TrayReady = false;
        }
    }

    /// <summary>検証用：指定時刻の文字盤を PNG に描き出して終了する。</summary>
    private void RenderToFile(RenderRequest request)
    {
        var mode = Enum.TryParse<DisplayMode>(request.Mode, ignoreCase: true, out var m)
            ? m
            : DisplayMode.AnalogDigital;

        Bitmap? baseBitmap = null;
        bool isStandard = true;
        if (request.BgPath is { } bgSpec)
        {
            if (bgSpec.StartsWith("pattern:", StringComparison.Ordinal))
            {
                baseBitmap = BundledAssets.Pattern(bgSpec["pattern:".Length..]);
                isStandard = false;
            }
            else
            {
                baseBitmap = new Bitmap(bgSpec);
                isStandard = false;
            }
        }

        var view = new ClockView
        {
            State = ClockEngine.Compute(request.Time),
            Mode = mode,
            Width = request.Size,
            Height = request.Size,
            BackgroundIsStandard = isStandard,
            BackgroundBitmap = baseBitmap,
            CharacterBitmap = BundledAssets.GirlBitmap,
            ShowCharacterImage = request.CharOn,
            FaceRotationDeg = request.RotDeg,
        };
        var size = new Size(request.Size, request.Size);
        view.Measure(size);
        view.Arrange(new Rect(size));

        int px = (int)Math.Ceiling(request.Size);
        using var bitmap = new RenderTargetBitmap(new PixelSize(px, px), new Vector(96, 96));
        bitmap.Render(view);
        bitmap.Save(request.OutPath);
        Console.WriteLine($"rendered: {request.OutPath}");

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            Dispatcher.UIThread.Post(() => desktop.Shutdown(0));
        else
            Environment.Exit(0);
    }

    /// <summary>
    /// 撮影用：本物のウィンドウを開き、少し置いてから指定の画面
    /// （設定画面／右クリックメニュー）を開き、撮影の間を開けて閉じる。
    /// </summary>
    private void RunShot(MainWindow window, IClassicDesktopStyleApplicationLifetime desktop, string mode)
    {
        var openTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1600) };
        openTimer.Tick += (_, _) =>
        {
            openTimer.Stop();
            if (mode == "settings")
            {
                window.OpenSettings();
                // 背景や時報の項目が見える位置まで少しスクロールする
                var scrollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
                scrollTimer.Tick += (_, _) =>
                {
                    scrollTimer.Stop();
                    window.ScrollSettingsForShot(430);
                };
                scrollTimer.Start();
            }
            else if (mode == "menu")
                window.OpenMenuForShot();
        };
        openTimer.Start();

        var closeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(7000) };
        closeTimer.Tick += (_, _) =>
        {
            closeTimer.Stop();
            desktop.Shutdown(0);
        };
        closeTimer.Start();
    }

    /// <summary>
    /// 検証用：本物のウィンドウを開き、少し置いてから
    /// 位置・大きさ・最前面・表示モードを変えて閉じる。閉じるときに設定が保存される。
    /// </summary>
    private void RunSmokeTest(MainWindow window)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            window.Position = new PixelPoint(150, 120);
            window.Width = 420;
            window.Height = 420;
            window.Topmost = false;
            window.SetModeForTest(DisplayMode.AnalogOnly);
            Console.WriteLine($"smoketest: applied changes, position now {window.Position}");

            // 移動がウィンドウ側に行き渡るのを待ってから閉じる（閉じるときに保存される）。
            var closer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            closer.Tick += (_, _) =>
            {
                closer.Stop();
                Console.WriteLine($"smoketest: closing, position {window.Position}");
                window.Close();
            };
            closer.Start();
        };
        timer.Start();
    }
}
