using System.Diagnostics;
using System.Runtime.InteropServices;
using MUSEClock.Core;

namespace MUSEClock;

/// <summary>
/// OS ごとの連携（自動起動・フォルダを開く・クリック透過・ウィンドウの層）。
/// Windows の細かい制御は WindowsIntegration が担当し、ここは macOS／Linux と
/// 共通の入口を担当する。使えない環境では静かに諦め、成否を正直に返す。
/// </summary>
internal static class PlatformIntegration
{
    public static string OsName =>
        OperatingSystem.IsWindows() ? "Windows" :
        OperatingSystem.IsMacOS() ? "macOS" :
        OperatingSystem.IsLinux() ? "Linux" : "このOS";

    /// <summary>自動起動に登録する実行ファイルのパス（AppImage のときは元のファイル）。</summary>
    public static string? ExecutablePath =>
        Environment.GetEnvironmentVariable("APPIMAGE") is { Length: > 0 } appImage
            ? appImage
            : Environment.ProcessPath;

    // ---------- 自動起動 ----------

    public static bool GetAutoStart()
    {
        try
        {
            if (OperatingSystem.IsWindows())
                return WindowsIntegration.GetAutoStart();
            if (OperatingSystem.IsMacOS())
                return File.Exists(AutoStart.MacLaunchAgentPath(HomeDir));
            if (OperatingSystem.IsLinux())
                return File.Exists(AutoStart.LinuxDesktopPath(ConfigHome));
        }
        catch
        {
        }
        return false;
    }

    /// <summary>自動起動の登録が、いまの実行ファイルを指しているか。</summary>
    public static bool AutoStartMatchesCurrent()
    {
        try
        {
            if (ExecutablePath is not { Length: > 0 } exe)
                return false;
            if (OperatingSystem.IsWindows())
                return WindowsIntegration.GetAutoStartCommand() == AutoStart.BuildCommand(exe);
            if (OperatingSystem.IsMacOS())
            {
                string path = AutoStart.MacLaunchAgentPath(HomeDir);
                return File.Exists(path) && File.ReadAllText(path).Contains(exe);
            }
            if (OperatingSystem.IsLinux())
            {
                string path = AutoStart.LinuxDesktopPath(ConfigHome);
                return File.Exists(path) && File.ReadAllText(path).Contains(exe);
            }
        }
        catch
        {
        }
        return false;
    }

    public static void SetAutoStart(bool on)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                WindowsIntegration.SetAutoStart(on);
                return;
            }
            if (ExecutablePath is not { Length: > 0 } exe)
                return;
            if (OperatingSystem.IsMacOS())
            {
                string path = AutoStart.MacLaunchAgentPath(HomeDir);
                if (on)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.WriteAllText(path, AutoStart.BuildMacPlist(exe));
                }
                else if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            else if (OperatingSystem.IsLinux())
            {
                string path = AutoStart.LinuxDesktopPath(ConfigHome);
                if (on)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.WriteAllText(path, AutoStart.BuildLinuxDesktop(exe));
                }
                else if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }
        catch
        {
        }
    }

    private static string HomeDir =>
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    private static string ConfigHome =>
        Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } xdg
            ? xdg
            : Path.Combine(HomeDir, ".config");

    // ---------- フォルダを開く ----------

    public static void OpenFolder(string dir)
    {
        try
        {
            if (!Directory.Exists(dir))
                return;
            if (OperatingSystem.IsWindows())
                Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
            else if (OperatingSystem.IsMacOS())
                Process.Start(new ProcessStartInfo("open", dir) { UseShellExecute = false });
            else
                Process.Start(new ProcessStartInfo("xdg-open", dir) { UseShellExecute = false });
        }
        catch
        {
        }
    }

    // ---------- クリック透過 ----------

    /// <summary>この環境でクリック透過が使えるか。</summary>
    public static bool ClickThroughSupported =>
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() || IsX11Session;

    private static bool IsX11Session =>
        OperatingSystem.IsLinux()
        && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY"))
        && !string.Equals(Environment.GetEnvironmentVariable("XDG_SESSION_TYPE"), "wayland",
            StringComparison.OrdinalIgnoreCase);

    /// <summary>クリック透過のオン／オフ。実際に反映できたら true。</summary>
    public static bool SetClickThrough(IntPtr handle, bool on)
    {
        if (handle == IntPtr.Zero)
            return false;
        try
        {
            if (OperatingSystem.IsWindows())
            {
                WindowsIntegration.SetClickThrough(handle, on);
                return true;
            }
            if (OperatingSystem.IsMacOS())
                return MacSetIgnoresMouseEvents(handle, on);
            if (IsX11Session)
                return X11SetClickThrough(handle, on);
        }
        catch
        {
        }
        return false;
    }

    // ---------- ウィンドウの層（最下層・壁紙側） ----------

    /// <summary>最下層・壁紙側の表示がこの環境で使えるか。</summary>
    public static bool BottomLayerSupported => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS();

    /// <summary>
    /// macOS のウィンドウレベルを設定する。
    /// 最下層は通常より一段下、壁紙側はデスクトップアイコンより下。
    /// 反映できたら true。
    /// </summary>
    public static bool MacSetWindowLevel(IntPtr handle, LayerMode layer)
    {
        if (!OperatingSystem.IsMacOS() || handle == IntPtr.Zero)
            return false;
        long level = layer switch
        {
            LayerMode.Topmost => 3,          // NSFloatingWindowLevel
            LayerMode.Bottom => -1,          // 通常ウィンドウより一段下
            LayerMode.Desktop => -2147483603, // kCGDesktopIconWindowLevel より下
            _ => 0,                          // NSNormalWindowLevel
        };
        try
        {
            var sel = sel_registerName("setLevel:");
            if (!RespondsTo(handle, sel))
                return false;
            objc_msgSend_long(handle, sel, level);
            return true;
        }
        catch
        {
            return false;
        }
    }

    // ---------- macOS（Objective-C） ----------

    [DllImport("/usr/lib/libobjc.A.dylib")]
    private static extern IntPtr sel_registerName(string name);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern bool objc_msgSend_bool(IntPtr receiver, IntPtr selector, IntPtr arg);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern void objc_msgSend_void_bool(IntPtr receiver, IntPtr selector, bool arg);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern void objc_msgSend_long(IntPtr receiver, IntPtr selector, long arg);

    private static bool RespondsTo(IntPtr receiver, IntPtr selector)
    {
        var responds = sel_registerName("respondsToSelector:");
        return objc_msgSend_bool(receiver, responds, selector);
    }

    private static bool MacSetIgnoresMouseEvents(IntPtr handle, bool on)
    {
        var sel = sel_registerName("setIgnoresMouseEvents:");
        if (!RespondsTo(handle, sel))
            return false;
        objc_msgSend_void_bool(handle, sel, on);
        return true;
    }

    // ---------- Linux（X11 の入力形状） ----------

    [DllImport("libX11.so.6")]
    private static extern IntPtr XOpenDisplay(string? displayName);

    [DllImport("libX11.so.6")]
    private static extern int XCloseDisplay(IntPtr display);

    [DllImport("libX11.so.6")]
    private static extern int XFlush(IntPtr display);

    [DllImport("libXext.so.6")]
    private static extern void XShapeCombineRectangles(
        IntPtr display, IntPtr window, int destKind, int xOff, int yOff,
        IntPtr rectangles, int nRects, int op, int ordering);

    [DllImport("libXext.so.6")]
    private static extern void XShapeCombineMask(
        IntPtr display, IntPtr window, int destKind, int xOff, int yOff,
        IntPtr source, int op);

    private const int ShapeInput = 2;
    private const int ShapeSet = 0;
    private const int YXBanded = 0;

    private static bool X11SetClickThrough(IntPtr window, bool on)
    {
        var display = XOpenDisplay(null);
        if (display == IntPtr.Zero)
            return false;
        try
        {
            if (on)
            {
                // 入力形状を空にして、クリックを下のウィンドウへ通す
                XShapeCombineRectangles(display, window, ShapeInput, 0, 0,
                    IntPtr.Zero, 0, ShapeSet, YXBanded);
            }
            else
            {
                // 入力形状を既定（ウィンドウ全体）に戻す
                XShapeCombineMask(display, window, ShapeInput, 0, 0, IntPtr.Zero, ShapeSet);
            }
            XFlush(display);
            return true;
        }
        finally
        {
            XCloseDisplay(display);
        }
    }
}
