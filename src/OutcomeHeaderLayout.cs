using System.Drawing;
using System.Windows.Forms;

namespace WindowsRepairTool;

public sealed class OutcomeHeaderPanel : Panel
{
    public OutcomeHeaderPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                 | ControlStyles.OptimizedDoubleBuffer, true);
    }
}

public static class OutcomeHeaderLayout
{
    public static int InkGapAfterSummaryPx(Graphics g, Font font, string summary, string titleRest, int summaryInkRightPx)
    {
        if (string.IsNullOrEmpty(summary) || string.IsNullOrEmpty(titleRest))
            return 0;
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        int dashIndex = titleRest.IndexOf('\u2014');
        if (dashIndex < 0)
            dashIndex = titleRest.IndexOf('-');
        if (dashIndex < 0)
            dashIndex = 0;
        string upToDash = titleRest[..dashIndex];
        int dashInkLeft = summaryInkRightPx
                          + TextRenderer.MeasureText(g, " " + upToDash, font, new Size(int.MaxValue, int.MaxValue), flags).Width;
        return Math.Max(0, dashInkLeft - summaryInkRightPx);
    }

    /// <summary>
    /// Blank columns between the right edge of the status-word ink and the left edge of the em-dash ink.
    /// </summary>
    public static int MeasureTitleInkGapOnBitmap(Bitmap bmp, Rectangle header)
    {
        if (header.Width < 8 || header.Height < 4) return 999;

        int scanLeft = Math.Min(header.Right, header.Left + Math.Max(40, header.Width / 6));
        int scanRight = Math.Min(header.Right, header.Left + Math.Min(240, (int)(header.Width * 0.65f)));
        if (scanRight <= scanLeft + 8) return 999;

        int bestGap = 0;
        int x = scanLeft;
        while (x < scanRight)
        {
            if (ColumnHasDarkInk(bmp, header, x))
            {
                x++;
                continue;
            }

            int runStart = x;
            while (x < scanRight && !ColumnHasDarkInk(bmp, header, x))
                x++;

            int runLen = x - runStart;
            if (runLen < 3 || runStart < header.Left + 70)
                continue;
            if (!HasInkInHorizontalRange(bmp, header, header.Left, runStart))
                continue;
            if (!HasInkInHorizontalRange(bmp, header, x, Math.Min(header.Right, x + 24)))
                continue;
            bestGap = Math.Max(bestGap, runLen);
        }

        return bestGap > 0 ? bestGap : 999;
    }

    static bool HasInkInHorizontalRange(Bitmap bmp, Rectangle header, int fromX, int toX)
    {
        for (int x = Math.Max(fromX, header.Left); x < Math.Min(toX, header.Right); x++)
        {
            if (ColumnHasDarkInk(bmp, header, x))
                return true;
        }

        return false;
    }

    static bool ColumnHasDarkInk(Bitmap bmp, Rectangle region, int x)
    {
        int h = region.Height;
        if (h <= 0) return false;
        int innerPad = Math.Max(0, h / 5);
        int y0 = region.Top + innerPad;
        int y1 = region.Bottom - innerPad;
        if (y1 <= y0)
        {
            y0 = region.Top;
            y1 = region.Bottom;
        }

        int hits = 0;
        int samples = 0;
        for (int y = y0; y < y1; y++)
        {
            if (x < 0 || x >= bmp.Width || y < 0 || y >= bmp.Height) continue;
            samples++;
            if (Luminance(bmp.GetPixel(x, y)) < 205) hits++;
        }

        if (samples == 0) return false;
        return hits >= Math.Max(1, samples / 4);
    }

    static int Luminance(Color c) => (c.R * 299 + c.G * 587 + c.B * 114) / 1000;
}