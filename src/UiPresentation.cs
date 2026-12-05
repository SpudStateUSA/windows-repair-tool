using System.Drawing;

namespace WindowsRepairTool;

public static class UiPresentation
{
    public const int StatusColumnLogicalWidth = 110;
    public const int RowPitchLogicalPx = 48;
    public const int StatusTimeOffsetLogicalPx = 8;

    public static readonly Color RowBandBase = SystemColors.Window;
    public static readonly Color RowBandLight = Color.FromArgb(0xF7, 0xF7, 0xF7);
    public static readonly Color RowDividerColor = Color.FromArgb(0xE1, 0xE1, 0xE1);
    public static readonly Color StatusNotRunForeColor = Color.FromArgb(0x6E, 0x6E, 0x6E);
    public static readonly Color StatusRunningForeColor = Color.FromArgb(0, 99, 177);
    public static readonly Color StatusDoneForeColor = Color.FromArgb(0x10, 0x7C, 0x10);

    /// <summary>WCAG 1.4.11 non-text contrast on white (~3.2:1).</summary>
    public static readonly Color CommandButtonBorderColor = Color.FromArgb(0x8A, 0x8A, 0x8A);

    public static readonly Color DescriptionForeColor = Color.FromArgb(0x59, 0x59, 0x59);
    public static readonly Color FailureForeColor = Color.FromArgb(0xC4, 0x2B, 0x1C);
    public static readonly Color RestartForeColor = Color.FromArgb(0x9D, 0x5D, 0x00);
    public static readonly Color SuccessForeColor = StatusDoneForeColor;

    public static Font StatusFontForSummary(string summary, Font baseFont)
    {
        bool emph = !string.Equals(summary, "Not run", StringComparison.OrdinalIgnoreCase);
        return emph ? new Font(baseFont.FontFamily, baseFont.Size, FontStyle.Bold, baseFont.Unit) : baseFont;
    }

    public static Color StatusForeColorForSummary(string summary, Color outcomeColor)
    {
        if (string.Equals(summary, "Not run", StringComparison.OrdinalIgnoreCase))
            return StatusNotRunForeColor;
        if (summary.StartsWith("Running", StringComparison.OrdinalIgnoreCase))
            return StatusRunningForeColor;
        if (string.Equals(summary, "Done", StringComparison.OrdinalIgnoreCase)
            || string.Equals(summary, "Fixed", StringComparison.OrdinalIgnoreCase))
            return StatusDoneForeColor;
        return outcomeColor;
    }

    public static string FormatOutcomeMetaLine(int exitCode, string elapsed)
    {
        string code = exitCode == 0 ? "0" : $"0x{unchecked((uint)exitCode):X8}";
        string t = (elapsed ?? "").Trim();
        return string.IsNullOrEmpty(t) ? $"Exit code {code}" : $"Exit code {code}   ·   Took {t}";
    }

    public static (string Summary, Color Color) StatusPresentation(RepairResultExplanation explanation, int exitCode, bool cancelled)
    {
        if (cancelled)
            return ("Cancelled", Color.DarkOrange);
        if (IsRestartNeeded(explanation, exitCode))
            return ("Restart needed", RestartForeColor);
        if (explanation.IsComponentStoreRepairableWarning)
            return ("Repairable", RestartForeColor);
        if (explanation.IsKnown && explanation.TreatAsSuccess)
            return ("Done", SuccessForeColor);
        return ("Failed", FailureForeColor);
    }

    /// <summary>Result-panel title word. Failure keeps the longer phrase; the status column stays short.</summary>
    public static string OutcomeTitleText(RepairResultExplanation explanation, int exitCode, bool cancelled)
    {
        if (cancelled)
            return "Cancelled";
        if (IsRestartNeeded(explanation, exitCode))
            return "Restart needed";
        if (explanation.IsComponentStoreRepairableWarning)
            return "Repairable";
        if (explanation.IsKnown && explanation.TreatAsSuccess)
            return "Done";
        return "Couldn't repair";
    }

    /// <summary>Higher = worse for default result panel after runs (failure &gt; restart &gt; success).</summary>
    public static int OutcomeSeverity(RepairResultExplanation explanation, int exitCode, bool cancelled)
    {
        if (cancelled)
            return 3;
        if (IsRestartNeeded(explanation, exitCode))
            return 2;
        if (explanation.IsComponentStoreRepairableWarning)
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
