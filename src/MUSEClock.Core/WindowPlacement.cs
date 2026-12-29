namespace MUSEClock.Core;

/// <summary>画面（モニターの作業領域）を表す矩形。物理ピクセル。</summary>
public readonly record struct ScreenArea(int X, int Y, int Width, int Height);

/// <summary>
/// ウィンドウの配置に関する計算（マルチモニター対応）。
/// モニターが外れて保存位置が見えなくなった場合の判定と、中央への置き直しに使う。
/// </summary>
public static class WindowPlacement
{
    /// <summary>「見えている」とみなす最小の重なり（ピクセル）。これ未満なら画面外扱い。</summary>
    public const int MinVisiblePx = 48;

    /// <summary>
    /// 正方形のウィンドウ（左上 x, y、一辺 size）が、どれかの画面に
    /// 十分な大きさで重なっているか。モニター構成が変わって
    /// ウィンドウが画面外に取り残される場合の検出に使う。
    /// </summary>
    public static bool IsSufficientlyVisible(int x, int y, int size, IReadOnlyList<ScreenArea> areas)
    {
        foreach (var a in areas)
        {
            int overlapW = Math.Min(x + size, a.X + a.Width) - Math.Max(x, a.X);
            int overlapH = Math.Min(y + size, a.Y + a.Height) - Math.Max(y, a.Y);
            if (overlapW >= MinVisiblePx && overlapH >= MinVisiblePx)
                return true;
        }
        return false;
    }

    /// <summary>指定した画面の中央に置くときの左上座標。</summary>
    public static (int X, int Y) CenteredPosition(ScreenArea area, int size)
        => (area.X + (area.Width - size) / 2, area.Y + (area.Height - size) / 2);
}

/// <summary>自動起動（Windows のレジストリ／macOS の LaunchAgent／Linux の .desktop）の組み立て。</summary>
public static class AutoStart
{
    /// <summary>Run キーに登録する値の名前。</summary>
    public const string ValueName = "MUSEClock";

    /// <summary>Run キーのパス。</summary>
    public const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>登録するコマンド文字列。パスに空白が含まれてもよいよう引用符で囲む。</summary>
    public static string BuildCommand(string exePath) => $"\"{exePath}\"";

    /// <summary>macOS の LaunchAgent の識別子。</summary>
    public const string MacLabel = "com.museclock.app";

    /// <summary>macOS の LaunchAgent ファイルの場所。</summary>
    public static string MacLaunchAgentPath(string homeDir)
        => Path.Combine(homeDir, "Library", "LaunchAgents", MacLabel + ".plist");

    /// <summary>macOS の LaunchAgent の中身（ログイン時に起動する）。</summary>
    public static string BuildMacPlist(string exePath) =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
        "<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n" +
        "<plist version=\"1.0\">\n<dict>\n" +
        $"  <key>Label</key><string>{MacLabel}</string>\n" +
        $"  <key>ProgramArguments</key><array><string>{EscapeXml(exePath)}</string></array>\n" +
        "  <key>RunAtLoad</key><true/>\n</dict>\n</plist>\n";

    /// <summary>Linux の自動起動 .desktop ファイルの場所。</summary>
    public static string LinuxDesktopPath(string configHome)
        => Path.Combine(configHome, "autostart", "museclock.desktop");

    /// <summary>Linux の自動起動 .desktop の中身。</summary>
    public static string BuildLinuxDesktop(string exePath) =>
        "[Desktop Entry]\n" +
        "Type=Application\n" +
        "Name=MUSE Clock\n" +
        $"Exec=\"{exePath.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"\n" +
        "X-GNOME-Autostart-enabled=true\n";

    private static string EscapeXml(string s) => s
        .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
        .Replace("\"", "&quot;").Replace("'", "&apos;");
}
