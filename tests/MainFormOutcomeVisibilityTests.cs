using System.Drawing;
using Xunit;

namespace WindowsRepairTool.Layout.Tests;

public class MainFormOutcomeVisibilityTests
{
    [Theory]
    [InlineData(860, 640, 96, false)]
    [InlineData(860, 640, 96, true)]
    [InlineData(860, 640, 120, false)]
    [InlineData(860, 640, 144, false)]
    [InlineData(980, 760, 96, false)]
    [InlineData(980, 760, 120, false)]
    [InlineData(980, 760, 144, false)]
    public void Restart_needed_outcome_shows_readable_reason_without_scrolling(
        int logicalW, int logicalH, int dpi, bool minimumOuter)
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = minimumOuter
            ? FormScreenshotHelper.ShowFormAtMinimumOuter(logicalW, logicalH, dpi)
            : FormScreenshotHelper.ShowFormAtDpi(logicalW, logicalH, dpi);

        var cleanup = form.GetCommandByTitle("Component Cleanup");
        var restartExp = ErrorExplainer.ExplainExitCode(unchecked((int)0x800F0806u));
        form.PreviewOutcomeForTest(cleanup, restartExp, "0:22:10", unchecked((int)0x800F0806u));
        form.RunLayoutPassForTest();
        form.PrepareForClientScreenshotForTest();

        Assert.Contains("restart", form.OutcomeReasonTextForTest, StringComparison.OrdinalIgnoreCase);

        var shell = form.OutcomeShellForTest;
        var shellOnForm = form.RectangleToClient(shell.RectangleToScreen(shell.ClientRectangle));
        var reasonOnForm = form.RectangleToClient(form.OutcomeReasonForTest.RectangleToScreen(form.OutcomeReasonForTest.ClientRectangle));
        var headerOnForm = form.RectangleToClient(form.OutcomeHeaderForTest.RectangleToScreen(form.OutcomeHeaderForTest.ClientRectangle));

        Assert.True(shellOnForm.Contains(new Rectangle(reasonOnForm.Location, reasonOnForm.Size)),
            "Reason label should intersect visible outcome shell");
        Assert.True(shellOnForm.Contains(new Rectangle(headerOnForm.Location, headerOnForm.Size)),
            "Result title should be inside visible outcome shell");
    }
}
