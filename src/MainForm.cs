using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace WindowsRepairTool;

sealed class RepairCommand
{
    public string Title;
    public string Exe;          // file name inside System32
    public string Args;
    public string Description;
    public Button RunButton;
    public ProgressBar Bar;
    public Label Status;
}

public sealed class MainForm : Form
{
    readonly List<RepairCommand> _commands = new();
    readonly TextBox _log;
    readonly Button _cancel;
    Process _proc;
    RepairCommand _running;
    bool _cancelRequested;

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

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(12) };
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
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200));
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

            c.Status = new Label { Text = "Not run", AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };

            grid.Controls.Add(c.RunButton);
            grid.Controls.Add(middle);
            grid.Controls.Add(c.Status);
        }
        root.Controls.Add(grid, 0, 1);

        _log = new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false,
            Dock = DockStyle.Fill, Font = new Font("Consolas", 9f), BackColor = Color.FromArgb(24, 24, 24), ForeColor = Color.Gainsboro,
            Margin = new Padding(0, 8, 0, 8)
        };
        root.Controls.Add(_log, 0, 2);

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
        root.Controls.Add(bottom, 0, 3);

        Controls.Add(root);
        FormClosing += OnFormClosing;
        AppendLog($"Windows Repair Tool ready. Running as administrator: {IsAdmin()}");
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
        foreach (var c in _commands) c.RunButton.Enabled = false;
        _cancel.Enabled = true;

        cmd.Bar.Style = ProgressBarStyle.Marquee;
        cmd.Bar.MarqueeAnimationSpeed = 30;
        cmd.Bar.Value = 0;
        cmd.Status.ForeColor = SystemColors.ControlText;
        cmd.Status.Text = "Starting…";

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
            cmd.Status.Text = $"Cancelled ({elapsed})";
            cmd.Status.ForeColor = Color.DarkOrange;
        }
        else if (exitCode == 0 || (cmd.Exe == "dism.exe" && exitCode == 3010))
        {
            cmd.Bar.Value = cmd.Bar.Maximum;
            cmd.Status.Text = exitCode == 3010 ? $"Done – reboot needed ({elapsed})" : $"Done, exit 0 ({elapsed})";
            cmd.Status.ForeColor = Color.ForestGreen;
        }
        else
        {
            cmd.Status.Text = $"Failed / issues, exit {exitCode} ({elapsed})";
            cmd.Status.ForeColor = Color.Firebrick;
        }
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
            if (!progressOnly) AppendLog(text);
        });
    }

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
