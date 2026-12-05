using System.Text;
using Xunit;

namespace WindowsRepairTool.Tests;

public class ErrorExplainerTests
{
    static readonly (int Code, bool Success, string Reason, string Next)[] HResultExpectations =
    {
        (unchecked((int)0x800F0806u), false, "A restart is already pending on this PC.", "Choose Restart (not Shut down), then run this check again."),
        (unchecked((int)0x800F081Fu), false, "Windows could not find repair source files on this PC.", "Use Windows Update or a Windows install disc as the repair source."),
        (unchecked((int)0x800F0906u), false, "Repair files could not be downloaded.", "Check your internet connection and that Windows Update can run."),
        (unchecked((int)0x800F0907u), false, "Group Policy blocked optional component repair.", "Review optional-features and repair policies with your administrator."),
        (unchecked((int)0x800F0922u), false, "A repair update could not finish, often because the recovery partition is too small.", "Free space on the recovery or system reserved partition, then retry updates or RestoreHealth."),
        (unchecked((int)0x800F0950u), false, "A component change you requested could not be completed.", "Install the latest Windows updates, then run RestoreHealth again."),
        (unchecked((int)0x8007000Eu), false, "The system ran out of memory or resources.", "Close other apps, restart, then run the check again."),
        (unchecked((int)0x80070005u), false, "Access was denied.", "Close the app, right-click it, and run as administrator."),
        (unchecked((int)0x800706BEu), false, "A Windows service call failed unexpectedly.", "Restart the PC, then confirm Windows Update and related services are running."),
        (unchecked((int)0x8007045Du), false, "The disk reported an I/O error.", "Run CHKDSK, check drive health in Disk Management or your PC vendor tools."),
        (unchecked((int)0x800F0831u), false, "A required update package is missing from the component store.", "Install earlier cumulative updates you may have skipped, then the latest one, and run RestoreHealth."),
    };

    [Theory]
    [MemberData(nameof(HResultSignedDecimalPairs))]
    public void HResult_maps_hex_and_signed_decimal(int signed, uint unsigned, string hexFragment)
    {
        var a = ErrorExplainer.ExplainExitCode(signed);
        var b = ErrorExplainer.ExplainExitCode(unchecked((int)unsigned));
        Assert.True(a.IsKnown);
        Assert.Equal(a.Reason, b.Reason);
        Assert.Equal(a.NextStep, b.NextStep);
        Assert.Contains(hexFragment, a.RawCode, StringComparison.OrdinalIgnoreCase);
    }

    public static TheoryData<int, uint, string> HResultSignedDecimalPairs()
    {
        var data = new TheoryData<int, uint, string>();
        foreach (var row in HResultExpectations)
        {
            uint u = unchecked((uint)row.Code);
            data.Add(row.Code, u, u.ToString("X8"));
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(HResultExpectationRows))]
    public void HResult_reason_and_success_locked(int code, bool success, string reason, string next)
    {
        var exp = ErrorExplainer.ExplainExitCode(code);
        Assert.True(exp.IsKnown);
        Assert.Equal(success, exp.TreatAsSuccess);
        Assert.Equal(reason, exp.Reason);
        Assert.Equal(next, exp.NextStep);
    }

    public static TheoryData<int, bool, string, string> HResultExpectationRows()
    {
        var data = new TheoryData<int, bool, string, string>();
        foreach (var row in HResultExpectations)
            data.Add(row.Code, row.Success, row.Reason, row.Next);
        return data;
    }

    [Fact]
    public void Exit_zero_is_success()
    {
        var exp = ErrorExplainer.ExplainExitCode(0);
        Assert.True(exp.TreatAsSuccess);
        Assert.True(exp.IsKnown);
        Assert.Equal("Completed successfully.", exp.Reason);
        Assert.Equal("", exp.NextStep);
        Assert.Contains("exit 0", exp.RawCode);
    }

    [Fact]
    public void Exit_3010_is_success_needs_reboot()
    {
        var exp = ErrorExplainer.ExplainExitCode(3010);
        Assert.True(exp.TreatAsSuccess);
        Assert.True(exp.IsKnown);
        Assert.Equal("Finished, but a restart is needed to complete it.", exp.Reason);
        Assert.Contains("Restart", exp.NextStep);
    }

    [Fact]
    public void Exit_1639_is_invalid_command_line_not_success()
    {
        var exp = ErrorExplainer.ExplainExitCode(1639);
        Assert.True(exp.IsKnown);
        Assert.False(exp.TreatAsSuccess);
        Assert.Equal("The command line or switches were not valid.", exp.Reason);
        Assert.Equal("Use the built-in button in this tool; see the log if you run commands yourself.", exp.NextStep);
    }

    [Fact]
    public void Exit_1641_is_success_restart_started()
    {
        var exp = ErrorExplainer.ExplainExitCode(1641);
        Assert.True(exp.IsKnown);
        Assert.True(exp.TreatAsSuccess);
        Assert.Equal("The repair finished and Windows started a restart.", exp.Reason);
        Assert.Equal("Let the restart complete, then open this tool again if you still need checks.", exp.NextStep);
    }

    [Theory]
    [InlineData(87, false, "The command line or option was not valid.")]
    [InlineData(50, false, "This operation is not supported in the current state.")]
    public void Dism_common_win32_codes_locked(int code, bool success, string reason)
    {
        var exp = ErrorExplainer.ExplainExitCode(code);
        Assert.True(exp.IsKnown);
        Assert.Equal(success, exp.TreatAsSuccess);
        Assert.Equal(reason, exp.Reason);
    }

    [Fact]
    public void Win32_1726_service_failure_locked()
    {
        var exp = ErrorExplainer.ExplainExitCode(1726);
        Assert.True(exp.IsKnown);
        Assert.False(exp.TreatAsSuccess);
        Assert.Equal("A Windows service call failed.", exp.Reason);
        Assert.Equal("Restart the PC or start stalled Windows services, then try again.", exp.NextStep);
    }

    [Theory]
    [InlineData(0, true, "The online scan found no file system problems.", "")]
    [InlineData(1, true, "The online scan fixed file system problems it could.", "Restart if Windows prompts you, then run DISM RestoreHealth and SFC if issues remain.")]
    [InlineData(2, true, "Disk cleanup ran or was skipped because the scan did not request it.", "No action needed unless you still see disk errors. You can run a deeper chkdsk if you want.")]
    [InlineData(3, false, "The online scan found errors that need an offline repair.", "Run chkdsk /spotfix or chkdsk /f, then restart when Windows asks.")]
    public void Chkdsk_online_scan_exit_codes(int code, bool success, string reason, string next)
    {
        var exp = ErrorExplainer.ExplainChkdsk(code);
        Assert.True(exp.IsKnown);
        Assert.Equal(success, exp.TreatAsSuccess);
        Assert.Equal(reason, exp.Reason);
        Assert.Equal(next, exp.NextStep);
    }

    [Fact]
    public void Chkdsk_unknown_falls_back()
    {
        var exp = ErrorExplainer.ExplainChkdsk(99);
        Assert.False(exp.IsKnown);
    }

    [Fact]
    public void Dism_repairable_with_exit_zero_is_not_generic_success()
    {
        const string output = "The component store is repairable.";
        var exp = ErrorExplainer.Explain(RepairToolKind.Dism, 0, output, "/Online /Cleanup-Image /ScanHealth");
        Assert.True(exp.IsKnown);
        Assert.False(exp.TreatAsSuccess);
        Assert.Equal("Found repairable problems — run RestoreHealth", exp.Reason);
        Assert.True(exp.IsComponentStoreRepairableWarning);
        Assert.Equal("Run DISM RestoreHealth in this tool.", exp.NextStep);
    }

    [Fact]
    public void Dism_no_corruption_locked()
    {
        var exp = ErrorExplainer.ExplainDismHealthOutput("No component store corruption detected.", 0);
        Assert.True(exp.TreatAsSuccess);
        Assert.Equal("No component store corruption was detected.", exp.Reason);
        Assert.Equal("", exp.NextStep);
    }

    [Fact]
    public void Dism_cannot_be_repaired_locked()
    {
        var exp = ErrorExplainer.ExplainDismHealthOutput("The component store is corrupted and cannot be repaired.", 0);
        Assert.False(exp.TreatAsSuccess);
        Assert.Equal("Component store corruption was found and cannot be repaired automatically.", exp.Reason);
        Assert.Contains("Install Windows", exp.NextStep);
    }

    [Theory]
    [InlineData("Windows Resource Protection did not find any integrity violations.", true, "No protected system files were corrupted.", "")]
    [InlineData("Windows Resource Protection found corrupt files and successfully repaired them.", true, "Corrupted files were found and repaired.", "Restart if Windows asks you to, then run SFC once more to confirm.")]
    [InlineData("Windows Resource Protection found corrupt files but was unable to fix some of them.", false, "Some corrupted files could not be repaired.", "Run DISM RestoreHealth, restart, then run SFC again.")]
    [InlineData("Windows Resource Protection could not perform the requested operation.", false, "SFC could not run the scan.", "Restart the PC or try Safe Mode, then run SFC again.")]
    [InlineData("There is a system repair pending which requires reboot to complete.", false, "A repair is waiting for a restart to finish.", "Restart (not Shut down), then run SFC again.")]
    public void Sfc_output_parsing_locked(string line, bool success, string reason, string next)
    {
        var exp = ErrorExplainer.ExplainSfcOutput(line);
        Assert.True(exp.IsKnown);
        Assert.Equal(success, exp.TreatAsSuccess);
        Assert.Equal(reason, exp.Reason);
        Assert.Equal(next, exp.NextStep);
        Assert.StartsWith("SFC:", exp.RawCode);
    }

    [Fact]
    public void Sfc_output_handles_null_padded_utf16_sample()
    {
        var utf16 = Encoding.Unicode.GetBytes("Windows Resource Protection did not find any integrity violations.");
        var withNulls = new StringBuilder();
        foreach (var b in utf16)
        {
            withNulls.Append((char)b);
            if (b != 0) withNulls.Append('\0');
        }
        var exp = ErrorExplainer.ExplainSfcOutput(withNulls.ToString());
        Assert.True(exp.IsKnown);
        Assert.True(exp.TreatAsSuccess);
        Assert.Equal("No protected system files were corrupted.", exp.Reason);
    }

    [Fact]
    public void Unknown_exit_preserves_fallback_shape()
    {
        var exp = ErrorExplainer.ExplainExitCode(424242);
        Assert.False(exp.IsKnown);
        Assert.Contains("424242", exp.RawCode);
        Assert.Contains("problems", exp.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Explain_prefers_sfc_text_over_exit_code()
    {
        var exp = ErrorExplainer.Explain(RepairToolKind.Sfc, 1,
            "Windows Resource Protection did not find any integrity violations.");
        Assert.True(exp.IsKnown);
        Assert.True(exp.TreatAsSuccess);
        Assert.Equal("SFC: no integrity violations", exp.RawCode);
    }
}
