using System.Drawing;
using Xunit;

namespace WindowsRepairTool.Tests;

public class LayoutPlanTests
{
    static LayoutInputs SampleInputs() => new()
    {
        Padding = 12,
        IntroHeight = 20,
        SectionGap = 8,
        RowGridContentHeight = 288,
        LogMinHeight = 60,
        LogMaxHeight = 120,
        ResultContentHeight = 160,
        BottomBarHeight = 40
    };

    [Theory]
    [InlineData(844, 601, 60, 265, true)]
    [InlineData(980, 749, 185, 288, false)]
    [InlineData(1280, 900, 336, 288, false)]
    public void Compute_keeps_fixed_row_pitch_then_gives_all_slack_to_log(
        int clientW, int clientH, int expectLog, int expectRows, bool expectScroll)
    {
        var plan = LayoutPlan.Compute(new Size(clientW, clientH), SampleInputs());

        Assert.Equal(40, plan.BottomBar.Height);
        Assert.Equal(expectLog, plan.Log.Height);
        Assert.Equal(expectRows, plan.Rows.Height);
        Assert.Equal(expectScroll, plan.RowsScroll);
        Assert.Equal(clientH - 12, plan.BottomBar.Bottom);
        Assert.Equal(12, plan.Intro.Left);
        Assert.Equal(clientW - 24, plan.Intro.Width);

        Assert.True(plan.Rows.Top - plan.Intro.Bottom <= 16);
        Assert.True(plan.Log.Top - plan.Rows.Bottom <= 16);
        Assert.True(plan.Result.Top - plan.Log.Bottom <= 16);
        Assert.True(plan.BottomBar.Top - plan.Result.Bottom <= 16);

        if (!expectScroll)
            Assert.Equal(288, plan.Rows.Height);

        Assert.Equal(0, plan.ResultExtraPadding);
        Assert.Equal(160, plan.Result.Height);
    }

    [Fact]
    public void Short_client_shrinks_log_to_minimum_before_the_row_grid_scrolls()
    {
        var plan = LayoutPlan.Compute(new Size(844, 601), SampleInputs());
        Assert.Equal(60, plan.Log.Height);
        Assert.True(plan.Rows.Height < 288);
        Assert.True(plan.RowsScroll);
        Assert.Equal(160, plan.Result.Height);
        Assert.Equal(0, plan.ResultExtraPadding);
    }

    [Fact]
    public void Result_height_in_plan_equals_measured_content_height()
    {
        var inputs = SampleInputs() with { ResultContentHeight = 132 };
        int minStack = LayoutPlan.MinimumClientStackHeight(inputs);
        Assert.True(minStack <= 601, $"minimum stack {minStack} should fit 844x601 client for realistic done outcome");
        var plan = LayoutPlan.Compute(new Size(844, 601), inputs);
        Assert.Equal(132, plan.Result.Height);
        Assert.Equal(0, plan.ResultExtraPadding);
    }

    [Fact]
    public void Extra_slack_at_980_goes_to_log_not_taller_result_shell()
    {
        var plan = LayoutPlan.Compute(new Size(980, 749), SampleInputs());
        Assert.Equal(288, plan.Rows.Height);
        Assert.Equal(185, plan.Log.Height);
        Assert.Equal(0, plan.ResultExtraPadding);
        Assert.Equal(160, plan.Result.Height);
        Assert.False(plan.RowsScroll);
    }
}
