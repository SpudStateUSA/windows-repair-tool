using System.Drawing;
using Xunit;

namespace WindowsRepairTool.Layout.Tests;

/// <summary>
/// High-DPI layout checks only (no PNG capture).
/// GitHub Actions windows-latest runs at 96 DPI; simulated 120/144% client sizes there do not
/// produce honest BitBlt PNGs (HWND vs WinForms client mismatch). Use
/// <c>WindowsRepairTool.exe --review-screenshots</c> on a machine at real 120%/144% scaling.
/// </summary>
public class HighDpiLayoutTests
{
    static readonly (int W, int H, int Dpi, bool MinimumOuter)[] HighDpiCombos =
    {
        (860, 640, 120, false),
        (860, 640, 144, false),
        (860, 640, 120, true),
        (860, 640, 144, true),
        (980, 760, 120, false),
        (980, 760, 144, false),
    };

    [Theory]
    [MemberData(nameof(HighDpiComboData))]
    public void Sections_fit_and_bottom_bar_visible(int logicalW, int logicalH, int dpi, bool minimumOuter)
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = minimumOuter
            ? FormScreenshotHelper.ShowFormAtMinimumOuter(logicalW, logicalH, dpi)
            : FormScreenshotHelper.ShowFormAtDpi(logicalW, logicalH, dpi);

        form.PreviewOutcomeForTest(form.Commands[2], ErrorExplainer.ExplainExitCode(87), "0:01:00", 87);
        form.OutputBoxForTest.Text = new string('x', 2000);
        form.RunLayoutPassForTest();

        var inset = ContentInset(form);
        AssertControlsWithinInset(form.Controls[0], form, inset, form.RowsScrollForTest, form.OutcomeShellForTest);

        var output = ToClient(form, form.OutputHostForTest);
        var outcome = ToClient(form, form.OutcomeShellForTest);
        var bottom = ToClient(form, form.BottomBarForTest);

        Assert.True(output.Bottom <= outcome.Top,
            $"Log overlaps result at {output.Bottom}/{outcome.Top}");
        Assert.True(outcome.Bottom <= bottom.Top + 2, "Result overlaps bottom bar");
        Assert.True(bottom.Bottom <= form.ClientSize.Height - form.Padding.Bottom,
            $"Bottom bar should be visible inside client");

        foreach (var cmd in form.Commands)
            AssertDescriptionFitsCell(form, cmd);
    }

    [Theory]
    [MemberData(nameof(HighDpiComboData))]
    public void Restart_outcome_text_within_result_shell(int logicalW, int logicalH, int dpi, bool minimumOuter)
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = minimumOuter
            ? FormScreenshotHelper.ShowFormAtMinimumOuter(logicalW, logicalH, dpi)
            : FormScreenshotHelper.ShowFormAtDpi(logicalW, logicalH, dpi);

        var cleanup = form.GetCommandByTitle("Component Cleanup");
        var restartExp = ErrorExplainer.ExplainExitCode(unchecked((int)0x800F0806u));
        form.PreviewOutcomeForTest(cleanup, restartExp, "0:22:10", unchecked((int)0x800F0806u));
        form.RunLayoutPassForTest();

        var shell = form.OutcomeShellForTest;
        var shellOnForm = form.RectangleToClient(shell.RectangleToScreen(shell.ClientRectangle));
        var reasonOnForm = form.RectangleToClient(form.OutcomeReasonForTest.RectangleToScreen(form.OutcomeReasonForTest.ClientRectangle));
        var headerOnForm = form.RectangleToClient(form.OutcomeHeaderForTest.RectangleToScreen(form.OutcomeHeaderForTest.ClientRectangle));

        Assert.True(shellOnForm.Contains(new Rectangle(reasonOnForm.Location, reasonOnForm.Size)));
        Assert.True(shellOnForm.Contains(new Rectangle(headerOnForm.Location, headerOnForm.Size)));
    }

    public static IEnumerable<object[]> HighDpiComboData =>
        HighDpiCombos.Select(c => new object[] { c.W, c.H, c.Dpi, c.MinimumOuter });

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
            if (child is ScrollableControl sc && sc.AutoScroll)
                r = new Rectangle(r.Location, sc.ClientSize);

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
                    $"{child.GetType().Name} outside client inset {inset}");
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
        var cell = ToClient(form, cmd.MiddleColumn);
        Assert.True(desc.Width <= cell.Width + 2,
            $"Description width {desc.Width} exceeds description cell for {cmd.Title}");
        if (desc.AutoEllipsis)
        {
            Assert.True(StatusTextLayout.FitsWithinWidth(cmd.Description, desc.Font, desc.Width),
                $"Single-line description overflows for {cmd.Title}");
        }
        else
        {
            Assert.True(StatusTextLayout.TextFullyReadable(cmd.Description, desc.Font, desc.Width),
                $"Description must wrap for {cmd.Title}");
        }
    }

    static Rectangle ToClient(Form form, Control c) =>
        FormScreenshotHelper.ControlRectInFormClient(form, c);
}
