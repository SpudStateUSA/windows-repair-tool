using System.Drawing;

namespace WindowsRepairTool;

/// <summary>
/// Inputs for <see cref="LayoutPlan.Compute"/>. Heights are device pixels.
/// Row grid content height stays at a fixed pitch times row count (no stretching).
/// When space is short the log shrinks to <see cref="LogMinHeight"/> first, then the row grid scrolls.
/// When there is extra space the log absorbs all slack; the result shell hugs content
/// (bottom padding stays at 8 logical px via layout; no shell stretch padding).
/// </summary>
public readonly struct LayoutInputs
{
    public int Padding { get; init; }
    public int IntroHeight { get; init; }
    public int SectionGap { get; init; }
    public int RowGridContentHeight { get; init; }
    public int LogMinHeight { get; init; }
    public int LogMaxHeight { get; init; } // unused; log takes all slack above LogMinHeight
    public int ResultContentHeight { get; init; }
    public int BottomBarHeight { get; init; }
}

public readonly struct LayoutPlan
{
    public Rectangle Intro { get; init; }
    public Rectangle Rows { get; init; }
    public Rectangle Log { get; init; }
    public Rectangle Result { get; init; }
    public Rectangle BottomBar { get; init; }
    public int ResultExtraPadding { get; init; }
    public bool RowsScroll { get; init; }

    public static LayoutPlan Compute(Size client, LayoutInputs input)
    {
        int pad = Math.Max(0, input.Padding);
        int gap = Math.Max(0, input.SectionGap);
        int innerLeft = pad;
        int innerTop = pad;
        int innerW = Math.Max(0, client.Width - pad * 2);
        int innerH = Math.Max(0, client.Height - pad * 2);

        int introH = Math.Max(0, input.IntroHeight);
        int resultContent = Math.Max(0, input.ResultContentHeight);
        int bottomH = Math.Max(0, input.BottomBarHeight);
        int gapsTotal = gap * 4;
        int rowsFull = Math.Max(0, input.RowGridContentHeight);
        int logMin = Math.Max(0, input.LogMinHeight);
        int minStack = introH + bottomH + resultContent + rowsFull + logMin + gapsTotal;
        int slack = innerH - minStack;

        int rowsH;
        int logH;
        const int resultExtra = 0;

        if (slack >= 0)
        {
            rowsH = rowsFull;
            logH = logMin + slack;
        }
        else
        {
            logH = logMin;
            int rowsBudget = innerH - introH - bottomH - resultContent - logMin - gapsTotal;
            rowsH = Math.Min(rowsFull, Math.Max(0, rowsBudget));
        }

        int resultH = resultContent;

        int y = innerTop;
        var intro = new Rectangle(innerLeft, y, innerW, introH);
        y += introH + gap;
        var rows = new Rectangle(innerLeft, y, innerW, rowsH);
        y += rowsH + gap;
        var log = new Rectangle(innerLeft, y, innerW, logH);
        y += logH + gap;
        var result = new Rectangle(innerLeft, y, innerW, resultH);
        y += resultH + gap;
        var bottom = new Rectangle(innerLeft, y, innerW, bottomH);

        return new LayoutPlan
        {
            Intro = intro,
            Rows = rows,
            Log = log,
            Result = result,
            BottomBar = bottom,
            ResultExtraPadding = resultExtra,
            RowsScroll = rowsH < rowsFull
        };
    }

    /// <summary>Minimum client height before the row grid must scroll (log at <see cref="LayoutInputs.LogMinHeight"/>).</summary>
    public static int MinimumClientStackHeight(LayoutInputs input)
    {
        int gap = Math.Max(0, input.SectionGap);
        return Math.Max(0, input.Padding) * 2
               + Math.Max(0, input.IntroHeight)
               + Math.Max(0, input.BottomBarHeight)
               + Math.Max(0, input.ResultContentHeight)
               + Math.Max(0, input.LogMinHeight)
               + Math.Max(0, input.RowGridContentHeight)
               + gap * 4;
    }
}
