namespace WindowsRepairTool;

public enum ComponentStoreState
{
    Unknown,
    Healthy,
    Repairable,
    Repaired,
    NotRepairable
}

/// <summary>Tracks DISM component-store health across CheckHealth, ScanHealth, and RestoreHealth.</summary>
public sealed class ComponentStoreTracker
{
    public ComponentStoreState State { get; private set; } = ComponentStoreState.Unknown;

    public void Reset() => State = ComponentStoreState.Unknown;

    public ComponentStoreState ApplyHealthScan(RepairResultExplanation explanation)
    {
        var next = ComponentStoreStateRules.FromHealthScan(explanation);
        if (next != ComponentStoreState.Unknown)
            State = next;
        return State;
    }

    public ComponentStoreState ApplyRestore(RepairResultExplanation explanation, int exitCode, bool cancelled)
    {
        if (cancelled)
            return State;
        State = ComponentStoreStateRules.AfterRestore(State, explanation, exitCode);
        return State;
    }

    public static bool IsHealthScanArgs(string args) => ErrorExplainer.IsDismHealthScan(args);

    public static bool IsRestoreArgs(string args) =>
        !string.IsNullOrEmpty(args) && args.Contains("RestoreHealth", StringComparison.OrdinalIgnoreCase);
}

public static class ComponentStoreStateRules
{
    public static ComponentStoreState FromHealthScan(RepairResultExplanation explanation)
    {
        if (explanation is not { IsKnown: true })
            return ComponentStoreState.Unknown;
        if (explanation.IsComponentStoreRepairableWarning)
            return ComponentStoreState.Repairable;
        if ((explanation.RawCode ?? "").Contains("cannot be repaired", StringComparison.OrdinalIgnoreCase)
            || (explanation.Reason ?? "").Contains("cannot be repaired", StringComparison.OrdinalIgnoreCase))
            return ComponentStoreState.NotRepairable;
        if (explanation.TreatAsSuccess
            && (explanation.RawCode ?? "").Contains("no component store corruption", StringComparison.OrdinalIgnoreCase))
            return ComponentStoreState.Healthy;
        return ComponentStoreState.Unknown;
    }

    public static ComponentStoreState AfterRestore(
        ComponentStoreState prior,
        RepairResultExplanation explanation,
        int exitCode)
    {
        if (!explanation.TreatAsSuccess || UiPresentation.IsRestartNeeded(explanation, exitCode))
            return prior;
        return prior switch
        {
            ComponentStoreState.Repairable => ComponentStoreState.Repaired,
            ComponentStoreState.NotRepairable => ComponentStoreState.NotRepairable,
            _ => ComponentStoreState.Healthy
        };
    }

    public static string ResolvedScanRowStatus => "Fixed";

    public static string ResolvedScanRowDetail => "Fixed by RestoreHealth";

    public static string RestorePanelSupplement =>
        "The component store corruption ScanHealth found was repaired.";

    public static bool ShouldShowRestoreSupplement(ComponentStoreState state) =>
        state == ComponentStoreState.Repaired;
}
