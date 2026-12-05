using System.Runtime.CompilerServices;

namespace WindowsRepairTool.Layout.Tests;

internal static class LayoutTestStartup
{
    [ModuleInitializer]
    internal static void EnsureApplicationConfiguration()
    {
        if (OperatingSystem.IsWindows())
            ApplicationConfiguration.Initialize();
    }
}
