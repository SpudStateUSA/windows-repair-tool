using System.Drawing;
using System.Drawing.Imaging;
using Xunit;

namespace WindowsRepairTool.Layout.Tests;

public class OutcomeScreenshotTests
{
    [Fact]
    public void Save_outcome_panel_screenshots_at_96_and_150_scale()
    {
        if (!OperatingSystem.IsWindows()) return;

        var dir = Environment.GetEnvironmentVariable("SCREENSHOT_DIR")
                  ?? Path.Combine(AppContext.BaseDirectory, "screenshots");
        Directory.CreateDirectory(dir);

        using var form = new MainForm();
        form.ShowInTaskbar = false;
        form.Size = new Size(980, 760);
        form.WindowState = FormWindowState.Normal;
        form.CreateControl();

        Capture(form, "chkdsk-exit-2", ErrorExplainer.ExplainChkdsk(2), dir);
        Capture(form, "dism-cannot-repair",
            ErrorExplainer.ExplainDismHealthOutput("The component store is corrupted and cannot be repaired.", 0), dir);

        foreach (float scale in new[] { 1.0f, 1.5f })
        {
            using var scaleForm = new MainForm();
            scaleForm.Font = new Font("Segoe UI", 9.5f * scale);
            scaleForm.ShowInTaskbar = false;
            scaleForm.Size = new Size(980, (int)(760 * scale));
            scaleForm.CreateControl();
            var exp = ErrorExplainer.ExplainChkdsk(2);
            var cmd = scaleForm.GetCommandByTitle("CHKDSK C: Scan");
            scaleForm.PreviewOutcomeForTest(cmd, exp, "0:12:34");
            scaleForm.PerformLayout();
            var bmp = new Bitmap(scaleForm.ClientSize.Width, Math.Min(scaleForm.ClientSize.Height, 400));
            scaleForm.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
            bmp.Save(Path.Combine(dir, $"chkdsk2-{scale * 100:0}-pct.png"), ImageFormat.Png);
        }

        Assert.True(Directory.EnumerateFiles(dir, "*.png").Any());
    }

    static void Capture(MainForm form, string name, RepairResultExplanation exp, string dir)
    {
        var cmd = form.GetCommandByTitle(
            name.StartsWith("chkdsk", StringComparison.OrdinalIgnoreCase) ? "CHKDSK C: Scan" : "DISM ScanHealth");
        form.PreviewOutcomeForTest(cmd, exp, "1:23:45");
        form.PerformLayout();
        var bmp = new Bitmap(form.ClientSize.Width, Math.Min(form.ClientSize.Height, 420));
        form.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
        bmp.Save(Path.Combine(dir, $"{name}.png"), ImageFormat.Png);
    }
}