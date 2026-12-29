using System.Text.Json.Serialization;

namespace MUSEClock.Core;

/// <summary>表示モード。設定ファイルには文字列で保存する。</summary>
public enum DisplayMode
{
    /// <summary>アナログ＋デジタル併記</summary>
    AnalogDigital,
    /// <summary>アナログのみ</summary>
    AnalogOnly,
    /// <summary>デジタルのみ</summary>
    DigitalOnly,
}

/// <summary>
/// アプリの設定。JSON で保存される。
/// 壊れた値が入っていても <see cref="Normalize"/> で安全な範囲に戻す。
/// </summary>
public sealed class AppSettings
{
    public const double MinSize = 160;
    public const double MaxSize = 800;
    public const double DefaultSize = 320;

    /// <summary>ウィンドウ左端（物理ピクセル）。null のときは画面中央に置く。</summary>
    public int? WindowX { get; set; }

    /// <summary>ウィンドウ上端（物理ピクセル）。null のときは画面中央に置く。</summary>
    public int? WindowY { get; set; }

    /// <summary>時計の直径（論理ピクセル）。</summary>
    public double Size { get; set; } = DefaultSize;

    /// <summary>常に最前面に表示するか。</summary>
    public bool Topmost { get; set; } = true;

    /// <summary>表示モード（DisplayMode の名前）。</summary>
    public string DisplayMode { get; set; } = nameof(Core.DisplayMode.AnalogDigital);

    /// <summary>表示モードを enum で得る。不正な文字列なら併記モードに戻す。</summary>
    [JsonIgnore]
    public DisplayMode Mode =>
        Enum.TryParse<DisplayMode>(DisplayMode, ignoreCase: true, out var m)
            ? m
            : Core.DisplayMode.AnalogDigital;

    /// <summary>値を安全な範囲に丸める。読み込み直後と保存直前に呼ぶ。</summary>
    public void Normalize()
    {
        if (double.IsNaN(Size) || double.IsInfinity(Size))
            Size = DefaultSize;
        Size = Math.Clamp(Size, MinSize, MaxSize);
        if (!Enum.TryParse<DisplayMode>(DisplayMode, ignoreCase: true, out _))
            DisplayMode = nameof(Core.DisplayMode.AnalogDigital);
    }
}
