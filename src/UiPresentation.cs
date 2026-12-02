using System.Drawing;

namespace WindowsRepairTool;

public static class UiPresentation
{
    /// <summary>WCAG 1.4.11 non-text contrast on white (~3.2:1).</summary>
    public static readonly Color CommandButtonBorderColor = Color.FromArgb(0x8A, 0x8A, 0x8A);

    public static readonly Color DescriptionForeColor = Color.FromArgb(0x59, 0x59, 0x59);
    public static readonly Color FailureForeColor = Color.FromArgb(0xC4, 0x2B, 0x1C);
    public static readonly Color RestartForeColor = Color.FromArgb(0x9D, 0x5D, 0x00);
    public static readonly Color SuccessForeColor = Color.FromArgb(34, 139, 34);

    public static (string Summary, Color Color) StatusPresentation(RepairResultExplanation explanation, int exitCode, bool cancelled)
    {
        if (cancelled)
            return ("Cancelled", Color.DarkOrange);
        if (IsRestartNeeded(explanation, exitCode))
            return ("Restart needed", RestartForeColor);
        if (!explanation.IsKnown)
            return ("Couldn't repair", FailureForeColor);
        if (explanation.TreatAsSuccess)
            return ("Done", SuccessForeColor);
        return ("Couldn't repair", FailureForeColor);
    }

    /// <summary>Higher = worse for default result panel after runs (failure &gt; restart &gt; success).</summary>
    public static int OutcomeSeverity(RepairResultExplanation explanation, int exitCode, bool cancelled)
    {
        if (cancelled)
            return 3;
        if (IsRestartNeeded(explanation, exitCode))
            return 2;
        if (!explanation.IsKnown || !explanation.TreatAsSuccess)
            return 3;
        return 1;
    }

    public static bool IsRestartNeeded(RepairResultExplanation explanation, int exitCode)
    {
        if (exitCode == 3010 || exitCode == 1641)
            return true;
        uint u = unchecked((uint)exitCode);
        if (u == 0x800F0806u)
            return true;
        string raw = explanation.RawCode ?? "";
        if (raw.Contains("pending restart", StringComparison.OrdinalIgnoreCase))
            return true;
        if ((explanation.Reason ?? "").Contains("restart is already pending", StringComparison.OrdinalIgnoreCase))
            return true;
        if ((explanation.Reason ?? "").Contains("restart is needed", StringComparison.OrdinalIgnoreCase) && explanation.TreatAsSuccess)
            return true;
        return false;
    }

    /// <summary>Hex-only exit for the status column; full <see cref="ErrorExplainer.FormatRawCode"/> stays in the result panel.</summary>
    public static double RelativeLuminance(Color c)
    {
        static double Chan(int v)
        {
            double s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Chan(c.R) + 0.7152 * Chan(c.G) + 0.0722 * Chan(c.B);
    }

    public static double ContrastRatio(Color foreground, Color background)
    {
        double l1 = RelativeLuminance(foreground);
        double l2 = RelativeLuminance(background);
        double lighter = Math.Max(l1, l2);
        double darker = Math.Min(l1, l2);
        return (lighter + 0.05) / (darker + 0.05);
    }

    public static string StatusColumnHexCode(int exitCode, RepairResultExplanation explanation)
    {
        if (exitCode != 0)
            return $"0x{unchecked((uint)exitCode):X8}";
        var raw = explanation.RawCode ?? "";
        var m = System.Text.RegularExpressions.Regex.Match(raw, @"\b0x([0-9A-Fa-f]+)\b");
        return m.Success ? "0x" + m.Groups[1].Value.ToUpperInvariant() : "";
    }
}