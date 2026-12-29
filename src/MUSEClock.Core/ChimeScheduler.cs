namespace MUSEClock.Core;

/// <summary>
/// 時報（正時＝00分と、30分）の発動判定。
/// 「境界をまたいだ瞬間」を検出する方式なので、アプリを起動した直後に
/// 境界の少し後だった場合は鳴らない（起動＝発動にしない）。
/// 同じ境界では二度発動しない。スリープ復帰などで境界から大きく
/// 遅れた場合も発動しない（遅れて鳴るくらいなら鳴らない方が自然なため）。
/// </summary>
public sealed class ChimeScheduler
{
    /// <summary>境界からこの秒数を過ぎていたら、遅すぎる発動として見送る。</summary>
    private static readonly TimeSpan MaxLate = TimeSpan.FromSeconds(5);

    private DateTime _prev;
    private DateTime? _lastFiredSlot;

    /// <summary>時報の間隔（分）。15・30・60 のどれか。それ以外は30分として扱う。</summary>
    public int IntervalMinutes { get; set; } = 30;

    private int EffectiveInterval => IntervalMinutes is 15 or 30 or 60 ? IntervalMinutes : 30;

    /// <param name="start">監視の開始時刻（通常はアプリ起動時刻）。</param>
    public ChimeScheduler(DateTime start) => _prev = start;

    /// <summary>
    /// 前回の確認時刻から今回の時刻の間に時報の境界があれば、その境界時刻を返す。
    /// なければ null。返すたびに「発動済み」として記録され、同じ境界は二度返さない。
    /// </summary>
    public DateTime? Check(DateTime now)
    {
        var prev = _prev;
        _prev = now;
        if (now <= prev)
            return null;

        var slot = FloorToSlot(now, EffectiveInterval);
        if (slot <= prev)
            return null; // 境界をまたいでいない
        if (_lastFiredSlot == slot)
            return null; // 二重発動防止
        if (now - slot > MaxLate)
            return null; // 遅すぎる発動は見送る

        _lastFiredSlot = slot;
        return slot;
    }

    /// <summary>時刻を直近の時報境界（間隔ごとの分、秒以下は0）に切り下げる。</summary>
    public static DateTime FloorToSlot(DateTime t, int intervalMinutes = 30)
    {
        int interval = intervalMinutes is 15 or 30 or 60 ? intervalMinutes : 30;
        int minute = interval >= 60 ? 0 : t.Minute / interval * interval;
        return new DateTime(t.Year, t.Month, t.Day, t.Hour, minute, 0, t.Kind);
    }
}
