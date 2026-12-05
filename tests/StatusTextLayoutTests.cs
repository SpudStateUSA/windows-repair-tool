using System.Drawing;
using System.Windows.Forms;
using Xunit;

namespace WindowsRepairTool.Layout.Tests;

public class StatusTextLayoutTests
{
    const float ReasonPt = 9.5f;
    const float CodePt = 7.5f;

    static Font ReasonFont(float dpiScale) => new("Segoe UI", ReasonPt * dpiScale, FontStyle.Regular, GraphicsUnit.Point);
    static Font CodeFont(float dpiScale) => new("Segoe UI", CodePt * dpiScale, FontStyle.Regular, GraphicsUnit.Point);

    static int ColumnWidthAtDpi(int dpi) => (int)Math.Round(ErrorExplainer.StatusColumnWidthPx * (dpi / 96f));

    [Theory]
    [InlineData(96)]
    [InlineData(144)]
    public void Cataloged_raw_codes_fit_wrapped_status_column(int dpi)
    {
        float scale = dpi / 96f;
        using var codeFont = CodeFont(scale);
        int colW = ColumnWidthAtDpi(dpi);

        foreach (var exp in ErrorExplainer.AllCatalogedExplanations())
            AssertLabelReadable(exp.RawCode, codeFont, colW);
    }

    [Theory]
    [InlineData(96)]
    [InlineData(144)]
    public void Short_status_words_fit_column(int dpi)
    {
        float scale = dpi / 96f;
        int inner = (int)Math.Round(UiPresentation.StatusColumnLogicalWidth * scale) - (int)Math.Round(8 * scale);
        using var regular = new Font("Segoe UI", 9f * scale, FontStyle.Regular, GraphicsUnit.Point);
        using var bold = new Font("Segoe UI", 9f * scale, FontStyle.Bold, GraphicsUnit.Point);
        AssertStatusFits("Not run", regular, inner, oneLine: true);
        AssertStatusFits("Running", bold, inner, oneLine: true);
        AssertStatusFits("Done", bold, inner, oneLine: true);
        AssertStatusFits("Failed", bold, inner, oneLine: true);
        AssertStatusFits("Restart needed", bold, inner, oneLine: false);
    }

    static void AssertStatusFits(string text, Font font, int inner, bool oneLine)
    {
        var flags = TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        var size = TextRenderer.MeasureText(text, font, new Size(inner, int.MaxValue), flags);
        Assert.True(size.Width <= inner + 1, $"{text} measured {size.Width}px in a {inner}px column");
        int lineCap = oneLine ? font.Height + 3 : font.Height * 2 + 6;
        Assert.True(size.Height <= lineCap, $"{text} measured {size.Height}px tall (max {lineCap})");
    }

    static void AssertLabelReadable(string text, Font font, int widthPx)
    {
        if (string.IsNullOrEmpty(text)) return;

        int required = StatusTextLayout.RequiredHeight(text, font, widthPx);
        Assert.True(required >= font.Height);
        using var label = new Label();
        StatusTextLayout.ApplyWrappedLabel(label, text, widthPx, font);
        Assert.False(label.AutoEllipsis);
        Assert.Equal(text, label.Text);
        Assert.True(label.Height >= required - 2, "Label height should cover wrapped text");
        var remeasure = StatusTextLayout.MeasureWrapped(text, font, widthPx);
        Assert.True(remeasure.Height <= label.Height);
    }

}
