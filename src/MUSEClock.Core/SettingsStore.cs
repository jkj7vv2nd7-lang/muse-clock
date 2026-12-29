using System.Text.Json;

namespace MUSEClock.Core;

/// <summary>
/// 設定の JSON 読み書き。
/// - ファイルが無い・壊れている・読めないときは、例外を出さず初期設定で起動できるよう既定値を返す。
/// - 保存は一時ファイルに書いてから差し替えるので、途中で落ちても設定ファイルが壊れにくい。
/// </summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    private readonly string _path;

    public SettingsStore(string path) => _path = path;

    /// <summary>設定ファイルのフルパス。</summary>
    public string FilePath => _path;

    /// <summary>
    /// 標準の保存場所：MUSEClock フォルダの中の settings.json。
    /// Windows は %APPDATA%\MUSEClock、macOS は ~/Library/Application Support/MUSEClock、
    /// Linux は ~/.config/MUSEClock（いずれも ApplicationData の下）。
    /// </summary>
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "MUSEClock",
        "settings.json");

    public static SettingsStore Default() => new(DefaultPath);

    /// <summary>設定を読む。どんな失敗でも既定値を返し、例外は投げない。</summary>
    public AppSettings Load()
    {
        // 本体が読めなければ、1世代前のバックアップから復旧を試みる
        foreach (var candidate in new[] { _path, _path + ".bak" })
        {
            try
            {
                if (!File.Exists(candidate))
                    continue;
                var settings = JsonSerializer.Deserialize<AppSettings>(
                    File.ReadAllText(candidate), JsonOptions);
                if (settings is null)
                    continue;
                settings.Normalize();
                return settings;
            }
            catch
            {
            }
        }
        // 壊れた設定ファイルでも初期設定で起動する（復旧処理）。
        return new AppSettings();
    }

    /// <summary>指定したファイルへ設定を書き出す（別のPCへ移すとき用）。成功したら true。</summary>
    public bool ExportTo(string path, AppSettings settings)
    {
        try
        {
            settings.Normalize();
            File.WriteAllText(path, JsonSerializer.Serialize(settings, JsonOptions));
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 指定したファイルから設定を読み込む。読めない・壊れているときは false で、
    /// いまの設定には触れない。
    /// </summary>
    public static bool TryImportFrom(string path, out AppSettings? settings)
    {
        settings = null;
        try
        {
            if (!File.Exists(path))
                return false;
            var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), JsonOptions);
            if (loaded is null)
                return false;
            loaded.Normalize();
            settings = loaded;
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>設定を保存する。失敗してもアプリは止めない。</summary>
    public void Save(AppSettings settings)
    {
        try
        {
            settings.Normalize();
            string? dir = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            string tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(settings, JsonOptions));
            if (File.Exists(_path))
                File.Copy(_path, _path + ".bak", overwrite: true);
            File.Move(tmp, _path, overwrite: true);
        }
        catch
        {
            // 保存できなくても時計の動作は続ける。
        }
    }
}
