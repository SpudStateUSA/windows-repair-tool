using System.Drawing;
using System.Runtime.InteropServices;

namespace WindowsRepairTool;

/// <summary>
/// Manual scaled PNG export for design review on a real 120%/144% display.
/// Not used in CI — see README and tools/Export-ReviewScreenshots.ps1.
/// </summary>
public static class ReviewScreenshotExport
{
    static readonly (int W, int H, bool MinimumOuter)[] Combos =
    {
        (860, 660, true),
        (980, 760, false)
    };

    static readonly int[] DefaultDpis = { 96, 120, 144 };

    [DllImport("user32.dll")]
    static extern IntPtr SetThreadDpiAwarenessContext(IntPtr dpiContext);

    static readonly IntPtr PerMonitorDpiV2 = (IntPtr)(-4);

    public static int Run(string outputDirectory, IEnumerable<int> dpis = null)
    {
        outputDirectory = Path.GetFullPath(outputDirectory);
        Directory.CreateDirectory(outputDirectory);
        var dpiList = (dpis ?? DefaultDpis).Distinct().OrderBy(d => d).ToArray();

        SetThreadDpiAwarenessContext(PerMonitorDpiV2);
        foreach (var (w, h, minimumOuter) in Combos)
        {
            foreach (var dpi in dpiList)
            {
                string sizeTag = minimumOuter ? $"minimum-{w}x{h}" : $"{w}x{h}";
                ExportOne(outputDirectory, sizeTag, w, h, dpi, minimumOuter, restart: true);
                ExportOne(outputDirectory, sizeTag, w, h, dpi, minimumOuter, restart: false);
            }
        }

        Console.WriteLine($"Wrote review screenshots under {outputDirectory}");
        return 0;
    }

    static void ExportOne(string dir, string sizeTag, int w, int h, int dpi, bool minimumOuter, bool restart)
    {
        using var form = new MainForm
        {
            ShowInTaskbar = false,
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-24000, -24000)
        };
        form.Show();
        if (minimumOuter)
            form.ConfigureTestMinimumOuter(w, h, dpi);
        else
            form.ConfigureTestViewport(w, h, dpi);
        form.RunLayoutPassForTest();

        if (restart)
        {
            var cleanup = form.GetCommandByTitle("Component Cleanup");
            var exp = ErrorExplainer.ExplainExitCode(unchecked((int)0x800F0806u));
            form.PreviewOutcomeForTest(cleanup, exp, "0:22:10", unchecked((int)0x800F0806u));
        }
        else
        {
            var restore = form.GetCommandByTitle("DISM RestoreHealth");
            var exp = ErrorExplainer.ExplainExitCode(unchecked((int)0x800F081Fu));
            form.PreviewOutcomeForTest(restore, exp, "1:05:00", unchecked((int)0x800F081Fu));
        }

        form.RunLayoutPassForTest();
        string suffix = restart ? "restart-needed" : "failure";
        string name = $"form-{sizeTag}-dpi{dpi}-{suffix}.png";
        string path = Path.Combine(dir, name);
        ClientScreenshotCapture.SaveClientPng(form, path);
        Console.WriteLine(name);
    }
}
