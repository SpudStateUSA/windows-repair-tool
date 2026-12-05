using System.Drawing;
using System.Windows.Forms;

namespace WindowsRepairTool;

/// <summary>Intro copy drawn with <see cref="TextRenderer"/> so left ink aligns with chrome at form padding.</summary>
public sealed class IntroLabel : Label
{
    static TextFormatFlags PaintFlags => TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix
                                         | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl;

    public IntroLabel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                 | ControlStyles.OptimizedDoubleBuffer, true);
        UseCompatibleTextRendering = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor, PaintFlags);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        if (proposedSize.Width <= 0)
            return base.GetPreferredSize(proposedSize);
        var measured = TextRenderer.MeasureText(Text, Font, proposedSize, PaintFlags);
        return new Size(proposedSize.Width, measured.Height);
    }
}
