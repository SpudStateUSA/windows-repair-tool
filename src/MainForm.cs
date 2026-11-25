using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace WindowsRepairTool;

public sealed class RepairCommand
{
    public string Title;
    public string Exe;          // file name inside System32
    public string Args;
    public string Description;
    public Button RunButton;
    public ProgressBar Bar;
    public Label Status;
    public Label StatusNext;
    public Label StatusElapsed;
    public Label StatusCode;
    public readonly StringBuilder OutputCapture = new();
    public CommandOutcome StoredOutcome;
    internal TableLayoutPanel StatusColumn;
    internal TableLayoutPanel MiddleColumn;
}

public sealed class MainForm : Form
{
    readonly List<RepairCommand> _commands = new();
    readonly TextBox _log;
    readonly Button _cancel;
    readonly Label _outcomeTitle;
    readonly Label _outcomeReason;
    readonly Label _outcomeNext;
    readonly Label _outcomeCode;
    readonly Label _outcomeElapsed;
    readonly TableLayoutPanel _outcomePanel;
    RepairCommand _firstFailureCommand;
    RepairCommand _manualPanelCommand;
    RepairCommand _panelCommand;
    string _panelReason = "";
    string _panelNext = "";
    string _panelCode = "";
    string _panelElapsed = "";
    Process _proc;
    RepairCommand _running;
    bool _cancelRequested;

    public IReadOnlyList<RepairCommand> Commands => _commands;
    public int OutcomePanelTextWidthPx => GetOutcomeTextWidthPx();

    static readonly Regex TotalPct = new(@"Total:\s*(\d{1,3}(?:[.,]\d+)?)\s*%", RegexOptions.IgnoreCase);
    static readonly Regex AnyPct = new(@"(\d{1,3}(?:[.,]\d+)?)\s*(?:%|percent)", RegexOptions.IgnoreCase);

    public MainForm()
    {
        Text = "Windows Repair Tool";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        Font = new Font("Segoe UI", 9.5f);
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(860, 640);
        Size = new Size(980, 760);

        _commands.Add(new RepairCommand { Title = "SFC Scan", Exe = "sfc.exe", Args = "/scannow",
            Description = "sfc /scannow — scans protected system files and repairs bad ones." });
        _commands.Add(new RepairCommand { Title = "DISM CheckHealth", Exe = "dism.exe", Args = "/Online /Cleanup-Image /CheckHealth",
            Description = "Quick check: has the Windows image already been flagged as corrupted?" });
        _commands.Add(new RepairCommand { Title = "DISM ScanHealth", Exe = "dism.exe", Args = "/Online /Cleanup-Image /ScanHealth",
            Description = "Deeper scan of the component store for corruption (no repairs)." });
        _commands.Add(new RepairCommand { Title = "DISM RestoreHealth", Exe = "dism.exe", Args = "/Online /Cleanup-Image /RestoreHealth",
            Description = "Repairs the component store (may download files from Windows Update)." });
        _commands.Add(new RepairCommand { Title = "CHKDSK C: Scan", Exe = "chkdsk.exe", Args = "C: /scan",
            Description = "chkdsk C: /scan — online, read-only file system check. No reboot." });
        _commands.Add(new RepairCommand { Title = "Component Cleanup", Exe = "dism.exe", Args = "/Online /Cleanup-Image /StartComponentCleanup",
            Description = "Removes superseded update files from WinSxS to free space." });

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(12) };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var header = new Label
        {
            Text = "Click a button to run that check. One runs at a time. Suggested order if something's wrong: " +
                   "DISM RestoreHealth first, then SFC Scan.",
            AutoSize = true, MaximumSize = new Size(900, 0), Margin = new Padding(0, 0, 0, 8)
        };
        root.Controls.Add(header, 0, 0);

        var grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3 };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ErrorExplainer.StatusColumnWidthPx));
        foreach (var c in _commands)
        {
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            c.RunButton = new Button { Text = c.Title, Dock = DockStyle.Fill, Height = 44, Margin = new Padding(0, 4, 8, 4) };
            var cmd = c;
            c.RunButton.Click += async (_, _) => await RunAsync(cmd);

            var middle = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, AutoSize = true, Margin = new Padding(0, 4, 8, 4) };
            var desc = new Label { Text = c.Description, AutoSize = true, ForeColor = Color.DimGray };
            c.Bar = new ProgressBar { Dock = DockStyle.Fill, Height = 20, Minimum = 0, Maximum = 1000, Style = ProgressBarStyle.Continuous };
            middle.Controls.Add(desc, 0, 0);
            middle.Controls.Add(c.Bar, 0, 1);
            c.MiddleColumn = middle;

            var statusCol = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, AutoSize = true, Margin = new Padding(0, 4, 0, 4) };
            c.StatusColumn = statusCol;
            foreach (int _ in new int[4]) statusCol.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            int statusW = ErrorExplainer.StatusColumnWidthPx;
            c.Status = new Label
            {
                Text = "Not run", AutoSize = true, MaximumSize = new Size(statusW, 0),
                Margin = new Padding(0), UseMnemonic = false, AutoEllipsis = false
            };
            c.StatusNext = new Label { Text = "", AutoEllipsis = false, UseMnemonic = false, Margin = new Padding(0, 2, 0, 0) };
            c.StatusElapsed = new Label
            {
                Text = "", AutoSize = true, ForeColor = Color.DimGray,
                Font = new Font("Segoe UI", 7.5f), Margin = new Padding(0, 2, 0, 0), AutoEllipsis = false
            };
            c.StatusCode = new Label
            {
                Text = "", AutoEllipsis = false, UseMnemonic = false,
                ForeColor = Color.DimGray, Font = new Font("Segoe UI", 7.5f), Margin = new Padding(0, 2, 0, 0)
            };
            statusCol.Controls.Add(c.Status, 0, 0);
            statusCol.Controls.Add(c.StatusNext, 0, 1);
            statusCol.Controls.Add(c.StatusElapsed, 0, 2);
            statusCol.Controls.Add(c.StatusCode, 0, 3);

            grid.Controls.Add(c.RunButton);
            grid.Controls.Add(middle);
            grid.Controls.Add(statusCol);
            WireRowSelect(c);
        }
        root.Controls.Add(grid, 0, 1);

        _outcomePanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Margin = new Padding(0, 8, 0, 8),
            Padding = new Padding(8), BackColor = Color.FromArgb(248, 248, 248)
        };
        _outcomePanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _outcomePanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _outcomePanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _outcomePanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _outcomePanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _outcomeTitle = new Label { Text = "Result", AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0, 0, 0, 4), AutoEllipsis = false, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
        _outcomeReason = new Label { Text = "Run a check, then click a row here to review its outcome.", AutoEllipsis = false, UseMnemonic = false, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
        _outcomeNext = new Label { Text = "", AutoEllipsis = false, UseMnemonic = false, ForeColor = Color.FromArgb(64, 64, 64), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
        _outcomeCode = new Label { Text = "", AutoEllipsis = false, Font = new Font("Segoe UI", 7.5f), ForeColor = Color.DimGray, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
        _outcomeElapsed = new Label { Text = "", AutoSize = true, AutoEllipsis = false, Font = new Font("Segoe UI", 7.5f), ForeColor = Color.DimGray };
        _outcomePanel.Controls.Add(_outcomeTitle, 0, 0);
        _outcomePanel.Controls.Add(_outcomeReason, 0, 1);
        _outcomePanel.Controls.Add(_outcomeNext, 0, 2);
        _outcomePanel.Controls.Add(_outcomeCode, 0, 3);
        _outcomePanel.Controls.Add(_outcomeElapsed, 0, 4);
        _outcomePanel.Resize += (_, _) => RelayoutOutcomePanel();
        root.Controls.Add(_outcomePanel, 0, 2);

        _log = new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false,
            Dock = DockStyle.Fill, Font = new Font("Consolas", 9f), BackColor = Color.FromArgb(24, 24, 24), ForeColor = Color.Gainsboro,
            Margin = new Padding(0, 8, 0, 8)
        };
        root.Controls.Add(_log, 0, 3);

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
        _cancel = new Button { Text = "Cancel", Enabled = false, AutoSize = true, Padding = new Padding(10, 2, 10, 2) };
        _cancel.Click += (_, _) => CancelRunning();
        var copy = new Button { Text = "Copy log", AutoSize = true };
        copy.Click += (_, _) => { if (_log.TextLength > 0) Clipboard.SetText(_log.Text); };
        var save = new Button { Text = "Save log…", AutoSize = true };
        save.Click += (_, _) => SaveLog();
        var clear = new Button { Text = "Clear log", AutoSize = true };
        clear.Click += (_, _) => _log.Clear();
        var cbs = new LinkLabel { Text = "Open CBS log (SFC)", AutoSize = true, Margin = new Padding(16, 8, 0, 0) };
        cbs.LinkClicked += (_, _) => OpenFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Logs\CBS\CBS.log"));
        var dismLog = new LinkLabel { Text = "Open DISM log", AutoSize = true, Margin = new Padding(16, 8, 0, 0) };
        dismLog.LinkClicked += (_, _) => OpenFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Logs\DISM\dism.log"));
        bottom.Controls.AddRange(new Control[] { _cancel, copy, save, clear, cbs, dismLog });
        root.Controls.Add(bottom, 0, 4);

        Controls.Add(root);
        Resize += (_, _) => RelayoutOutcomePanel();
        Layout += (_, _) => RelayoutOutcomePanel();
        FormClosing += OnFormClosing;
        AppendLog($"Windows Repair Tool ready. Running as administrator: {IsAdmin()}");
    }

    void WireRowSelect(RepairCommand cmd)
    {
        void select(object _, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (cmd.StoredOutcome == null) return;
            _manualPanelCommand = cmd;
            DisplayCommandOutcome(cmd);
        }
        cmd.MiddleColumn.Cursor = Cursors.Hand;
        cmd.StatusColumn.Cursor = Cursors.Hand;
        cmd.MiddleColumn.MouseClick += select;
        cmd.StatusColumn.MouseClick += select;
        foreach (Control child in cmd.StatusColumn.Controls)
        {
            child.Cursor = Cursors.Hand;
            child.MouseClick += select;
        }
        foreach (Control child in cmd.MiddleColumn.Controls)
        {
            if (child is ProgressBar) continue;
            child.Cursor = Cursors.Hand;
            child.MouseClick += select;
        }
    }

    int GetOutcomeTextWidthPx()
    {
        if (_outcomePanel == null) return 100;
        int fromClient = ClientSize.Width - 24; // root left+right padding
        fromClient -= _outcomePanel.Margin.Horizontal + _outcomePanel.Padding.Horizontal;
        int fromPanel = _outcomePanel.ClientSize.Width - _outcomePanel.Padding.Horizontal;
        // AutoSize panels can stay wide until labels shrink; never exceed the form's usable width.
        int inner = Math.Min(fromPanel, fromClient);
        return Math.Max(120, inner);
    }

    static bool IsAdmin()
    {
        try
        {
            using var id = System.Security.Principal.WindowsIdentity.GetCurrent();
            return new System.Security.Principal.WindowsPrincipal(id).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }

    async Task RunAsync(RepairCommand cmd)
    {
        if (_running != null) return;
        _running = cmd;
        _cancelRequested = false;
        _manualPanelCommand = null;
        foreach (var c in _commands) c.RunButton.Enabled = false;
        _cancel.Enabled = true;

        cmd.Bar.Style = ProgressBarStyle.Marquee;
        cmd.Bar.MarqueeAnimationSpeed = 30;
        cmd.Bar.Value = 0;
        cmd.Status.ForeColor = SystemColors.ControlText;
        cmd.Status.Text = "Starting…";
        cmd.StatusNext.Text = "";
        cmd.StatusElapsed.Text = "";
        cmd.StatusCode.Text = "";
        cmd.OutputCapture.Clear();
        ClearWrapped(cmd.StatusNext, ErrorExplainer.StatusColumnWidthPx);
        ClearWrapped(cmd.StatusCode, ErrorExplainer.StatusColumnWidthPx);

        string exePath = Path.Combine(Environment.SystemDirectory, cmd.Exe);
        AppendLog("");
        AppendLog($"===== {DateTime.Now:yyyy-MM-dd HH:mm:ss}  {cmd.Exe.Replace(".exe", "")} {cmd.Args} =====");
        var sw = Stopwatch.StartNew();
        int exitCode = -1;
        try
        {
            var psi = new ProcessStartInfo(exePath, cmd.Args)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
                WorkingDirectory = Environment.SystemDirectory
            };
            _proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
            _proc.Start();
            _proc.StandardInput.Close();
            var t1 = PumpAsync(_proc.StandardOutput.BaseStream, cmd);
            var t2 = PumpAsync(_proc.StandardError.BaseStream, cmd);
            await _proc.WaitForExitAsync();
            await Task.WhenAll(t1, t2);
            exitCode = _proc.ExitCode;
        }
        catch (Exception ex)
        {
            AppendLog("ERROR: " + ex.Message);
        }
        finally
        {
            _proc?.Dispose();
            _proc = null;
        }
        sw.Stop();

        cmd.Bar.Style = ProgressBarStyle.Continuous;
        string elapsed = sw.Elapsed.ToString(@"h\:mm\:ss");
        if (_cancelRequested)
        {
            cmd.Status.Text = "Cancelled";
            cmd.StatusElapsed.Text = elapsed;
            cmd.StatusNext.Text = "";
            cmd.StatusCode.Text = "";
            cmd.Status.ForeColor = Color.DarkOrange;
            var cancelled = new RepairResultExplanation
            {
                IsKnown = true,
                TreatAsSuccess = false,
                Reason = "Cancelled before it finished.",
                NextStep = "",
                RawCode = ""
            };
            ApplyExplanation(cmd, cancelled, exitCode, elapsed);
        }
        else
        {
            var kind = ErrorExplainer.Classify(cmd.Exe, cmd.Args);
            var explanation = ErrorExplainer.Explain(kind, exitCode, cmd.OutputCapture.ToString(), cmd.Args);
            ApplyExplanation(cmd, explanation, exitCode, elapsed);
        }
        ShowPanelAfterRun(cmd);
        AppendLog($"===== Finished: exit code {exitCode}, elapsed {elapsed}{(_cancelRequested ? ", CANCELLED" : "")} =====");

        _running = null;
        foreach (var c in _commands) c.RunButton.Enabled = true;
        _cancel.Enabled = false;
    }

    // Reads raw bytes so we can (a) auto-detect UTF-16 (sfc) vs OEM code page (dism/chkdsk)
    // and (b) split on '\r' too, since these tools redraw their progress line with carriage returns.
    async Task PumpAsync(Stream stream, RepairCommand cmd)
    {
        var buf = new byte[4096];
        Decoder decoder = null;
        var line = new StringBuilder();
        var chars = new char[8192];
        int n;
        while ((n = await stream.ReadAsync(buf, 0, buf.Length).ConfigureAwait(false)) > 0)
        {
            if (decoder == null) decoder = DetectEncoding(buf, n).GetDecoder();
            int cc = decoder.GetChars(buf, 0, n, chars, 0);
            for (int i = 0; i < cc; i++)
            {
                char ch = chars[i];
                if (ch == '\r' || ch == '\n')
                {
                    if (line.Length > 0) { HandleLine(line.ToString(), cmd); line.Clear(); }
                }
                else if (ch != '\0' && ch != '\uFEFF') line.Append(ch);
            }
        }
        if (line.Length > 0) HandleLine(line.ToString(), cmd);
    }

    static Encoding DetectEncoding(byte[] b, int n)
    {
        if (n >= 2 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode;
        int zerosOdd = 0, pairs = n / 2;
        for (int i = 1; i < n; i += 2) if (b[i] == 0) zerosOdd++;
        if (pairs > 0 && zerosOdd > pairs * 0.4) return Encoding.Unicode;
        try { return Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage); }
        catch { return Encoding.UTF8; }
    }

    void HandleLine(string raw, RepairCommand cmd)
    {
        string text = raw.TrimEnd();
        if (text.Trim().Length == 0) return;

        double? pct = null;
        var m = TotalPct.Match(text);
        if (!m.Success) m = AnyPct.Match(text);
        if (m.Success && double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var p) && p >= 0 && p <= 100)
            pct = p;

        bool progressOnly = pct.HasValue && text.Length < 160 &&
                            (text.Contains('[') || text.Contains("complete", StringComparison.OrdinalIgnoreCase) ||
                             text.Contains("Progress", StringComparison.OrdinalIgnoreCase) || text.Contains("Stage", StringComparison.OrdinalIgnoreCase));

        BeginInvoke(() =>
        {
            if (pct.HasValue)
            {
                if (cmd.Bar.Style != ProgressBarStyle.Continuous) cmd.Bar.Style = ProgressBarStyle.Continuous;
                cmd.Bar.Value = Math.Clamp((int)(pct.Value * 10), 0, cmd.Bar.Maximum);
                cmd.Status.Text = $"Running… {pct.Value.ToString("0.#", CultureInfo.InvariantCulture)}%";
            }
            else if (_running == cmd)
            {
                cmd.Status.Text = "Running…";
            }
            if (!progressOnly)
            {
                AppendLog(text);
                cmd.OutputCapture.AppendLine(text);
            }
        });
    }

    void ApplyExplanation(RepairCommand cmd, RepairResultExplanation explanation, int exitCode, string elapsed)
    {
        string summary = !explanation.IsKnown
            ? $"Issues (exit {exitCode})"
            : explanation.TreatAsSuccess ? "Done" : "Issues";

        cmd.Status.Text = summary;
        cmd.StatusElapsed.Text = elapsed;
        cmd.Status.ForeColor = !explanation.IsKnown
            ? Color.Firebrick
            : explanation.TreatAsSuccess ? Color.ForestGreen : Color.Firebrick;

        if (explanation.TreatAsSuccess)
            cmd.Bar.Value = cmd.Bar.Maximum;

        string reason = explanation.IsKnown
            ? explanation.Reason
            : "The check reported problems or could not finish cleanly.";
        string next = explanation.NextStep ?? "";
        string code = explanation.RawCode ?? "";

        ClearWrapped(cmd.StatusNext, ErrorExplainer.StatusColumnWidthPx);
        ApplyWrapped(cmd.StatusCode, code, new Font("Segoe UI", 7.5f), ErrorExplainer.StatusColumnWidthPx);

        cmd.StoredOutcome = new CommandOutcome
        {
            Explanation = explanation,
            ExitCode = exitCode,
            Elapsed = elapsed,
            Summary = summary,
            StatusColor = cmd.Status.ForeColor,
            Reason = reason,
            NextStep = next,
            RawCode = code
        };

        if (cmd.StoredOutcome.IsFailure)
            _firstFailureCommand ??= cmd;

        AppendLog($"Outcome: {reason}");
        if (!string.IsNullOrEmpty(next))
            AppendLog($"Next: {next}");
        if (!string.IsNullOrEmpty(code))
            AppendLog(code);
    }

    void ShowPanelAfterRun(RepairCommand justFinished)
    {
        if (_manualPanelCommand?.StoredOutcome != null)
        {
            DisplayCommandOutcome(_manualPanelCommand);
            return;
        }
        if (_firstFailureCommand?.StoredOutcome != null)
            DisplayCommandOutcome(_firstFailureCommand);
        else
            DisplayCommandOutcome(justFinished);
    }

    void DisplayCommandOutcome(RepairCommand cmd)
    {
        if (cmd?.StoredOutcome == null) return;
        _panelCommand = cmd;
        var o = cmd.StoredOutcome;
        _panelReason = o.Reason;
        _panelNext = o.NextStep ?? "";
        _panelCode = o.RawCode ?? "";
        _panelElapsed = o.Elapsed ?? "";
        _outcomeTitle.Text = $"Result — {cmd.Title}";
        _outcomeTitle.ForeColor = o.StatusColor;
        _outcomeElapsed.Text = string.IsNullOrEmpty(_panelElapsed) ? "" : $"Time: {_panelElapsed}";
        RelayoutOutcomePanel();
    }

    void RelayoutOutcomePanel()
    {
        if (_outcomePanel == null) return;
        int w = GetOutcomeTextWidthPx();
        ApplyWrapped(_outcomeReason, _panelReason, Font, w);
        ApplyWrapped(_outcomeNext, _panelNext, Font, w);
        ApplyWrapped(_outcomeCode, _panelCode, new Font("Segoe UI", 7.5f), w);
        foreach (var lbl in new[] { _outcomeTitle, _outcomeReason, _outcomeNext, _outcomeCode })
        {
            lbl.AutoEllipsis = false;
            lbl.MaximumSize = new Size(w, 0);
        }
    }

    public void RelayoutOutcomePanelForTest() => RelayoutOutcomePanel();

    public RepairCommand PanelCommandForTest => _panelCommand;

    public void ShowPanelAfterRunForTest(RepairCommand justFinished) => ShowPanelAfterRun(justFinished);

    static void ApplyWrapped(Label label, string text, Font font, int widthPx)
    {
        if (string.IsNullOrEmpty(text))
        {
            ClearWrapped(label, widthPx);
            return;
        }
        StatusTextLayout.ApplyWrappedLabel(label, text, widthPx, font);
    }

    static void ClearWrapped(Label label, int widthPx)
    {
        label.Text = "";
        label.AutoEllipsis = false;
        label.AutoSize = true;
        label.MaximumSize = new Size(widthPx, 0);
        label.Size = new Size(widthPx, 0);
    }

    public void PreviewOutcomeForTest(RepairCommand cmd, RepairResultExplanation explanation, string elapsed)
    {
        ApplyExplanation(cmd, explanation, 0, elapsed);
        DisplayCommandOutcome(cmd);
    }

    public RepairCommand GetCommandByTitle(string title)
        => _commands.First(c => c.Title.Equals(title, StringComparison.Ordinal));

    void AppendLog(string s)
    {
        if (_log.TextLength > 2_000_000) _log.Text = _log.Text[^1_000_000..];
        _log.AppendText(s + Environment.NewLine);
    }

    void CancelRunning()
    {
        if (_proc == null || _running == null) return;
        string warn = _running.Args.Contains("RestoreHealth") || _running.Args.Contains("StartComponentCleanup") || _running.Exe == "sfc.exe"
            ? "\n\nStopping a repair in the middle is usually safe, but it's better to let it finish. Re-run it later to complete the repair."
            : "";
        if (MessageBox.Show(this, $"Stop {_running.Title}?{warn}", "Cancel", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;
        try
        {
            _cancelRequested = true;
            _proc.Kill(entireProcessTree: true);
            AppendLog("Cancel requested — process stopped.");
        }
        catch (Exception ex) { AppendLog("Cancel failed: " + ex.Message); }
    }

    void OnFormClosing(object sender, FormClosingEventArgs e)
    {
        if (_running == null) return;
        if (MessageBox.Show(this, $"{_running.Title} is still running. Stop it and exit?", "Exit", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
        { e.Cancel = true; return; }
        try { _cancelRequested = true; _proc?.Kill(true); } catch { }
    }

    void SaveLog()
    {
        using var dlg = new SaveFileDialog { Filter = "Text file|*.txt", FileName = $"repair-log-{DateTime.Now:yyyyMMdd-HHmm}.txt" };
        if (dlg.ShowDialog(this) == DialogResult.OK) File.WriteAllText(dlg.FileName, _log.Text);
    }

    void OpenFile(string path)
    {
        try
        {
            if (!File.Exists(path)) { MessageBox.Show(this, "Not found: " + path); return; }
            Process.Start(new ProcessStartInfo("notepad.exe", $"\"{path}\"") { UseShellExecute = true });
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message); }
    }
}
