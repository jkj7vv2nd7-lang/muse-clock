using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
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
        else if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            desktop.MainWindow = window;
            if (Program.SmokeTest)
                RunSmokeTest(window);
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>検証用：指定時刻の文字盤を PNG に描き出して終了する。</summary>
    private void RenderToFile(RenderRequest request)
    {
        var mode = Enum.TryParse<DisplayMode>(request.Mode, ignoreCase: true, out var m)
            ? m
            : DisplayMode.AnalogDigital;

        var view = new ClockView
        {
            State = ClockEngine.Compute(request.Time),
            Mode = mode,
            Width = request.Size,
            Height = request.Size,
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
