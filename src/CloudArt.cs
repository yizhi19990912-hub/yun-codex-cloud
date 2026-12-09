using System;
using System.Drawing;
using System.Drawing.Drawing2D;

struct CloudPose
{
    internal CloudTool Tool;
    internal long ToolElapsed;
    internal bool Sleeping, Rain, Failed;
    internal long DaySpin, DayFish, Time, RainElapsed, FailureElapsed;
}

static class CloudArt
{
    static readonly SolidBrush Slate = new SolidBrush(Color.FromArgb(47, 66, 77));
    static readonly SolidBrush Mist = new SolidBrush(Color.FromArgb(200, 223, 226));
    static readonly SolidBrush Teal = new SolidBrush(Color.FromArgb(51, 133, 125));
    static readonly SolidBrush Mint = new SolidBrush(Color.FromArgb(147, 218, 172));
    static readonly SolidBrush PaperEdge = new SolidBrush(Color.FromArgb(137, 105, 67));
    static readonly SolidBrush Paper = new SolidBrush(Color.FromArgb(255, 248, 222));
    static readonly SolidBrush Honey = new SolidBrush(Color.FromArgb(242, 194, 103));
    static readonly SolidBrush Coral = new SolidBrush(Color.FromArgb(217, 114, 97));
    static readonly SolidBrush Rose = new SolidBrush(Color.FromArgb(255, 188, 161));
    static readonly SolidBrush Apricot = new SolidBrush(Color.FromArgb(247, 179, 119));
    static readonly SolidBrush CloudHand = new SolidBrush(Color.FromArgb(175, 165, 255));
    static readonly SolidBrush BallColor = new SolidBrush(Color.FromArgb(115, 177, 236));
    static readonly SolidBrush LensBase = new SolidBrush(Color.FromArgb(213, 236, 251));
    static readonly SolidBrush LensTint = new SolidBrush(Color.FromArgb(115, 183, 222, 249));
    static readonly SolidBrush Aluminum = new SolidBrush(Color.FromArgb(179, 190, 200));
    static readonly SolidBrush AluminumLight = new SolidBrush(Color.FromArgb(232, 238, 243));
    static readonly SolidBrush GalleryWall = new SolidBrush(Color.FromArgb(246, 238, 225));
    static readonly SolidBrush WindowBase = new SolidBrush(Color.FromArgb(222, 239, 234));
    static readonly SolidBrush WindowTint = new SolidBrush(Color.FromArgb(126, 180, 229, 217));
    static readonly SolidBrush WindowChrome = new SolidBrush(Color.FromArgb(152, 77, 128, 123));
    static readonly SolidBrush WindowLine = new SolidBrush(Color.FromArgb(120, 54, 104, 100));
    static readonly SolidBrush Sweat = new SolidBrush(Color.FromArgb(96, 173, 233));
    static readonly SolidBrush ErrorRed = new SolidBrush(Color.FromArgb(226, 63, 76));
    static readonly SolidBrush ThoughtOutline = new SolidBrush(Color.FromArgb(135, 119, 202));
    static readonly SolidBrush ThoughtHand = new SolidBrush(Color.FromArgb(206, 194, 255));
    static readonly SolidBrush FormulaInk = new SolidBrush(Color.FromArgb(119, 111, 164));
    static readonly Font FormulaFont = new Font("Segoe UI", 6.5f, FontStyle.Regular, GraphicsUnit.Pixel);
    static readonly string[] Formulas = { "a²+b²=c²", "y=sin x", "∫f(x)dx", "Σx/n", "x→∞", "P(A|B)", "√(x²+y²)", "exp(iπ)=-1" };
    static readonly SolidBrush RainInk = new SolidBrush(Color.FromArgb(96, 69, 172));
    static readonly SolidBrush RainMid = new SolidBrush(Color.FromArgb(134, 111, 198));
    static readonly SolidBrush RainTrail = new SolidBrush(Color.FromArgb(173, 153, 217));
    static readonly byte[] ZeroDigits = { 2, 5, 5, 5, 2 };
    static readonly byte[] OneDigits = { 2, 6, 2, 2, 7 };
    static readonly Rectangle[] CommandPanels =
    {
        new Rectangle(1, 4, 14, 10), new Rectangle(27, 3, 16, 12),
        new Rectangle(32, 20, 13, 10), new Rectangle(27, 42, 18, 11),
        new Rectangle(3, 41, 16, 11), new Rectangle(0, 22, 12, 10)
    };

    internal const int IdleDelay = 180000;
    internal const int IdleRepeat = 240000;
    internal const int SpinDuration = 1120;
    internal const int HandoffDuration = 1850;
    internal const int CompactDuration = 1900;
    internal const int RainDuration = 3000;
    internal const int FailureDuration = 3000;
    internal const float RainScale = 1.5f;
    const int HandoffReveal = 410;

    internal static bool IsNight(int hour) { return hour >= 22 || hour < 7; }
    internal static bool IsSleeping(bool night, bool idle, long inactive) { return night && idle && inactive >= IdleDelay; }

    internal static long DaySpin(bool night, bool idle, long inactive)
    {
        long phase = DayIdlePhase(night, idle, inactive);
        return phase < SpinDuration ? phase : -1;
    }

    internal static long DayFish(bool night, bool idle, long inactive)
    {
        long phase = DayIdlePhase(night, idle, inactive);
        return phase >= SpinDuration ? phase - SpinDuration + 1 : 0;
    }

    static long DayIdlePhase(bool night, bool idle, long inactive)
    {
        return night || !idle || inactive < IdleDelay ? -1 : (inactive - IdleDelay) % IdleRepeat;
    }

    internal static void CodeRain(Graphics g, long elapsed)
    {
        g.SmoothingMode = SmoothingMode.None;
        double rise = Math.Sin(Math.PI / 2 * Math.Min(1, elapsed / 400.0));
        double settle = Math.Min(1, (RainDuration - elapsed) / 180.0);
        float zoom = .75f + .25f * (float)(rise * settle);
        int top = 16 - (int)Math.Round(14 * rise * settle) + (int)Math.Round(Math.Sin(elapsed * .007));
        var saved = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(22.5f, top);
        g.ScaleTransform(zoom, zoom);
        g.FillEllipse(CloudHand, -22, 9, 20, 15);
        g.FillEllipse(CloudHand, -14, 3, 19, 20);
        g.FillEllipse(CloudHand, -4, 0, 23, 23);
        g.FillEllipse(CloudHand, 9, 8, 13, 16);
        g.FillRectangle(CloudHand, -14, 17, 29, 7);
        g.TranslateTransform(0, 12);
        g.ScaleTransform(.65f, .65f);
        g.TranslateTransform(0, -12);
        CodexFace(g, -20, -7);
        g.Restore(saved);

        int start = top + (int)Math.Round(24 * zoom);
        for (int column = 0; column < 12; column++)
        {
            bool near = column % 2 == 0;
            float unit = near ? .64f : .54f;
            float spacing = near ? 4.05f : 3.65f;
            float travel = elapsed * (.0215f + .0025f * (column % 5));
            float head = (10.5f + travel + column * 5.37f) % 34;
            int changes = (int)(travel / 5);
            for (int digit = 0; digit < 7; digit++)
            {
                float y = start + head - digit * spacing;
                if (y < start || y + 5 * unit > 53.8f) continue;
                bool one = ((changes + column * 3 + digit * 5) & 2) != 0;
                var ink = near && digit <= 1 ? RainInk : digit <= 3 ? RainMid : RainTrail;
                BinaryDigit(g, 7.2f + column * 2.65f, y, unit, one ? OneDigits : ZeroDigits, ink);
            }
        }
    }

    internal static void CodexFace(Graphics g, int x, int y)
    {
        Chevron(g, x + 8.5f, y + 14, 1, 11, 2.65f);
        PixelEye(g, x + 21, y + 23, 9, 2.6f);
    }

    internal static void Chevron(Graphics g, float x, float y, int direction, int height, float width)
    {
        float tip = x + direction * height * .47f;
        g.FillPolygon(Brushes.White, new[] { new PointF(x, y), new PointF(x + width, y),
            new PointF(tip + width, y + height / 2f), new PointF(x + width, y + height),
            new PointF(x, y + height), new PointF(tip, y + height / 2f) });
    }

    internal static void PixelEye(Graphics g, float x, float y, float width, float height)
    {
        const float corner = .6f;
        float right = x + width, bottom = y + height;
        g.FillPolygon(Brushes.White, new[] { new PointF(x + corner, y), new PointF(right - corner, y),
            new PointF(right, y + corner), new PointF(right, bottom - corner), new PointF(right - corner, bottom),
            new PointF(x + corner, bottom), new PointF(x, bottom - corner), new PointF(x, y + corner) });
    }

    internal static void FailureCross(Graphics g, long elapsed)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int drop = Math.Max(0, 4 - (int)(elapsed / 55));
        g.TranslateTransform(28, 2 + drop);
        g.FillPolygon(ErrorRed, new[] { new PointF(0, 2.5f), new PointF(2.5f, 0), new PointF(8.5f, 6),
            new PointF(14.5f, 0), new PointF(17, 2.5f), new PointF(11, 8.5f), new PointF(17, 14.5f),
            new PointF(14.5f, 17), new PointF(8.5f, 11), new PointF(2.5f, 17), new PointF(0, 14.5f),
            new PointF(6, 8.5f) });
        g.Restore(state);
    }

    internal static void FrightenedEyes(Graphics g, int x, int y, long elapsed)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float shift = (float)(1.1 * Math.Sin(elapsed * .036));
        float dip = (float)(.75 * Math.Sin(elapsed * .045));
        g.FillEllipse(Brushes.White, x + 18.4f + shift, y + 12.5f + dip, 9.4f, 9.8f);
        g.TranslateTransform(x + 9.9f + shift, y + 20 + dip);
        g.RotateTransform(-10 + shift * 4);
        g.FillEllipse(Brushes.White, -3.1f, -4.6f, 6.2f, 9.2f);
        g.Restore(state);
    }

    internal static void ThinkingHand(Graphics g, int cloudY, long elapsed)
    {
        long phase = elapsed % 1550;
        int lift = (int)Math.Round(2 * Math.Sin(Math.PI * Math.Min(1, phase / 1050.0)));
        int sweep = (int)Math.Round(Math.Sin(2 * Math.PI * phase / 800.0));
        var pose = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(22 + sweep, cloudY + 28 - lift);
        g.ScaleTransform(.8f, .8f);
        g.TranslateTransform(-24, 0);
        g.FillPolygon(ThoughtOutline, new[] { new PointF(17, 1), new PointF(19.5f, 1), new PointF(21, 4),
            new PointF(24, 4), new PointF(28, 1.5f), new PointF(30.5f, 1.5f), new PointF(32, 3), new PointF(30, 5.5f),
            new PointF(27, 6.5f), new PointF(26, 11), new PointF(23, 13.5f), new PointF(19, 13.5f),
            new PointF(16, 11), new PointF(16, 6), new PointF(17.5f, 4) });
        g.FillPolygon(ThoughtHand, new[] { new PointF(18, 2), new PointF(19, 2), new PointF(20.5f, 5),
            new PointF(24.5f, 5), new PointF(28.5f, 2.5f), new PointF(30, 2.5f), new PointF(30.75f, 3.25f),
            new PointF(29.5f, 4.5f), new PointF(26, 6), new PointF(25, 10.5f), new PointF(22.5f, 12.5f),
            new PointF(19.5f, 12.5f), new PointF(17, 10.5f), new PointF(17, 6.5f), new PointF(18.5f, 4) });
        g.Restore(pose);
    }

    internal static void ThinkingFormulas(Graphics g, long elapsed)
    {
        const int period = 690;
        var clip = g.Save();
        g.SetClip(new Rectangle(0, 0, 34, 28), CombineMode.Intersect);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit;
        for (int row = 0; row < 3; row++)
        {
            long phase = elapsed + 310 * row;
            int index = (int)(phase / period + row * 2) % Formulas.Length;
            int drift = (int)(phase % period / 170);
            g.DrawString(Formulas[index], FormulaFont, FormulaInk, 1 + 2 * row - drift, 1 + 8 * row);
        }
        g.Restore(clip);
    }

    static void BinaryDigit(Graphics g, float x, float y, float unit, byte[] rows, Brush ink)
    {
        for (int row = 0; row < rows.Length; row++)
            for (int col = 0; col < 3; col++)
                if ((rows[row] & (4 >> col)) != 0) g.FillRectangle(ink, x + col * unit, y + row * unit, unit, unit);
    }

    internal static void BehindCloud(Graphics g, CloudTool tool, long elapsed)
    {
        if (elapsed < 0) return;
        g.SmoothingMode = SmoothingMode.None;
        switch (tool)
        {
            case CloudTool.Search: Lens(g, MagnifierX((int)(elapsed / 115)), LensBase); break;
            case CloudTool.Terminal: CommandWindows(g, elapsed, true); break;
            case CloudTool.Compact: DocumentStack(g, StackHeight(elapsed)); break;
            case CloudTool.Edit: CodeScreen(g, elapsed); break;
            case CloudTool.Preview: Gallery(g, elapsed); break;
            case CloudTool.Draw: DrawingBoard(g, elapsed); break;
            case CloudTool.Delegate:
                if (elapsed < HandoffReveal)
                {
                    double progress = elapsed / (double)HandoffReveal;
                    SmallBall(g, 18 - (int)Math.Round(10 * progress), 38 + (int)Math.Round(5 * progress));
                }
                break;
        }
    }

    internal static int CompactLift(long elapsed)
    {
        int height = StackHeight(elapsed);
        int jump = elapsed < 1500 ? (int)Math.Round(5 * Math.Sin(Math.PI * (elapsed % 500) / 500.0)) : 0;
        return height - 1 + jump;
    }

    static int StackHeight(long elapsed) { return 12 - 3 * Math.Min(3, (int)(elapsed / 500)); }

    static void DocumentStack(Graphics g, int height)
    {
        g.SmoothingMode = SmoothingMode.None;
        int top = 54 - height;
        g.FillRectangle(PaperEdge, 5, top, 36, height);
        g.FillRectangle(Paper, 6, top + 1, 34, height - 2);
        for (int y = top + 2; y < 53; y += 3)
        {
            g.FillRectangle(Teal, 8, y, 13, 1);
            g.FillRectangle(Honey, 23, y, 12, 1);
        }
    }

    internal static void InFrontOfCloud(Graphics g, CloudTool tool, long elapsed, bool sleeping, int lift, long clock)
    {
        g.SmoothingMode = SmoothingMode.None;
        if (sleeping)
        {
            SleepHat(g, lift);
            SleepMarks(g, clock);
        }
        if (elapsed < 0) return;

        int frame = (int)(elapsed / 115);
        switch (tool)
        {
            case CloudTool.Search: Magnifier(g, frame); break;
            case CloudTool.Terminal: CommandWindows(g, elapsed, false); break;
            case CloudTool.Browser: Laptop(g, elapsed); break;
            case CloudTool.Draw: PaintingTools(g, elapsed, lift); break;
            case CloudTool.Delegate: Handoff(g, elapsed); break;
            case CloudTool.Reconnect: Wifi(g, elapsed); break;
        }
    }

    internal static void PetFish(Graphics g, long elapsed)
    {
        g.SmoothingMode = SmoothingMode.None;
        int bob = (int)Math.Round(Math.Sin(elapsed * .005));
        int tail = (int)Math.Round(2 * Math.Sin(elapsed * .020));
        var saved = g.Save();
        g.TranslateTransform(23, 41 + bob);
        g.FillPolygon(Coral, new[] { new Point(13, 4), new Point(20, tail), new Point(19, 4),
            new Point(20, 8 - tail), new Point(13, 6) });
        g.FillPolygon(Apricot, new[] { new Point(15, 4), new Point(18, 2 + tail),
            new Point(18, 6 - tail), new Point(15, 5) });
        g.FillPolygon(Coral, new[] { new Point(0, 4), new Point(3, 1), new Point(8, 0),
            new Point(12, 1), new Point(16, 4), new Point(14, 7), new Point(10, 9),
            new Point(5, 9), new Point(1, 7) });
        g.FillPolygon(Apricot, new[] { new PointF(1.5f, 4.5f), new PointF(4, 2), new PointF(8, 1),
            new PointF(12, 2.5f), new PointF(14.5f, 4.5f), new PointF(12, 7), new PointF(9.5f, 8),
            new PointF(5, 8), new PointF(2.5f, 6.5f) });
        g.FillRectangle(Slate, 4, 3.5f, 1.5f, 1.5f);
        g.FillRectangle(Rose, 9, 2.5f, 1, 4);
        g.FillRectangle(Paper, 7.5f, 2, 1.5f, 1);
        g.Restore(saved);

        long motion = elapsed % 2300;
        if (motion >= 1180) return;
        int stroke = (int)Math.Round(5 * Math.Sin(Math.PI * (motion % 590) / 590.0));
        int touch = 37 + (int)Math.Round(2 * Math.Sin(Math.PI * (motion % 590) / 590.0)) + bob;
        g.FillRectangle(CloudHand, 25 + stroke, touch, 4, 3);
        g.FillRectangle(CloudHand, 26 + stroke, touch + 2, 2, 2);
    }

    static int MagnifierX(int frame) { return 7 + (int)Math.Round(4 * Math.Sin(frame * .49)); }

    const int MagnifierY = 11;

    static void Lens(Graphics g, int x, Brush color)
    {
        int y = MagnifierY;
        g.FillPolygon(color, new[] { new Point(x + 4, y + 1), new Point(x + 11, y + 1),
            new Point(x + 14, y + 4), new Point(x + 14, y + 11), new Point(x + 11, y + 14),
            new Point(x + 4, y + 14), new Point(x + 1, y + 11), new Point(x + 1, y + 4) });
    }

    static void Magnifier(Graphics g, int frame)
    {
        int x = MagnifierX(frame), y = MagnifierY;
        Lens(g, x, LensTint);
        g.FillRectangle(PaperEdge, x + 3, y, 9, 2);
        g.FillRectangle(PaperEdge, x, y + 3, 2, 9);
        g.FillRectangle(PaperEdge, x + 13, y + 3, 2, 9);
        g.FillRectangle(PaperEdge, x + 3, y + 13, 9, 2);
        g.FillRectangle(Honey, x + 1, y + 1, 3, 3);
        g.FillRectangle(Honey, x + 11, y + 1, 3, 3);
        g.FillRectangle(Honey, x + 1, y + 11, 3, 3);
        g.FillRectangle(Honey, x + 11, y + 11, 3, 3);
        g.FillRectangle(Brushes.White, x + 4, y + 4, 1, 4);
        g.FillRectangle(Brushes.White, x + 5, y + 3, 3, 1);
        for (int i = 0; i < 6; i++) g.FillRectangle(PaperEdge, x + 13 + i, y + 13 + i, 3, 2);
        QuestionMark(g, 32, 5 - frame % 3, Teal);
        if (frame % 8 < 5) QuestionMark(g, 40, 10 - (frame + 1) % 3, Sweat);
    }

    static void QuestionMark(Graphics g, int x, int y, Brush ink)
    {
        g.FillRectangle(ink, x + 1, y, 3, 1);
        g.FillRectangle(ink, x, y + 1, 1, 1);
        g.FillRectangle(ink, x + 4, y + 1, 1, 2);
        g.FillRectangle(ink, x + 2, y + 3, 2, 1);
        g.FillRectangle(ink, x + 2, y + 4, 1, 1);
        g.FillRectangle(ink, x + 2, y + 6, 1, 1);
    }

    static void Wifi(Graphics g, long elapsed)
    {
        int wave = (int)(elapsed / 170 % 4);
        WifiArc(g, 36, 12, 3, 2, wave >= 1 ? Teal : Mist);
        WifiArc(g, 36, 9, 6, 3, wave >= 2 ? Teal : Mist);
        WifiArc(g, 36, 6, 9, 4, wave >= 3 ? Teal : Mist);
        g.FillRectangle(wave == 0 ? Honey : Sweat, 35, 15, 2, 2);
        int fall = (int)(elapsed / 95 % 8);
        if (fall < 6) SweatDrop(g, 6 - fall / 3, 23 + fall * 2);
        int echo = (fall + 4) % 8;
        if (echo < 5) SweatDrop(g, 2, 27 + echo * 2);
    }

    static void WifiArc(Graphics g, int x, int y, int radius, int rise, Brush ink)
    {
        g.FillRectangle(ink, x - radius / 2, y, 2 * (radius / 2) + 1, 1);
        for (int i = 1; i <= rise; i++)
        {
            int step = Math.Min(radius, radius / 2 + i);
            g.FillRectangle(ink, x - step, y + i, 1, 1);
            g.FillRectangle(ink, x + step, y + i, 1, 1);
        }
    }

    static void SweatDrop(Graphics g, int x, int y)
    {
        g.FillRectangle(Sweat, x, y, 1, 2);
        g.FillRectangle(Sweat, x - 1, y + 2, 3, 2);
        g.FillRectangle(Sweat, x, y + 4, 1, 1);
        g.FillRectangle(Mist, x, y + 2, 1, 1);
    }

    static Rectangle CommandPanel(int index, long elapsed)
    {
        var panel = CommandPanels[index];
        panel.Offset(0, (int)Math.Round(Math.Sin(elapsed * .011 + index)));
        return panel;
    }

    static int CommandClick(long elapsed) { return (int)(elapsed / 145 % CommandPanels.Length); }

    internal static Point CommandGaze(long elapsed)
    {
        var window = CommandPanel(CommandClick(elapsed), elapsed);
        return new Point(window.Left < 17 ? -3 : 3, Math.Sign(window.Top - 20) * 2);
    }

    static void CommandWindows(Graphics g, long elapsed, bool behind)
    {
        int active = CommandClick(elapsed);
        bool pressing = elapsed % 145 >= 65;
        for (int index = 0; index < CommandPanels.Length; index++)
        {
            var panel = CommandPanel(index, elapsed);
            if (behind)
            {
                g.FillRectangle(WindowBase, panel);
                continue;
            }

            bool clicked = index == active && pressing;
            g.FillRectangle(WindowTint, panel);
            g.FillRectangle(clicked ? Teal : WindowChrome, panel.X, panel.Y, panel.Width, 2.5f);
            g.FillRectangle(WindowChrome, panel.X, panel.Bottom - .5f, panel.Width, .5f);
            g.FillRectangle(WindowChrome, panel.X, panel.Y + 2, .5f, panel.Height - 2);
            g.FillRectangle(WindowChrome, panel.Right - .5f, panel.Y + 2, .5f, panel.Height - 2);
            g.FillRectangle(Paper, panel.X + 2, panel.Y + .75f, 1, 1);
            g.FillRectangle(clicked ? Honey : Paper, panel.X + 4, panel.Y + .75f, 1, 1);
            g.FillRectangle(WindowLine, panel.X + 2, panel.Y + 4.5f, panel.Width - 5, 1);
            g.FillRectangle(WindowLine, panel.X + 2, panel.Y + 7, panel.Width - 8, .75f);
        }
        if (behind) return;

        var target = CommandPanel(active, elapsed);
        int x = target.Left < 17 ? target.Right - 3 : target.Left + 1;
        int y = target.Top + (pressing ? 2 : 5);
        g.FillRectangle(CloudHand, x, y, 3, 3);
        if (pressing) g.FillRectangle(Honey, x - 1, y - 1, 2, 1);
        var next = CommandPanel((active + 3) % CommandPanels.Length, elapsed);
        g.FillRectangle(CloudHand, next.Left < 17 ? next.Right - 2 : next.Left, next.Top + 7, 2.5f, 2);
    }

    static void CodeScreen(Graphics g, long elapsed)
    {
        g.SmoothingMode = SmoothingMode.None;
        g.FillRectangle(Teal, 14, 2, 31, 22);
        g.FillRectangle(Slate, 15, 3, 29, 20);
        g.FillRectangle(Mist, 17, 4, 3, 1);
        g.FillRectangle(Coral, 21, 4, 2, 1);
        var region = g.Save();
        g.SetClip(new Rectangle(17, 6, 25, 16), CombineMode.Intersect);
        int scroll = (int)(elapsed / 37);
        for (int row = 0; row < 7; row++)
        {
            int y = 6 + row * 3 - scroll % 3;
            int line = row + scroll / 3;
            int x = 17 + line % 3;
            g.FillRectangle(line % 3 == 0 ? Honey : Mint, x, y, 4 + (line * 7) % 9, 1);
            g.FillRectangle(Mist, x + 15, y, 3 + (line * 3) % 5, 1);
        }
        g.Restore(region);
    }

    internal static int GalleryLift(long elapsed) { return 3 + Math.Abs((int)(elapsed / 55 % 6) - 3); }

    static void Gallery(Graphics g, long elapsed)
    {
        var wall = g.Save();
        g.SetClip(new Rectangle(0, 3, 46, 27), CombineMode.Intersect);
        g.FillRectangle(GalleryWall, 0, 3, 46, 26);
        g.FillRectangle(Paper, 0, 3, 46, 1);
        int scroll = (int)(elapsed / 47);
        for (int row = 0; row < 2; row++)
        {
            int step = row == 0 ? 11 : 12;
            int offset = scroll + 5 * row;
            for (int cell = -1; cell < 6; cell++)
            {
                int index = (offset / step + cell + row * 2) & 3;
                int x = cell * step - offset % step;
                int y = 5 + row * 11 + (index & 1);
                int width = step - 2 - (index & 1);
                g.FillRectangle(index == 2 ? Slate : PaperEdge, x, y, width, 9);
                g.FillRectangle(Paper, x + 1, y + 1, width - 2, 7);
                g.FillRectangle(index == 0 ? Mist : index == 1 ? Rose : index == 2 ? Mint : Honey,
                    x + 2, y + 2, width - 4, 5);
                g.FillRectangle(index == 3 ? Coral : Honey, x + width - 4, y + 2, 1.5f, 1.5f);
                g.FillPolygon(index == 1 ? Coral : Teal, new[] { new PointF(x + 2, y + 7),
                    new PointF(x + 3.5f, y + 4), new PointF(x + width - 2, y + 7) });
            }
        }
        g.Restore(wall);
    }

    static void Picture(Graphics g, int x, int y, int width, int page)
    {
        g.FillRectangle(PaperEdge, x, y, width, 17);
        g.FillRectangle(Paper, x + 1, y + 1, width - 2, 15);
        var aperture = g.Save();
        g.SetClip(new Rectangle(x + 2, y + 2, width - 4, 13), CombineMode.Intersect);
        g.FillRectangle(page == 1 ? Rose : Mist, x + 2, y + 2, width - 4, 13);
        int sun = x + (page == 2 ? 5 : 14);
        g.FillRectangle(page == 1 ? Paper : Honey, sun + .5f, y + 3.5f, 3, 4);
        g.FillRectangle(page == 1 ? Paper : Honey, sun, y + 4, 4, 3);
        g.FillPolygon(page == 1 ? Coral : Teal, new[] { new PointF(x + 2, y + 14), new PointF(x + 7, y + 7.5f),
            new PointF(x + 12, y + 12), new PointF(x + 16, y + (page == 2 ? 7.5f : 10.5f)), new PointF(x + 19, y + 14) });
        g.FillPolygon(page == 1 ? Honey : Mint, new[] { new PointF(x + 2, y + 12.5f), new PointF(x + 9, y + 10.5f),
            new PointF(x + 17, y + 13.5f), new PointF(x + 19, y + 12.5f), new PointF(x + 19, y + 15), new PointF(x + 2, y + 15) });
        g.FillRectangle(Paper, x + 4, y + 13.5f, 3, .5f);
        g.Restore(aperture);
    }

    static void Laptop(Graphics g, long elapsed)
    {
        int frame = (int)(elapsed / 115);
        g.FillPolygon(Slate, new[] { new Point(12, 43), new Point(28, 40), new Point(45, 47),
            new Point(45, 49), new Point(27, 52), new Point(12, 46) });
        g.FillPolygon(AluminumLight, new[] { new Point(13, 43), new Point(29, 41), new Point(41, 47), new Point(27, 50) });
        g.FillRectangle(Slate, 18, 44, 3, 1);
        g.FillRectangle(Slate, 22, 46, 3, 1);
        g.FillRectangle(CloudHand, 16, frame % 2 == 0 ? 42 : 40, 3.5f, 2.5f);
        g.FillRectangle(CloudHand, 22, frame % 2 == 0 ? 43 : 45, 3.5f, 2.5f);
        g.FillPolygon(Slate, new[] { new Point(27, 34), new Point(45, 30), new Point(43, 47), new Point(25, 51) });
        g.FillPolygon(Aluminum, new[] { new PointF(28.5f, 35), new PointF(43.5f, 31.5f), new PointF(41.5f, 46), new PointF(27, 49.5f) });
        g.FillPolygon(AluminumLight, new[] { new PointF(28.5f, 35), new PointF(43.5f, 31.5f),
            new PointF(43.5f, 32.5f), new PointF(28.5f, 36) });
        g.FillPolygon(AluminumLight, new[] { new PointF(33.5f, 39.5f), new PointF(34.5f, 38.5f),
            new PointF(36.5f, 38.5f), new PointF(37.5f, 39), new PointF(36.75f, 40),
            new PointF(37.5f, 40.5f), new PointF(36.5f, 42), new PointF(34.5f, 42), new PointF(33.5f, 41) });
        g.FillRectangle(AluminumLight, 35.5f, 37, 1.5f, 1);
    }

    static void DrawingBoard(Graphics g, long elapsed)
    {
        const int cycle = 3000;
        int page = (int)(elapsed / cycle % 3);
        long phase = elapsed % cycle;
        int reveal = Math.Min(19, (int)(phase / 81));
        g.FillRectangle(PaperEdge, 29, 16, 2, 10);
        g.FillRectangle(PaperEdge, 41, 16, 2, 10);
        g.FillRectangle(PaperEdge, 23, 2, 22, 18);
        g.FillRectangle(Paper, 24, 3, 20, 15);
        if (reveal > 0)
        {
            var state = g.Save();
            g.SetClip(new Rectangle(24, 3, reveal, 15), CombineMode.Intersect);
            Picture(g, 22, 1, 23, page);
            g.Restore(state);
        }
        if (reveal > 0 && reveal < 19) g.FillRectangle(Brushes.White, 24 + reveal, 4, 1, 13);
        g.FillRectangle(Honey, 22.5f, 18.5f, 23, 1.5f);
        g.FillRectangle(PaperEdge, 22.5f, 20, 23, .5f);
        if (phase >= 1540 && phase < 1800)
        {
            g.FillRectangle(Honey, 41, 2, 5, 1);
            g.FillRectangle(Honey, 43, 0, 1, 5);
            g.FillRectangle(Paper, 43, 2, 1, 1);
        }
    }

    static void PaintingTools(Graphics g, long elapsed, int lift)
    {
        var state = g.Save();
        int bob = (int)Math.Round(Math.Sin(elapsed * .006));
        g.TranslateTransform(0, -lift + bob);
        g.FillPolygon(PaperEdge, new[] { new PointF(1, 41), new PointF(2, 38),
            new PointF(6, 36.5f), new PointF(11, 37), new PointF(15, 40), new PointF(14, 44),
            new PointF(10.5f, 47), new PointF(5, 47), new PointF(2, 45) });
        g.FillPolygon(Paper, new[] { new PointF(2, 41), new PointF(3.5f, 38.5f),
            new PointF(6.5f, 37.5f), new PointF(11, 38), new PointF(14, 40), new PointF(13, 44),
            new PointF(10, 46), new PointF(5, 46), new PointF(3, 44) });
        g.FillRectangle(Teal, 4, 39.5f, 2.5f, 2);
        g.FillRectangle(Coral, 7.5f, 38.5f, 2.5f, 2);
        g.FillRectangle(Honey, 4.5f, 43, 3, 2);
        g.FillRectangle(CloudHand, 10.5f, 42, 2.5f, 2.5f);
        g.FillRectangle(CloudHand, 13.5f, 39, 3.5f, 3);
        g.Restore(state);

        state = g.Save();
        g.TranslateTransform(37.5f, 41 - lift);
        g.RotateTransform(20 * (float)Math.Sin(elapsed * .007));
        g.FillRectangle(PaperEdge, -.75f, -9, 1.5f, 12);
        g.FillRectangle(Honey, -.25f, -5, .5f, 6);
        g.FillRectangle(Mist, -1, -9, 2, 2.5f);
        g.FillPolygon(Teal, new[] { new PointF(-1.5f, -9), new PointF(-1, -12),
            new PointF(.5f, -14), new PointF(1.5f, -11), new PointF(1, -9) });
        g.Restore(state);
        g.FillRectangle(CloudHand, 36, 39 - lift, 3, 3);
    }

    static void SleepHat(Graphics g, int lift)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(39, -Math.Min(5, lift));
        g.ScaleTransform(-1, 1);
        g.FillPolygon(Coral, new[] { new PointF(10.5f, 14.5f), new PointF(12, 10.5f), new PointF(15, 6),
            new PointF(19, 3.5f), new PointF(24, 3), new PointF(29, 5), new PointF(33.5f, 8),
            new PointF(35.5f, 12), new PointF(33, 13.5f), new PointF(30.5f, 10.5f), new PointF(27.5f, 10),
            new PointF(25.5f, 17), new PointF(21, 17.5f) });
        g.FillPolygon(Apricot, new[] { new PointF(12, 14), new PointF(13, 10.5f), new PointF(15.5f, 7),
            new PointF(19.5f, 4.5f), new PointF(24, 4), new PointF(28.5f, 6), new PointF(32.5f, 8.5f),
            new PointF(34, 11.5f), new PointF(31, 10), new PointF(27, 9), new PointF(24.5f, 16) });
        g.FillRectangle(Rose, 18.5f, 5.5f, 5, 1);
        g.FillPolygon(Coral, new[] { new PointF(11, 12.5f), new PointF(15.5f, 12), new PointF(24.5f, 14),
            new PointF(27, 15.5f), new PointF(26, 18), new PointF(22.5f, 18.5f),
            new PointF(12.5f, 16.5f), new PointF(10, 15) });
        g.FillPolygon(Paper, new[] { new PointF(11.5f, 13), new PointF(15.5f, 12.75f), new PointF(24.25f, 14.75f),
            new PointF(26.25f, 15.75f), new PointF(25.5f, 17.25f), new PointF(22.5f, 17.75f),
            new PointF(13, 15.75f), new PointF(10.75f, 14.75f) });
        g.FillRectangle(Coral, 33.5f, 10.5f, 3.5f, 6);
        g.FillRectangle(Coral, 32.5f, 11.5f, 5.5f, 4);
        g.FillRectangle(Paper, 34, 11.25f, 2.5f, 4.5f);
        g.FillRectangle(Paper, 33.25f, 12, 4, 3);
        g.Restore(state);
    }

    static void SleepMarks(Graphics g, long clock)
    {
        int frame = (int)(clock / 180 % 9);
        Z(g, 36 + frame / 4, 22 - frame);
        if (frame >= 3) Z(g, 41, 15 - frame);
    }

    static void Z(Graphics g, int x, int y)
    {
        g.FillRectangle(Coral, x, y, 5, 1);
        g.FillRectangle(Coral, x + 3, y + 1, 1, 1);
        g.FillRectangle(Coral, x + 2, y + 2, 1, 1);
        g.FillRectangle(Coral, x + 1, y + 3, 1, 1);
        g.FillRectangle(Coral, x, y + 4, 5, 1);
    }

    static void SmallBall(Graphics g, int x, int y)
    {
        g.FillPolygon(BallColor, new[] { new PointF(x - 2, y - 6), new PointF(x + 2, y - 6),
            new PointF(x + 5, y - 4), new PointF(x + 6, y - 2), new PointF(x + 6, y + 2), new PointF(x + 4, y + 5),
            new PointF(x + 2, y + 6), new PointF(x - 2, y + 6), new PointF(x - 5, y + 4), new PointF(x - 6, y + 2),
            new PointF(x - 6, y - 2), new PointF(x - 4, y - 5) });
        g.FillRectangle(Brushes.White, x - 3, y - 1, 2, 3);
        g.FillRectangle(Brushes.White, x + 1, y - 1, 2, 3);
    }

    static void Handoff(Graphics g, long elapsed)
    {
        if (elapsed < HandoffReveal || elapsed >= HandoffDuration) return;
        const int passStart = 490, passEnd = 1090, leaveStart = 1240;
        double leave = Math.Max(0, (elapsed - leaveStart) / (double)(HandoffDuration - leaveStart));
        int x = 8 - (int)Math.Round(19 * leave);
        int y = 43 + (int)Math.Round(4 * leave) - (int)Math.Round(Math.Abs(Math.Sin(3 * Math.PI * leave)) * 5);
        SmallBall(g, x, y);
        if (elapsed < passStart) return;
        double pass = Math.Min(1, (elapsed - passStart) / (double)(passEnd - passStart));
        double raise = Math.Max(0, Math.Min(1, (elapsed - passEnd) / (double)(leaveStart - passEnd)));
        int fileX = x + 3 + (int)Math.Round(15 * (1 - pass) - 7 * raise);
        int fileY = y - 1 - (int)Math.Round(13 * (1 - pass) + 5 * Math.Sin(Math.PI * pass) + 15 * raise);
        g.FillRectangle(PaperEdge, fileX, fileY, 8, 9);
        g.FillRectangle(Paper, fileX + 1, fileY + 1, 6, 7);
        g.FillRectangle(Honey, fileX + 5, fileY + 1, 2, 2);
        g.FillRectangle(Teal, fileX + 2, fileY + 4, 4, 1);
        g.FillRectangle(PaperEdge, fileX + 2, fileY + 6, 3, 1);
        if (raise > .65)
        {
            g.FillRectangle(BallColor, fileX - 1, fileY + 6.5f, 2, 3.5f);
            g.FillRectangle(BallColor, fileX + 7, fileY + 6.5f, 2, 3.5f);
        }
    }
}
