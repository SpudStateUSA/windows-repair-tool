using System.Windows.Forms;

namespace WindowsRepairTool;

/// <summary>Scroll host for command rows; enables double-buffered band painting.</summary>
internal sealed class RowBandsScrollPanel : Panel
{
    public RowBandsScrollPanel()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
    }
}
