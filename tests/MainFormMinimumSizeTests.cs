using System.Drawing;
using Xunit;

namespace WindowsRepairTool.Layout.Tests;

public class MainFormMinimumSizeTests
{
    [Theory]
    [InlineData(860, 640, 96, true)]
    [InlineData(980, 760, 96, false)]
    public void Outcome_failure_shows_next_code_and_time_in_visible_shell(int w, int h, int dpi, bool minimumOuter)
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = minimumOuter
            ? FormScreenshotHelper.ShowFormAtMinimumOuter(w, h, dpi)
            : FormScreenshotHelper.ShowFormAtDpi(w, h, dpi);

        var restore = form.GetCommandByTitle("DISM RestoreHealth");
        var failExp = ErrorExplainer.ExplainExitCode(unchecked((int)0x800F081Fu));
        form.PreviewOutcomeForTest(restore, failExp, "1:05:00", unchecked((int)0x800F081Fu));
        form.RunLayoutPassForTest();
        form.PrepareForClientScreenshotForTest();

        AssertOutcomeFieldInsideShell(form, form.OutcomeReasonForTest, "reason");
        AssertOutcomeFieldInsideShell(form, form.OutcomeNextForTest, "next step");
        AssertOutcomeFieldInsideShell(form, form.OutcomeCodeForTest, "raw code");
        AssertOutcomeFieldInsideShell(form, form.OutcomeElapsedForTest, "elapsed");

        Assert.Contains("repair source", form.OutcomeNextForTest.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("0x800F081F", form.OutcomeCodeForTest.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("1:05:00", form.OutcomeElapsedForTest.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(860, 640, 96, true)]
    [InlineData(980, 760, 96, false)]
    public void Outcome_restart_shows_next_code_and_time_in_visible_shell(int w, int h, int dpi, bool minimumOuter)
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = minimumOuter
            ? FormScreenshotHelper.ShowFormAtMinimumOuter(w, h, dpi)
            : FormScreenshotHelper.ShowFormAtDpi(w, h, dpi);

        var cleanup = form.GetCommandByTitle("Component Cleanup");
        var restartExp = ErrorExplainer.ExplainExitCode(unchecked((int)0x800F0806u));
        form.PreviewOutcomeForTest(cleanup, restartExp, "0:22:10", unchecked((int)0x800F0806u));
        form.RunLayoutPassForTest();

        AssertOutcomeFieldInsideShell(form, form.OutcomeReasonForTest, "reason");
        AssertOutcomeFieldInsideShell(form, form.OutcomeNextForTest, "next step");
        AssertOutcomeFieldInsideShell(form, form.OutcomeCodeForTest, "raw code");
        AssertOutcomeFieldInsideShell(form, form.OutcomeElapsedForTest, "elapsed");
    }

    [Fact]
    public void Minimum_outer_860_shows_sfc_or_vertical_scrollbar()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = FormScreenshotHelper.ShowFormAtMinimumOuter(860, 640, 96);
        form.RunLayoutPassForTest();
        Assert.True(form.IsSfcRowVisibleInRowsViewportForTest(),
            "At minimum size the SFC row should be visible or a vertical scrollbar should indicate more commands");
    }

    static void AssertOutcomeFieldInsideShell(MainForm form, Label control, string part) =>
        FormScreenshotHelper.AssertControlFullyInsideShell(form, control, part);
}