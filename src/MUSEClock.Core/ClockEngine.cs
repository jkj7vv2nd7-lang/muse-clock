namespace MUSEClock.Core;

/// <summary>
/// ある瞬間の時計の状態（針の角度と表示文字列）。描画側はこの値だけを見て描く。
/// 角度は「12時方向を 0 度、時計回りに正」。
/// </summary>
public readonly record struct ClockState(
    double HourAngleDeg,
    double MinuteAngleDeg,
    double SecondAngleDeg,
    string DigitalTime,
    string DateText,
    DateTime Time);

/// <summary>
/// 時計エンジン。時刻から針の角度と表示文字列を計算する純粋なモジュールで、
/// 描画（Avalonia）には依存しない。秒針はミリ秒まで使って滑らかに動かす。
/// </summary>
public static class ClockEngine
{
    private static readonly string[] WeekdayJa = { "日", "月", "火", "水", "木", "金", "土" };

    public static ClockState Compute(DateTime now)
    {
        double seconds = now.Second + now.Millisecond / 1000.0;
        double minutes = now.Minute + seconds / 60.0;
        double hours = (now.Hour % 12) + minutes / 60.0;

        double secondAngle = seconds * 6.0;   // 360度 / 60秒
        double minuteAngle = minutes * 6.0;   // 360度 / 60分
        double hourAngle = hours * 30.0;      // 360度 / 12時

        string digital = $"{now.Hour}:{now.Minute:00}:{now.Second:00}";
        string date = $"{now.Month}月{now.Day}日（{WeekdayJa[(int)now.DayOfWeek]}）";

        return new ClockState(hourAngle, minuteAngle, secondAngle, digital, date, now);
    }
}
