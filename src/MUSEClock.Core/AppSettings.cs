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

/// <summary>ウィンドウの重なり順。設定ファイルには文字列で保存する。</summary>
public enum LayerMode
{
    /// <summary>常に最前面</summary>
    Topmost,
    /// <summary>通常のウィンドウ</summary>
    Normal,
    /// <summary>最下層（他のウィンドウの下に置き続ける）</summary>
    Bottom,
    /// <summary>壁紙側（デスクトップ層）。実現できなければ最下層で代替する</summary>
    Desktop,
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

    /// <summary>時報のときに文字盤を1回転させるか。</summary>
    public bool ChimeRotation { get; set; } = true;

    /// <summary>時報のときに「ミュー」の音を鳴らすか。</summary>
    public bool ChimeSound { get; set; } = true;

    /// <summary>
    /// 背景に使う画像ファイルのパス（背景の種類が Custom のときに使う）。
    /// ファイルそのものは加工せず、参照だけを保存する。
    /// </summary>
    public string? BackgroundImagePath { get; set; }

    /// <summary>
    /// 背景の種類（BackgroundSource の名前）。空のときは旧形式から決める：
    /// 画像パスがあれば Custom、無ければ Standard。
    /// キャラクター表示（ShowCharacter）とは独立に選べる。
    /// </summary>
    public string BackgroundKind { get; set; } = "";

    /// <summary>同梱の背景パターンの ID（BackgroundPatterns のもの）。</summary>
    public string BackgroundPatternId { get; set; } = BackgroundPatterns.DefaultId;

    /// <summary>
    /// 時報の音に使う WAV ファイルのパス。null のときは同梱の標準音。
    /// </summary>
    public string? ChimeSoundPath { get; set; }

    /// <summary>
    /// 重なり順（LayerMode の名前）。空のときは旧形式（Topmost の真偽）から決める。
    /// </summary>
    public string Layer { get; set; } = "";

    /// <summary>クリック透過（マウス操作を受け付けない表示）にするか。</summary>
    public bool ClickThrough { get; set; }

    /// <summary>OS 起動時に自動起動するか（登録の意図を保持する）。</summary>
    public bool AutoStart { get; set; }

    /// <summary>ウィンドウの不透明度（％）。30〜100。</summary>
    public int OpacityPercent { get; set; } = 100;

    /// <summary>標準キャラクターを文字盤に表示するか（自分の画像を背景にしたときはそちらが優先）。</summary>
    public bool ShowCharacter { get; set; } = true;

    /// <summary>時報のときに時刻を読み上げるか。</summary>
    public bool SpeechEnabled { get; set; }

    /// <summary>時刻の読み上げの音量（0〜100）。</summary>
    public int SpeechVolume { get; set; } = 80;

    /// <summary>
    /// 同梱の時報音候補の ID（ChimeVoices のもの）。
    /// 自分の WAV が登録されているときはそちらが優先される。
    /// </summary>
    public string ChimeVoiceId { get; set; } = ChimeVoices.StandardId;

    /// <summary>時報の間隔（分）。15・30・60 のどれか。初期値は30分ごと。</summary>
    public int ChimeIntervalMinutes { get; set; } = 30;

    /// <summary>正時（00分）の時報音に使う WAV。null のときは共通の設定に従う。</summary>
    public string? ChimeSoundPathHour { get; set; }

    /// <summary>30分の時報音に使う WAV。null のときは共通の設定に従う。</summary>
    public string? ChimeSoundPathHalf { get; set; }

    /// <summary>表示モードを enum で得る。不正な文字列なら併記モードに戻す。</summary>
    [JsonIgnore]
    public DisplayMode Mode =>
        Enum.TryParse<DisplayMode>(DisplayMode, ignoreCase: true, out var m) && Enum.IsDefined(m)
            ? m
            : Core.DisplayMode.AnalogDigital;

    /// <summary>重なり順を enum で得る。Normalize 済みなら常に正しい値が返る。</summary>
    [JsonIgnore]
    public LayerMode LayerValue =>
        Enum.TryParse<LayerMode>(Layer, ignoreCase: true, out var l) && Enum.IsDefined(l)
            ? l
            : LayerMode.Topmost;

    /// <summary>背景の種類を enum で得る。Normalize 済みなら常に正しい値が返る。</summary>
    [JsonIgnore]
    public BackgroundSource BackgroundSourceValue =>
        Enum.TryParse<BackgroundSource>(BackgroundKind, ignoreCase: true, out var k) && Enum.IsDefined(k)
            ? k
            : BackgroundSource.Standard;

    /// <summary>将来版で増えた未知の設定項目を、保存し直しても失わないための受け皿。</summary>
    [JsonExtensionData]
    public Dictionary<string, System.Text.Json.JsonElement>? ExtraFields { get; set; }

    /// <summary>値を安全な範囲に丸める。読み込み直後と保存直前に呼ぶ。</summary>
    public void Normalize()
    {
        if (double.IsNaN(Size) || double.IsInfinity(Size))
            Size = DefaultSize;
        Size = Math.Clamp(Size, MinSize, MaxSize);
        if (!Enum.TryParse<DisplayMode>(DisplayMode, ignoreCase: true, out var mode) || !Enum.IsDefined(mode))
            DisplayMode = nameof(Core.DisplayMode.AnalogDigital);
        if (string.IsNullOrWhiteSpace(BackgroundImagePath))
            BackgroundImagePath = null;
        if (string.IsNullOrWhiteSpace(ChimeSoundPath))
            ChimeSoundPath = null;
        // 重なり順：未設定・不正なら旧形式の Topmost から決め、Topmost 側も同期する
        if (!Enum.TryParse<LayerMode>(Layer, ignoreCase: true, out var layer) || !Enum.IsDefined(layer))
            layer = Topmost ? LayerMode.Topmost : LayerMode.Normal;
        Layer = layer.ToString();
        Topmost = layer == LayerMode.Topmost;
        OpacityPercent = Math.Clamp(OpacityPercent, 30, 100);
        if (ChimeIntervalMinutes is not (15 or 30 or 60))
            ChimeIntervalMinutes = 30;
        SpeechVolume = Math.Clamp(SpeechVolume, 0, 100);
        if (!ChimeVoices.IsKnown(ChimeVoiceId))
            ChimeVoiceId = ChimeVoices.StandardId;
        if (string.IsNullOrWhiteSpace(ChimeSoundPathHour))
            ChimeSoundPathHour = null;
        if (string.IsNullOrWhiteSpace(ChimeSoundPathHalf))
            ChimeSoundPathHalf = null;
        // 背景の種類：未設定・不正なら旧形式（画像パスの有無）から決める
        if (!Enum.TryParse<BackgroundSource>(BackgroundKind, ignoreCase: true, out var kind) || !Enum.IsDefined(kind))
            kind = BackgroundImagePath is not null ? BackgroundSource.Custom : BackgroundSource.Standard;
        BackgroundKind = kind.ToString();
        if (!BackgroundPatterns.IsKnown(BackgroundPatternId))
            BackgroundPatternId = BackgroundPatterns.DefaultId;
    }
}
