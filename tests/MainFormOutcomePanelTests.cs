using System.Drawing;
using Xunit;

namespace WindowsRepairTool.Layout.Tests;

public class MainFormOutcomePanelTests
{
    [Theory]
    [InlineData(860, 640, 96)]
    [InlineData(980, 760, 96)]
    [InlineData(860, 640, 120)]
    [InlineData(860, 640, 144)]
    [InlineData(980, 760, 120)]
    [InlineData(980, 760, 144)]
    public void Cataloged_outcomes_fit_outcome_panel_client_width(int formW, int formH, int dpi)
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = CreateSizedForm(formW, formH, dpi);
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
            AssertPanelTextFits(UiPresentation.FormatOutcomeMetaLine(0, "0:12:34"), new Font("Segoe UI", 9f), panelW);
        }
    }

    [Fact]
    public void Done_outcome_with_exit_and_time_fits_measured_shell_at_844x601()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = FormScreenshotHelper.ShowFormAtDpi(844, 601, 96);
        var restore = form.GetCommandByTitle("DISM RestoreHealth");
        form.PreviewOutcomeForTest(restore, ErrorExplainer.ExplainExitCode(0), "0:05:44", 0);
        int measured = form.OutcomeShellContentHeightPxForTest();
        Assert.Equal(measured, form.OutcomeShellForTest.Height);
        Assert.True(form.OutcomeCodeForTest.Visible);
        Assert.Contains("Exit code 0", form.OutcomeCodeForTest.Text, StringComparison.Ordinal);
        Assert.Contains("0:05:44", form.OutcomeCodeForTest.Text, StringComparison.Ordinal);

        var shell = form.RectangleToClient(form.OutcomeShellForTest.RectangleToScreen(form.OutcomeShellForTest.ClientRectangle));
        var meta = form.RectangleToClient(form.OutcomeCodeForTest.RectangleToScreen(form.OutcomeCodeForTest.ClientRectangle));
        Assert.True(shell.Contains(meta));
        Assert.True(shell.Bottom - meta.Bottom >= MainForm.DevicePixelsFromLogical(4, 96));
    }

    [Theory]
    [InlineData(860, 640, 96)]
    [InlineData(980, 760, 96)]
    [InlineData(860, 640, 120)]
    [InlineData(860, 640, 144)]
    [InlineData(980, 760, 120)]
    [InlineData(980, 760, 144)]
    public void Result_panel_bottom_inset_and_no_clip_at_min_sizes(int formW, int formH, int dpi)
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = formW == 860 && dpi == 96
            ? FormScreenshotHelper.ShowFormAtMinimumOuter(formW, formH, dpi)
            : CreateSizedForm(formW, formH, dpi);
        var longest = ErrorExplainer.AllCatalogedExplanations()
            .OrderByDescending(e => (e.Reason?.Length ?? 0) + (e.NextStep?.Length ?? 0))
            .First();
        var cmd = form.GetCommandByTitle("Component Cleanup");
        form.PreviewOutcomeForTest(cmd, longest, "0:12:34", unchecked((int)0x800F0806u));
        form.RunLayoutPassForTest();

        int minInset = formW <= 860
            ? MainForm.DevicePixelsFromLogical(4, dpi)
            : MainForm.DevicePixelsFromLogical(12, dpi);
        int inset = form.OutcomeBottomInsetPxForTest();
        Assert.True(inset >= minInset,
            $"Result panel bottom inset {inset} should be >= {minInset} logical px at {formW}x{formH} @{dpi}dpi");

        var shell = form.RectangleToClient(form.OutcomeShellForTest.RectangleToScreen(form.OutcomeShellForTest.ClientRectangle));
        Assert.True(shell.Bottom <= form.ClientSize.Height - form.Padding.Bottom,
            "Result panel extends below form client area");
        Assert.True(shell.Left >= 0 && shell.Right <= form.ClientSize.Width);
    }

    [Theory]
    [InlineData(860, 640, 96)]
    [InlineData(980, 760, 144)]
    public void Rows_output_and_result_do_not_overlap(int formW, int formH, int dpi)
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = CreateSizedForm(formW, formH, dpi);
        form.PreviewOutcomeForTest(form.Commands[2], ErrorExplainer.ExplainExitCode(87), "0:01:00", 87);
        form.OutputBoxForTest.Text = new string('x', 4000);
        form.PerformLayout();

        Rectangle scroll = ToClient(form, form.RowsScrollForTest);
        Rectangle output = ToClient(form, form.OutputHostForTest);
        Rectangle outcome = ToClient(form, form.OutcomeShellForTest);

        Assert.True(scroll.Bottom <= output.Top + 4, "Grid overlaps output box");
        Assert.True(output.Bottom <= outcome.Top, "Output box overlaps result panel");
        Assert.True(outcome.Top - output.Bottom >= MainForm.DevicePixelsFromLogical(2, dpi),
            "Output box and result panel should have a visible gap");
    }

    [Theory]
    [InlineData(96)]
    [InlineData(144)]
    public void Status_summary_fits_100_logical_column(int dpi)
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = CreateSizedForm(860, 640, dpi);
        var cmd = form.GetCommandByTitle("Component Cleanup");
        var exp = ErrorExplainer.ExplainExitCode(unchecked((int)0x800F0806u));
        form.ApplyRowStatusForTest(cmd, exp, "0:05:00", unchecked((int)0x800F0806u));
        form.PerformLayout();

        int colW = MainForm.DevicePixelsFromLogical(UiPresentation.StatusColumnLogicalWidth, dpi);
        Assert.True(StatusTextLayout.FitsWithinWidth(cmd.Status.Text, cmd.Status.Font, colW - 4),
            "Status summary must fit the status column");
        Assert.Equal(colW, form.MeasureStatusColumnWidthPxForTest());
    }

    [Fact]
    public void DpiChanged_reapplies_status_column_width()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = new MainForm();
        form.CreateControl();
        form.Show();
        form.PerformLayout();
        form.RunLayoutPassForTest();
        int before = form.MeasureStatusColumnWidthPxForTest();
        Assert.Equal(before, (int)Math.Round(form.GridForTest.ColumnStyles[3].Width));
        form.ApplyDpiScaleForTest(144);
        form.RunLayoutPassForTest();
        int after = form.MeasureStatusColumnWidthPxForTest();
        Assert.True(after > before, $"fixed status column should scale with DPI ({before} -> {after})");
        Assert.Equal(after, (int)Math.Round(form.GridForTest.ColumnStyles[3].Width));
        form.Hide();
    }

    [Fact]
    public void Panel_shows_latest_finished_command_not_earlier_worse_state()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = new MainForm();
        form.CreateControl();
        var restart = form.GetCommandByTitle("Component Cleanup");
        var success = form.GetCommandByTitle("SFC Scan");
        form.PreviewOutcomeForTest(restart, ErrorExplainer.ExplainExitCode(unchecked((int)0x800F0806u)), "0:01:00",
            unchecked((int)0x800F0806u));
        form.PreviewOutcomeForTest(success, ErrorExplainer.ExplainSfcOutput(
            "Windows Resource Protection did not find any integrity violations."), "0:02:00");
        form.ShowPanelAfterRunForTest(success);

        Assert.Same(success, form.PanelCommandForTest);
        Assert.Equal("Done", form.OutcomeStateForTest.Text);
    }

    [Fact]
    public void Panel_shows_latest_real_failure_after_repairable_scan()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = new MainForm();
        form.CreateControl();
        var scan = form.GetCommandByTitle("DISM ScanHealth");
        var failure = form.GetCommandByTitle("DISM RestoreHealth");
        form.PreviewOutcomeForTest(scan,
            ErrorExplainer.ExplainDismHealthOutput("The component store is repairable.", 0), "0:01:00");
        form.PreviewOutcomeForTest(failure, ErrorExplainer.ExplainExitCode(unchecked((int)0x800F081Fu)), "0:02:00",
            unchecked((int)0x800F081Fu));
        form.ShowPanelAfterRunForTest(failure);

        Assert.Same(failure, form.PanelCommandForTest);
        Assert.Equal("Couldn't repair", form.OutcomeStateForTest.Text);
    }

    [Fact]
    public void Dism_sequence_ends_with_resolved_restore_panel_not_stuck_on_scan()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = new MainForm();
        form.CreateControl();

        var check = form.GetCommandByTitle("DISM CheckHealth");
        var scan = form.GetCommandByTitle("DISM ScanHealth");
        var restore = form.GetCommandByTitle("DISM RestoreHealth");
        var sfc = form.GetCommandByTitle("SFC Scan");

        form.ApplyExplanationForTest(check,
            ErrorExplainer.ExplainDismHealthOutput("No component store corruption detected.", 0), 0, "0:00:30");
        form.ApplyExplanationForTest(scan,
            ErrorExplainer.ExplainDismHealthOutput("The component store is repairable.", 0), 0, "0:05:10");
        form.ApplyExplanationForTest(restore, ErrorExplainer.ExplainExitCode(0), 0, "0:12:00");
        form.ApplyExplanationForTest(sfc,
            ErrorExplainer.ExplainSfcOutput("Windows Resource Protection did not find any integrity violations."),
            0, "0:18:00");
        form.ShowPanelAfterRunForTest(sfc);

        Assert.Same(sfc, form.PanelCommandForTest);
        Assert.Equal("Done", form.OutcomeStateForTest.Text);
        Assert.Equal(ComponentStoreState.Repaired, form.ComponentStoreStateForTest);
        Assert.Equal(ComponentStoreStateRules.ResolvedScanRowStatus, scan.Status.Text);
        Assert.Equal("0:05:10", scan.StatusElapsed.Text);
        Assert.Equal("Done", restore.StoredOutcome.Summary);
    }

    [Fact]
    public void Resolved_restore_panel_shows_supplement_and_fits_without_clipping()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = FormScreenshotHelper.ShowFormAtDpi(844, 601, 96);
        var scan = form.GetCommandByTitle("DISM ScanHealth");
        var restore = form.GetCommandByTitle("DISM RestoreHealth");
        form.ApplyExplanationForTest(scan,
            ErrorExplainer.ExplainDismHealthOutput("The component store is repairable.", 0), 0, "0:09:12");
        form.ApplyExplanationForTest(restore, ErrorExplainer.ExplainExitCode(0), 0, "0:14:44");
        form.ShowPanelAfterRunForTest(restore);

        string reason = form.OutcomeReasonTextForTest;
        Assert.Contains(ComponentStoreStateRules.RestorePanelSupplement, reason, StringComparison.Ordinal);
        Assert.Contains("successfully", reason, StringComparison.OrdinalIgnoreCase);

        int measured = form.OutcomeShellContentHeightPxForTest();
        Assert.Equal(measured, form.OutcomeShellForTest.Height);

        var shell = form.RectangleToClient(form.OutcomeShellForTest.RectangleToScreen(form.OutcomeShellForTest.ClientRectangle));
        var reasonRect = form.RectangleToClient(form.OutcomeReasonForTest.RectangleToScreen(form.OutcomeReasonForTest.ClientRectangle));
        Assert.True(shell.Contains(reasonRect));
        Assert.False(form.OutcomeReasonForTest.AutoEllipsis);
        Assert.True(reasonRect.Height >= form.Font.Height * 2 - 2,
            $"Resolved supplement should wrap to at least two lines (height {reasonRect.Height}px)");
    }

    [Fact]
    public void Restore_after_repairable_scan_keeps_scan_row_elapsed_not_restore_time()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = new MainForm();
        form.CreateControl();
        var scan = form.GetCommandByTitle("DISM ScanHealth");
        var restore = form.GetCommandByTitle("DISM RestoreHealth");
        form.ApplyExplanationForTest(scan,
            ErrorExplainer.ExplainDismHealthOutput("The component store is repairable.", 0), 0, "0:09:12");
        form.ApplyExplanationForTest(restore, ErrorExplainer.ExplainExitCode(0), 0, "0:14:44");

        Assert.Equal("0:09:12", scan.StatusElapsed.Text);
        Assert.Equal("0:14:44", restore.StatusElapsed.Text);
        Assert.Equal(ComponentStoreStateRules.ResolvedScanRowStatus, scan.Status.Text);
        Assert.Equal(ComponentStoreStateRules.ResolvedScanRowDetail,
            form.StatusToolTipForTest(scan), StringComparer.Ordinal);
        form.SelectRowForTest(scan);
        Assert.Equal(ComponentStoreStateRules.ResolvedScanRowDetail, form.OutcomeReasonTextForTest);
    }

    [Fact]
    public void Repairable_scan_shows_amber_warning_not_failed()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = new MainForm();
        form.CreateControl();
        var scan = form.GetCommandByTitle("DISM ScanHealth");
        var exp = ErrorExplainer.ExplainDismHealthOutput("The component store is repairable.", 0);
        form.ApplyExplanationForTest(scan, exp, 0, "0:04:00");
        form.ShowPanelAfterRunForTest(scan);

        Assert.Equal("Repairable", scan.Status.Text);
        Assert.Equal("Repairable", form.OutcomeStateForTest.Text);
        Assert.Equal(UiPresentation.RestartForeColor.ToArgb(), form.OutcomeStateForTest.ForeColor.ToArgb());
        Assert.Contains("Found repairable problems", form.OutcomeReasonTextForTest, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Show_panel_after_run_clears_manual_row_pick()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = new MainForm();
        form.CreateControl();
        var scan = form.GetCommandByTitle("DISM ScanHealth");
        var sfc = form.GetCommandByTitle("SFC Scan");
        form.PreviewOutcomeForTest(scan,
            ErrorExplainer.ExplainDismHealthOutput("The component store is repairable.", 0), "0:01:00");
        form.PreviewOutcomeForTest(sfc,
            ErrorExplainer.ExplainSfcOutput("Windows Resource Protection did not find any integrity violations."), "0:02:00");
        form.SelectRowForTest(scan);
        Assert.Same(scan, form.PanelCommandForTest);

        form.ShowPanelAfterRunForTest(sfc);
        Assert.Same(sfc, form.PanelCommandForTest);
    }

    [Fact]
    public void Clicking_row_shows_its_output_and_result()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = new MainForm();
        form.CreateControl();
        var sfc = form.GetCommandByTitle("SFC Scan");
        var chkdsk = form.GetCommandByTitle("CHKDSK C: Scan");
        sfc.OutputCapture.AppendLine("SFC output line");
        chkdsk.OutputCapture.AppendLine("CHKDSK output line");
        form.PreviewOutcomeForTest(sfc, ErrorExplainer.ExplainSfcOutput("Windows Resource Protection did not find any integrity violations."), "0:01:00");
        form.PreviewOutcomeForTest(chkdsk, ErrorExplainer.ExplainChkdsk(3), "0:10:00", 3);

        form.SelectRowForTest(sfc);
        Assert.Same(sfc, form.DisplayedOutputCommandForTest);
        Assert.Contains("SFC output", form.OutputBoxForTest.Text);
        Assert.Same(sfc, form.PanelCommandForTest);
    }

    static MainForm CreateSizedForm(int logicalW, int logicalH, int dpi)
    {
        var form = new MainForm
        {
            StartPosition = FormStartPosition.Manual,
            ShowInTaskbar = false,
            Location = new Point(-24000, -24000)
        };
        form.Show();
        form.ConfigureTestViewport(logicalW, logicalH, dpi);
        form.RelayoutOutcomePanelForTest();
        return form;
    }

    static Rectangle ToClient(Form form, Control c) =>
        FormScreenshotHelper.ControlRectInFormClient(form, c);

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
