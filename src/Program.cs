using System.Runtime.InteropServices;
using System.Text;

namespace WindowsRepairTool;

static class Program
{
    [DllImport("kernel32.dll")]
    static extern bool AllocConsole();

    [STAThread]
    static int Main(string[] args)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        if (args.Length >= 2 && string.Equals(args[0], "--review-screenshots", StringComparison.OrdinalIgnoreCase))
        {
            AllocConsole();
            ApplicationConfiguration.Initialize();
            return ReviewScreenshotExport.Run(args[1]);
        }

        if (args.Length > 0 && (args[0] is "-h" or "--help"))
        {
            Console.WriteLine("Usage:");
            Console.WriteLine("  WindowsRepairTool.exe");
            Console.WriteLine("  WindowsRepairTool.exe --review-screenshots <output-directory>");
            Console.WriteLine("    Export layout review PNGs (fake outcomes only, no repairs). Run on a real");
            Console.WriteLine("    120%/144% scaled display; not used in CI.");
            return 0;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
        return 0;
    }
}
