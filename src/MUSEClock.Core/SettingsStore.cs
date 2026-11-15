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

    /// <summary>標準の保存場所：%APPDATA%\MUSEClock\settings.json</summary>
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "MUSEClock",
        "settings.json");

    public static SettingsStore Default() => new(DefaultPath);

    /// <summary>設定を読む。どんな失敗でも既定値を返し、例外は投げない。</summary>
    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_path))
                return new AppSettings();
            string json = File.ReadAllText(_path);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            settings.Normalize();
            return settings;
        }
        catch
        {
            // 壊れた設定ファイルでも初期設定で起動する（復旧処理）。
            return new AppSettings();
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
            File.Move(tmp, _path, overwrite: true);
        }
        catch
        {
            // 保存できなくても時計の動作は続ける。
        }
    }
}
