using System.Drawing;
using System.Windows.Forms;

namespace WindowsRepairTool;

/// <summary>Status column cell: left divider inset from row top/bottom.</summary>
internal sealed class StatusColumnPanel : Panel
{
    public int DividerInsetPx { get; set; } = 6;

    public StatusColumnPanel()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = UiPresentation.RowBandBase;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width < 2 || Height < 4) return;
        int top = Math.Min(Height - 2, DividerInsetPx);
        int bottom = Math.Max(top + 1, Height - DividerInsetPx);
        using var pen = new Pen(UiPresentation.RowDividerColor);
        e.Graphics.DrawLine(pen, 0, top, 0, bottom);
    }
}
