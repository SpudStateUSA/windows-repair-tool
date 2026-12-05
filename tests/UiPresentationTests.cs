using System.Drawing;
using Xunit;

namespace WindowsRepairTool.Tests;

public class UiPresentationTests
{
    [Theory]
    [InlineData(3010, true)]
    [InlineData(1641, true)]
    [InlineData(unchecked((int)0x800F0806u), true)]
    [InlineData(0, false)]
    [InlineData(87, false)]
    public void Restart_needed_detection(int exitCode, bool expected)
    {
        var exp = ErrorExplainer.ExplainExitCode(exitCode);
        Assert.Equal(expected, UiPresentation.IsRestartNeeded(exp, exitCode));
    }

    [Fact]
    public void Restart_needed_presentation_uses_amber_summary()
    {
        var exp = ErrorExplainer.ExplainExitCode(unchecked((int)0x800F0806u));
        var (summary, _) = UiPresentation.StatusPresentation(exp, unchecked((int)0x800F0806u), cancelled: false);
        Assert.Equal("Restart needed", summary);
    }

    [Fact]
    public void Repairable_scan_uses_amber_warning_not_failed()
    {
        var exp = ErrorExplainer.ExplainDismHealthOutput("The component store is repairable.", 0);
        var (summary, color) = UiPresentation.StatusPresentation(exp, 0, cancelled: false);
        Assert.Equal("Repairable", summary);
        Assert.Equal(UiPresentation.RestartForeColor.ToArgb(), color.ToArgb());
        Assert.Equal("Repairable", UiPresentation.OutcomeTitleText(exp, 0, cancelled: false));
    }

    [Fact]
    public void Failure_column_is_failed_and_title_keeps_couldnt_repair()
    {
        var exp = ErrorExplainer.ExplainExitCode(unchecked((int)0x800F081Fu));
        var (summary, _) = UiPresentation.StatusPresentation(exp, unchecked((int)0x800F081Fu), cancelled: false);
        Assert.Equal("Failed", summary);
        Assert.Equal("Couldn't repair", UiPresentation.OutcomeTitleText(exp, unchecked((int)0x800F081Fu), cancelled: false));
        var done = ErrorExplainer.ExplainExitCode(0);
        Assert.Equal("Done", UiPresentation.StatusPresentation(done, 0, cancelled: false).Summary);
        Assert.Equal("Done", UiPresentation.OutcomeTitleText(done, 0, cancelled: false));
    }

    [Fact]
    public void Outcome_severity_orders_failure_above_restart_above_success()
    {
        var success = ErrorExplainer.ExplainSfcOutput("Windows Resource Protection did not find any integrity violations.");
        var restart = ErrorExplainer.ExplainExitCode(unchecked((int)0x800F0806u));
        var failure = ErrorExplainer.ExplainExitCode(unchecked((int)0x800F081Fu));
        Assert.True(UiPresentation.OutcomeSeverity(failure, unchecked((int)0x800F081Fu), false) >
                    UiPresentation.OutcomeSeverity(restart, unchecked((int)0x800F0806u), false));
        Assert.True(UiPresentation.OutcomeSeverity(restart, unchecked((int)0x800F0806u), false) >
                    UiPresentation.OutcomeSeverity(success, 0, false));
    }

    [Fact]
    public void Status_column_shows_hex_only_for_hresult()
    {
        var exp = ErrorExplainer.ExplainExitCode(unchecked((int)0x800F0806u));
        Assert.Equal("0x800F0806", UiPresentation.StatusColumnHexCode(unchecked((int)0x800F0806u), exp));
    }

    [Fact]
    public void Command_button_border_contrast_at_least_3_to_1_on_white()
    {
        double ratio = UiPresentation.ContrastRatio(UiPresentation.CommandButtonBorderColor, Color.White);
        Assert.True(ratio >= 3.0, $"Command border contrast {ratio:F2} should be >= 3:1");
    }
}
