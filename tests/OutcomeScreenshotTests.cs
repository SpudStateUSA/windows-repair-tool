using System.Drawing;
using Xunit;

namespace WindowsRepairTool.Layout.Tests;

/// <summary>
/// CI captures PNGs at 96 DPI only (windows-latest host). For 120/144% see <see cref="HighDpiLayoutTests"/>
/// and manual <c>--review-screenshots</c>.
/// </summary>
public class OutcomeScreenshotTests
{
    const int CiDpi = 96;

    static readonly (int W, int H, bool MinimumOuter, bool RealDoneOutcome)[] CiCombos =
    {
        (860, 660, true, false),
        (980, 760, false, false),
        (844, 601, true, true),
        (980, 749, false, true),
    };

    [Fact]
    public void Save_form_screenshots_for_release()
    {
        if (!OperatingSystem.IsWindows()) return;

        var dir = Environment.GetEnvironmentVariable("SCREENSHOT_DIR")
                  ?? Path.Combine(AppContext.BaseDirectory, "screenshots");
        Directory.CreateDirectory(dir);

        var hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        using (FormScreenshotHelper.EnterPerMonitorDpiV2())
        {
            foreach (var (w, h, minimumOuter, realDoneOutcome) in CiCombos)
            {
                string sizeTag = minimumOuter ? $"{w}x{h}-minimum-outer" : $"{w}x{h}";
                string primaryName = realDoneOutcome
                    ? $"form-{sizeTag}-dpi{CiDpi}-done.png"
                    : $"form-{sizeTag}-dpi{CiDpi}-restart-needed.png";
                string failureName = $"form-{sizeTag}-dpi{CiDpi}-failure.png";

                using (var form = minimumOuter
                    ? FormScreenshotHelper.ShowFormAtMinimumOuter(w, h, CiDpi)
                    : FormScreenshotHelper.ShowFormAtDpi(w, h, CiDpi))
                {
                    if (realDoneOutcome)
                    {
                        var restore = form.GetCommandByTitle("DISM RestoreHealth");
                        var chkdsk = form.GetCommandByTitle("CHKDSK C: Scan");
                        var doneExp = ErrorExplainer.ExplainExitCode(0);
                        form.ApplyRowStatusForTest(restore, doneExp, "0:05:44", 0);
                        form.ApplyRowStatusForTest(chkdsk, ErrorExplainer.ExplainChkdsk(0), "0:02:15", 0);
                        form.PreviewOutcomeForTest(restore, doneExp, "0:05:44", 0);
                        form.RunLayoutPassForTest();
                        Assert.Contains("success", form.OutcomeReasonTextForTest, StringComparison.OrdinalIgnoreCase);
                    }
                    else
                    {
                        var cleanup = form.GetCommandByTitle("Component Cleanup");
                        var restartExp = ErrorExplainer.ExplainExitCode(unchecked((int)0x800F0806u));
                        form.PreviewOutcomeForTest(cleanup, restartExp, "0:22:10", unchecked((int)0x800F0806u));
                        form.RunLayoutPassForTest();
                        Assert.Contains("restart", form.OutcomeReasonTextForTest, StringComparison.OrdinalIgnoreCase);
                    }

                    string primaryPath = FormScreenshotHelper.SaveClientScreenshot(form, dir, primaryName);
                    hashes[primaryName] = FormScreenshotHelper.Sha256OfFile(primaryPath);
                    AssertScreenshotContent(form, primaryPath, primaryName);
                    AssertEveryRowStatusVisible(form, primaryPath, primaryName);
                    AssertCapturePixels(form, primaryPath, primaryName);
                }

                using (var form = minimumOuter
                    ? FormScreenshotHelper.ShowFormAtMinimumOuter(w, h, CiDpi)
                    : FormScreenshotHelper.ShowFormAtDpi(w, h, CiDpi))
                {
                    var restore = form.GetCommandByTitle("DISM RestoreHealth");
                    var failExp = ErrorExplainer.ExplainExitCode(unchecked((int)0x800F081Fu));
                    form.PreviewOutcomeForTest(restore, failExp, "1:05:00", unchecked((int)0x800F081Fu));
                    form.RunLayoutPassForTest();
                    Assert.Contains("repair source", form.OutcomeReasonTextForTest, StringComparison.OrdinalIgnoreCase);
                    string failurePath = FormScreenshotHelper.SaveClientScreenshot(form, dir, failureName);
                    hashes[failureName] = FormScreenshotHelper.Sha256OfFile(failurePath);
                    AssertScreenshotContent(form, failurePath, failureName);
                    AssertEveryRowStatusVisible(form, failurePath, failureName);
                    AssertCapturePixels(form, failurePath, failureName);
                }

                Assert.NotEqual(hashes[primaryName], hashes[failureName]);
            }
        }

        Assert.Equal(CiCombos.Length * 2, hashes.Count);
    }

    [Fact]
    public void Save_repairable_and_resolved_outcome_screenshots()
    {
        if (!OperatingSystem.IsWindows()) return;

        var dir = Environment.GetEnvironmentVariable("SCREENSHOT_DIR")
                  ?? Path.Combine(AppContext.BaseDirectory, "screenshots");
        Directory.CreateDirectory(dir);

        using (FormScreenshotHelper.EnterPerMonitorDpiV2())
        using (var form = FormScreenshotHelper.ShowFormAtDpi(980, 749, CiDpi))
        {
            var scan = form.GetCommandByTitle("DISM ScanHealth");
            var repairable = ErrorExplainer.ExplainDismHealthOutput("The component store is repairable.", 0);
            form.ApplyExplanationForTest(scan, repairable, 0, "0:09:12");
            form.ShowPanelAfterRunForTest(scan);
            form.RunLayoutPassForTest();
            string repairablePath = FormScreenshotHelper.SaveClientScreenshot(form, dir,
                "form-980x749-dpi96-repairable.png");
            AssertScreenshotContent(form, repairablePath, "form-980x749-dpi96-repairable.png");
        }

        using (FormScreenshotHelper.EnterPerMonitorDpiV2())
        using (var form = FormScreenshotHelper.ShowFormAtDpi(980, 749, CiDpi))
        {
            var scan = form.GetCommandByTitle("DISM ScanHealth");
            var restore = form.GetCommandByTitle("DISM RestoreHealth");
            form.ApplyExplanationForTest(scan,
                ErrorExplainer.ExplainDismHealthOutput("The component store is repairable.", 0), 0, "0:09:12");
            var done = ErrorExplainer.ExplainExitCode(0);
            form.ApplyExplanationForTest(restore, done, 0, "0:14:44");
            form.ShowPanelAfterRunForTest(restore);
            form.RunLayoutPassForTest();
            Assert.Contains("repaired", form.OutcomeReasonTextForTest, StringComparison.OrdinalIgnoreCase);
            string resolvedPath = FormScreenshotHelper.SaveClientScreenshot(form, dir,
                "form-980x749-dpi96-resolved.png");
            AssertScreenshotContent(form, resolvedPath, "form-980x749-dpi96-resolved.png");
        }
    }

    static void AssertScreenshotContent(MainForm form, string path, string fileName)
    {
        using var bmp = FormScreenshotHelper.LoadBitmap(path);
        Assert.Equal(form.ClientSize.Width, bmp.Width);
        Assert.Equal(form.ClientSize.Height, bmp.Height);
        Assert.True(bmp.Width > 100 && bmp.Height > 200,
            $"{fileName}: screenshot should include client area, not title-bar only");
        Assert.True(FormScreenshotHelper.ClientPixelVariance(bmp) > 80,
            $"{fileName}: client area should have meaningful pixel variance");
        FormScreenshotHelper.AssertNoLargeBlackMargins(bmp, fileName);
        AssertChromeVisibleInCapture(form, bmp, fileName);

        Assert.False(string.IsNullOrWhiteSpace(form.OutcomeReasonTextForTest));
        var shellRect = FormScreenshotHelper.OutcomeShellRectOnBitmap(form, bmp);
        Assert.True(shellRect.Height > 20 && shellRect.Width > 100,
            $"{fileName}: outcome shell rect on bitmap: {shellRect}");
        AssertOutcomePrimaryTextVisibleOnBitmap(form, bmp, shellRect, fileName);
        AssertOutcomeDetailLabelsVisibleOnBitmap(form, bmp, shellRect, fileName);

        var reasonRect = FormScreenshotHelper.OutcomeReasonRectOnBitmap(form, bmp);
        Assert.True(reasonRect.Height > 8 && reasonRect.Width > 40,
            $"{fileName}: outcome reason rect on bitmap: {reasonRect}");
        Assert.True(FormScreenshotHelper.RegionHasContrast(bmp, reasonRect, minSpread: 6),
            $"Outcome reason text should be visible in {fileName}");
    }

    static void AssertOutcomePrimaryTextVisibleOnBitmap(MainForm form, Bitmap bmp, Rectangle shellRect, string fileName)
    {
        var headerR = FormScreenshotHelper.ControlRectOnBitmap(form, bmp, form.OutcomeHeaderForTest);
        headerR.Intersect(new Rectangle(0, 0, bmp.Width, bmp.Height));
        Assert.True(headerR.Width > 12 && headerR.Height > 8, $"{fileName}: outcome title rect: {headerR}");
        Assert.True(shellRect.Contains(headerR),
            $"{fileName}: outcome title {headerR} should be inside shell {shellRect}");
        Assert.True(FormScreenshotHelper.RegionHasContrast(bmp, headerR),
            $"{fileName}: outcome title should be visible in capture");
        int inkGap = OutcomeHeaderLayout.MeasureTitleInkGapOnBitmap(bmp, headerR);
        Assert.True(inkGap <= MainForm.DevicePixelsFromLogical(8, form.TestTargetDpiForTest),
            $"{fileName}: outcome title ink gap {inkGap}px should be <= 8");

        var reasonR = FormScreenshotHelper.ControlRectOnBitmap(form, bmp, form.OutcomeReasonForTest);
        reasonR.Intersect(new Rectangle(0, 0, bmp.Width, bmp.Height));
        Assert.True(reasonR.Width > 4 && reasonR.Height > 4, $"{fileName}: reason rect: {reasonR}");
        Assert.True(shellRect.Contains(reasonR),
            $"{fileName}: reason should be inside outcome shell");
        Assert.True(FormScreenshotHelper.RegionHasContrast(bmp, reasonR),
            $"Result panel should show reason in {fileName}");
    }

    static void AssertCapturePixels(MainForm form, string path, string fileName)
    {
        using var bmp = FormScreenshotHelper.LoadBitmap(path);

        FormScreenshotHelper.AssertStatusColumnsPainted(form, bmp, fileName);
        FormScreenshotHelper.AssertNoProgressInkInDescription(form, bmp, fileName);
        FormScreenshotHelper.AssertDescriptionsComplete(form, bmp, fileName);

        var shell = FormScreenshotHelper.OutcomeShellRectOnBitmap(form, bmp);
        int thumb = FormScreenshotHelper.ScrollbarThumbPixels(bmp, shell);
        Assert.True(thumb < 40,
            $"{fileName}: result panel shows a vertical scrollbar ({thumb} thumb pixels). The full result must fit with no scrolling");
        Assert.False(form.OutcomeShellForTest.VerticalScroll.Visible,
            $"{fileName}: result panel VerticalScroll is visible");

        var header = FormScreenshotHelper.ControlRectOnBitmap(form, bmp, form.OutcomeHeaderForTest);
        Assert.True(header.Top >= shell.Top + 6,
            $"{fileName}: result header touches the panel top (header {header.Top}, shell {shell.Top})");

        var reasonRect = FormScreenshotHelper.ControlRectOnBitmap(form, bmp, form.OutcomeReasonForTest);
        int titleInkX = FormScreenshotHelper.OutcomeTitleInkX(bmp, header);
        int reasonInkX = FormScreenshotHelper.LeftInkX(bmp, reasonRect);
        Assert.True(Math.Abs(titleInkX - reasonInkX) <= 1,
            $"{fileName}: result title ink x {titleInkX} should match body ink x {reasonInkX} (±1px)");

        var introRect = FormScreenshotHelper.ControlRectOnBitmap(form, bmp, form.IntroLabelForTest);
        var firstBtnRect = FormScreenshotHelper.ControlRectOnBitmap(form, bmp, form.Commands[0].RunButton);
        int introInkX = FormScreenshotHelper.LeftInkX(bmp, introRect);
        int chromeInkX = FormScreenshotHelper.LeftInkX(bmp, firstBtnRect);
        Assert.True(introInkX >= chromeInkX - 1 && introInkX <= chromeInkX + 1,
            $"{fileName}: intro ink x {introInkX} should align with chrome/button ink x {chromeInkX} (±1px)");

        var lines = new[]
        {
            FormScreenshotHelper.ControlRectOnBitmap(form, bmp, form.OutcomeReasonForTest),
            FormScreenshotHelper.ControlRectOnBitmap(form, bmp, form.OutcomeCodeForTest),
        };
        var lefts = lines.Where(r => r.Width > 4 && r.Height > 4)
            .Select(r => FormScreenshotHelper.LeftInkX(bmp, r))
            .ToArray();
        Assert.True(lefts.Length >= 2,
            $"{fileName}: expected ink on reason and exit/time meta line, got {lefts.Length}");
        Assert.True(lefts.Max() - lefts.Min() <= 2,
            $"{fileName}: result lines do not share a left edge (ink x {string.Join(",", lefts)})");

        if ((form.OutcomeCodeForTest.Text ?? "").Contains("0x800F081F", StringComparison.Ordinal))
        {
            var code = FormScreenshotHelper.ControlRectOnBitmap(form, bmp, form.OutcomeCodeForTest);
            int gaps = FormScreenshotHelper.CountGlyphGaps(bmp, code, minGapPx: 4);
            Assert.True(gaps >= 2,
                $"{fileName}: meta line is missing spaces (wide glyph gaps {gaps}, text '{form.OutcomeCodeForTest.Text}')");
        }

        var intro = FormScreenshotHelper.ControlRectOnBitmap(form, bmp, form.IntroLabelForTest);
        var rows = FormScreenshotHelper.ControlRectOnBitmap(form, bmp, form.RowsScrollForTest);
        var log = FormScreenshotHelper.ControlRectOnBitmap(form, bmp, form.OutputHostForTest);
        var bottom = FormScreenshotHelper.ControlRectOnBitmap(form, bmp, form.BottomBarForTest);
        foreach (var (above, below, name) in new[]
                 {
                     (intro, rows, "intro/rows"),
                     (rows, log, "rows/log"),
                     (log, shell, "log/result"),
                     (shell, bottom, "result/bottom bar"),
                 })
        {
            int gap = FormScreenshotHelper.SectionGapPx(above, below);
            Assert.True(gap >= 0 && gap <= 16, $"{fileName}: {name} gap is {gap}px on the capture");
        }

        var headerR = FormScreenshotHelper.ControlRectOnBitmap(form, bmp, form.OutcomeHeaderForTest);
        int titleInkGap = OutcomeHeaderLayout.MeasureTitleInkGapOnBitmap(bmp, headerR);
        Assert.True(titleInkGap <= MainForm.DevicePixelsFromLogical(8, form.TestTargetDpiForTest),
            $"{fileName}: status-to-dash title ink gap measured {titleInkGap}px (max 8)");

        if ((fileName.Contains("980x760", StringComparison.Ordinal) || fileName.Contains("980x749", StringComparison.Ordinal))
            && !fileName.Contains("minimum-outer", StringComparison.Ordinal))
        {
            int blankBelowInk = FormScreenshotHelper.OutcomeBlankBelowLastInkPx(bmp, shell);
            int maxBlank = fileName.Contains("failure", StringComparison.Ordinal) ? 40 : 16;
            Assert.True(blankBelowInk <= maxBlank,
                $"{fileName}: blank below last result ink measured {blankBelowInk}px (max {maxBlank})");
        }

        if (fileName.Contains("844x601", StringComparison.Ordinal) || fileName.Contains("980x749", StringComparison.Ordinal))
        {
            int lastLineBottomMargin = FormScreenshotHelper.OutcomeLastInkBottomMarginPx(bmp, shell);
            Assert.True(lastLineBottomMargin >= 7,
                $"{fileName}: last result ink bottom margin {lastLineBottomMargin}px (min 7)");
            int maxLineGap = FormScreenshotHelper.OutcomeMaxConsecutiveLineInkGapPx(form, bmp);
            Assert.True(maxLineGap <= 12,
                $"{fileName}: largest consecutive result line ink gap {maxLineGap}px (max 12)");

            if (fileName.Contains("-done.png", StringComparison.Ordinal))
            {
                FormScreenshotHelper.AssertStatusInkInsideRowBand(form, bmp, form.GetCommandByTitle("DISM RestoreHealth"), fileName);
                FormScreenshotHelper.AssertStatusInkInsideRowBand(form, bmp, form.GetCommandByTitle("CHKDSK C: Scan"), fileName);
                FormScreenshotHelper.AssertDoneStatusHasGreenAndTime(form, bmp, fileName);
            }
        }

        var descLefts = FormScreenshotHelper.DescriptionLeftInkPx(form, bmp);
        Assert.True(descLefts.Count == 6,
            $"{fileName}: expected 6 description ink positions, got {descLefts.Count}");
        Assert.True(descLefts.Max() - descLefts.Min() <= 2,
            $"{fileName}: description left ink spread {descLefts.Max() - descLefts.Min()}px (values {string.Join(",", descLefts)})");

        var vDeltas = FormScreenshotHelper.TextCenterMinusButtonCenterPx(form, bmp);
        int maxVDelta = vDeltas.Count == 0 ? 999 : vDeltas.Max(Math.Abs);
        Assert.True(maxVDelta <= 3,
            $"{fileName}: max vertical center delta {maxVDelta}px (per-row {string.Join(",", vDeltas)})");

        var chromeLefts = FormScreenshotHelper.ChromeLeftInkPx(form, bmp);
        Assert.True(chromeLefts.Max() - chromeLefts.Min() <= 2,
            $"{fileName}: chrome left ink spread {chromeLefts.Max() - chromeLefts.Min()}px (intro/btn/log ink x {string.Join(",", chromeLefts)})");

        if (fileName.Contains("980x760", StringComparison.Ordinal) && !fileName.Contains("minimum-outer", StringComparison.Ordinal))
        {
            var btnGaps = FormScreenshotHelper.ButtonToButtonVerticalGaps(form, bmp);
            int maxBtnGap = btnGaps.Count == 0 ? 999 : btnGaps.Max();
            Assert.True(maxBtnGap <= 8,
                $"{fileName}: max button-to-button vertical gap {maxBtnGap}px (gaps {string.Join(",", btnGaps)})");
        }
    }

    static void AssertEveryRowStatusVisible(MainForm form, string path, string fileName)
    {
        using var bmp = FormScreenshotHelper.LoadBitmap(path);
        foreach (var cmd in form.Commands)
        {
            Assert.False(string.IsNullOrWhiteSpace(cmd.Status.Text), $"{fileName}: {cmd.Title} status text must be set");
            var statusR = FormScreenshotHelper.ControlRectOnBitmap(form, bmp, cmd.Status);
            Assert.True(statusR.Width > 8 && statusR.Height > 6,
                $"{fileName}: {cmd.Title} status rect {statusR} should be visible");
            Assert.True(statusR.Width > 8 && statusR.Height > 6,
                $"{fileName}: {cmd.Title} status rect {statusR} should appear in capture");
            Assert.False(string.IsNullOrWhiteSpace(cmd.Status.Text),
                $"{fileName}: {cmd.Title} status must be non-empty");
        }
    }

    static void AssertOutcomeDetailLabelsVisibleOnBitmap(MainForm form, Bitmap bmp, Rectangle shellRect, string fileName)
    {
        var details = new (Label Control, string Name)[]
        {
            (form.OutcomeCodeForTest, "exit/time meta"),
        };

        foreach (var (control, part) in details)
        {
            if (control == null || string.IsNullOrWhiteSpace(control.Text)) continue;
            var r = FormScreenshotHelper.ControlRectOnBitmap(form, bmp, control);
            Assert.True(r.Width > 4 && r.Height > 4, $"{fileName}: {part} rect on bitmap: {r}");
            Assert.True(shellRect.Contains(r),
                $"{fileName}: {part} {r} should be fully inside outcome shell {shellRect}");
            int minSpread = part == "time" ? 4 : 6;
            Assert.True(FormScreenshotHelper.RegionHasContrast(bmp, r, minSpread: minSpread),
                $"{fileName}: {part} should be visible in capture");
        }
    }

    static void AssertChromeVisibleInCapture(MainForm form, Bitmap bmp, string fileName)
    {
        int dpi = form.TestTargetDpiForTest;
        var dism = form.GetCommandByTitle("DISM RestoreHealth").RunButton;
        var btn = FormScreenshotHelper.ControlRectOnBitmap(form, bmp, dism);
        Assert.True(btn.Width >= MainForm.DevicePixelsFromLogical(120, dpi) - 6,
            $"{fileName}: DISM button too narrow ({btn.Width}px); label may be clipped");
        Assert.True(FormScreenshotHelper.RegionHasContrast(bmp, btn, minSpread: 6),
            $"{fileName}: DISM Run button should be visible in capture");

        var cancel = FormScreenshotHelper.ControlRectOnBitmap(form, bmp, form.CancelButtonForTest);
        Assert.True(cancel.Height >= MainForm.DevicePixelsFromLogical(20, dpi),
            $"{fileName}: bottom bar missing or clipped in capture ({cancel})");
        Assert.True(FormScreenshotHelper.RegionHasContrast(bmp, cancel, minSpread: 6),
            $"{fileName}: bottom bar should be visible in capture");

        var shell = FormScreenshotHelper.OutcomeShellRectOnBitmap(form, bmp);
        Assert.True(shell.Height >= MainForm.DevicePixelsFromLogical(40, dpi),
            $"{fileName}: outcome shell not visible in capture");
    }
}
