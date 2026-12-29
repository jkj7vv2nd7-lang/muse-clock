using System.Diagnostics;
using System.Globalization;

namespace MUSEClock;

/// <summary>
/// 時刻の読み上げ。
/// Windows は SAPI、macOS は say、Linux は spd-say／espeak-ng／espeak のうち
/// 使えるものを使う。使えなければ静かに諦める（時計は止めない）。
/// </summary>
internal static class Speech
{
    private static object? _voice;
    private static bool _failed;
    private static Process? _external;

    /// <summary>文を読み上げる（非同期：読み上げの間も時計は動き続ける）。</summary>
    public static void Speak(string text, int volume)
    {
        if (_failed)
            return;
        try
        {
            if (OperatingSystem.IsWindows())
                SpeakWindows(text, volume);
            else if (OperatingSystem.IsMacOS())
            {
                string vol = (Math.Clamp(volume, 0, 100) / 100.0).ToString("0.00", CultureInfo.InvariantCulture);
                SpeakExternal("say", new[] { $"[[volm {vol}]] {text}" });
            }
            else if (OperatingSystem.IsLinux())
                SpeakLinux(text, volume);
        }
        catch
        {
            _failed = true;
        }
    }

    private static void SpeakLinux(string text, int volume)
    {
        int v = Math.Clamp(volume, 0, 100);
        if (SoundPlayer.FindInPath("spd-say") is not null)
            SpeakExternal("spd-say", new[] { "-l", "ja", "-i", (v * 2 - 100).ToString(CultureInfo.InvariantCulture), text });
        else if (SoundPlayer.FindInPath("espeak-ng") is not null)
            SpeakExternal("espeak-ng", new[] { "-v", "ja", "-a", (v * 2).ToString(CultureInfo.InvariantCulture), text });
        else if (SoundPlayer.FindInPath("espeak") is not null)
            SpeakExternal("espeak", new[] { "-v", "ja", "-a", (v * 2).ToString(CultureInfo.InvariantCulture), text });
        else
            _failed = true;
    }

    private static void SpeakExternal(string command, string[] args)
    {
        try
        {
            if (_external is { HasExited: false })
                _external.Kill();
        }
        catch
        {
        }
        var psi = new ProcessStartInfo(command)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var a in args)
            psi.ArgumentList.Add(a);
        _external = Process.Start(psi);
    }

    private static void SpeakWindows(string text, int volume)
    {
        _voice ??= CreateVoice();
        if (_voice is null)
        {
            _failed = true;
            return;
        }
        dynamic v = _voice;
        v.Volume = Math.Clamp(volume, 0, 100);
        v.Speak(text, 1);
    }

    private static object? CreateVoice()
    {
        var type = Type.GetTypeFromProgID("SAPI.SpVoice");
        if (type is null)
            return null;
        dynamic v = Activator.CreateInstance(type)!;
        try
        {
            var voices = v.GetVoices();
            for (int i = 0; i < voices.Count; i++)
            {
                dynamic token = voices.Item(i);
                string language = "";
                try
                {
                    language = (string)token.GetAttribute("Language");
                }
                catch
                {
                }
                string id = (string)token.Id;
                if (language == "411" || id.Contains("JA-JP", StringComparison.OrdinalIgnoreCase))
                {
                    v.Voice = token;
                    break;
                }
            }
        }
        catch
        {
        }
        return v;
    }
}
