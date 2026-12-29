using System.Globalization;
using Avalonia;

namespace MUSEClock;

/// <summary>
/// 描画確認用の隠しモードの引数。
/// 使い方： MUSEClock --render &lt;出力PNG&gt; &lt;yyyy-MM-ddTHH:mm:ss&gt; [表示モード] [大きさ] [背景画像パス] [回転角]
/// 背景画像パスを省略すると標準キャラクター、回転角を省略すると 0 度。
/// 指定した時刻の文字盤を PNG に描き出して終了する（動作検証専用。通常起動には影響しない）。
/// </summary>
public sealed record RenderRequest(string OutPath, DateTime Time, string Mode, double Size, string? BgPath, double RotDeg, bool CharOn = true);

internal static class Program
{
    public static RenderRequest? Render { get; private set; }

    /// <summary>検証用：本物のウィンドウを開いて位置・大きさ・最前面・表示モードを変え、閉じて設定保存を確認する。</summary>
    public static bool SmokeTest { get; private set; }

    /// <summary>検証用：設定画面を PNG に描き出す（--render-settings &lt;出力PNG&gt;）。</summary>
    public static string? SettingsRenderPath { get; private set; }

    /// <summary>撮影用：実ウィンドウを開き、指定の画面（settings／menu）を開いて少し後に閉じる。</summary>
    public static string? ShotMode { get; private set; }

    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    private static Mutex? _singleInstance;

    [STAThread]
    public static void Main(string[] args)
    {
        // 検証用モードは環境変数で明示したときだけ有効（製品版の通常起動では無効）
        bool verifyAllowed = Environment.GetEnvironmentVariable("MUSECLOCK_VERIFY") == "1";
        bool isVerifyMode = verifyAllowed && args.Length >= 1 && args[0] is "--dumpload" or "--smoketest"
            or "--render" or "--render-settings" or "--shot";
        if (!verifyAllowed)
            args = Array.Empty<string>();
        if (!isVerifyMode)
        {
            try
            {
                _singleInstance = new Mutex(initiallyOwned: true, "MUSEClock.SingleInstance", out bool createdNew);
                if (!createdNew)
                    return;
            }
            catch
            {
                // 判定に失敗したら、起動を止めない
            }
        }

        // 検証用：設定ファイルの読み込み結果だけを表示して終わる（画面は開かない）。
        if (args.Length >= 1 && args[0] == "--dumpload")
        {
            var s = MUSEClock.Core.SettingsStore.Default().Load();
            Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(s));
            return;
        }

        if (args.Length >= 1 && args[0] == "--smoketest")
            SmokeTest = true;

        if (args.Length >= 2 && args[0] == "--render-settings")
            SettingsRenderPath = args[1];

        if (args.Length >= 2 && args[0] == "--shot")
            ShotMode = args[1];

        if (args.Length >= 3 && args[0] == "--render")
        {
            Render = new RenderRequest(
                OutPath: args[1],
                Time: DateTime.Parse(args[2], CultureInfo.InvariantCulture),
                Mode: args.Length >= 4 ? args[3] : "AnalogDigital",
                Size: args.Length >= 5 ? double.Parse(args[4], CultureInfo.InvariantCulture) : 480,
                BgPath: args.Length >= 6 && args[5] != "-" ? args[5] : null,
                RotDeg: args.Length >= 7 ? double.Parse(args[6], CultureInfo.InvariantCulture) : 0,
                CharOn: !(args.Length >= 8 && args[7] == "nochar"));
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
