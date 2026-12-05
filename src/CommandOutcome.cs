using System.Drawing;

namespace WindowsRepairTool;

public sealed class CommandOutcome
{
    public RepairResultExplanation Explanation { get; init; }
    public int ExitCode { get; init; }
    public string Elapsed { get; init; } = "";
    public string Summary { get; init; } = "";
    public Color StatusColor { get; init; }
    public string Reason { get; init; } = "";
    public string NextStep { get; init; } = "";
    public string RawCode { get; init; } = "";

    public bool IsFailure =>
        Explanation is { IsKnown: true, TreatAsSuccess: false }
        || Explanation is { IsKnown: false };
}
