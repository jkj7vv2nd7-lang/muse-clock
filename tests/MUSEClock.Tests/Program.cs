using MUSEClock.Core;

// MUSE Clock Core の自動テスト。失敗があれば終了コード 1 を返す。
int passed = 0, failed = 0;

void Check(string name, bool ok, string detail = "")
{
    if (ok) { passed++; Console.WriteLine($"  PASS  {name}"); }
    else { failed++; Console.WriteLine($"  FAIL  {name}  {detail}"); }
}

bool Near(double a, double b, double eps = 1e-9) => Math.Abs(a - b) < eps;

Console.WriteLine("== 時計エンジン：針の角度 ==");

var s = ClockEngine.Compute(new DateTime(2026, 11, 15, 0, 0, 0));
Check("0時0分0秒は全ての針が0度", Near(s.HourAngleDeg, 0) && Near(s.MinuteAngleDeg, 0) && Near(s.SecondAngleDeg, 0), s.ToString());

s = ClockEngine.Compute(new DateTime(2026, 11, 15, 6, 0, 0));
Check("6時ちょうどは時針180度", Near(s.HourAngleDeg, 180) && Near(s.MinuteAngleDeg, 0), s.ToString());

s = ClockEngine.Compute(new DateTime(2026, 11, 15, 12, 30, 0));
Check("12時30分は時針15度・分針180度", Near(s.HourAngleDeg, 15) && Near(s.MinuteAngleDeg, 180), s.ToString());

s = ClockEngine.Compute(new DateTime(2026, 11, 15, 3, 15, 0));
Check("3時15分は時針97.5度", Near(s.HourAngleDeg, 97.5) && Near(s.MinuteAngleDeg, 90), s.ToString());

s = ClockEngine.Compute(new DateTime(2026, 11, 15, 0, 0, 30, 500));
Check("秒針はミリ秒で滑らか（30.5秒=183度）", Near(s.SecondAngleDeg, 183.0), s.ToString());
Check("分針も滑らか（30.5秒=3.05度）", Near(s.MinuteAngleDeg, 3.05), s.ToString());
Check("時針も滑らか（30.5秒≈0.2542度）", Near(s.HourAngleDeg, 30.5 / 120.0, 1e-6), s.ToString());

s = ClockEngine.Compute(new DateTime(2026, 11, 15, 23, 59, 59, 999));
Check("23時59分59秒999では時針が360度直前", s.HourAngleDeg > 359.9 && s.HourAngleDeg < 360.0, s.ToString());
Check("秒針も360度直前", s.SecondAngleDeg > 359.9 && s.SecondAngleDeg < 360.0, s.ToString());

var sNext = ClockEngine.Compute(new DateTime(2026, 11, 16, 0, 0, 0, 0));
Check("0秒に戻ると秒針は0度（巻き戻らない）", Near(sNext.SecondAngleDeg, 0), sNext.ToString());

Console.WriteLine("== 時計エンジン：表示文字列 ==");

s = ClockEngine.Compute(new DateTime(2026, 11, 15, 9, 5, 3));
Check("デジタル表示 9:05:03", s.DigitalTime == "9:05:03", s.DigitalTime);
Check("日付表示 11月15日（日）", s.DateText == "11月15日（日）", s.DateText);

s = ClockEngine.Compute(new DateTime(2025, 1, 1, 23, 59, 59));
Check("デジタル表示 23:59:59", s.DigitalTime == "23:59:59", s.DigitalTime);
Check("日付表示 1月1日（水）", s.DateText == "1月1日（水）", s.DateText);

s = ClockEngine.Compute(new DateTime(2026, 2, 28, 12, 0, 0));
Check("日付表示 2月28日（土）", s.DateText == "2月28日（土）", s.DateText);

Console.WriteLine("== 設定：保存と復元 ==");

string dir = Path.Combine(Path.GetTempPath(), "museclock-tests-" + Guid.NewGuid().ToString("N"));
string file = Path.Combine(dir, "nested", "settings.json");
try
{
    var store = new SettingsStore(file);

    var loaded = store.Load();
    Check("ファイルが無ければ初期設定", loaded.Size == AppSettings.DefaultSize && loaded.Topmost && loaded.Mode == DisplayMode.AnalogDigital && loaded.WindowX is null);

    var want = new AppSettings { WindowX = 120, WindowY = 240, Size = 420, Topmost = false, DisplayMode = "AnalogOnly" };
    store.Save(want);
    Check("保存でフォルダが作られる", File.Exists(file));

    var back = store.Load();
    Check("保存→読み込みで値が復元される",
        back.WindowX == 120 && back.WindowY == 240 && Near(back.Size, 420) && !back.Topmost && back.Mode == DisplayMode.AnalogOnly,
        $"X={back.WindowX} Y={back.WindowY} Size={back.Size} Top={back.Topmost} Mode={back.Mode}");

    Console.WriteLine("== 設定：壊れたファイルからの復旧 ==");

    File.WriteAllText(file, "{ this is not json !!!");
    var recovered = store.Load();
    Check("壊れたJSONでも初期設定で起動できる", recovered.Size == AppSettings.DefaultSize && recovered.Mode == DisplayMode.AnalogDigital);

    File.WriteAllText(file, "");
    recovered = store.Load();
    Check("空ファイルでも初期設定", recovered.Size == AppSettings.DefaultSize);

    File.WriteAllText(file, "{\"Size\": 5000, \"DisplayMode\": \"Banana\"}");
    recovered = store.Load();
    Check("大きすぎるサイズは上限800に丸める", Near(recovered.Size, AppSettings.MaxSize), recovered.Size.ToString());
    Check("不正な表示モードは併記に戻す", recovered.Mode == DisplayMode.AnalogDigital, recovered.DisplayMode);

    File.WriteAllText(file, "{\"Size\": 10}");
    recovered = store.Load();
    Check("小さすぎるサイズは下限160に丸める", Near(recovered.Size, AppSettings.MinSize), recovered.Size.ToString());

    File.WriteAllText(file, "{\"Size\": \"abc\"}");
    recovered = store.Load();
    Check("型の違う値でも初期設定に戻る", recovered.Size == AppSettings.DefaultSize);
}
finally
{
    try { Directory.Delete(dir, recursive: true); } catch { }
}

Console.WriteLine("== 時報：発動条件と二重発動防止 ==");

DateTime T(int h, int m, int s, int ms = 0) => new(2026, 11, 15, h, m, s, ms);

var chime = new ChimeScheduler(T(10, 29, 50));
Check("境界前は鳴らない", chime.Check(T(10, 29, 59, 900)) is null);
var fired = chime.Check(T(10, 30, 0, 10));
Check("30分の境界で発動する", fired == T(10, 30, 0), fired?.ToString() ?? "null");
Check("同じ境界では二度鳴らない", chime.Check(T(10, 30, 0, 100)) is null && chime.Check(T(10, 30, 1)) is null);
Check("境界の間は鳴らない", chime.Check(T(10, 44, 0)) is null);
fired = chime.Check(T(11, 0, 0, 20));
Check("次の正時でも発動する", fired == T(11, 0, 0), fired?.ToString() ?? "null");

var chimeLate = new ChimeScheduler(T(10, 14, 0));
Check("スリープ復帰などの大きな遅れでは鳴らない", chimeLate.Check(T(10, 44, 0)) is null);

var chimeStart = new ChimeScheduler(T(10, 30, 0, 500));
Check("境界の直後に起動しても鳴らない", chimeStart.Check(T(10, 30, 1)) is null);

var chimeBack = new ChimeScheduler(T(10, 30, 0));
Check("時刻が巻き戻っても鳴らない・落ちない", chimeBack.Check(T(10, 29, 0)) is null);

Check("FloorToSlot は30分単位に切り下げる",
    ChimeScheduler.FloorToSlot(T(10, 44, 30)) == T(10, 30, 0) &&
    ChimeScheduler.FloorToSlot(T(10, 5, 30)) == T(10, 0, 0) &&
    ChimeScheduler.FloorToSlot(T(10, 30, 0)) == T(10, 30, 0));

Console.WriteLine("== 設定：Phase 3 の項目 ==");

string dir3 = Path.Combine(Path.GetTempPath(), "museclock-tests3-" + Guid.NewGuid().ToString("N"));
string file3 = Path.Combine(dir3, "settings.json");
try
{
    var store3 = new SettingsStore(file3);
    var want3 = new AppSettings
    {
        ChimeRotation = false,
        ChimeSound = false,
        BackgroundImagePath = @"C:\Users\test\Pictures\my photo.jpg",
        ChimeSoundPath = @"C:\Users\test\Music\mew.wav",
    };
    store3.Save(want3);
    var back3 = store3.Load();
    Check("時報・背景・音声の設定が保存→復元される",
        !back3.ChimeRotation && !back3.ChimeSound &&
        back3.BackgroundImagePath == want3.BackgroundImagePath &&
        back3.ChimeSoundPath == want3.ChimeSoundPath,
        $"rot={back3.ChimeRotation} snd={back3.ChimeSound} bg={back3.BackgroundImagePath} wav={back3.ChimeSoundPath}");

    // v0.1 の設定ファイル（新しい項目が無い）でも、新項目は初期値で読み込めること
    File.WriteAllText(file3, "{\"Size\": 300, \"Topmost\": false}");
    var backOld = store3.Load();
    Check("古い設定ファイルでも新項目は初期値（回転・音オン、画像なし）",
        backOld.ChimeRotation && backOld.ChimeSound &&
        backOld.BackgroundImagePath is null && backOld.ChimeSoundPath is null &&
        Near(backOld.Size, 300) && !backOld.Topmost);

    File.WriteAllText(file3, "{\"BackgroundImagePath\": \"  \", \"ChimeSoundPath\": \"\"}");
    var backEmpty = store3.Load();
    Check("空文字のパスは null（標準）に戻る",
        backEmpty.BackgroundImagePath is null && backEmpty.ChimeSoundPath is null);
}
finally
{
    try { Directory.Delete(dir3, recursive: true); } catch { }
}

Console.WriteLine("== 設定：Phase 4 の項目（重なり順・クリック透過・自動起動） ==");

string dir4 = Path.Combine(Path.GetTempPath(), "museclock-tests4-" + Guid.NewGuid().ToString("N"));
string file4 = Path.Combine(dir4, "settings.json");
try
{
    Directory.CreateDirectory(dir4);
    var store4 = new SettingsStore(file4);

    File.WriteAllText(file4, "{\"Topmost\": true}");
    var mig1 = store4.Load();
    Check("旧形式（Topmost=true）は最前面に移行する",
        mig1.LayerValue == LayerMode.Topmost && mig1.Topmost);

    File.WriteAllText(file4, "{\"Topmost\": false}");
    var mig2 = store4.Load();
    Check("旧形式（Topmost=false）は通常に移行する",
        mig2.LayerValue == LayerMode.Normal && !mig2.Topmost);

    File.WriteAllText(file4, "{\"Layer\": \"Desktop\", \"Topmost\": true}");
    var mig3 = store4.Load();
    Check("Layer が明記されていればそちらが優先され、Topmost が同期する",
        mig3.LayerValue == LayerMode.Desktop && !mig3.Topmost);

    File.WriteAllText(file4, "{\"Layer\": \"変な値\", \"Topmost\": false}");
    var mig4 = store4.Load();
    Check("不正な Layer は Topmost から決め直す",
        mig4.LayerValue == LayerMode.Normal);

    var want4 = new AppSettings { Layer = nameof(LayerMode.Bottom), ClickThrough = true, AutoStart = true };
    want4.Normalize();
    store4.Save(want4);
    var back4 = store4.Load();
    Check("重なり順・クリック透過・自動起動が保存→復元される",
        back4.LayerValue == LayerMode.Bottom && back4.ClickThrough && back4.AutoStart,
        $"layer={back4.Layer} ct={back4.ClickThrough} auto={back4.AutoStart}");
}
finally
{
    try { Directory.Delete(dir4, recursive: true); } catch { }
}

Console.WriteLine("== 配置：マルチモニターと画面外の検出 ==");

var oneScreen = new List<ScreenArea> { new(0, 0, 1920, 1040) };
var twoScreens = new List<ScreenArea> { new(0, 0, 1920, 1040), new(1920, 0, 1920, 1040) };

Check("画面の中なら見える", WindowPlacement.IsSufficientlyVisible(100, 100, 320, oneScreen));
Check("画面の外なら見えない", !WindowPlacement.IsSufficientlyVisible(-800, 100, 320, oneScreen));
Check("少しだけはみ出す程度なら見える", WindowPlacement.IsSufficientlyVisible(-220, 100, 320, oneScreen));
Check("わずかしか重ならなければ見えない", !WindowPlacement.IsSufficientlyVisible(-300, 100, 320, oneScreen));
Check("2台目のモニター上なら見える", WindowPlacement.IsSufficientlyVisible(2000, 100, 320, twoScreens));
Check("外れたモニターの位置は見えない（付け直し対象）",
    !WindowPlacement.IsSufficientlyVisible(2000, 100, 320, oneScreen));

var centered = WindowPlacement.CenteredPosition(new ScreenArea(0, 0, 1920, 1040), 320);
Check("中央配置の計算", centered == (800, 360), centered.ToString());
var centered2 = WindowPlacement.CenteredPosition(new ScreenArea(1920, 0, 1920, 1040), 320);
Check("2台目の中央配置の計算", centered2 == (2720, 360), centered2.ToString());

Console.WriteLine("== 自動起動：登録コマンド ==");

Check("パスは引用符で囲む",
    AutoStart.BuildCommand(@"C:\Users\test\My Apps\MUSEClock.exe") == "\"C:\\Users\\test\\My Apps\\MUSEClock.exe\"",
    AutoStart.BuildCommand(@"C:\Users\test\My Apps\MUSEClock.exe"));

Console.WriteLine("== 設定：Phase 5 の項目（透明度・読み上げ・時報別の音） ==");

var norm5 = new AppSettings { OpacityPercent = 5, SpeechVolume = 140 };
norm5.Normalize();
Check("不透明度は下限30に丸める", norm5.OpacityPercent == 30, norm5.OpacityPercent.ToString());
Check("読み上げ音量は上限100に丸める", norm5.SpeechVolume == 100, norm5.SpeechVolume.ToString());

string dir5 = Path.Combine(Path.GetTempPath(), "museclock-tests5-" + Guid.NewGuid().ToString("N"));
string file5 = Path.Combine(dir5, "settings.json");
try
{
    Directory.CreateDirectory(dir5);
    var store5 = new SettingsStore(file5);
    var want5 = new AppSettings
    {
        OpacityPercent = 70,
        ShowCharacter = false,
        SpeechEnabled = true,
        SpeechVolume = 55,
        ChimeSoundPathHour = @"C:\sounds\hour.wav",
        ChimeSoundPathHalf = @"C:\sounds\half.wav",
    };
    store5.Save(want5);
    var back5 = store5.Load();
    Check("Phase 5 の項目が保存→復元される",
        back5.OpacityPercent == 70 && !back5.ShowCharacter && back5.SpeechEnabled &&
        back5.SpeechVolume == 55 &&
        back5.ChimeSoundPathHour == want5.ChimeSoundPathHour &&
        back5.ChimeSoundPathHalf == want5.ChimeSoundPathHalf);

    File.WriteAllText(file5, "{\"Size\": 320}");
    var backOld5 = store5.Load();
    Check("v0.3 までの設定でも Phase 5 の項目は初期値で読める",
        backOld5.OpacityPercent == 100 && backOld5.ShowCharacter && !backOld5.SpeechEnabled &&
        backOld5.SpeechVolume == 80 &&
        backOld5.ChimeSoundPathHour is null && backOld5.ChimeSoundPathHalf is null);
}
finally
{
    try { Directory.Delete(dir5, recursive: true); } catch { }
}

Console.WriteLine("== 読み上げ文 ==");

Check("正時は「10時です」", SpeechText.For(T(10, 0, 0)) == "10時です。", SpeechText.For(T(10, 0, 0)));
Check("30分は「10時30分です」", SpeechText.For(T(10, 30, 0)) == "10時30分です。", SpeechText.For(T(10, 30, 0)));
Check("0時は「0時です」", SpeechText.For(T(0, 0, 0)) == "0時です。", SpeechText.For(T(0, 0, 0)));

Console.WriteLine("== 時報ごとの音声ファイルの決定 ==");

Func<string, bool> allExist = _ => true;
Func<string, bool> noneExist = _ => false;
Check("正時は正時用の音が優先される",
    ChimeSounds.Resolve(T(10, 0, 0), "common.wav", "hour.wav", "half.wav", allExist) == "hour.wav");
Check("30分は30分用の音が優先される",
    ChimeSounds.Resolve(T(10, 30, 0), "common.wav", "hour.wav", "half.wav", allExist) == "half.wav");
Check("個別の登録が無ければ共通の音になる",
    ChimeSounds.Resolve(T(10, 0, 0), "common.wav", null, null, allExist) == "common.wav" &&
    ChimeSounds.Resolve(T(10, 30, 0), "common.wav", null, null, allExist) == "common.wav");
Check("ファイルが無ければ標準音（null）になる",
    ChimeSounds.Resolve(T(10, 0, 0), "common.wav", "hour.wav", null, noneExist) is null);
Check("何も登録が無ければ標準音（null）になる",
    ChimeSounds.Resolve(T(10, 30, 0), null, null, null, allExist) is null);

Console.WriteLine("== 時報音の候補 ==");

Check("候補は7種類ある", ChimeVoices.All.Count == 7, ChimeVoices.All.Count.ToString());
Check("候補の ID は重複しない",
    ChimeVoices.All.Select(v => v.Id).Distinct().Count() == ChimeVoices.All.Count);
Check("標準の候補が知られている", ChimeVoices.IsKnown(ChimeVoices.StandardId));
Check("知らない ID は知らないと判定される", !ChimeVoices.IsKnown("そんな音はない"));
Check("候補の名前が引ける", ChimeVoices.NameOf("bell") == "鈴の音とミュー", ChimeVoices.NameOf("bell"));
Check("知らない ID の名前は標準になる", ChimeVoices.NameOf("???") == "標準のミュー");

var voiceNorm = new AppSettings { ChimeVoiceId = "存在しない候補" };
voiceNorm.Normalize();
Check("知らない候補 ID は標準に戻る", voiceNorm.ChimeVoiceId == ChimeVoices.StandardId, voiceNorm.ChimeVoiceId);

string dir6 = Path.Combine(Path.GetTempPath(), "museclock-tests6-" + Guid.NewGuid().ToString("N"));
try
{
    Directory.CreateDirectory(dir6);
    var store6 = new SettingsStore(Path.Combine(dir6, "settings.json"));
    store6.Save(new AppSettings { ChimeVoiceId = "double" });
    Check("選んだ候補が保存→復元される", store6.Load().ChimeVoiceId == "double");
    File.WriteAllText(Path.Combine(dir6, "settings.json"), "{\"Size\": 320}");
    Check("候補の無い古い設定では標準になる", store6.Load().ChimeVoiceId == ChimeVoices.StandardId);
}
finally
{
    try { Directory.Delete(dir6, recursive: true); } catch { }
}

Console.WriteLine("== 背景パターンと背景の種類 ==");

Check("パターンは5種類ある", BackgroundPatterns.All.Count == 5, BackgroundPatterns.All.Count.ToString());
Check("パターンの ID は重複しない",
    BackgroundPatterns.All.Select(p => p.Id).Distinct().Count() == BackgroundPatterns.All.Count);
Check("パターンの名前が引ける", BackgroundPatterns.NameOf("stars") == "星空");

string dir7 = Path.Combine(Path.GetTempPath(), "museclock-tests7-" + Guid.NewGuid().ToString("N"));
string file7 = Path.Combine(dir7, "settings.json");
try
{
    Directory.CreateDirectory(dir7);
    var store7 = new SettingsStore(file7);

    File.WriteAllText(file7, "{\"BackgroundImagePath\": \"C:\\\\pic\\\\a.jpg\"}");
    Check("旧形式（画像パスあり）は自分の画像に移行する",
        store7.Load().BackgroundSourceValue == BackgroundSource.Custom);

    File.WriteAllText(file7, "{\"Size\": 320}");
    Check("旧形式（画像パスなし）は標準に移行する",
        store7.Load().BackgroundSourceValue == BackgroundSource.Standard);

    store7.Save(new AppSettings
    {
        BackgroundKind = nameof(BackgroundSource.Pattern),
        BackgroundPatternId = "stars",
        ShowCharacter = false,
    });
    var back7 = store7.Load();
    Check("背景の種類とパターンが保存→復元される（キャラクターなしと両立）",
        back7.BackgroundSourceValue == BackgroundSource.Pattern &&
        back7.BackgroundPatternId == "stars" && !back7.ShowCharacter);

    var bad7 = new AppSettings { BackgroundKind = "変な種類", BackgroundPatternId = "変な模様" };
    bad7.Normalize();
    Check("不正な種類は標準に、不正なパターンは初期パターンに戻る",
        bad7.BackgroundSourceValue == BackgroundSource.Standard &&
        bad7.BackgroundPatternId == BackgroundPatterns.DefaultId,
        $"{bad7.BackgroundKind}/{bad7.BackgroundPatternId}");
}
finally
{
    try { Directory.Delete(dir7, recursive: true); } catch { }
}

Console.WriteLine("== v1.1.0：時報の間隔 ==");

{
    var c15 = new ChimeScheduler(new DateTime(2026, 12, 30, 10, 14, 50)) { IntervalMinutes = 15 };
    Check("15分間隔では10:15に発動する",
        c15.Check(new DateTime(2026, 12, 30, 10, 15, 1)) == new DateTime(2026, 12, 30, 10, 15, 0));
    Check("15分間隔では同じ境界で二度発動しない",
        c15.Check(new DateTime(2026, 12, 30, 10, 15, 2)) is null);

    var c60 = new ChimeScheduler(new DateTime(2026, 12, 30, 10, 29, 50)) { IntervalMinutes = 60 };
    Check("1時間間隔では10:30に発動しない",
        c60.Check(new DateTime(2026, 12, 30, 10, 30, 1)) is null);
    Check("1時間間隔では11:00に発動する",
        c60.Check(new DateTime(2026, 12, 30, 11, 0, 1)) == new DateTime(2026, 12, 30, 11, 0, 0));

    var badInterval = new AppSettings { ChimeIntervalMinutes = 7 };
    badInterval.Normalize();
    Check("不正な時報間隔は30分に戻る", badInterval.ChimeIntervalMinutes == 30);
    Check("時報間隔の既定は30分", new AppSettings().ChimeIntervalMinutes == 30);
    Check("15分の読み上げ文", SpeechText.For(new DateTime(2026, 12, 30, 10, 15, 0)) == "10時15分です。");
}

Console.WriteLine("== v1.1.0：設定の書き出し・読み込み ==");

string dir8 = Path.Combine(Path.GetTempPath(), "museclock-tests8-" + Guid.NewGuid().ToString("N"));
try
{
    Directory.CreateDirectory(dir8);
    var store8 = new SettingsStore(Path.Combine(dir8, "settings.json"));
    string exportFile = Path.Combine(dir8, "export.json");
    var original = new AppSettings { Size = 420, ChimeIntervalMinutes = 15, OpacityPercent = 80 };
    Check("設定を書き出せる", store8.ExportTo(exportFile, original));
    Check("書き出した設定を読み込める",
        SettingsStore.TryImportFrom(exportFile, out var imported) && imported is not null
        && imported.Size == 420 && imported.ChimeIntervalMinutes == 15 && imported.OpacityPercent == 80);

    string brokenFile = Path.Combine(dir8, "broken.json");
    File.WriteAllText(brokenFile, "これはJSONではありません");
    Check("壊れたファイルは読み込み失敗になる",
        !SettingsStore.TryImportFrom(brokenFile, out var broken) && broken is null);
    Check("無いファイルは読み込み失敗になる",
        !SettingsStore.TryImportFrom(Path.Combine(dir8, "none.json"), out _));
}
finally
{
    try { Directory.Delete(dir8, recursive: true); } catch { }
}

Console.WriteLine("== v1.1.0：自動起動の組み立て（Mac・Linux） ==");

Check("MacのLaunchAgentの場所",
    AutoStart.MacLaunchAgentPath("/Users/test").EndsWith(
        Path.Combine("Library", "LaunchAgents", "com.museclock.app.plist")));
string plist = AutoStart.BuildMacPlist("/Applications/MUSEClock.app/Contents/MacOS/MUSEClock");
Check("Macのplistに実行パスとRunAtLoadが入る",
    plist.Contains("/Applications/MUSEClock.app/Contents/MacOS/MUSEClock") && plist.Contains("RunAtLoad"));
Check("MacのplistでXML特殊文字が逃がされる",
    AutoStart.BuildMacPlist("/tmp/a&b/MUSEClock").Contains("a&amp;b"));
Check("Linuxの.desktopの場所",
    AutoStart.LinuxDesktopPath("/home/test/.config").EndsWith(
        Path.Combine("autostart", "museclock.desktop")));
string desktop = AutoStart.BuildLinuxDesktop("/home/test/MUSEClock.AppImage");
Check("Linuxの.desktopにExecが入る",
    desktop.Contains("Exec=\"/home/test/MUSEClock.AppImage\"") && desktop.Contains("Type=Application"));

Console.WriteLine("== v1.1.0：点検指摘の修正 ==");

{
    var numeric = new AppSettings { Layer = "999", DisplayMode = "-1", BackgroundKind = "42" };
    numeric.Normalize();
    Check("数字だけの不正な列挙値は既定に戻る",
        numeric.LayerValue == LayerMode.Topmost
        && numeric.Mode == DisplayMode.AnalogDigital
        && numeric.BackgroundSourceValue == BackgroundSource.Standard,
        $"{numeric.Layer}/{numeric.DisplayMode}/{numeric.BackgroundKind}");

    Check("専用の音が消えていたら共通の音に戻る",
        ChimeSounds.Resolve(new DateTime(2026, 12, 30, 10, 0, 0),
            "common.wav", "gone.wav", null, path => path == "common.wav") == "common.wav");
}

string dir9 = Path.Combine(Path.GetTempPath(), "museclock-tests9-" + Guid.NewGuid().ToString("N"));
try
{
    Directory.CreateDirectory(dir9);
    string file9 = Path.Combine(dir9, "settings.json");
    var store9 = new SettingsStore(file9);
    store9.Save(new AppSettings { Size = 420 });
    store9.Save(new AppSettings { Size = 240 });
    Check("保存で1世代バックアップが残る", File.Exists(file9 + ".bak"));
    File.WriteAllText(file9, "壊れたJSON");
    Check("本体が壊れたらバックアップから復旧する", store9.Load().Size == 420);

    File.WriteAllText(file9, "{\"Size\": 320, \"FutureField\": \"keep-me\"}");
    var loaded9 = store9.Load();
    store9.Save(loaded9);
    Check("未知の将来フィールドが保存し直しても残る",
        File.ReadAllText(file9).Contains("keep-me"));
}
finally
{
    try { Directory.Delete(dir9, recursive: true); } catch { }
}

Console.WriteLine();
Console.WriteLine($"結果： {passed} 件合格 / {failed} 件失敗");
return failed == 0 ? 0 : 1;
