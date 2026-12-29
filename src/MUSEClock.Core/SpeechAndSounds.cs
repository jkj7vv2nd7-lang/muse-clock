namespace MUSEClock.Core;

/// <summary>時刻の読み上げ文の組み立て。</summary>
public static class SpeechText
{
    /// <summary>読み上げのテスト用の文。</summary>
    public const string TestPhrase = "時刻の読み上げのテストです。";

    /// <summary>
    /// 時報の時刻を読み上げる文にする。
    /// 正時は「10時です」、30分は「10時30分です」の形。
    /// </summary>
    public static string For(DateTime slot)
        => slot.Minute == 0
            ? $"{slot.Hour}時です。"
            : $"{slot.Hour}時{slot.Minute}分です。";
}

/// <summary>同梱の時報音候補の一覧。ID は設定ファイルに保存される。</summary>
public static class ChimeVoices
{
    /// <summary>標準の候補の ID。</summary>
    public const string StandardId = "standard";

    /// <summary>候補の一覧（表示順）。</summary>
    public static IReadOnlyList<(string Id, string Name)> All { get; } = new[]
    {
        ("standard", "標準のミュー"),
        ("high", "高めのミュー"),
        ("soft", "柔らかいミュー"),
        ("cheerful", "短く元気なミュー"),
        ("double", "ミューミュー（2声）"),
        ("bell", "鈴の音とミュー"),
        ("calm", "低めの落ち着いたミュー"),
    };

    /// <summary>知っている候補の ID かどうか。</summary>
    public static bool IsKnown(string? id)
        => id is not null && All.Any(v => v.Id == id);

    /// <summary>候補の表示名。知らない ID なら標準の名前を返す。</summary>
    public static string NameOf(string? id)
        => All.FirstOrDefault(v => v.Id == id).Name ?? All[0].Name;
}

/// <summary>背景の出どころ。</summary>
public enum BackgroundSource
{
    /// <summary>標準の背景（キャラクターの地）</summary>
    Standard,
    /// <summary>同梱のパターン</summary>
    Pattern,
    /// <summary>自分の画像ファイル</summary>
    Custom,
}

/// <summary>同梱の背景パターンの一覧。ID は設定ファイルに保存される。</summary>
public static class BackgroundPatterns
{
    /// <summary>初期のパターンの ID。</summary>
    public const string DefaultId = "cat";

    /// <summary>パターンの一覧（表示順）。</summary>
    public static IReadOnlyList<(string Id, string Name)> All { get; } = new[]
    {
        ("cat", "猫"),
        ("flowers", "花畑"),
        ("sky", "空と雲"),
        ("stars", "星空"),
        ("pastel", "パステル模様"),
    };

    /// <summary>知っているパターンの ID かどうか。</summary>
    public static bool IsKnown(string? id)
        => id is not null && All.Any(p => p.Id == id);

    /// <summary>パターンの表示名。知らない ID なら初期パターンの名前を返す。</summary>
    public static string NameOf(string? id)
        => All.FirstOrDefault(p => p.Id == id).Name ?? All[0].Name;
}

/// <summary>時報ごとの音声ファイルの決定。</summary>
public static class ChimeSounds
{
    /// <summary>
    /// その時報で鳴らす WAV ファイルを決める。
    /// 正時用／30分用の登録があればそれを、なければ共通の登録を使う。
    /// 使えるファイルが無い場合は null（＝同梱の標準音を鳴らす）。
    /// </summary>
    /// <param name="slot">時報の境界時刻（00分または30分）。</param>
    /// <param name="exists">ファイルが実在するかの判定（テストで差し替え可能にするため）。</param>
    public static string? Resolve(
        DateTime slot,
        string? commonPath,
        string? hourPath,
        string? halfPath,
        Func<string, bool> exists)
    {
        var specific = slot.Minute == 0 ? hourPath : halfPath;
        if (specific is not null && exists(specific))
            return specific;
        // 専用の音が消えていたら、共通の音に戻る
        return commonPath is not null && exists(commonPath) ? commonPath : null;
    }
}
