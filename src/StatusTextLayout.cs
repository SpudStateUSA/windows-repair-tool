using System.Drawing;

namespace WindowsRepairTool;

public static class StatusTextLayout
{
    public static Size MeasureWrapped(string text, Font font, int widthPx)
    {
        if (string.IsNullOrEmpty(text)) return new Size(widthPx, 0);
        return TextRenderer.MeasureText(
            text, font, new Size(widthPx, int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
    }

    public static int RequiredHeight(string text, Font font, int widthPx)
    {
        if (string.IsNullOrEmpty(text)) return font.Height;
        var sz = MeasureWrapped(text, font, widthPx);
        return Math.Max(font.Height, sz.Height) + 6;
    }

    public static void ApplyWrappedLabel(Label label, string text, int widthPx, Font font)
    {
        label.AutoEllipsis = false;
        label.UseMnemonic = false;
        label.Font = font;
        label.Text = text ?? "";
        label.AutoSize = false;
        label.MaximumSize = new Size(widthPx, 0);
        label.Size = new Size(widthPx, RequiredHeight(label.Text, font, widthPx));
    }

    public static bool FitsWithinWidth(string text, Font font, int widthPx)
    {
        if (string.IsNullOrEmpty(text)) return true;
        var measured = MeasureWrapped(text, font, widthPx);
        return measured.Width <= widthPx + 2;
    }

    public static bool TextFullyReadable(string text, Font font, int widthPx, int maxHeightPx = int.MaxValue)
    {
        if (string.IsNullOrEmpty(text)) return true;
        var measured = MeasureWrapped(text, font, widthPx);
        if (measured.Height > maxHeightPx) return false;
        return !string.IsNullOrEmpty(text.Trim());
    }

    public static void ApplySingleLineLabel(Label label, string text, int widthPx, Font font, int lineHeightPx)
    {
        label.Font = font;
        label.Text = text ?? "";
        label.AutoEllipsis = false;
        label.AutoSize = false;
        label.MaximumSize = new Size(widthPx, lineHeightPx);
        label.Size = new Size(widthPx, lineHeightPx);
        label.UseMnemonic = false;
    }
}
