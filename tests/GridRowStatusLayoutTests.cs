using Xunit;

namespace WindowsRepairTool.Layout.Tests;

public class GridRowStatusLayoutTests
{
    [Theory]
    [InlineData(844, 601, 96)]
    [InlineData(980, 749, 96)]
    public void Status_time_stack_stays_inside_row_pitch(int w, int h, int dpi)
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = FormScreenshotHelper.ShowFormAtDpi(w, h, dpi);
        int pitch = form.RowPitchPxForTest();
        foreach (var title in new[] { "DISM RestoreHealth", "CHKDSK C: Scan" })
        {
            var cmd = form.GetCommandByTitle(title);
            form.ApplyRowStatusForTest(cmd, ErrorExplainer.ExplainExitCode(0), title.Contains("DISM") ? "0:05:44" : "0:02:15", 0);
            var row = form.CommandRowClientBoundsForTest(cmd);
            Assert.Equal(pitch, row.Height);

            var status = form.RectangleToClient(cmd.Status.RectangleToScreen(cmd.Status.ClientRectangle));
            var elapsed = form.RectangleToClient(cmd.StatusElapsed.RectangleToScreen(cmd.StatusElapsed.ClientRectangle));
            Assert.True(row.Contains(status), $"{title} status {status} outside row {row}");
            Assert.True(row.Contains(elapsed), $"{title} elapsed {elapsed} outside row {row}");
            Assert.True(status.Top <= elapsed.Top, $"{title} status should sit above elapsed time");
        }
    }

    [Fact]
    public void LayoutPlan_row_grid_height_unchanged_at_48px_pitch()
    {
        int pitch = 48 * 6;
        var inputs = new LayoutInputs
        {
            Padding = 12,
            IntroHeight = 20,
            SectionGap = 8,
            RowGridContentHeight = pitch,
            LogMinHeight = 60,
            ResultContentHeight = 140,
            BottomBarHeight = 40
        };
        var plan = LayoutPlan.Compute(new Size(980, 749), inputs);
        Assert.Equal(pitch, plan.Rows.Height);
    }
}
