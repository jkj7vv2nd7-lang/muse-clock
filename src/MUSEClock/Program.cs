using System.Globalization;
using Avalonia;

namespace MUSEClock;

/// <summary>
/// 描画確認用の隠しモードの引数。
/// 使い方： MUSEClock --render &lt;出力PNG&gt; &lt;yyyy-MM-ddTHH:mm:ss&gt; [表示モード] [大きさ]
/// 指定した時刻の文字盤を PNG に描き出して終了する（動作検証専用。通常起動には影響しない）。
/// </summary>
public sealed record RenderRequest(string OutPath, DateTime Time, string Mode, double Size);

internal static class Program
{
    public static RenderRequest? Render { get; private set; }

    /// <summary>検証用：本物のウィンドウを開いて位置・大きさ・最前面・表示モードを変え、閉じて設定保存を確認する。</summary>
    public static bool SmokeTest { get; private set; }

    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        // 検証用：設定ファイルの読み込み結果だけを表示して終わる（画面は開かない）。
        if (args.Length >= 1 && args[0] == "--dumpload")
        {
            var s = MUSEClock.Core.SettingsStore.Default().Load();
            Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(s));
            return;
        }

        if (args.Length >= 1 && args[0] == "--smoketest")
            SmokeTest = true;

        if (args.Length >= 3 && args[0] == "--render")
        {
            Render = new RenderRequest(
                OutPath: args[1],
                Time: DateTime.Parse(args[2], CultureInfo.InvariantCulture),
                Mode: args.Length >= 4 ? args[3] : "AnalogDigital",
                Size: args.Length >= 5 ? double.Parse(args[4], CultureInfo.InvariantCulture) : 480);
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
