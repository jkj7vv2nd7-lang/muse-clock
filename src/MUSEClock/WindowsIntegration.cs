using System.Runtime.InteropServices;
using Microsoft.Win32;
using MUSEClock.Core;

namespace MUSEClock;

/// <summary>
/// Windows 連携の下回り（重なり順・デスクトップ層・クリック透過・自動起動）。
/// すべて Windows でのみ動き、それ以外では何もしない（検証環境でも落ちないように）。
/// デスクトップ層は Windows の非公式な仕組み（WorkerW）に触れるため、
/// 失敗したら呼び出し側が「最下層」方式に切り替える前提で、成否を正直に返す。
/// </summary>
internal static class WindowsIntegration
{
    public static bool IsWindows => OperatingSystem.IsWindows();

    // ---------- Zオーダー（最下層） ----------

    private static readonly IntPtr HWND_BOTTOM = new(1);
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    /// <summary>ウィンドウを重なり順の一番下へ送る（公式 API のみ使用）。</summary>
    public static void SendToBottom(IntPtr hwnd)
    {
        if (!IsWindows || hwnd == IntPtr.Zero)
            return;
        try
        {
            SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }
        catch
        {
            // 失敗しても時計は止めない
        }
    }

    /// <summary>ウィンドウを指定した画面座標（物理ピクセル）へ動かす。</summary>
    public static void SetPosition(IntPtr hwnd, int x, int y)
    {
        if (!IsWindows || hwnd == IntPtr.Zero)
            return;
        try
        {
            SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);
        }
        catch
        {
        }
    }

    // ---------- クリック透過 ----------

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_LAYERED = 0x00080000;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    /// <summary>
    /// クリック透過のオン／オフ。透過ビットだけを着脱し、
    /// 最前面などの他の拡張スタイルには触れない。
    /// </summary>
    public static void SetClickThrough(IntPtr hwnd, bool on)
    {
        if (!IsWindows || hwnd == IntPtr.Zero)
            return;
        try
        {
            int cur = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt32();
            int next = on
                ? cur | WS_EX_TRANSPARENT | WS_EX_LAYERED
                : cur & ~WS_EX_TRANSPARENT;
            if (next != cur)
                SetWindowLongPtr(hwnd, GWL_EXSTYLE, (IntPtr)next);
        }
        catch
        {
        }
    }

    // ---------- デスクトップ層（WorkerW） ----------

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr FindWindow(string lpClassName, string? lpWindowName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr FindWindowEx(IntPtr hWndParent, IntPtr hWndChildAfter, string lpszClass, string? lpszWindow);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

    [DllImport("user32.dll")]
    private static extern IntPtr GetParent(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    /// <summary>
    /// デスクトップのアイコン層の後ろにある WorkerW ウィンドウを探す。
    /// 見つからなければ IntPtr.Zero（この環境ではデスクトップ層は使えない）。
    /// </summary>
    public static IntPtr FindDesktopWorkerW()
    {
        if (!IsWindows)
            return IntPtr.Zero;
        try
        {
            var progman = FindWindow("Progman", null);
            if (progman == IntPtr.Zero)
                return IntPtr.Zero;

            // デスクトップに WorkerW を作らせる（壁紙アプリで広く使われている手順）
            SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, 0, 1000, out _);

            IntPtr workerW = IntPtr.Zero;
            EnumWindows((hwnd, _) =>
            {
                var shell = FindWindowEx(hwnd, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (shell != IntPtr.Zero)
                    workerW = FindWindowEx(IntPtr.Zero, hwnd, "WorkerW", null);
                return true;
            }, IntPtr.Zero);
            return workerW;
        }
        catch
        {
            return IntPtr.Zero;
        }
    }

    /// <summary>
    /// ウィンドウをデスクトップ層（WorkerW の子）にする。
    /// 画面上の見た目の位置が変わらないよう、座標は付け替え後に補正する。
    /// </summary>
    public static bool TryAttachToDesktop(IntPtr hwnd, IntPtr workerW, int screenX, int screenY)
    {
        if (!IsWindows || hwnd == IntPtr.Zero || workerW == IntPtr.Zero)
            return false;
        try
        {
            SetParent(hwnd, workerW);
            if (GetParent(hwnd) != workerW)
                return false;
            MoveWithinParent(hwnd, workerW, screenX, screenY);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>親（WorkerW）の中での位置を、画面座標に合わせて置き直す。</summary>
    public static void MoveWithinParent(IntPtr hwnd, IntPtr parent, int screenX, int screenY)
    {
        if (!IsWindows || hwnd == IntPtr.Zero || parent == IntPtr.Zero)
            return;
        try
        {
            if (GetWindowRect(parent, out var rect))
                SetWindowPos(hwnd, IntPtr.Zero, screenX - rect.Left, screenY - rect.Top, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);
        }
        catch
        {
        }
    }

    /// <summary>いまデスクトップ層に付いているか（Explorer 再起動などで外れていないか）。</summary>
    public static bool IsAttachedTo(IntPtr hwnd, IntPtr workerW)
    {
        if (!IsWindows || hwnd == IntPtr.Zero || workerW == IntPtr.Zero)
            return false;
        try
        {
            return IsWindow(workerW) && GetParent(hwnd) == workerW;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>デスクトップ層から外して、通常のウィンドウに戻す。</summary>
    public static void DetachFromDesktop(IntPtr hwnd)
    {
        if (!IsWindows || hwnd == IntPtr.Zero)
            return;
        try
        {
            SetParent(hwnd, IntPtr.Zero);
        }
        catch
        {
        }
    }

    /// <summary>ウィンドウの画面座標（物理ピクセル）。取得できなければ null。</summary>
    public static (int X, int Y)? GetScreenPosition(IntPtr hwnd)
    {
        if (!IsWindows || hwnd == IntPtr.Zero)
            return null;
        try
        {
            return GetWindowRect(hwnd, out var rect) ? (rect.Left, rect.Top) : null;
        }
        catch
        {
            return null;
        }
    }

    // ---------- 自動起動（レジストリ） ----------

    /// <summary>レジストリに登録されている自動起動コマンド。無ければ null。</summary>
    public static string? GetAutoStartCommand()
    {
        if (!IsWindows)
            return null;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(AutoStart.RunKeyPath, writable: false);
            return key?.GetValue(AutoStart.ValueName) as string;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>自動起動がレジストリに登録されているか。</summary>
    public static bool GetAutoStart()
    {
        if (!IsWindows)
            return false;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(AutoStart.RunKeyPath, writable: false);
            return key?.GetValue(AutoStart.ValueName) is string s && s.Length > 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>自動起動の登録／解除。今動いている EXE のパスを登録する。</summary>
    public static void SetAutoStart(bool on)
    {
        if (!IsWindows)
            return;
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(AutoStart.RunKeyPath, writable: true);
            if (key is null)
                return;
            if (on)
            {
                var path = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(path))
                    key.SetValue(AutoStart.ValueName, AutoStart.BuildCommand(path));
            }
            else
            {
                key.DeleteValue(AutoStart.ValueName, throwOnMissingValue: false);
            }
        }
        catch
        {
        }
    }
}
