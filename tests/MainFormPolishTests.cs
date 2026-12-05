using System.Drawing;
using Xunit;

namespace WindowsRepairTool.Layout.Tests;

public class MainFormPolishTests
{
    [Theory]
    [InlineData(860, 640, 96, true)]
    [InlineData(980, 760, 96, false)]
    public void Start_here_inline_on_description_rows(int w, int h, int dpi, bool minimumOuter)
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = minimumOuter
            ? FormScreenshotHelper.ShowFormAtMinimumOuter(w, h, dpi)
            : FormScreenshotHelper.ShowFormAtDpi(w, h, dpi);
        form.RunLayoutPassForTest();

        var pitches = form.CommandRowPitchPxForTest();
        Assert.True(pitches.Count >= 5, "Expected pitches between six command rows");
        int pitch = pitches[0];
        Assert.All(pitches, p => Assert.InRange(p, pitch - 2, pitch + 2));

        foreach (var title in new[] { "DISM RestoreHealth", "SFC Scan" })
        {
            var cmd = form.GetCommandByTitle(title);
            Assert.NotNull(cmd.StartHereTagForTest);
            Assert.True(cmd.StartHereTagForTest.Visible);
            Assert.Contains("Start here", cmd.StartHereTagForTest.Text, StringComparison.Ordinal);
            var tagR = FormScreenshotHelper.ControlRectInFormClient(form, cmd.StartHereTagForTest);
            var btnR = FormScreenshotHelper.ControlRectInFormClient(form, cmd.RunButton);
            Assert.True(tagR.Top >= btnR.Top - 2 && tagR.Bottom <= btnR.Bottom + 2,
                $"{title}: Start here tag should sit on the button row, not above it");
        }
    }

    [Fact]
    public void At_860_component_cleanup_visible_or_documented_scroll()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = FormScreenshotHelper.ShowFormAtMinimumOuter(860, 640, 96);
        form.RunLayoutPassForTest();
        if (form.IsComponentCleanupRowFullyVisibleForTest())
            return;
        Assert.True(form.RowsScrollHasVerticalScrollbarForTest,
            "If Component Cleanup is not fully visible at 860×640, the rows area must show a vertical scrollbar");
        Assert.True(form.GridForTest.Height > form.RowsScrollForTest.ClientSize.Height,
            $"Grid content ({form.GridForTest.Height}px) exceeds viewport ({form.RowsScrollForTest.ClientSize.Height}px)");
    }

    [Theory]
    [InlineData(860, 640, 96, true)]
    [InlineData(980, 760, 96, false)]
    public void Bottom_bar_sits_within_16px_of_client_bottom(int w, int h, int dpi, bool minimumOuter)
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = minimumOuter
            ? FormScreenshotHelper.ShowFormAtMinimumOuter(w, h, dpi)
            : FormScreenshotHelper.ShowFormAtDpi(w, h, dpi);
        form.RunLayoutPassForTest();
        int inset = form.BottomBarBottomInsetPxForTest();
        Assert.InRange(inset, 0, MainForm.DevicePixelsFromLogical(16, dpi));
    }

    [Fact]
    public void Failure_raw_code_renders_with_spaces()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = FormScreenshotHelper.ShowFormAtDpi(980, 760, 96);
        var restore = form.GetCommandByTitle("DISM RestoreHealth");
        var failExp = ErrorExplainer.ExplainExitCode(unchecked((int)0x800F081Fu));
        form.PreviewOutcomeForTest(restore, failExp, "1:05:00", unchecked((int)0x800F081Fu));
        Assert.Contains("Exit code 0x800F081F", form.OutcomeCodeForTest.Text, StringComparison.Ordinal);
        Assert.Contains("Took 1:05:00", form.OutcomeCodeForTest.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(860, 640, 96, true)]
    [InlineData(980, 760, 96, false)]
    public void Outcome_title_ink_gap_at_most_8px_on_capture(int w, int h, int dpi, bool minimumOuter)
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
        using var bmp = ClientScreenshotCapture.CaptureClient(form);
        var header = FormScreenshotHelper.ControlRectOnBitmap(form, bmp, form.OutcomeHeaderForTest);
        int gap = OutcomeHeaderLayout.MeasureTitleInkGapOnBitmap(bmp, header);
        Assert.True(gap <= MainForm.DevicePixelsFromLogical(8, dpi),
            $"Outcome title ink gap should be <= 8px, was {gap}px on capture");
    }

    [Fact]
    public void At_980_no_rows_scrollbar_and_gap_below_grid_at_most_16px()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = FormScreenshotHelper.ShowFormAtDpi(980, 760, 96);
        form.RunLayoutPassForTest();
        Assert.False(form.RowsScrollNeedsVerticalScrollbarForTest,
            "At 980×760 all command rows should fit without a vertical scrollbar");
        int gap = form.GridToLogGapPxForTest();
        Assert.True(gap <= MainForm.DevicePixelsFromLogical(16, 96),
            $"Gap between last row and log should be <= 16px, was {gap}px");
    }

    [Fact]
    public void At_860_vertical_scrollbar_only_when_grid_taller_than_viewport()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = FormScreenshotHelper.ShowFormAtMinimumOuter(860, 640, 96);
        form.RunLayoutPassForTest();
        int gridH = form.GridForTest.Height;
        int viewH = form.RowsScrollForTest.ClientSize.Height;
        bool scroll = form.RowsScrollHasVerticalScrollbarForTest;
        if (gridH <= viewH + 1)
            Assert.False(scroll, $"Scrollbar should be hidden when grid {gridH}px fits viewport {viewH}px");
        else
            Assert.True(scroll, $"Scrollbar should appear when grid {gridH}px exceeds viewport {viewH}px");
    }

    [Fact]
    public void Minimum_outer_description_keeps_full_text_in_tooltip()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = FormScreenshotHelper.ShowFormAtMinimumOuter(860, 660, 96);
        var cmd = form.GetCommandByTitle("DISM RestoreHealth");
        Assert.False(cmd.DescriptionLabel.AutoEllipsis);
        Assert.Equal(cmd.Description, cmd.DescriptionLabel.Text);
        Assert.Contains("Windows Update", cmd.DescriptionLabel.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Cancel_hidden_when_idle()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = FormScreenshotHelper.ShowFormAtDpi(980, 760, 96);
        Assert.False(form.CancelButtonForTest.Visible);
    }
}
