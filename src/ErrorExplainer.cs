using System.Text;
using System.Text.RegularExpressions;

namespace WindowsRepairTool;

public enum RepairToolKind
{
    Generic,
    Dism,
    Sfc,
    Chkdsk
}

public sealed class RepairResultExplanation
{
    public bool TreatAsSuccess { get; init; }
    public string Reason { get; init; } = "";
    public string NextStep { get; init; } = "";
    public string RawCode { get; init; } = "";
    public bool IsKnown { get; init; }
    public bool IsComponentStoreRepairableWarning { get; init; }
}

public static class ErrorExplainer
{
    public const int StatusColumnWidthPx = 110;

    static readonly Dictionary<uint, (string Reason, string Next, bool Success)> HResultMap = new()
    {
        [0x00000000u] = ("Completed successfully.", "", true),
        [0x00000BC2u] = ("Finished, but a restart is needed to complete it.", "Use Restart (not Shut down), then run this check again if needed.", true), // 3010
        [0x800F0806u] = ("A restart is already pending on this PC.", "Choose Restart (not Shut down), then run this check again.", false),
        [0x800F081Fu] = ("Windows could not find repair source files on this PC.", "Use Windows Update or a Windows install disc as the repair source.", false),
        [0x800F0906u] = ("Repair files could not be downloaded.", "Check your internet connection and that Windows Update can run.", false),
        [0x800F0907u] = ("Group Policy blocked optional component repair.", "Review optional-features and repair policies with your administrator.", false),
        [0x800F0922u] = ("A repair update could not finish, often because the recovery partition is too small.", "Free space on the recovery or system reserved partition, then retry updates or RestoreHealth.", false),
        [0x800F0950u] = ("A component change you requested could not be completed.", "Install the latest Windows updates, then run RestoreHealth again.", false),
        [0x8007000Eu] = ("The system ran out of memory or resources.", "Close other apps, restart, then run the check again.", false),
        [0x80070005u] = ("Access was denied.", "Close the app, right-click it, and run as administrator.", false),
        [0x800706BEu] = ("A Windows service call failed unexpectedly.", "Restart the PC, then confirm Windows Update and related services are running.", false),
        [0x8007045Du] = ("The disk reported an I/O error.", "Run CHKDSK, check drive health in Disk Management or your PC vendor tools.", false),
        [0x800F0831u] = ("A required update package is missing from the component store.", "Install earlier cumulative updates you may have skipped, then the latest one, and run RestoreHealth.", false),
        [0x00000057u] = ("The command line or option was not valid.", "Do not change the built-in command; if this persists, check for system corruption.", false), // 87
        [0x00000032u] = ("This operation is not supported in the current state.", "Try RestoreHealth or a newer Windows build; see the log for details.", false), // 50
        [0x00000667u] = ("The command line or switches were not valid.", "Use the built-in button in this tool; see the log if you run commands yourself.", false), // 1639
        [0x00000669u] = ("The repair finished and Windows started a restart.", "Let the restart complete, then open this tool again if you still need checks.", true), // 1641
        [0x000006BEu] = ("A Windows service call failed.", "Restart the PC or start stalled Windows services, then try again.", false), // 1726
    };

    static readonly Regex SfcNoViolations = new(@"did not find any integrity violations", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex SfcRepaired = new(@"found corrupt files and successfully repaired them", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex SfcCouldNotRepair = new(@"found corrupt files but was unable to fix some", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex SfcCouldNotRun = new(@"could not (?:perform|start) the requested operation|couldn't (?:perform|run)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex SfcPendingRestart = new(@"(?:repair|pending).*(?:restart|reboot)|pending.*repair", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    static readonly Regex DismNoCorruption = new(@"No component store corruption detected", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex DismRepairable = new(@"component store is repairable", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex DismCannotRepair = new(@"component store (?:is corrupted and )?cannot be repaired|corruption was detected but could not be repaired", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static RepairToolKind Classify(string exe, string args)
    {
        if (exe.Equals("sfc.exe", StringComparison.OrdinalIgnoreCase)) return RepairToolKind.Sfc;
        if (exe.Equals("chkdsk.exe", StringComparison.OrdinalIgnoreCase)) return RepairToolKind.Chkdsk;
        if (exe.Equals("dism.exe", StringComparison.OrdinalIgnoreCase)) return RepairToolKind.Dism;
        return RepairToolKind.Generic;
    }

    public static bool IsDismHealthScan(string args)
    {
        if (string.IsNullOrEmpty(args)) return false;
        return args.Contains("CheckHealth", StringComparison.OrdinalIgnoreCase)
            || args.Contains("ScanHealth", StringComparison.OrdinalIgnoreCase);
    }

    public static RepairResultExplanation Explain(RepairToolKind kind, int exitCode, string capturedOutput, string args = "")
    {
        if (kind == RepairToolKind.Dism && IsDismHealthScan(args))
        {
            var dism = ExplainDismHealthOutput(capturedOutput, exitCode);
            if (dism.IsKnown) return dism;
        }

        if (kind == RepairToolKind.Sfc)
        {
            var fromText = ExplainSfcOutput(capturedOutput);
            if (fromText.IsKnown) return fromText;
        }

        if (kind == RepairToolKind.Chkdsk)
            return ExplainChkdsk(exitCode);

        return ExplainExitCode(exitCode);
    }

    public static RepairResultExplanation ExplainExitCode(int exitCode)
    {
        uint key = unchecked((uint)exitCode);
        if (HResultMap.TryGetValue(key, out var mapped))
        {
            return new RepairResultExplanation
            {
                TreatAsSuccess = mapped.Success,
                Reason = mapped.Reason,
                NextStep = mapped.Next,
                RawCode = FormatRawCode(exitCode),
                IsKnown = true
            };
        }

        return Unknown(exitCode);
    }

    public static RepairResultExplanation ExplainDismHealthOutput(string output, int exitCode)
    {
        string text = NormalizeToolText(output);
        if (string.IsNullOrWhiteSpace(text))
            return new RepairResultExplanation { IsKnown = false };

        if (DismCannotRepair.IsMatch(text))
        {
            return new RepairResultExplanation
            {
                TreatAsSuccess = false,
                Reason = "Component store corruption was found and cannot be repaired automatically.",
                NextStep = "Install Windows from install media or a repair image, or seek hands-on support.",
                RawCode = "DISM: component store cannot be repaired",
                IsKnown = true
            };
        }

        if (DismRepairable.IsMatch(text))
        {
            return new RepairResultExplanation
            {
                TreatAsSuccess = false,
                Reason = "Found repairable problems — run RestoreHealth",
                NextStep = "Run DISM RestoreHealth in this tool.",
                RawCode = exitCode == 0 ? "DISM: component store is repairable (exit 0)" : FormatRawCode(exitCode),
                IsKnown = true,
                IsComponentStoreRepairableWarning = true
            };
        }

        if (DismNoCorruption.IsMatch(text))
        {
            return new RepairResultExplanation
            {
                TreatAsSuccess = true,
                Reason = "No component store corruption was detected.",
                NextStep = "",
                RawCode = exitCode == 0 ? "DISM: no component store corruption (exit 0)" : FormatRawCode(exitCode),
                IsKnown = true
            };
        }

        return new RepairResultExplanation { IsKnown = false };
    }

    public static RepairResultExplanation ExplainChkdsk(int exitCode)
    {
        return exitCode switch
        {
            0 => new RepairResultExplanation
            {
                TreatAsSuccess = true,
                Reason = "The online scan found no file system problems.",
                NextStep = "",
                RawCode = FormatRawCode(exitCode),
                IsKnown = true
            },
            1 => new RepairResultExplanation
            {
                TreatAsSuccess = true,
                Reason = "The online scan fixed file system problems it could.",
                NextStep = "Restart if Windows prompts you, then run DISM RestoreHealth and SFC if issues remain.",
                RawCode = FormatRawCode(exitCode),
                IsKnown = true
            },
            2 => new RepairResultExplanation
            {
                TreatAsSuccess = true,
                Reason = "Disk cleanup ran or was skipped because the scan did not request it.",
                NextStep = "No action needed unless you still see disk errors. You can run a deeper chkdsk if you want.",
                RawCode = FormatRawCode(exitCode),
                IsKnown = true
            },
            3 => new RepairResultExplanation
            {
                TreatAsSuccess = false,
                Reason = "The online scan found errors that need an offline repair.",
                NextStep = "Run chkdsk /spotfix or chkdsk /f, then restart when Windows asks.",
                RawCode = FormatRawCode(exitCode),
                IsKnown = true
            },
            _ => Unknown(exitCode)
        };
    }

    public static RepairResultExplanation ExplainSfcOutput(string output)
    {
        string text = NormalizeToolText(output);
        if (string.IsNullOrWhiteSpace(text))
            return new RepairResultExplanation { IsKnown = false };

        if (SfcNoViolations.IsMatch(text))
        {
            return new RepairResultExplanation
            {
                TreatAsSuccess = true,
                Reason = "No protected system files were corrupted.",
                NextStep = "",
                RawCode = "SFC: no integrity violations",
                IsKnown = true
            };
        }

        if (SfcRepaired.IsMatch(text))
        {
            return new RepairResultExplanation
            {
                TreatAsSuccess = true,
                Reason = "Corrupted files were found and repaired.",
                NextStep = "Restart if Windows asks you to, then run SFC once more to confirm.",
                RawCode = "SFC: found corrupt files and repaired",
                IsKnown = true
            };
        }

        if (SfcCouldNotRepair.IsMatch(text))
        {
            return new RepairResultExplanation
            {
                TreatAsSuccess = false,
                Reason = "Some corrupted files could not be repaired.",
                NextStep = "Run DISM RestoreHealth, restart, then run SFC again.",
                RawCode = "SFC: found corrupt files, could not repair all",
                IsKnown = true
            };
        }

        if (SfcCouldNotRun.IsMatch(text))
        {
            return new RepairResultExplanation
            {
                TreatAsSuccess = false,
                Reason = "SFC could not run the scan.",
                NextStep = "Restart the PC or try Safe Mode, then run SFC again.",
                RawCode = "SFC: could not perform the requested operation",
                IsKnown = true
            };
        }

        if (SfcPendingRestart.IsMatch(text))
        {
            return new RepairResultExplanation
            {
                TreatAsSuccess = false,
                Reason = "A repair is waiting for a restart to finish.",
                NextStep = "Restart (not Shut down), then run SFC again.",
                RawCode = "SFC: repair pending restart",
                IsKnown = true
            };
        }

        return new RepairResultExplanation { IsKnown = false };
    }

    static string NormalizeToolText(string output) => output?.Replace("\0", "", StringComparison.Ordinal) ?? "";

    /// <summary>Every cataloged reason/next pair shown in the UI (for layout verification).</summary>
    public static IEnumerable<RepairResultExplanation> AllCatalogedExplanations()
    {
        foreach (var key in HResultMap.Keys)
            yield return ExplainExitCode(unchecked((int)key));

        for (int i = 0; i <= 3; i++)
            yield return ExplainChkdsk(i);

        yield return ExplainSfcOutput("Windows Resource Protection did not find any integrity violations.");
        yield return ExplainSfcOutput("Windows Resource Protection found corrupt files and successfully repaired them.");
        yield return ExplainSfcOutput("Windows Resource Protection found corrupt files but was unable to fix some of them.");
        yield return ExplainSfcOutput("Windows Resource Protection could not perform the requested operation.");
        yield return ExplainSfcOutput("There is a system repair pending which requires reboot to complete.");

        yield return ExplainDismHealthOutput("No component store corruption detected.", 0);
        yield return ExplainDismHealthOutput("The component store is repairable.", 0);
        yield return ExplainDismHealthOutput("The component store is corrupted and cannot be repaired.", 0);

        yield return Unknown(424242);
    }

    public static int CountDistinctMappedOutcomes()
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var key in HResultMap.Keys)
            set.Add("hresult:" + key.ToString("X8"));
        for (int i = 0; i <= 3; i++)
            set.Add("chkdsk:" + i);
        set.Add("sfc:no-violations");
        set.Add("sfc:repaired");
        set.Add("sfc:could-not-repair");
        set.Add("sfc:could-not-run");
        set.Add("sfc:pending-restart");
        set.Add("dism:no-corruption");
        set.Add("dism:repairable");
        set.Add("dism:cannot-repair");
        set.Add("unknown");
        return set.Count;
    }

    static RepairResultExplanation Unknown(int exitCode)
    {
        return new RepairResultExplanation
        {
            TreatAsSuccess = false,
            Reason = "The check reported problems or could not finish cleanly.",
            NextStep = "",
            RawCode = FormatRawCode(exitCode),
            IsKnown = false
        };
    }

    public static string FormatRawCode(int exitCode)
    {
        if (exitCode == 0) return "exit 0";
        uint u = unchecked((uint)exitCode);
        if (exitCode > 0 && exitCode < 0x10000)
            return $"exit {exitCode}";
        return $"exit 0x{u:X8} ({exitCode})";
    }
}
