using Xunit;

namespace WindowsRepairTool.Tests;

public class ComponentStoreStateTests
{
    [Fact]
    public void Health_scan_healthy_sets_state()
    {
        var tracker = new ComponentStoreTracker();
        var exp = ErrorExplainer.ExplainDismHealthOutput("No component store corruption detected.", 0);
        tracker.ApplyHealthScan(exp);
        Assert.Equal(ComponentStoreState.Healthy, tracker.State);
    }

    [Fact]
    public void Health_scan_repairable_sets_state()
    {
        var tracker = new ComponentStoreTracker();
        var exp = ErrorExplainer.ExplainDismHealthOutput("The component store is repairable.", 0);
        tracker.ApplyHealthScan(exp);
        Assert.Equal(ComponentStoreState.Repairable, tracker.State);
    }

    [Fact]
    public void Restore_after_repairable_scan_becomes_repaired()
    {
        var tracker = new ComponentStoreTracker();
        tracker.ApplyHealthScan(ErrorExplainer.ExplainDismHealthOutput("The component store is repairable.", 0));
        tracker.ApplyRestore(ErrorExplainer.ExplainExitCode(0), 0, cancelled: false);
        Assert.Equal(ComponentStoreState.Repaired, tracker.State);
        Assert.True(ComponentStoreStateRules.ShouldShowRestoreSupplement(tracker.State));
    }

    [Fact]
    public void Restore_success_without_scan_is_healthy()
    {
        var tracker = new ComponentStoreTracker();
        tracker.ApplyRestore(ErrorExplainer.ExplainExitCode(0), 0, cancelled: false);
        Assert.Equal(ComponentStoreState.Healthy, tracker.State);
    }

    [Fact]
    public void Restore_failure_keeps_repairable()
    {
        var tracker = new ComponentStoreTracker();
        tracker.ApplyHealthScan(ErrorExplainer.ExplainDismHealthOutput("The component store is repairable.", 0));
        tracker.ApplyRestore(ErrorExplainer.ExplainExitCode(unchecked((int)0x800F081Fu)), unchecked((int)0x800F081Fu),
            cancelled: false);
        Assert.Equal(ComponentStoreState.Repairable, tracker.State);
    }
}
