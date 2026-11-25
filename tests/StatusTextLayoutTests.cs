using System.Drawing;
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