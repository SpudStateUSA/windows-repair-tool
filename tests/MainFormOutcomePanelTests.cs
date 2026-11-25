using System.Drawing;
using Xunit;

namespace WindowsRepairTool.Layout.Tests;

public class MainFormOutcomePanelTests
{
    [Theory]
    [InlineData(860, 640, 96)]
    [InlineData(980, 760, 96)]
    [InlineData(860, 640, 144)]
    [InlineData(980, 760, 144)]
    public void Cataloged_outcomes_fit_outcome_panel_client_width(int formW, int formH, int dpi)
    {
        if (!OperatingSystem.IsWindows()) return;

        float scale = dpi / 96f;
        using var form = new MainForm
        {
            Font = new Font("Segoe UI", 9.5f * scale),
            Size = new Size(formW, formH),
            MinimumSize = new Size(formW, formH),
            MaximumSize = new Size(formW, formH),
            StartPosition = FormStartPosition.Manual
        };
        form.CreateControl();
        form.PerformLayout();
        form.RelayoutOutcomePanelForTest();

        int panelW = form.OutcomePanelTextWidthPx;
        Assert.True(panelW > 0);
        Assert.True(panelW < form.ClientSize.Width,
            $"Panel text width {panelW} exceeds form client width {form.ClientSize.Width}");
        if (formW == 860 && dpi == 96)
            Assert.True(panelW < 920,
                $"Panel text width {panelW} would match old hardcoded 920px label width at minimum window size");

        var cmd = form.Commands[0];
        foreach (var exp in ErrorExplainer.AllCatalogedExplanations())
        {
            form.PreviewOutcomeForTest(cmd, exp, "0:12:34");
            form.PerformLayout();
            form.RelayoutOutcomePanelForTest();
            panelW = form.OutcomePanelTextWidthPx;

            AssertPanelTextFits(exp.Reason, form.Font, panelW);
            AssertPanelTextFits(exp.NextStep, form.Font, panelW);
            AssertPanelTextFits(exp.RawCode, new Font("Segoe UI", 7.5f * scale), panelW);
        }
    }

    [Fact]
    public void After_failures_panel_defaults_to_first_failure_not_last()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = new MainForm();
        form.CreateControl();

        var first = form.GetCommandByTitle("DISM ScanHealth");
        var second = form.GetCommandByTitle("SFC Scan");
        form.PreviewOutcomeForTest(first, ErrorExplainer.ExplainDismHealthOutput("The component store is repairable.", 0), "0:01:00");
        form.PreviewOutcomeForTest(second, ErrorExplainer.ExplainSfcOutput("Windows Resource Protection did not find any integrity violations."), "0:02:00");
        form.ShowPanelAfterRunForTest(second);

        Assert.Same(first, form.PanelCommandForTest);
        Assert.Contains("corruption was found", first.StoredOutcome.Reason, StringComparison.OrdinalIgnoreCase);
    }

    static void AssertPanelTextFits(string text, Font font, int widthPx)
    {
        if (string.IsNullOrEmpty(text)) return;
        Assert.True(StatusTextLayout.FitsWithinWidth(text, font, widthPx),
            $"Horizontal overflow at width {widthPx}: {text[..Math.Min(60, text.Length)]}");
        Assert.True(StatusTextLayout.TextFullyReadable(text, font, widthPx));
        using var label = new Label();
        StatusTextLayout.ApplyWrappedLabel(label, text, widthPx, font);
        Assert.False(label.AutoEllipsis);
        Assert.Equal(text, label.Text);
        Assert.True(label.Width <= widthPx + 1, $"Label width {label.Width} exceeds panel inner {widthPx}");
    }
}