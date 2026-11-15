using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using MUSEClock.Core;

namespace MUSEClock;

/// <summary>
/// 時計の文字盤を描くコントロール。
/// 時刻の計算は <see cref="ClockEngine"/> に任せ、ここは <see cref="ClockState"/> を絵にするだけ。
/// Phase 2 は無地＋シンプルな文字盤（キャラクター画像は Phase 3）。
/// </summary>
public sealed class ClockView : Control
{
    private static readonly FontFamily UiFont =
        FontFamily.Parse("Yu Gothic UI, Yu Gothic, Meiryo, Noto Sans CJK JP, Noto Sans CJK, sans-serif");

    private static readonly IBrush FaceBrush = new SolidColorBrush(Color.Parse("#FFFBF1"));
    private static readonly IBrush RimBrush = new SolidColorBrush(Color.Parse("#8C6A2F"));
    private static readonly IBrush InnerRingBrush = new SolidColorBrush(Color.Parse("#E4D5B5"));
    private static readonly IBrush ShadowBrush = new SolidColorBrush(Color.FromArgb(46, 60, 45, 20));
    private static readonly IBrush InkBrush = new SolidColorBrush(Color.Parse("#33302A"));
    private static readonly IBrush SubInkBrush = new SolidColorBrush(Color.Parse("#7A6A4D"));
    private static readonly IBrush TickBrush = new SolidColorBrush(Color.Parse("#B4A582"));
    private static readonly IBrush AccentBrush = new SolidColorBrush(Color.Parse("#D64541"));
    private static readonly IBrush ChipBrush = new SolidColorBrush(Color.FromArgb(225, 51, 48, 43));
    private static readonly IBrush ChipTextBrush = Brushes.White;

    private ClockState _state = ClockEngine.Compute(DateTime.Now);
    private DisplayMode _mode = DisplayMode.AnalogDigital;

    /// <summary>表示する時刻の状態。セットするたびに描き直す。</summary>
    public ClockState State
    {
        get => _state;
        set
        {
            _state = value;
            InvalidateVisual();
        }
    }

    /// <summary>表示モード。セットするたびに描き直す。</summary>
    public DisplayMode Mode
    {
        get => _mode;
        set
        {
            _mode = value;
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, h = Bounds.Height;
        double r = Math.Min(w, h) / 2.0;
        if (r <= 0)
            return;
        var center = new Point(w / 2, h / 2);

        DrawFace(ctx, center, r);

        switch (_mode)
        {
            case DisplayMode.AnalogOnly:
                DrawBrand(ctx, center, r);
                DrawHands(ctx, center, r);
                break;
            case DisplayMode.DigitalOnly:
                DrawDigitalOnly(ctx, center, r);
                break;
            default: // AnalogDigital
                DrawBrand(ctx, center, r);
                DrawHands(ctx, center, r);
                DrawDigitalChip(ctx, center, r);
                break;
        }
    }

    private static void DrawFace(DrawingContext ctx, Point center, double r)
    {
        // 落ち影（透明な窓の上でも輪郭が分かるように、ほんの少しだけ）
        ctx.DrawEllipse(ShadowBrush, null, new Point(center.X, center.Y + r * 0.02), r * 0.97, r * 0.97);
        // 盤面と縁
        ctx.DrawEllipse(FaceBrush, new Pen(RimBrush, Math.Max(2, r * 0.022)), center, r * 0.97, r * 0.97);
        ctx.DrawEllipse(null, new Pen(InnerRingBrush, Math.Max(1, r * 0.006)), center, r * 0.925, r * 0.925);
    }

    private void DrawTicksAndNumerals(DrawingContext ctx, Point center, double r)
    {
        var hourTickPen = new Pen(InkBrush, Math.Max(1.2, r * 0.011)) { LineCap = PenLineCap.Round };
        var minuteTickPen = new Pen(TickBrush, Math.Max(0.8, r * 0.005)) { LineCap = PenLineCap.Round };
        for (int i = 0; i < 60; i++)
        {
            bool isHour = i % 5 == 0;
            double from = r * (isHour ? 0.845 : 0.885);
            ctx.DrawLine(isHour ? hourTickPen : minuteTickPen,
                PointOnCircle(center, from, i * 6), PointOnCircle(center, r * 0.915, i * 6));
        }
        for (int n = 1; n <= 12; n++)
        {
            var text = Text(n.ToString(CultureInfo.InvariantCulture), r * 0.15, FontWeight.Bold, InkBrush);
            var p = PointOnCircle(center, r * 0.715, n * 30);
            ctx.DrawText(text, new Point(p.X - text.Width / 2, p.Y - text.Height / 2));
        }
    }

    private static void DrawBrand(DrawingContext ctx, Point center, double r)
    {
        var text = Text("MUSE", r * 0.068, FontWeight.Bold, SubInkBrush);
        ctx.DrawText(text, new Point(center.X - text.Width / 2, center.Y - r * 0.47));
    }

    private void DrawHands(DrawingContext ctx, Point center, double r)
    {
        DrawTicksAndNumerals(ctx, center, r);

        var hourPen = new Pen(InkBrush, Math.Max(2, r * 0.040)) { LineCap = PenLineCap.Round };
        var minutePen = new Pen(InkBrush, Math.Max(1.5, r * 0.027)) { LineCap = PenLineCap.Round };
        var secondPen = new Pen(AccentBrush, Math.Max(1, r * 0.011)) { LineCap = PenLineCap.Round };

        ctx.DrawLine(hourPen, center, PointOnCircle(center, r * 0.47, _state.HourAngleDeg));
        ctx.DrawLine(minutePen, center, PointOnCircle(center, r * 0.70, _state.MinuteAngleDeg));

        // 秒針（後ろに短い尾と重り）
        var tail = PointOnCircle(center, r * 0.17, _state.SecondAngleDeg + 180);
        var tip = PointOnCircle(center, r * 0.79, _state.SecondAngleDeg);
        ctx.DrawLine(secondPen, tail, tip);
        ctx.DrawEllipse(AccentBrush, null, tail, r * 0.026, r * 0.026);

        // 中心の留め具
        ctx.DrawEllipse(InkBrush, null, center, r * 0.033, r * 0.033);
        ctx.DrawEllipse(AccentBrush, null, center, r * 0.014, r * 0.014);
    }

    private void DrawDigitalChip(DrawingContext ctx, Point center, double r)
    {
        var time = Text(_state.DigitalTime, r * 0.148, FontWeight.Bold, ChipTextBrush);
        double chipW = time.Width + r * 0.11;
        double chipH = time.Height + r * 0.06;
        var chip = new Rect(center.X - chipW / 2, center.Y + r * 0.295, chipW, chipH);
        ctx.DrawRectangle(ChipBrush, null, chip, r * 0.05, r * 0.05);
        ctx.DrawText(time, new Point(center.X - time.Width / 2, chip.Y + (chipH - time.Height) / 2));

        var date = Text(_state.DateText, r * 0.082, FontWeight.Normal, SubInkBrush);
        ctx.DrawText(date, new Point(center.X - date.Width / 2, center.Y + r * 0.555));
    }

    private void DrawDigitalOnly(DrawingContext ctx, Point center, double r)
    {
        var brand = Text("MUSE Clock", r * 0.075, FontWeight.Bold, SubInkBrush);
        ctx.DrawText(brand, new Point(center.X - brand.Width / 2, center.Y - r * 0.44));

        var time = Text(_state.DigitalTime, r * 0.26, FontWeight.Bold, InkBrush);
        ctx.DrawText(time, new Point(center.X - time.Width / 2, center.Y - time.Height / 2));

        var date = Text(_state.DateText, r * 0.115, FontWeight.Normal, SubInkBrush);
        ctx.DrawText(date, new Point(center.X - date.Width / 2, center.Y + r * 0.20));
    }

    private static Point PointOnCircle(Point center, double radius, double angleDeg)
    {
        double rad = angleDeg * Math.PI / 180.0;
        return new Point(center.X + radius * Math.Sin(rad), center.Y - radius * Math.Cos(rad));
    }

    private static FormattedText Text(string value, double size, FontWeight weight, IBrush brush)
        => new(value, CultureInfo.GetCultureInfo("ja-JP"), FlowDirection.LeftToRight,
               new Typeface(UiFont, FontStyle.Normal, weight), size, brush);
}
