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

Console.WriteLine();
Console.WriteLine($"結果： {passed} 件合格 / {failed} 件失敗");
return failed == 0 ? 0 : 1;
