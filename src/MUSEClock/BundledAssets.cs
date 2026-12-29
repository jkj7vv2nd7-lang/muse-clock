using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace MUSEClock;

/// <summary>同梱素材（標準キャラクター画像と、標準の時報音「ミュー」）の読み込み。</summary>
internal static class BundledAssets
{
    private static Bitmap? _face;
    private static byte[]? _voice;

    /// <summary>標準キャラクターの文字盤イラスト（Catherine の書き下ろし）。</summary>
    public static Bitmap StandardFace
        => _face ??= new Bitmap(AssetLoader.Open(new Uri("avares://MUSEClock/Assets/muse-face.png")));

    /// <summary>
    /// 標準の時報音（合成した「ミュー」の WAV）。
    /// メモリ再生では再生中ずっとバイト列が必要なので、読み込んだ配列は保持し続ける。
    /// </summary>
    public static byte[] StandardVoiceWav
    {
        get
        {
            if (_voice is null)
            {
                using var stream = AssetLoader.Open(new Uri("avares://MUSEClock/Assets/muse-voice.wav"));
                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                _voice = ms.ToArray();
            }
            return _voice;
        }
    }

    private static Bitmap? _girl;
    private static readonly Dictionary<string, Bitmap> _patterns = new();

    /// <summary>キャラクターの透過イラスト（背景の上に重ねて描く）。</summary>
    public static Bitmap GirlBitmap
        => _girl ??= new Bitmap(AssetLoader.Open(new Uri("avares://MUSEClock/Assets/muse-girl.png")));

    /// <summary>同梱の背景パターン（ID は MUSEClock.Core.BackgroundPatterns と対応）。</summary>
    public static Bitmap? Pattern(string id)
    {
        if (_patterns.TryGetValue(id, out var cached))
            return cached;
        try
        {
            var bmp = new Bitmap(AssetLoader.Open(new Uri($"avares://MUSEClock/Assets/bg-{id}.jpg")));
            _patterns[id] = bmp;
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private static readonly Dictionary<string, byte[]> _voices = new();

    /// <summary>
    /// 同梱の時報音候補（ID は MUSEClock.Core.ChimeVoices と対応）。
    /// 知らない ID のときは標準のミューを返す。
    /// </summary>
    public static byte[] Voice(string id)
    {
        if (id == "standard")
            return StandardVoiceWav;
        if (_voices.TryGetValue(id, out var cached))
            return cached;
        try
        {
            using var stream = AssetLoader.Open(new Uri($"avares://MUSEClock/Assets/voice-{id}.wav"));
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            var bytes = ms.ToArray();
            _voices[id] = bytes;
            return bytes;
        }
        catch
        {
            return StandardVoiceWav;
        }
    }
}
