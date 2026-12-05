using System.Drawing;
using Xunit;

namespace WindowsRepairTool.Layout.Tests;

/// <summary>Designer showcase: four command-grid states at 980×749 (uploaded as CI artifact).</summary>
public class ShowcaseScreenshotTests
{
    const int CiDpi = 96;

    [Fact]
    public void Save_showcase_states_at_980x749()
    {
        if (!OperatingSystem.IsWindows()) return;

        var dir = Environment.GetEnvironmentVariable("SHOWCASE_DIR")
                  ?? Path.Combine(AppContext.BaseDirectory, "showcase");
        Directory.CreateDirectory(dir);

        using var _ = FormScreenshotHelper.EnterPerMonitorDpiV2();
        using var form = FormScreenshotHelper.ShowFormAtDpi(980, 749, CiDpi);
        form.RunLayoutPassForTest();

        Save(form, dir, "showcase-1-fresh.png", Fresh, expectDoneGreen: false);
        Save(form, dir, "showcase-2-running.png", Running, expectDoneGreen: false);
        Save(form, dir, "showcase-3-done.png", Done, expectDoneGreen: true);
        Save(form, dir, "showcase-4-failed.png", Failed, expectDoneGreen: false);
        Save(form, dir, "showcase-5-repairable.png", Repairable, expectDoneGreen: false);
        Save(form, dir, "showcase-6-resolved.png", Resolved, expectDoneGreen: true);
    }

    static void Save(MainForm form, string dir, string name, Action<MainForm> setup, bool expectDoneGreen)
    {
        foreach (var c in form.Commands)
        {
            c.Status.Text = "Not run";
            c.Status.ForeColor = UiPresentation.StatusNotRunForeColor;
            c.Status.Font = UiPresentation.StatusFontForSummary("Not run", form.Font);
            c.StatusElapsed.Visible = false;
            c.StatusElapsed.Text = "";
            c.Bar.Visible = false;
            c.StoredOutcome = null;
            c.OutputCapture.Clear();
        }

        setup(form);
        form.RunLayoutPassForTest();
        string path = FormScreenshotHelper.SaveClientScreenshot(form, dir, name);
        using var bmp = FormScreenshotHelper.LoadBitmap(path);
        FormScreenshotHelper.AssertStatusColumnsPainted(form, bmp, name);
        FormScreenshotHelper.AssertNoProgressInkInDescription(form, bmp, name);
        FormScreenshotHelper.AssertDescriptionsComplete(form, bmp, name);
        var shell = FormScreenshotHelper.OutcomeShellRectOnBitmap(form, bmp);
        int pad = FormScreenshotHelper.OutcomeLastInkBottomMarginPx(bmp, shell);
        Assert.True(pad >= 7, $"{name}: result panel bottom padding {pad}px (min 7)");
        if (expectDoneGreen)
            FormScreenshotHelper.AssertDoneStatusHasGreenAndTime(form, bmp, name);
    }

    static void Fresh(MainForm form) { }

    static void Running(MainForm form)
    {
        var restore = form.GetCommandByTitle("DISM RestoreHealth");
        form.PreviewRunningRowForTest(restore, 38.5);
        form.SetSampleOutputForTest(restore,
            "Deployment Image Servicing and Management tool\r\nVersion: 10.0.26100.1\r\n\r\n[===========                38.5%                          ]\r\n");
    }

    static void Done(MainForm form)
    {
        var restore = form.GetCommandByTitle("DISM RestoreHealth");
        var doneExp = ErrorExplainer.ExplainExitCode(0);
        form.ApplyRowStatusForTest(restore, doneExp, "0:05:44", 0);
        form.PreviewOutcomeForTest(restore, doneExp, "0:05:44", 0);
        form.SetSampleOutputForTest(restore,
            "Deployment Image Servicing and Management tool\r\nVersion: 10.0.26100.1\r\n\r\nThe restore operation completed successfully.\r\n");
    }

    static void Failed(MainForm form)
    {
        var restore = form.GetCommandByTitle("DISM RestoreHealth");
        var failExp = ErrorExplainer.ExplainExitCode(unchecked((int)0x800F081Fu));
        form.ApplyRowStatusForTest(restore, failExp, "1:05:00", unchecked((int)0x800F081Fu));
        form.PreviewOutcomeForTest(restore, failExp, "1:05:00", unchecked((int)0x800F081Fu));
        form.SetSampleOutputForTest(restore,
            "Deployment Image Servicing and Management tool\r\nVersion: 10.0.26100.1\r\n\r\nError: 0x800f081f\r\n\r\nThe source files could not be found.\r\n");
    }

    static void Repairable(MainForm form)
    {
        var scan = form.GetCommandByTitle("DISM ScanHealth");
        var exp = ErrorExplainer.ExplainDismHealthOutput("The component store is repairable.", 0);
        form.ApplyExplanationForTest(scan, exp, 0, "0:09:12");
        form.ShowPanelAfterRunForTest(scan);
        form.SetSampleOutputForTest(scan,
            "Deployment Image Servicing and Management tool\r\nVersion: 10.0.26100.1\r\n\r\nThe component store is repairable.\r\n");
    }

    static void Resolved(MainForm form)
    {
        var scan = form.GetCommandByTitle("DISM ScanHealth");
        var restore = form.GetCommandByTitle("DISM RestoreHealth");
        form.ApplyExplanationForTest(scan,
            ErrorExplainer.ExplainDismHealthOutput("The component store is repairable.", 0), 0, "0:09:12");
        var doneExp = ErrorExplainer.ExplainExitCode(0);
        form.ApplyExplanationForTest(restore, doneExp, 0, "0:14:44");
        form.ShowPanelAfterRunForTest(restore);
        form.SetSampleOutputForTest(restore,
            "Deployment Image Servicing and Management tool\r\nVersion: 10.0.26100.1\r\n\r\nThe restore operation completed successfully.\r\n");
    }
}
