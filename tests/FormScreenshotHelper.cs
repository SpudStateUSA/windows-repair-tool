using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows.Forms;
using Xunit;

namespace WindowsRepairTool.Layout.Tests;

internal static class FormScreenshotHelper
{
    static readonly IntPtr PerMonitorDpiV2 = (IntPtr)(-4);
    [DllImport("user32.dll")]
    static extern IntPtr SetThreadDpiAwarenessContext(IntPtr dpiContext);

    public static IDisposable EnterPerMonitorDpiV2()
    {
        IntPtr previous = SetThreadDpiAwarenessContext(PerMonitorDpiV2);
        return new DpiScope(previous);
    }

    sealed class DpiScope : IDisposable
    {
        readonly IntPtr _previous;
        public DpiScope(IntPtr previous) => _previous = previous;
        public void Dispose() => SetThreadDpiAwarenessContext(_previous);
    }

    public static MainForm ShowFormAtDpi(int logicalW, int logicalH, int dpi) =>
        ShowFormAtDpi(logicalW, logicalH, dpi, minimumOuter: false);

    public static MainForm ShowFormAtMinimumOuter(int logicalOuterW, int logicalOuterH, int dpi) =>
        ShowFormAtDpi(logicalOuterW, logicalOuterH, dpi, minimumOuter: true);

    static MainForm ShowFormAtDpi(int logicalW, int logicalH, int dpi, bool minimumOuter)
    {
        using var _ = EnterPerMonitorDpiV2();
        var form = new MainForm
        {
            ShowInTaskbar = false,
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-24000, -24000)
        };
        form.Show();
        if (minimumOuter)
            form.ConfigureTestMinimumOuter(logicalW, logicalH, dpi);
        else
            form.ConfigureTestViewport(logicalW, logicalH, dpi);
        form.RunLayoutPassForTest();
        return form;
    }

    public static string SaveClientScreenshot(MainForm form, string directory, string fileName)
    {
        form.PrepareForClientScreenshotForTest();
        string path = Path.Combine(directory, fileName);
        using var bmp = ClientScreenshotCapture.CaptureClient(form);
        bmp.Save(path, ImageFormat.Png);
        return path;
    }

    public static string Sha256OfFile(string path)
    {
        using var sha = SHA256.Create();
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(sha.ComputeHash(stream)).ToLowerInvariant();
    }

    public static double ClientPixelVariance(Bitmap bmp)
    {
        long sum = 0, sumSq = 0;
        int n = bmp.Width * bmp.Height;
        if (n == 0) return 0;
        for (int y = 0; y < bmp.Height; y++)
        for (int x = 0; x < bmp.Width; x++)
        {
            var c = bmp.GetPixel(x, y);
            int lum = (c.R * 299 + c.G * 587 + c.B * 114) / 1000;
            sum += lum;
            sumSq += lum * lum;
        }
        double mean = sum / (double)n;
        return sumSq / (double)n - mean * mean;
    }

    public static Bitmap LoadBitmap(string path) => new(path);

    public static Rectangle ControlRectOnBitmap(MainForm form, Bitmap bmp, Control control)
    {
        var r = form.RectangleToClient(control.RectangleToScreen(control.ClientRectangle));
        r.Intersect(new Rectangle(0, 0, bmp.Width, bmp.Height));
        return r;
    }

    public static Rectangle OutcomeShellRectOnBitmap(MainForm form, Bitmap bmp) =>
        ControlRectOnBitmap(form, bmp, form.OutcomeShellForTest);

    public static Rectangle OutcomeReasonRectOnBitmap(MainForm form, Bitmap bmp) =>
        ControlRectOnBitmap(form, bmp, form.OutcomeReasonForTest);

    public static Rectangle ControlRectInFormClient(Form form, Control c)
    {
        var onScreen = c.RectangleToScreen(c.ClientRectangle);
        var loc = form.PointToClient(onScreen.Location);
        return new Rectangle(loc, onScreen.Size);
    }

    public static Rectangle OutcomeShellClientInForm(MainForm form) =>
        ControlRectInFormClient(form, form.OutcomeShellForTest);

    public static void AssertControlFullyInsideShell(MainForm form, Control control, string part)
    {
        var shell = OutcomeShellClientInForm(form);
        var r = ControlRectInFormClient(form, control);
        Assert.True(shell.Contains(r),
            $"{part} {r} should be fully inside outcome shell client {shell}");
    }

    public static bool RegionHasContrast(Bitmap bmp, Rectangle region, int minSpread = 8)
    {
        region = Rectangle.Intersect(region, new Rectangle(0, 0, bmp.Width, bmp.Height));
        if (region.Width < 4 || region.Height < 4) return false;

        int minLum = 255, maxLum = 0;
        for (int y = region.Top; y < region.Bottom; y++)
        for (int x = region.Left; x < region.Right; x++)
        {
            var c = bmp.GetPixel(x, y);
            int lum = (c.R * 299 + c.G * 587 + c.B * 114) / 1000;
            minLum = Math.Min(minLum, lum);
            maxLum = Math.Max(maxLum, lum);
        }

        return maxLum - minLum >= minSpread;
    }

    public static void AssertNoLargeBlackMargins(Bitmap bmp, string fileName, int maxOuterMarginPx = 6)
    {
        AssertContentReachesEdge(bmp, fileName, horizontal: true, maxOuterMarginPx);
        AssertContentReachesEdge(bmp, fileName, horizontal: false, maxOuterMarginPx);
    }

    static void AssertContentReachesEdge(Bitmap bmp, string fileName, bool horizontal, int insetFromEdge)
    {
        int step = Math.Max(1, Math.Min(bmp.Width, bmp.Height) / 80);
        int filled = 0, total = 0;
        if (horizontal)
        {
            int x = Math.Max(0, bmp.Width - insetFromEdge);
            for (int y = 0; y < bmp.Height; y += step)
            {
                total++;
                if (!IsNearBlack(bmp.GetPixel(x, y))) filled++;
            }
        }
        else
        {
            int y = Math.Max(0, bmp.Height - insetFromEdge);
            for (int x = 0; x < bmp.Width; x += step)
            {
                total++;
                if (!IsNearBlack(bmp.GetPixel(x, y))) filled++;
            }
        }

        Assert.True(total > 0, $"{fileName}: edge sample count");
        Assert.True(filled > total * 0.45,
            $"{fileName}: {(horizontal ? "right" : "bottom")} content should fill within {insetFromEdge}px of client edge (filled={filled}/{total})");
    }

    static bool IsNearBlack(Color c) => c.R <= 12 && c.G <= 12 && c.B <= 12;

    public static double WhiteFraction(Bitmap bmp, Rectangle region)
    {
        region = Rectangle.Intersect(region, new Rectangle(0, 0, bmp.Width, bmp.Height));
        if (region.Width < 2 || region.Height < 2) return 1;
        int white = 0, n = 0;
        for (int y = region.Top; y < region.Bottom; y++)
        for (int x = region.Left; x < region.Right; x++)
        {
            n++;
            var c = bmp.GetPixel(x, y);
            if (c.R >= 250 && c.G >= 250 && c.B >= 250) white++;
        }
        return n == 0 ? 1 : white / (double)n;
    }

    public static int LeftInkX(Bitmap bmp, Rectangle region, int lumThreshold = 160, int minHits = 2)
    {
        region = Rectangle.Intersect(region, new Rectangle(0, 0, bmp.Width, bmp.Height));
        for (int x = region.Left; x < region.Right; x++)
        {
            int hits = 0;
            for (int y = region.Top; y < region.Bottom; y++)
            {
                if (Luminance(bmp.GetPixel(x, y)) < lumThreshold) hits++;
            }
            if (hits >= minHits) return x;
        }
        return region.Right;
    }

    public static int CountGlyphGaps(Bitmap bmp, Rectangle region, int minGapPx, int lumThreshold = 175)
    {
        region = Rectangle.Intersect(region, new Rectangle(0, 0, bmp.Width, bmp.Height));
        if (region.Width < 8 || region.Height < 4) return 0;
        var ink = new bool[region.Width];
        for (int i = 0; i < region.Width; i++)
        {
            int x = region.Left + i;
            for (int y = region.Top; y < region.Bottom; y++)
            {
                if (Luminance(bmp.GetPixel(x, y)) < lumThreshold)
                {
                    ink[i] = true;
                    break;
                }
            }
        }
        int gaps = 0;
        int iRun = 0;
        while (iRun < ink.Length)
        {
            if (!ink[iRun]) { iRun++; continue; }
            int end = iRun;
            while (end < ink.Length && ink[end]) end++;
            int next = end;
            while (next < ink.Length && !ink[next]) next++;
            if (next < ink.Length && next - end >= minGapPx) gaps++;
            iRun = end;
        }
        return gaps;
    }

    public static int ScrollbarThumbPixels(Bitmap bmp, Rectangle shell)
    {
        shell = Rectangle.Intersect(shell, new Rectangle(0, 0, bmp.Width, bmp.Height));
        if (shell.Width < 24 || shell.Height < 20) return 0;
        int x0 = Math.Max(shell.Left, shell.Right - 18);
        int x1 = Math.Max(shell.Left, shell.Right - 4);
        int hits = 0;
        for (int x = x0; x < x1; x++)
        for (int y = shell.Top + 4; y < shell.Bottom - 4; y++)
        {
            int lum = Luminance(bmp.GetPixel(x, y));
            if (lum >= 100 && lum <= 180) hits++;
        }
        return hits;
    }

    public static int SectionGapPx(Rectangle above, Rectangle below) => below.Top - above.Bottom;

    public static IReadOnlyList<int> ButtonToButtonVerticalGaps(MainForm form, Bitmap bmp)
    {
        var rects = form.Commands
            .Select(c => ControlRectOnBitmap(form, bmp, c.RunButton))
            .ToList();
        var gaps = new List<int>(Math.Max(0, rects.Count - 1));
        for (int i = 1; i < rects.Count; i++)
            gaps.Add(rects[i].Top - rects[i - 1].Bottom);
        return gaps;
    }

    public static IReadOnlyList<int> DescriptionLeftInkPx(MainForm form, Bitmap bmp)
    {
        return form.Commands
            .Select(c =>
            {
                var r = ControlRectOnBitmap(form, bmp, c.DescriptionLabel);
                return LeftInkX(bmp, r);
            })
            .ToList();
    }

    public static IReadOnlyList<int> TextCenterMinusButtonCenterPx(MainForm form, Bitmap bmp)
    {
        var deltas = new List<int>(form.Commands.Count * 2);
        foreach (var c in form.Commands)
        {
            var btn = ControlRectOnBitmap(form, bmp, c.RunButton);
            int btnCenter = btn.Top + btn.Height / 2;
            var desc = ControlRectOnBitmap(form, bmp, c.DescriptionLabel);
            deltas.Add((desc.Top + desc.Height / 2) - btnCenter);
            var status = ControlRectOnBitmap(form, bmp, c.Status);
            deltas.Add((status.Top + status.Height / 2) - btnCenter);
        }
        return deltas;
    }

    public static int OutcomeBlankBelowLastInkPx(Bitmap bmp, Rectangle shell)
    {
        shell = Rectangle.Intersect(shell, new Rectangle(0, 0, bmp.Width, bmp.Height));
        if (shell.Width < 8 || shell.Height < 8) return shell.Height;
        int lastInkY = shell.Top;
        for (int y = shell.Top; y < shell.Bottom; y++)
        {
            for (int x = shell.Left; x < shell.Right; x++)
            {
                if (Luminance(bmp.GetPixel(x, y)) >= 200) continue;
                lastInkY = Math.Max(lastInkY, y);
                break;
            }
        }

        return Math.Max(0, shell.Bottom - lastInkY - 1);
    }

    /// <summary>Intro, first run button, and shared log — same horizontal chrome column (form padding).</summary>
    public static IReadOnlyList<int> ChromeLeftInkPx(MainForm form, Bitmap bmp)
    {
        var intro = ControlRectOnBitmap(form, bmp, form.IntroLabelForTest);
        var firstBtn = ControlRectOnBitmap(form, bmp, form.Commands[0].RunButton);
        var log = ControlRectOnBitmap(form, bmp, form.OutputHostForTest);
        return new[]
        {
            LeftInkX(bmp, intro),
            LeftInkX(bmp, firstBtn),
            LeftInkX(bmp, log),
        };
    }

    public static int OutcomeTitleInkX(Bitmap bmp, Rectangle headerOnBitmap) => LeftInkX(bmp, headerOnBitmap);

    static int Luminance(Color c) => (c.R * 299 + c.G * 587 + c.B * 114) / 1000;
}