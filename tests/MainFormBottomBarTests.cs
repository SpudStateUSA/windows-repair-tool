using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using Xunit;

namespace WindowsRepairTool.Layout.Tests;

public class MainFormBottomBarTests
{
    [Fact]
    public void Bottom_bar_buttons_invoke_click_handlers()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = CreateShownForm();
        form.AppendSessionLogForTest("line one");
        form.AppendSessionLogForTest("line two");

        string saved = null;
        form.CopySessionLogForTest = _ => { };
        form.TrySaveSessionLogForTest = text =>
        {
            saved = text;
            return true;
        };

        var copy = FindBottomButton(form, "Copy log");
        ClickButtonForTest(copy);
        Assert.Contains("line one", form.LastCopiedSessionLogForTest, StringComparison.Ordinal);
        Assert.Contains("line two", form.LastCopiedSessionLogForTest, StringComparison.Ordinal);

        var save = FindBottomButton(form, "Save log…");
        ClickButtonForTest(save);
        Assert.NotNull(saved);
        Assert.Contains("line one", saved, StringComparison.Ordinal);

        var clear = FindBottomButton(form, "Clear log");
        ClickButtonForTest(clear);
        Assert.Equal("", form.OutputBoxForTest.Text.Trim());
    }

    [Fact]
    public void Every_bottom_bar_button_does_something_when_clicked()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var form = CreateShownForm();
        form.AppendSessionLogForTest("probe");
        form.CopySessionLogForTest = _ => { };
        form.TrySaveSessionLogForTest = _ => true;

        foreach (var button in BottomButtons(form))
        {
            switch (button.Text)
            {
                case "Copy log":
                    ClickButtonForTest(button);
                    Assert.Contains("probe", form.LastCopiedSessionLogForTest, StringComparison.Ordinal);
                    break;
                case "Save log…":
                    bool saved = false;
                    form.TrySaveSessionLogForTest = _ =>
                    {
                        saved = true;
                        return true;
                    };
                    ClickButtonForTest(button);
                    Assert.True(saved);
                    form.TrySaveSessionLogForTest = _ => true;
                    break;
                case "Clear log":
                    ClickButtonForTest(button);
                    Assert.Equal("", form.OutputBoxForTest.Text.Trim());
                    form.AppendSessionLogForTest("probe");
                    break;
                case "Cancel":
                    ClickButtonForTest(button);
                    break;
                default:
                    Assert.Fail($"Unexpected bottom bar button: {button.Text}");
                    break;
            }
        }
    }

    static MainForm CreateShownForm()
    {
        var form = new MainForm
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-24000, -24000),
            ShowInTaskbar = false
        };
        form.Show();
        form.CreateControl();
        return form;
    }

    static IEnumerable<Button> BottomButtons(MainForm form) =>
        form.BottomBarForTest.Controls.OfType<Button>();

    static Button FindBottomButton(MainForm form, string text) =>
        BottomButtons(form).First(b => b.Text == text);

    static void ClickButtonForTest(Button button)
    {
        var onClick = typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(onClick);
        onClick!.Invoke(button, new object[] { EventArgs.Empty });
    }
}
