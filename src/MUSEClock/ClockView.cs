using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using MUSEClock.Core;

namespace MUSEClock;

/// <summary>
/// 時計の文字盤を描くコントロール。
/// 時刻の計算は <see cref="ClockEngine"/> に任せ、ここは <see cref="ClockState"/> を絵にするだけ。
/// 文字盤の絵柄（背景画像・目盛り・数字）は時報のときにまとめて1回転する。
/// 針とデジタル表示は回転しない（時刻が読めなくならないように）。
/// </summary>
public sealed class ClockView : Control
{
    private static readonly FontFamily UiFont =
        FontFamily.Parse("Yu Gothic UI, Yu Gothic, Meiryo, Hiragino Sans, Hiragino Kaku Gothic ProN, Noto Sans CJK JP, Noto Sans CJK, sans-serif");

    private static readonly IBrush FaceBrush = new SolidColorBrush(Color.Parse("#FFFBF1"));
    private static readonly IBrush StandardFaceBrush = new SolidColorBrush(Color.Parse("#FDF9ED")); // 標準イラストの地の色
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
    private double _faceRotationDeg;
    private Bitmap? _backgroundBitmap;
    private bool _backgroundIsStandard = true;
    private Bitmap? _characterBitmap;
    private bool _showCharacterImage = true;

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

    /// <summary>時報演出での文字盤の回転角（度）。0 のときは通常表示。</summary>
    public double FaceRotationDeg
    {
        get => _faceRotationDeg;
        set
        {
            _faceRotationDeg = value;
            InvalidateVisual();
        }
    }

    /// <summary>文字盤の背景画像。null のときは無地。</summary>
    public Bitmap? BackgroundBitmap
    {
        get => _backgroundBitmap;
        set
        {
            _backgroundBitmap = value;
            InvalidateVisual();
        }
    }

    /// <summary>背景が標準かどうか（盤面の地の色の選び方に使う）。</summary>
    public bool BackgroundIsStandard
    {
        get => _backgroundIsStandard;
        set
        {
            _backgroundIsStandard = value;
            InvalidateVisual();
        }
    }

    /// <summary>キャラクターの透過イラスト。背景とは独立に重ねて描く。</summary>
    public Bitmap? CharacterBitmap
    {
        get => _characterBitmap;
        set
        {
            _characterBitmap = value;
            InvalidateVisual();
        }
    }

    /// <summary>キャラクターを描くかどうか。背景の選択とは独立。</summary>
    public bool ShowCharacterImage
    {
        get => _showCharacterImage;
        set
        {
            _showCharacterImage = value;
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
                using (PushRotation(ctx, center))
                {
                    DrawBackground(ctx, center, r);
                    DrawCharacter(ctx, center, r, digital: false);
                    DrawTicksAndNumerals(ctx, center, r);
                    DrawBrand(ctx, center, r);
                }
                DrawHands(ctx, center, r);
                break;
            case DisplayMode.DigitalOnly:
                using (PushRotation(ctx, center))
                {
                    DrawBackground(ctx, center, r);
                    DrawCharacter(ctx, center, r, digital: true);
                }
                DrawDigitalOnly(ctx, center, r);
                break;
            default: // AnalogDigital
                using (PushRotation(ctx, center))
                {
                    DrawBackground(ctx, center, r);
                    DrawCharacter(ctx, center, r, digital: false);
                    DrawTicksAndNumerals(ctx, center, r);
                }
                DrawHands(ctx, center, r);
                DrawDigitalChip(ctx, center, r);
                break;
        }
    }

    /// <summary>回転角が 0 でないときだけ、中心まわりの回転をかける。</summary>
    private IDisposable? PushRotation(DrawingContext ctx, Point center)
    {
        if (Math.Abs(_faceRotationDeg) < 0.01)
            return null;
        double rad = _faceRotationDeg * Math.PI / 180.0;
        return ctx.PushTransform(Matrix.CreateRotation(rad, center));
    }

    private void DrawFace(DrawingContext ctx, Point center, double r)
    {
        // 落ち影（透明な窓の上でも輪郭が分かるように、ほんの少しだけ）
        ctx.DrawEllipse(ShadowBrush, null, new Point(center.X, center.Y + r * 0.02), r * 0.97, r * 0.97);
        // 盤面と縁（標準キャラクターのときは、地の色をイラストの地に合わせて継ぎ目を消す）
        var face = _backgroundBitmap is not null && _backgroundIsStandard ? StandardFaceBrush : FaceBrush;
        ctx.DrawEllipse(face, new Pen(RimBrush, Math.Max(2, r * 0.022)), center, r * 0.97, r * 0.97);
        ctx.DrawEllipse(null, new Pen(InnerRingBrush, Math.Max(1, r * 0.006)), center, r * 0.925, r * 0.925);
    }

    /// <summary>背景画像を、内側の輪の内側いっぱいに広げて（cover）切り抜いて描く。</summary>
    private void DrawBackground(DrawingContext ctx, Point center, double r)
    {
        if (_backgroundBitmap is not { } bg)
            return;
        double clipR = r * 0.925;
        using (ctx.PushGeometryClip(new EllipseGeometry(new Rect(
            center.X - clipR, center.Y - clipR, clipR * 2, clipR * 2))))
        {
            ctx.DrawImage(bg, CoverDestRect(center, r, bg));
        }
    }

    /// <summary>画像を内側の輪いっぱいに広げる描き先（cover）。</summary>
    private static Rect CoverDestRect(Point center, double r, Bitmap bg)
    {
        double clipD = r * 0.925 * 2;
        double iw = bg.PixelSize.Width, ih = bg.PixelSize.Height;
        if (iw <= 0 || ih <= 0)
            return new Rect(center.X - clipD / 2, center.Y - clipD / 2, clipD, clipD);
        double scale = Math.Max(clipD / iw, clipD / ih);
        double dw = iw * scale, dh = ih * scale;
        return new Rect(center.X - dw / 2, center.Y - dh / 2, dw, dh);
    }

    /// <summary>
    /// キャラクターを背景の上に重ねて描く。
    /// 配置は標準イラスト時代の決め打ち（少し下寄せ・中央の軸まわりは空ける）を引き継ぐ。
    /// </summary>
    private void DrawCharacter(DrawingContext ctx, Point center, double r, bool digital)
    {
        if (!_showCharacterImage || _characterBitmap is not { } girl)
            return;
        double clipR = r * 0.925;
        double faceR = r * 0.97;
        Rect dest;
        if (digital)
        {
            // デジタル表示では時刻の文字と重ならないよう、さらに下へ
            double sizeD = faceR * 1.6;
            dest = new Rect(center.X - sizeD / 2, center.Y - faceR * 0.452, sizeD, sizeD);
        }
        else
        {
            double size = faceR * 1.84;
            dest = new Rect(center.X - size / 2, center.Y - faceR * 0.844, size, size);
        }
        using (ctx.PushGeometryClip(new EllipseGeometry(new Rect(
            center.X - clipR, center.Y - clipR, clipR * 2, clipR * 2))))
        {
            ctx.DrawImage(girl, dest);
        }
    }

    private void DrawTicksAndNumerals(DrawingContext ctx, Point center, double r)
    {
        var hourTickPen = new Pen(InkBrush, Math.Max(1.2, r * 0.011)) { LineCap = PenLineCap.Round };
        var hourTickHaloPen = new Pen(FaceBrush, Math.Max(2.4, r * 0.026)) { LineCap = PenLineCap.Round };
        var minuteTickPen = new Pen(TickBrush, Math.Max(0.8, r * 0.005)) { LineCap = PenLineCap.Round };
        for (int i = 0; i < 60; i++)
        {
            bool isHour = i % 5 == 0;
            double from = r * (isHour ? 0.845 : 0.885);
            var p1 = PointOnCircle(center, from, i * 6);
            var p2 = PointOnCircle(center, r * 0.915, i * 6);
            if (isHour)
                ctx.DrawLine(hourTickHaloPen, p1, p2); // 絵柄の上でも読めるよう、地の色の縁取り
            ctx.DrawLine(isHour ? hourTickPen : minuteTickPen, p1, p2);
        }
        for (int n = 1; n <= 12; n++)
        {
            var p = PointOnCircle(center, r * 0.715, n * 30);
            DrawNumeralWithHalo(ctx, n.ToString(CultureInfo.InvariantCulture), r * 0.15, p, r * 0.010);
        }
    }

    /// <summary>数字の周りに地の色の縁取りを描いてから、本体の数字を描く（絵柄の上での読みやすさ用）。</summary>
    private static void DrawNumeralWithHalo(DrawingContext ctx, string value, double size, Point center, double haloOffset)
    {
        var text = Text(value, size, FontWeight.Bold, InkBrush);
        var halo = Text(value, size, FontWeight.Bold, FaceBrush);
        var origin = new Point(center.X - text.Width / 2, center.Y - text.Height / 2);
        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1) })
            ctx.DrawText(halo, new Point(origin.X + dx * haloOffset, origin.Y + dy * haloOffset));
        ctx.DrawText(text, origin);
    }

    private static void DrawBrand(DrawingContext ctx, Point center, double r)
    {
        var text = Text("MUSE", r * 0.068, FontWeight.Bold, SubInkBrush);
        ctx.DrawText(text, new Point(center.X - text.Width / 2, center.Y - r * 0.47));
    }

    private void DrawHands(DrawingContext ctx, Point center, double r)
    {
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
        // キャラクターの顔（下寄せ）と重ならないよう、デジタルの札は上部に置く
        var time = Text(_state.DigitalTime, r * 0.148, FontWeight.Bold, ChipTextBrush);
        double chipW = time.Width + r * 0.11;
        double chipH = time.Height + r * 0.06;
        double chipCenterY = center.Y - r * 0.30;
        var chip = new Rect(center.X - chipW / 2, chipCenterY - chipH / 2, chipW, chipH);
        ctx.DrawRectangle(ChipBrush, null, chip, r * 0.05, r * 0.05);
        ctx.DrawText(time, new Point(center.X - time.Width / 2, chip.Y + (chipH - time.Height) / 2));

        var date = Text(_state.DateText, r * 0.082, FontWeight.Normal, SubInkBrush);
        ctx.DrawText(date, new Point(center.X - date.Width / 2, chip.Y + chipH + r * 0.025));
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
