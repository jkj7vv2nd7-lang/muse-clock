using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace MUSEClock;

/// <summary>
/// 時報音の再生（WAV 専用）。
/// Windows は PlaySound、macOS は afplay、Linux は paplay／pw-play／aplay／ffplay の
/// うち使えるものを使う。どれも無ければ静かに諦める（時計は止めない）。
/// </summary>
internal static class SoundPlayer
{
    private const uint SND_ASYNC = 0x0001;
    private const uint SND_NODEFAULT = 0x0002;
    private const uint SND_MEMORY = 0x0004;
    private const uint SND_FILENAME = 0x00020000;

    [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "PlaySound")]
    private static extern bool PlaySoundFromFile(string? pszSound, IntPtr hmod, uint fdwSound);

    [DllImport("winmm.dll", EntryPoint = "PlaySound")]
    private static extern bool PlaySoundFromMemory(byte[]? pszSound, IntPtr hmod, uint fdwSound);

    /// <summary>ユーザーが選んだ WAV ファイルを再生する（元のファイルは参照のみ）。</summary>
    public static void PlayWavFile(string path)
    {
        try
        {
            if (OperatingSystem.IsWindows())
                PlaySoundFromFile(path, IntPtr.Zero, SND_ASYNC | SND_FILENAME | SND_NODEFAULT);
            else
                PlayWithExternalPlayer(path);
        }
        catch
        {
        }
    }

    /// <summary>同梱の標準音（メモリ上の WAV バイト列）を再生する。</summary>
    public static void PlayWavBytes(byte[] wav)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                PlaySoundFromMemory(wav, IntPtr.Zero, SND_ASYNC | SND_MEMORY | SND_NODEFAULT);
                return;
            }
            string hash = Convert.ToHexString(SHA256.HashData(wav))[..16];
            string tmp = Path.Combine(Path.GetTempPath(), $"museclock-chime-{hash}.wav");
            if (!File.Exists(tmp) || new FileInfo(tmp).Length != wav.Length)
                File.WriteAllBytes(tmp, wav);
            PlayWithExternalPlayer(tmp);
        }
        catch
        {
        }
    }

    private static void PlayWithExternalPlayer(string path)
    {
        (string Cmd, string[] Args)? player = null;
        if (OperatingSystem.IsMacOS())
        {
            player = ("afplay", new[] { path });
        }
        else if (OperatingSystem.IsLinux())
        {
            foreach (var (cmd, args) in new (string, string[])[]
            {
                ("paplay", new[] { path }),
                ("pw-play", new[] { path }),
                ("aplay", new[] { "-q", path }),
                ("ffplay", new[] { "-nodisp", "-autoexit", "-loglevel", "quiet", path }),
            })
            {
                if (FindInPath(cmd) is not null)
                {
                    player = (cmd, args);
                    break;
                }
            }
        }
        if (player is null)
            return;

        var psi = new ProcessStartInfo(player.Value.Cmd)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var a in player.Value.Args)
            psi.ArgumentList.Add(a);
        Process.Start(psi)?.Dispose();
    }

    /// <summary>PATH の中から実行ファイルを探す。無ければ null。</summary>
    internal static string? FindInPath(string command)
    {
        string? pathVar = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(pathVar))
            return null;
        foreach (var dir in pathVar.Split(Path.PathSeparator))
        {
            if (string.IsNullOrWhiteSpace(dir))
                continue;
            string candidate = Path.Combine(dir, command);
            if (File.Exists(candidate))
                return candidate;
        }
        return null;
    }
}
