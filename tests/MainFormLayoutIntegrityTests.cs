using System.Drawing;
using System.Windows.Forms;
using Xunit;

namespace WindowsRepairTool.Layout.Tests;

/// <summary>96 DPI uses exact client sizing; 120/144 rely on WinForms layout coordinates only (no HWND parity on 96-DPI CI).</summary>
public class MainFormLayoutIntegrityTests
{
    [Theory]
    [InlineData(860, 640, 96)]
    [InlineData(980, 760, 96)]
    [InlineData(860, 640, 120)]
    [InlineData(980, 760, 120)]
    [InlineData(860, 640, 144)]
    [InlineData(980, 760, 144)]
    public void All_sections_fit_client_with_padding_and_no_vertical_overlap(int logicalW, int logicalH, int dpi)
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = FormScreenshotHelper.ShowFormAtDpi(logicalW, logicalH, dpi);
        form.PreviewOutcomeForTest(form.Commands[2], ErrorExplainer.ExplainExitCode(87), "0:01:00", 87);
        form.OutputBoxForTest.Text = new string('x', 2000);
        form.PerformLayout();
        form.RunLayoutPassForTest();

        AssertDeviceClientSize(form, logicalW, logicalH, dpi);

        var inset = ContentInset(form);
        AssertControlsWithinInset(form.Controls[0], form, inset, form.RowsScrollForTest, form.OutcomeShellForTest);

        var header = ToClient(form, form.Controls[0].Controls[0]);
        var rows = ToClient(form, form.RowsScrollForTest);
        var output = ToClient(form, form.OutputHostForTest);
        var outcome = ToClient(form, form.OutcomeShellForTest);
        var bottom = ToClient(form, form.BottomBarForTest);

        Assert.True(header.Bottom <= rows.Top + 2, "Header overlaps rows");
        Assert.True(rows.Bottom <= output.Top + 2, $"Rows overlap log at {rows.Bottom}/{output.Top}");
        Assert.True(output.Bottom <= outcome.Top, $"Log overlaps result at {output.Bottom}/{outcome.Top}");
        Assert.True(outcome.Top - output.Bottom >= MainForm.DevicePixelsFromLogical(2, dpi),
            $"Gap between log and result too small: {outcome.Top - output.Bottom}px");
        Assert.True(outcome.Bottom <= bottom.Top + 2, "Result overlaps bottom bar");
        Assert.True(bottom.Bottom <= form.ClientSize.Height - form.Padding.Bottom,
            $"Bottom bar clips: bottom={bottom.Bottom} client={form.ClientSize.Height} pad={form.Padding.Bottom}");

        foreach (var cmd in form.Commands)
        {
            AssertDescriptionFitsCell(form, cmd);
        }

        var sfc = form.GetCommandByTitle("SFC Scan");
        var statusCol = ToClient(form, sfc.StatusColumn);
        int statusExpect = form.MeasureStatusColumnWidthPxForTest();
        Assert.True(statusCol.Width >= statusExpect - 4,
            $"Status column too narrow ({statusCol.Width}px vs {statusExpect}px); SFC row may clip");
        Assert.True(statusCol.Right <= form.ClientSize.Width - form.Padding.Right,
            "Status column extends past client");
        int contentW = form.ClientSize.Width - form.Padding.Horizontal;
        int scrollSlack = Math.Max(
            form.RowsScrollHasVerticalScrollbarForTest ? SystemInformation.VerticalScrollBarWidth : 0,
            Math.Min(SystemInformation.VerticalScrollBarWidth, Math.Max(0, contentW - form.GridForTest.Width)));
        Assert.True(form.GridForTest.Width >= contentW - scrollSlack - 4,
            $"Command grid should span client content width ({form.GridForTest.Width} vs {contentW}, scrollSlack={scrollSlack})");
    }

    static void AssertDeviceClientSize(MainForm form, int logicalW, int logicalH, int dpi)
    {
        if (dpi > 96)
        {
            // Bounds tests only at simulated high DPI; see HighDpiLayoutTests.
            Assert.True(form.ClientSize.Width > logicalW && form.ClientSize.Height > logicalH);
            return;
        }

        int expectW = MainForm.DevicePixelsFromLogical(logicalW, dpi);
        int expectH = MainForm.DevicePixelsFromLogical(logicalH, dpi);
        Assert.Equal(expectW, form.ClientSize.Width);
        Assert.Equal(expectH, form.ClientSize.Height);
    }

    static Rectangle ContentInset(MainForm form)
    {
        var pad = form.Padding;
        return new Rectangle(pad.Left, pad.Top,
            Math.Max(0, form.ClientSize.Width - pad.Horizontal),
            Math.Max(0, form.ClientSize.Height - pad.Vertical));
    }

    static void AssertControlsWithinInset(Control root, Form form, Rectangle inset, Panel rowsScroll, Panel outcomeShell)
    {
        foreach (Control child in root.Controls)
        {
            if (!child.Visible || child.Width == 0 && child.Height == 0) continue;
            var r = ToClient(form, child);

            if (IsDescendantOf(child, rowsScroll) && child != rowsScroll)
            {
                var viewport = ToClient(form, rowsScroll);
                Assert.True(r.Width <= viewport.Width + 2,
                    $"{child.GetType().Name} width {r.Width} exceeds rows viewport {viewport.Width}");
            }
            else if (IsDescendantOf(child, outcomeShell) && child != outcomeShell)
            {
                var viewport = ToClient(form, outcomeShell);
                Assert.True(r.Width <= viewport.Width + 2,
                    $"{child.GetType().Name} width {r.Width} exceeds outcome viewport {viewport.Width}");
            }
            else
            {
                Assert.True(inset.Contains(r),
                    $"{child.GetType().Name} '{child.Text?.Substring(0, Math.Min(20, child.Text?.Length ?? 0))}' {r} outside {inset}");
            }

            AssertControlsWithinInset(child, form, inset, rowsScroll, outcomeShell);
        }
    }

    static bool IsDescendantOf(Control child, Control ancestor)
    {
        for (var p = child.Parent; p != null; p = p.Parent)
            if (p == ancestor) return true;
        return false;
    }

    static void AssertDescriptionFitsCell(MainForm form, RepairCommand cmd)
    {
        var desc = cmd.DescriptionLabel;
        Assert.NotNull(desc);
        Assert.Equal(cmd.Description, desc.Text);
        Assert.False(desc.AutoEllipsis, $"Description must not ellipsize for {cmd.Title}");
        Assert.False((desc.Text ?? "").EndsWith("...", StringComparison.Ordinal) || (desc.Text ?? "").EndsWith("…", StringComparison.Ordinal));
        var cell = ToClient(form, cmd.MiddleColumn);
        Assert.True(desc.Width <= cell.Width + 2,
            $"Description width {desc.Width} exceeds description cell {cell.Width} for {cmd.Title}");
        Assert.True(StatusTextLayout.TextFullyReadable(cmd.Description, desc.Font, desc.Width, maxHeightPx: form.RowPitchPxForTest()),
            $"Description text must fit the row for {cmd.Title}");
        Assert.True(StatusTextLayout.FitsWithinWidth(cmd.Description, desc.Font, desc.Width),
            $"Description overflows its column for {cmd.Title}");
    }

    [Fact]
    public void Longest_description_width_covers_text_at_96dpi()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = FormScreenshotHelper.ShowFormAtMinimumOuter(860, 660, 96);
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        RepairCommand longest = form.Commands[0];
        int need = 0;
        foreach (var c in form.Commands)
        {
            int w = TextRenderer.MeasureText(c.Description, c.DescriptionLabel.Font, Size.Empty, flags).Width;
            if (w > need)
            {
                need = w;
                longest = c;
            }
        }

        Assert.True(longest.DescriptionLabel.Width >= need,
            $"{longest.Title} description column {longest.DescriptionLabel.Width}px is narrower than the text ({need}px)");
        Assert.False(longest.DescriptionLabel.AutoEllipsis);
    }

    [Fact]
    public void Minimum_outer_860x660_at_96_fits_sections_and_bottom_bar()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = FormScreenshotHelper.ShowFormAtMinimumOuter(860, 660, 96);
        form.PreviewOutcomeForTest(form.Commands[2], ErrorExplainer.ExplainExitCode(87), "0:01:00", 87);
        form.OutputBoxForTest.Text = new string('x', 2000);
        form.RunLayoutPassForTest();

        var inset = ContentInset(form);
        AssertControlsWithinInset(form.Controls[0], form, inset, form.RowsScrollForTest, form.OutcomeShellForTest);

        var bottom = ToClient(form, form.BottomBarForTest);
        Assert.True(bottom.Bottom <= form.ClientSize.Height - form.Padding.Bottom,
            $"Bottom bar clips at minimum outer size: bottom={bottom.Bottom} client={form.ClientSize.Height}");

        foreach (var cmd in form.Commands)
            AssertDescriptionFitsCell(form, cmd);
    }

    static Rectangle ToClient(Form form, Control c) =>
        FormScreenshotHelper.ControlRectInFormClient(form, c);
}
