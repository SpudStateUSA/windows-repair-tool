using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace WindowsRepairTool;

public sealed class RepairCommand
{
    public string Title;
    public string Exe;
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
    internal Panel StatusColumn;
    internal Panel TagColumn;
    internal TableLayoutPanel MiddleColumn;
    internal FlowLayoutPanel DescLine;
    internal Label DescriptionLabel;
    internal Label StartHereTag;
    public Label StartHereTagForTest => StartHereTag;
}

public sealed class MainForm : Form
{
    const int LogicalMinWidth = 860;
    const int LogicalMinHeight = 660;

    readonly List<RepairCommand> _commands = new();
    readonly StringBuilder _sessionLog = new();
    readonly ToolTip _toolTip = new();
    readonly IntroLabel _header;
    readonly Panel _rowsScroll;
    readonly TableLayoutPanel _grid;
    readonly Panel _outputHost;
    readonly TextBox _outputBox;
    readonly Label _outputPlaceholder;
    readonly Panel _outcomeShell;
    readonly TableLayoutPanel _outcomePanel;
    readonly OutcomeHeaderPanel _outcomeHeader;
    readonly Label _outcomeState;
    readonly Label _outcomeTitleRest;
    readonly Label _outcomeReason;
    readonly Label _outcomeNext;
    readonly Label _outcomeCode;
    readonly Label _outcomeElapsed;
    readonly Panel _root;
    readonly FlowLayoutPanel _bottomBar;
    readonly Button _cancel;

    bool _testDpiScaled;
    bool _applyingPlan;
    int _testTargetDpi;
    int _testLogicalClientW;
    int _testLogicalClientH;
    RepairCommand _manualPanelCommand;
    readonly ComponentStoreTracker _componentStore = new();
    RepairCommand _panelCommand;
    RepairCommand _displayedOutputCommand;
    string _panelReason = "";
    string _panelNext = "";
    string _panelCode = "";
    string _panelElapsed = "";
    Process _proc;
    RepairCommand _running;
    Stopwatch _runWatch;
    bool _cancelRequested;

    public IReadOnlyList<RepairCommand> Commands => _commands;
    public int OutcomePanelTextWidthPx => GetOutcomeTextWidthPx();
    public Panel OutcomeShellForTest => _outcomeShell;
    public TextBox OutputBoxForTest => _outputBox;
    public Panel OutputHostForTest => _outputHost;
    public TableLayoutPanel GridForTest => _grid;
    public Panel RowsScrollForTest => _rowsScroll;
    public FlowLayoutPanel BottomBarForTest => _bottomBar;
    public ComponentStoreState ComponentStoreStateForTest => _componentStore.State;
    public Func<string, bool> TrySaveSessionLogForTest { get; set; }
    public Action<string> CopySessionLogForTest { get; set; }
    public string LastCopiedSessionLogForTest { get; private set; } = "";
    public Button CancelButtonForTest => _cancel;
    public RepairCommand DisplayedOutputCommandForTest => _displayedOutputCommand;

    static readonly Regex TotalPct = new(@"Total:\s*(\d{1,3}(?:[.,]\d+)?)\s*%", RegexOptions.IgnoreCase);
    static readonly Regex AnyPct = new(@"(\d{1,3}(?:[.,]\d+)?)\s*(?:%|percent)", RegexOptions.IgnoreCase);

    public MainForm()
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);

        Text = "Windows Repair Tool";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        Font = new Font("Segoe UI", 9.5f);
        StartPosition = FormStartPosition.CenterScreen;
        Padding = new Padding(12);
        MinimumSize = ScaleSize(new Size(LogicalMinWidth, LogicalMinHeight));
        Size = ScaleSize(new Size(980, 760));

        AddCommandsInOrder();

        _root = new Panel { Dock = DockStyle.Fill, Padding = Padding.Empty, Margin = Padding.Empty };

        _header = new IntroLabel
        {
            Text = "Run one check at a time. If something's wrong, start with DISM RestoreHealth, then SFC Scan.",
            AutoSize = false,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            UseMnemonic = false
        };
        _root.Controls.Add(_header);

        _rowsScroll = new RowBandsScrollPanel { AutoScroll = true, Margin = Padding.Empty, BackColor = UiPresentation.RowBandBase };
        _rowsScroll.Paint += OnRowsScrollBandPaint;
        _grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 4,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = Color.Transparent
        };
        _grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, LogicalToDeviceUnits(180)));
        _grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, LogicalToDeviceUnits(84)));
        _grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, LogicalToDeviceUnits(316)));
        _grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, LogicalToDeviceUnits(UiPresentation.StatusColumnLogicalWidth)));
        _grid.CellPaint += OnCommandGridCellPaint;
        BuildCommandRows();
        _rowsScroll.Controls.Add(_grid);
        _root.Controls.Add(_rowsScroll);

        _outputHost = new Panel { Margin = Padding.Empty };
        _outputBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            WordWrap = true,
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 9f),
            BackColor = SystemColors.Window,
            ForeColor = SystemColors.WindowText,
            Margin = Padding.Empty,
            MinimumSize = new Size(0, LogicalToDeviceUnits(60))
        };
        _outputPlaceholder = new Label
        {
            Text = "Output appears here when a check runs.",
            ForeColor = UiPresentation.DescriptionForeColor,
            Dock = DockStyle.Fill,
            AutoSize = false,
            TextAlign = ContentAlignment.TopLeft,
            Padding = new Padding(0, 6, 6, 6),
            BackColor = SystemColors.Window,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = Padding.Empty
        };
        _outputHost.Controls.Add(_outputBox);
        _outputHost.Controls.Add(_outputPlaceholder);
        _outputPlaceholder.BringToFront();
        _root.Controls.Add(_outputHost);

        _outcomeShell = new Panel
        {
            AutoSize = false,
            AutoScroll = false,
            BackColor = SystemColors.Window,
            Padding = new Padding(0, 8, 0, 8),
            Margin = Padding.Empty
        };
        _outcomeShell.Paint += (_, e) =>
        {
            using var pen = new Pen(SystemColors.ControlDark);
            e.Graphics.DrawLine(pen, 0, 0, _outcomeShell.Width - 1, 0);
        };

        _outcomeState = new Label
        {
            Text = "Result",
            Visible = false,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = SystemColors.ControlText,
            UseMnemonic = false,
            UseCompatibleTextRendering = false
        };
        _outcomeTitleRest = new Label
        {
            Text = "",
            Visible = false,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = SystemColors.ControlText,
            UseMnemonic = false,
            UseCompatibleTextRendering = false
        };
        _outcomeHeader = new OutcomeHeaderPanel
        {
            AutoSize = false,
            Margin = new Padding(0, 0, 0, 2),
            Padding = Padding.Empty,
            BackColor = SystemColors.Window,
            Height = LogicalToDeviceUnits(18)
        };
        _outcomeHeader.Paint += OnOutcomeHeaderPaint;

        _outcomePanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            Padding = Padding.Empty,
            Margin = Padding.Empty,
            BackColor = SystemColors.Window
        };
        for (int i = 0; i < 5; i++) _outcomePanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _outcomeReason = new Label
        {
            Text = "Run a check, then click a row to review its command output and result.",
            AutoEllipsis = false,
            UseMnemonic = false,
            UseCompatibleTextRendering = false,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            Margin = new Padding(0, 0, 0, 2),
            Padding = Padding.Empty
        };
        _outcomeNext = new Label
        {
            Text = "",
            AutoEllipsis = false,
            UseMnemonic = false,
            ForeColor = UiPresentation.DescriptionForeColor,
            UseCompatibleTextRendering = false,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            Margin = new Padding(0, 0, 0, 2),
            Padding = Padding.Empty
        };
        _outcomeCode = new Label
        {
            Text = "",
            AutoEllipsis = false,
            UseMnemonic = false,
            Font = new Font("Segoe UI", 9f),
            ForeColor = UiPresentation.DescriptionForeColor,
            UseCompatibleTextRendering = false,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            Margin = new Padding(0, 0, 0, 2),
            Padding = Padding.Empty
        };
        _outcomeElapsed = new Label
        {
            Text = "",
            AutoSize = true,
            AutoEllipsis = false,
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            ForeColor = UiPresentation.DescriptionForeColor,
            Margin = Padding.Empty,
            UseCompatibleTextRendering = false,
            UseMnemonic = false,
            Padding = Padding.Empty
        };
        _outcomePanel.Controls.Add(_outcomeHeader, 0, 0);
        _outcomePanel.Controls.Add(_outcomeReason, 0, 1);
        _outcomePanel.Controls.Add(_outcomeNext, 0, 2);
        _outcomePanel.Controls.Add(_outcomeCode, 0, 3);
        _outcomePanel.Controls.Add(_outcomeElapsed, 0, 4);
        _outcomePanel.Resize += (_, _) => RelayoutOutcomePanel();

        _outcomeShell.Controls.Add(_outcomePanel);
        _outcomePanel.Dock = DockStyle.Top;

        _bottomBar = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = Padding.Empty
        };
        int bottomBtnW = LogicalToDeviceUnits(88);
        _cancel = new Button
        {
            Text = "Cancel",
            Enabled = false,
            Visible = false,
            AutoSize = false,
            Width = bottomBtnW,
            Height = LogicalToDeviceUnits(32),
            MinimumSize = new Size(bottomBtnW, LogicalToDeviceUnits(32)),
            Margin = new Padding(0, 0, 8, 0)
        };
        _cancel.Click += (_, _) => CancelRunning();
        Button MkBarBtn(string text, EventHandler click)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = false,
                Width = bottomBtnW,
                Height = LogicalToDeviceUnits(32),
                MinimumSize = new Size(bottomBtnW, LogicalToDeviceUnits(32)),
                Margin = new Padding(0, 0, 8, 0)
            };
            btn.Click += click;
            return btn;
        }
        var copy = MkBarBtn("Copy log", (_, _) => CopySessionLog());
        var save = MkBarBtn("Save log…", (_, _) => SaveLog());
        var clear = MkBarBtn("Clear log", (_, _) => ClearSessionLog());
        var cbs = new LinkLabel
        {
            Text = "Open SFC log",
            AutoSize = true,
            Margin = new Padding(8, 8, 0, 0),
            LinkColor = SystemColors.HotTrack,
            ActiveLinkColor = SystemColors.HotTrack,
            VisitedLinkColor = SystemColors.HotTrack,
            LinkBehavior = LinkBehavior.HoverUnderline
        };
        cbs.LinkClicked += (_, _) => OpenFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Logs\CBS\CBS.log"));
        var dismLog = new LinkLabel
        {
            Text = "Open DISM log",
            AutoSize = true,
            Margin = new Padding(16, 8, 0, 0),
            LinkColor = SystemColors.HotTrack,
            ActiveLinkColor = SystemColors.HotTrack,
            VisitedLinkColor = SystemColors.HotTrack,
            LinkBehavior = LinkBehavior.HoverUnderline
        };
        dismLog.LinkClicked += (_, _) => OpenFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Logs\DISM\dism.log"));
        _bottomBar.Controls.AddRange(new Control[] { _cancel, copy, save, clear, cbs, dismLog });
        _root.Controls.Add(_outcomeShell);
        _root.Controls.Add(_bottomBar);

        Controls.Add(_root);

        Resize += (_, _) => RunLayoutPass();
        Layout += (_, _) => RunLayoutPass();
        DpiChangedAfterParent += (_, _) => OnFormDpiChanged();
        DpiChanged += (_, _) => OnFormDpiChanged();
        FormClosing += OnFormClosing;
        Shown += (_, _) =>
        {
            ActiveControl = null;
            RunLayoutPass();
        };

        _panelReason = _outcomeReason.Text;
        AppendSessionLog($"Windows Repair Tool ready. Running as administrator: {IsAdmin()}");
        UpdateOutputPlaceholder();
    }

    void AddCommandsInOrder()
    {
        _commands.Add(new RepairCommand
        {
            Title = "DISM CheckHealth",
            Exe = "dism.exe",
            Args = "/Online /Cleanup-Image /CheckHealth",
            Description = "Quick check: has the Windows image already been flagged as corrupted?"
        });
        _commands.Add(new RepairCommand
        {
            Title = "DISM ScanHealth",
            Exe = "dism.exe",
            Args = "/Online /Cleanup-Image /ScanHealth",
            Description = "Deeper scan of the component store for corruption (no repairs)."
        });
        _commands.Add(new RepairCommand
        {
            Title = "DISM RestoreHealth",
            Exe = "dism.exe",
            Args = "/Online /Cleanup-Image /RestoreHealth",
            Description = "Repairs the component store (may download files from Windows Update)."
        });
        _commands.Add(new RepairCommand
        {
            Title = "SFC Scan",
            Exe = "sfc.exe",
            Args = "/scannow",
            Description = "sfc /scannow — scans protected system files and repairs bad ones."
        });
        _commands.Add(new RepairCommand
        {
            Title = "CHKDSK C: Scan",
            Exe = "chkdsk.exe",
            Args = "C: /scan",
            Description = "chkdsk C: /scan — online, read-only file system check. No reboot."
        });
        _commands.Add(new RepairCommand
        {
            Title = "Component Cleanup",
            Exe = "dism.exe",
            Args = "/Online /Cleanup-Image /StartComponentCleanup",
            Description = "Removes superseded update files from WinSxS to free space."
        });
    }

    void BuildCommandRows()
    {
        int buttonH = LogicalToDeviceUnits(40);
        int rowPitch = LayoutPx(48);
        int statusW = LayoutPx(UiPresentation.StatusColumnLogicalWidth);
        var statusFont = Font;
        int vPad = Math.Max(0, (rowPitch - buttonH) / 2);
        _grid.RowCount = _commands.Count;
        for (int row = 0; row < _commands.Count; row++)
        {
            var c = _commands[row];
            _grid.RowStyles.Add(new RowStyle(SizeType.Absolute, rowPitch));

            bool startHere = c.Title is "DISM RestoreHealth" or "SFC Scan";
            c.RunButton = new Button
            {
                Text = c.Title,
                Height = buttonH,
                MinimumSize = new Size(LogicalToDeviceUnits(172), buttonH),
                MaximumSize = new Size(LogicalToDeviceUnits(172), buttonH),
                Anchor = AnchorStyles.Top | AnchorStyles.Left,
                Margin = new Padding(0, 0, 0, 0),
                TextAlign = ContentAlignment.MiddleCenter,
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                BackColor = UiPresentation.RowBandBase
            };
            c.RunButton.FlatAppearance.BorderSize = 1;
            c.RunButton.FlatAppearance.BorderColor = UiPresentation.CommandButtonBorderColor;
            var cmd = c;
            c.RunButton.Click += async (_, _) => await RunAsync(cmd);

            c.StartHereTag = new Label
            {
                Text = "Start here · ",
                AutoSize = true,
                Visible = startHere,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(0, 99, 177),
                Margin = Padding.Empty,
                UseCompatibleTextRendering = true,
                UseMnemonic = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left
            };

            c.TagColumn = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BackColor = Color.Transparent
            };
            c.TagColumn.Controls.Add(c.StartHereTag);

            var middle = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                AutoSize = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Margin = new Padding(0, vPad, 8, vPad)
            };
            middle.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            middle.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var descLine = new FlowLayoutPanel
            {
                AutoSize = false,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = new Padding(0, 0, 0, 4),
                Padding = Padding.Empty,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top
            };
            c.DescLine = descLine;
            var desc = new Label
            {
                Text = c.Description,
                AutoSize = true,
                AutoEllipsis = false,
                UseMnemonic = false,
                ForeColor = UiPresentation.DescriptionForeColor,
                Anchor = AnchorStyles.Top | AnchorStyles.Left,
                Margin = Padding.Empty,
                UseCompatibleTextRendering = true
            };
            c.DescriptionLabel = desc;
            descLine.Controls.Add(desc);
            c.Bar = new ProgressBar
            {
                Height = LogicalToDeviceUnits(20),
                Minimum = 0,
                Maximum = 1000,
                Style = ProgressBarStyle.Continuous,
                Margin = Padding.Empty,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Dock = DockStyle.Top,
                Visible = false
            };
            middle.Controls.Add(descLine, 0, 0);
            c.MiddleColumn = middle;

            var statusCol = new StatusColumnPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Margin = Padding.Empty,
                DividerInsetPx = LayoutPx(6)
            };
            c.StatusColumn = statusCol;
            c.StatusNext = new Label { Visible = false };

            c.Status = new Label
            {
                Text = "Not run",
                AutoSize = true,
                MaximumSize = new Size(statusW, rowPitch),
                Margin = Padding.Empty,
                UseMnemonic = false,
                AutoEllipsis = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = UiPresentation.StatusNotRunForeColor,
                Font = statusFont,
                BackColor = UiPresentation.RowBandBase,
                UseCompatibleTextRendering = false
            };
            c.StatusElapsed = new Label
            {
                Text = "",
                Visible = false,
                AutoSize = true,
                ForeColor = UiPresentation.DescriptionForeColor,
                BackColor = UiPresentation.RowBandBase,
                Font = new Font("Segoe UI", 8.25f),
                Margin = Padding.Empty,
                AutoEllipsis = false,
                MaximumSize = new Size(statusW, rowPitch),
                Anchor = AnchorStyles.Top | AnchorStyles.Left,
                TextAlign = ContentAlignment.MiddleCenter,
                UseCompatibleTextRendering = false
            };
            c.StatusCode = new Label { Visible = false };
            c.Bar.Visible = false;
            c.Bar.Dock = DockStyle.None;
            c.Bar.Height = LogicalToDeviceUnits(4);
            statusCol.Controls.Add(c.Bar);
            statusCol.Controls.Add(c.Status);
            statusCol.Controls.Add(c.StatusElapsed);

            c.RunButton.Margin = new Padding(0, vPad, 8, vPad);
            _grid.Controls.Add(c.RunButton, 0, row);
            _grid.Controls.Add(c.TagColumn, 1, row);
            _grid.Controls.Add(middle, 2, row);
            _grid.Controls.Add(statusCol, 3, row);
            WireRowSelect(c);
        }
    }

    void OnCommandGridCellPaint(object sender, TableLayoutCellPaintEventArgs e)
    {
        if (e.Row < 0) return;
        var color = e.Row % 2 == 0 ? UiPresentation.RowBandBase : UiPresentation.RowBandLight;
        using var brush = new SolidBrush(color);
        e.Graphics.FillRectangle(brush, e.CellBounds);
    }

    void OnRowsScrollBandPaint(object sender, PaintEventArgs e)
    {
        if (_grid == null || _commands.Count == 0) return;
        int w = Math.Max(_rowsScroll.ClientSize.Width, _grid.Width);
        int pitch = LayoutPx(UiPresentation.RowPitchLogicalPx);
        int y0 = _grid.Top;
        using var pen = new Pen(UiPresentation.RowDividerColor);
        e.Graphics.DrawLine(pen, 0, y0, w - 1, y0);
        for (int i = 0; i < _commands.Count; i++)
        {
            var color = i % 2 == 0 ? UiPresentation.RowBandBase : UiPresentation.RowBandLight;
            var band = new Rectangle(0, y0 + i * pitch, w, pitch);
            using var brush = new SolidBrush(color);
            e.Graphics.FillRectangle(brush, band);
            e.Graphics.DrawLine(pen, 0, band.Bottom - 1, w - 1, band.Bottom - 1);
            var c = _commands[i];
            if (c.RunButton != null)
                c.RunButton.BackColor = color;
        }
    }

    void RunLayoutPass()
    {
        if (_applyingPlan) return;
        _applyingPlan = true;
        try
        {
            PinGridRowPitch();
            ApplyLayoutPlan();
            SyncRowsScrollAutoScroll();
            ConstrainGridToScrollWidth();
            SyncGridColumnWidth();
            RelayoutDescriptionColumns();
            RelayoutOutcomePanel();
            ApplyLayoutPlan();
            SyncRowsScrollAutoScroll();
            ConstrainGridToScrollWidth();
            SyncGridColumnWidth();
            RelayoutDescriptionColumns();
            RelayoutOutcomePanel();
            PinGridRowPitch();
        }
        finally
        {
            _applyingPlan = false;
        }
    }


    void PinGridRowPitch()
    {
        if (_grid == null) return;
        int count = Math.Max(1, _commands.Count);
        int pitch = LayoutPx(UiPresentation.RowPitchLogicalPx);
        int gridH = pitch * count;
        for (int i = 0; i < count && i < _grid.RowStyles.Count; i++)
        {
            _grid.RowStyles[i].SizeType = SizeType.Absolute;
            _grid.RowStyles[i].Height = pitch;
        }
        int buttonH = LayoutPx(40);
        int vPadBtn = Math.Max(0, (pitch - buttonH) / 2);
        for (int i = 0; i < _commands.Count; i++)
        {
            var c = _commands[i];
            var band = i % 2 == 0 ? UiPresentation.RowBandBase : UiPresentation.RowBandLight;
            if (c.RunButton != null)
            {
                c.RunButton.Margin = new Padding(0, vPadBtn, 8, vPadBtn);
                c.RunButton.BackColor = band;
            }

            int descH = Math.Min(pitch, Math.Max(1, c.DescriptionLabel?.Height ?? c.DescLine?.Height ?? 0));
            int tagH = c.StartHereTag is { Visible: true } ? c.StartHereTag.Height : 0;
            int vDesc = Math.Max(0, (pitch - descH) / 2);
            int vTag = Math.Max(0, (pitch - tagH) / 2);
            if (c.TagColumn != null)
                c.TagColumn.Margin = new Padding(0, vTag, 4, Math.Max(0, pitch - tagH - vTag));
            if (c.MiddleColumn != null)
                c.MiddleColumn.Margin = new Padding(0, vDesc, 8, Math.Max(0, pitch - descH - vDesc));
            if (c.StatusColumn is StatusColumnPanel sc)
            {
                sc.DividerInsetPx = LayoutPx(6);
                sc.Margin = Padding.Empty;
                sc.BackColor = band;
            }
            LayoutStatusInRow(c, pitch);
        }
        _grid.Height = gridH;
        int gridW = Math.Max(_grid.Width, 1);
        _grid.MaximumSize = new Size(gridW, gridH);
        _grid.MinimumSize = new Size(gridW, gridH);
        _rowsScroll?.Invalidate();
    }

    int MeasureStatusStackHeightPx(RepairCommand c)
    {
        bool hasTime = c.StatusElapsed is { Visible: true } && !string.IsNullOrWhiteSpace(c.StatusElapsed.Text);
        int statusH = Math.Max(1, c.Status?.Height ?? LayoutPx(14));
        if (!hasTime) return statusH;
        int elapsedH = Math.Max(1, c.StatusElapsed?.Height ?? LayoutPx(12));
        return statusH + elapsedH;
    }

    void LayoutStatusInRow(RepairCommand c, int pitch)
    {
        if (c.StatusColumn == null || c.Status == null) return;
        int statusW = LayoutPx(UiPresentation.StatusColumnLogicalWidth);
        c.StatusColumn.Size = new Size(statusW, pitch);
        int row = Math.Max(0, _commands.IndexOf(c));
        var band = row % 2 == 0 ? UiPresentation.RowBandBase : UiPresentation.RowBandLight;
        c.StatusColumn.BackColor = band;
        if (c.Bar != null)
        {
            c.Bar.Visible = false;
            c.Bar.SetBounds(LayoutPx(6), Math.Max(0, pitch - LayoutPx(6)), Math.Max(1, statusW - LayoutPx(12)), LayoutPx(4));
        }

        float dpiScale = Math.Max(1f, LayoutPx(96) / 96f);
        c.StatusElapsed.Font = new Font("Segoe UI", 8.25f * dpiScale, FontStyle.Regular, GraphicsUnit.Point);
        bool hasTime = c.StatusElapsed is { Visible: true } && !string.IsNullOrWhiteSpace(c.StatusElapsed.Text);
        int inset = LayoutPx(4);
        int inner = Math.Max(8, statusW - inset * 2);
        PlaceStatusLabel(c.Status, band, inner, inset, statusW);
        if (!hasTime)
        {
            c.Status.Top = Math.Max(0, (pitch - c.Status.Height) / 2);
            c.StatusElapsed.Visible = false;
            c.Status.BringToFront();
            return;
        }

        PlaceStatusLabel(c.StatusElapsed, band, inner, inset, statusW);
        c.StatusElapsed.Visible = true;
        int mid = pitch / 2;
        int offset = LayoutPx(UiPresentation.StatusTimeOffsetLogicalPx);
        bool singleLine = c.Status.Height <= LayoutPx(22);
        if (singleLine)
        {
            c.Status.Top = Math.Max(0, mid - offset - c.Status.Height / 2);
            int elapsedY = Math.Max(c.Status.Bottom, mid + offset - c.StatusElapsed.Height / 2);
            if (elapsedY + c.StatusElapsed.Height > pitch)
                elapsedY = Math.Max(0, pitch - c.StatusElapsed.Height);
            c.StatusElapsed.Top = elapsedY;
        }
        else
        {
            int gap = LayoutPx(2);
            int block = c.Status.Height + gap + c.StatusElapsed.Height;
            int top = Math.Max(0, (pitch - block) / 2);
            if (top + block > pitch)
                top = Math.Max(0, pitch - block);
            c.Status.Top = top;
            c.StatusElapsed.Top = top + c.Status.Height + gap;
        }

        c.Status.BringToFront();
        c.StatusElapsed.BringToFront();
    }

    static void PlaceStatusLabel(Label label, Color band, int inner, int inset, int columnW)
    {
        label.AutoSize = false;
        label.AutoEllipsis = false;
        label.UseCompatibleTextRendering = false;
        label.TextAlign = ContentAlignment.MiddleCenter;
        label.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        label.BackColor = band;
        label.MaximumSize = new Size(inner, 1000);
        var flags = TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        var measured = TextRenderer.MeasureText(label.Text ?? "", label.Font, new Size(inner, int.MaxValue), flags);
        int h = Math.Max(label.Font.Height, measured.Height);
        label.SetBounds(Math.Max(inset, (columnW - inner) / 2), label.Top, inner, h);
    }

    int MeasureStartHereTagColumnWidthPx()
    {
        using var g = CreateGraphics();
        var font = new Font("Segoe UI", 9f, FontStyle.Bold);
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        int textW = TextRenderer.MeasureText(g, "Start here · ", font, Size.Empty, flags).Width;
        return textW + LayoutPx(8);
    }

    void OnFormDpiChanged() => RunLayoutPass();

    int LayoutPx(int logicalPx) =>
        _testDpiScaled && _testTargetDpi > 0
            ? DevicePixelsFromLogical(logicalPx, _testTargetDpi)
            : LogicalToDeviceUnits(logicalPx);

    void ApplyLayoutPlan()
    {
        if (_root == null || ClientSize.Width < 40 || ClientSize.Height < 40) return;

        int innerW = Math.Max(1, ClientSize.Width - Padding.Horizontal);
        _header.MaximumSize = new Size(innerW, 0);
        _header.AutoSize = true;
        int introH = _header.GetPreferredSize(new Size(innerW, 0)).Height;
        _header.AutoSize = false;

        _bottomBar.AutoSize = true;
        _bottomBar.MaximumSize = new Size(innerW, 0);
        _bottomBar.PerformLayout();
        int bottomH = Math.Max(LayoutPx(32), _bottomBar.GetPreferredSize(new Size(innerW, 0)).Height);
        _bottomBar.AutoSize = false;

        int baseResultBottomPad = LayoutPx(8);
        _outcomeShell.Padding = new Padding(0, LayoutPx(8), 0, baseResultBottomPad);
        RelayoutOutcomePanel();
        int resultContent = MeasureOutcomeShellHeight(innerW);
        LayoutPlan plan = default;

        for (int pass = 0; pass < 2; pass++)
        {
            var inputs = new LayoutInputs
            {
                Padding = Padding.Left,
                IntroHeight = introH,
                SectionGap = LayoutPx(8),
                RowGridContentHeight = LayoutPx(48) * Math.Max(1, _commands.Count),
                LogMinHeight = LayoutPx(60),
                LogMaxHeight = LayoutPx(120),
                ResultContentHeight = resultContent,
                BottomBarHeight = bottomH
            };
            plan = LayoutPlan.Compute(ClientSize, inputs);
            _outcomeShell.Padding = new Padding(0, LayoutPx(8), 0, baseResultBottomPad);
            _root.Dock = DockStyle.None;
            _root.Bounds = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height);
            var origin = Point.Empty;
            Place(_header, plan.Intro, origin);
            Place(_rowsScroll, plan.Rows, origin);
            Place(_outputHost, plan.Log, origin);
            Place(_outcomeShell, plan.Result, origin);
            _outcomeShell.AutoScroll = false;
            _outcomeShell.AutoScrollMinSize = Size.Empty;
            Place(_bottomBar, plan.BottomBar, origin);
            PinGridRowPitch();

            int remeasured = MeasureOutcomeShellHeight(innerW);
            if (remeasured <= resultContent + 1) break;
            resultContent = remeasured;
        }

        _outputBox.MinimumSize = new Size(0, plan.Log.Height);
        _outputBox.MaximumSize = new Size(innerW, plan.Log.Height);
        _outputHost.MinimumSize = new Size(0, plan.Log.Height);
        _outputHost.MaximumSize = new Size(innerW, plan.Log.Height);
    }

    static void Place(Control control, Rectangle rect, Point origin)
    {
        control.SetBounds(rect.X - origin.X, rect.Y - origin.Y, Math.Max(1, rect.Width), Math.Max(1, rect.Height));
    }

    int MeasureOutcomeShellHeight(int innerW)
    {
        if (_outcomeShell == null || _outcomePanel == null) return LayoutPx(72);
        _outcomeShell.Width = innerW;
        RelayoutOutcomePanel();
        int panelW = Math.Max(1, innerW - _outcomeShell.Padding.Horizontal);
        _outcomePanel.Width = panelW;
        _outcomePanel.PerformLayout();
        int panelBottom = 0;
        foreach (Control c in _outcomePanel.Controls)
        {
            if (!c.Visible) continue;
            panelBottom = Math.Max(panelBottom, c.Bottom + c.Margin.Bottom);
        }

        return _outcomeShell.Padding.Vertical + panelBottom + LayoutPx(4);
    }

    void SyncRowsScrollAutoScroll()
    {
        if (_rowsScroll == null || _grid == null) return;
        _grid.PerformLayout();
        int contentH = _grid.Height;
        int viewH = _rowsScroll.ClientSize.Height;
        if (contentH <= viewH + 3)
            _rowsScroll.AutoScrollMinSize = Size.Empty;
        else
            _rowsScroll.AutoScrollMinSize = new Size(0, contentH);
    }

    void UpdateOutputPlaceholder()
    {
        bool hasOutput = !string.IsNullOrWhiteSpace(_outputBox.Text) || _running != null;
        _outputPlaceholder.Visible = !hasOutput;
        _outputBox.Visible = hasOutput;
    }

    int MeasureStatusColumnWidthPx() => LayoutPx(UiPresentation.StatusColumnLogicalWidth);

    void EnsureOutcomePrimaryTextVisible()
    {
        _outcomePanel?.BringToFront();
    }

    void ConstrainGridToScrollWidth()
    {
        int w = Math.Max(1, ClientSize.Width - Padding.Horizontal);
        if (_rowsScroll.IsHandleCreated && _rowsScroll.ClientSize.Width > 0)
            w = Math.Min(w, _rowsScroll.ClientSize.Width);
        int gridH = Math.Max(_grid.Height, LayoutPx(48));
        _grid.Width = w;
        _grid.MaximumSize = new Size(w, gridH);
        _grid.MinimumSize = new Size(w, gridH);
        _grid.Height = gridH;
    }

    int GetDescColumnWidthPx()
    {
        if (_grid == null || _grid.ColumnStyles.Count < 4) return 200;
        int total = _grid.Width;
        if (total <= 0) total = _grid.ClientSize.Width;
        if (total <= 0) total = _rowsScroll.ClientSize.Width;
        if (total <= 0) total = ClientSize.Width - Padding.Horizontal - LayoutPx(180 + 84 + UiPresentation.StatusColumnLogicalWidth) - 24;
        int btn = (int)Math.Round(_grid.ColumnStyles[0].Width);
        int tag = (int)Math.Round(_grid.ColumnStyles[1].Width);
        int status = (int)Math.Round(_grid.ColumnStyles[3].Width);
        return Math.Max(48, total - btn - tag - status);
    }

    void RelayoutDescriptionColumns()
    {
        if (_commands.Count == 0) return;
        _grid?.PerformLayout();
        int w = GetDescColumnWidthPx();
        int lineH = Math.Max(LayoutPx(18), Font.Height);
        var singleFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        foreach (var c in _commands)
        {
            if (c.DescriptionLabel == null) continue;
            int cellW = c.MiddleColumn?.ClientSize.Width ?? 0;
            int descW = Math.Max(LayoutPx(24), cellW > 0 ? cellW : w);
            int textW = TextRenderer.MeasureText(c.Description ?? "", Font, Size.Empty, singleFlags).Width;
            bool oneLine = textW <= descW;
            c.DescriptionLabel.AutoEllipsis = false;
            c.DescriptionLabel.UseMnemonic = false;
            _toolTip.SetToolTip(c.DescriptionLabel, null);
            if (oneLine)
            {
                c.DescriptionLabel.AutoSize = false;
                c.DescriptionLabel.Font = Font;
                c.DescriptionLabel.Text = c.Description ?? "";
                c.DescriptionLabel.MaximumSize = new Size(descW, lineH);
                c.DescriptionLabel.Size = new Size(descW, lineH);
                if (c.DescLine != null)
                {
                    c.DescLine.MaximumSize = new Size(descW, lineH);
                    c.DescLine.Size = new Size(descW, lineH);
                }
            }
            else
            {
                int wrapH = Math.Min(LayoutPx(40), Math.Max(lineH * 2, StatusTextLayout.RequiredHeight(c.Description, Font, descW)));
                StatusTextLayout.ApplyWrappedLabel(c.DescriptionLabel, c.Description, descW, Font);
                c.DescriptionLabel.AutoEllipsis = false;
                c.DescriptionLabel.Height = Math.Min(c.DescriptionLabel.Height, wrapH);
                if (c.DescLine != null)
                {
                    c.DescLine.MaximumSize = new Size(descW, c.DescriptionLabel.Height);
                    c.DescLine.Size = new Size(descW, c.DescriptionLabel.Height);
                }
            }
        }
        _grid?.PerformLayout();
    }

    void SyncGridColumnWidth()
    {
        if (_grid?.ColumnStyles == null || _grid.ColumnStyles.Count < 4) return;
        int gridW = _grid.Width > 0 ? _grid.Width : Math.Max(1, _rowsScroll.ClientSize.Width);
        if (gridW <= 1) gridW = Math.Max(1, ClientSize.Width - Padding.Horizontal);
        int btn = LayoutPx(180);
        int tag = MeasureStartHereTagColumnWidthPx();
        int status = MeasureStatusColumnWidthPx();
        _grid.ColumnStyles[0].SizeType = SizeType.Absolute;
        _grid.ColumnStyles[0].Width = btn;
        _grid.ColumnStyles[1].SizeType = SizeType.Absolute;
        _grid.ColumnStyles[1].Width = tag;
        _grid.ColumnStyles[3].SizeType = SizeType.Absolute;
        _grid.ColumnStyles[3].Width = status;
        _grid.ColumnStyles[2].SizeType = SizeType.Absolute;
        _grid.ColumnStyles[2].Width = Math.Max(LayoutPx(48), gridW - btn - tag - status);
        int statusW = status;
        foreach (var c in _commands)
        {
            int inner = Math.Max(8, statusW - LayoutPx(8));
            c.Status.MaximumSize = new Size(inner, LayoutPx(48));
            c.StatusElapsed.MaximumSize = new Size(inner, LayoutPx(48));
            c.StatusCode.MaximumSize = new Size(inner, LayoutPx(48));
            if (c.Bar != null)
            {
                c.Bar.Visible = false;
                c.Bar.MaximumSize = new Size(Math.Max(1, statusW - LayoutPx(12)), LayoutPx(4));
            }
        }
    }

    Size ScaleSize(Size logical) =>
        new(LogicalToDeviceUnits(logical.Width), LogicalToDeviceUnits(logical.Height));

    void RelayoutHeader()
    {
        int w = ClientSize.Width - Padding.Horizontal;
        _header.MaximumSize = new Size(Math.Max(120, w), 0);
        _header.Margin = Padding.Empty;
    }

    void WireRowSelect(RepairCommand cmd)
    {
        void select(object _, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            SelectRow(cmd);
        }
        cmd.RunButton.MouseClick += select;
        if (cmd.StartHereTag != null)
        {
            cmd.StartHereTag.MouseClick += select;
            cmd.StartHereTag.Cursor = Cursors.Hand;
        }
        if (cmd.TagColumn != null)
        {
            cmd.TagColumn.MouseClick += select;
            cmd.TagColumn.Cursor = Cursors.Hand;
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

    void SelectRow(RepairCommand cmd)
    {
        _displayedOutputCommand = cmd;
        RefreshOutputBox(cmd);
        if (cmd.StoredOutcome != null)
        {
            _manualPanelCommand = cmd;
            DisplayCommandOutcome(cmd);
            RunLayoutPass();
        }
    }

    void RefreshOutputBox(RepairCommand cmd)
    {
        _outputBox.Text = cmd?.OutputCapture.ToString() ?? "";
        UpdateOutputPlaceholder();
    }

    int GetOutcomeTextWidthPx()
    {
        if (_outcomeShell == null) return 100;
        int fromClient = ClientSize.Width - Padding.Horizontal - _outcomeShell.Margin.Horizontal
                         - _outcomeShell.Padding.Horizontal;
        int fromPanel = _outcomeShell.ClientSize.Width - _outcomeShell.Padding.Horizontal;
        if (fromPanel <= 0 || fromPanel > fromClient + 2)
            fromPanel = fromClient;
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
        _displayedOutputCommand = cmd;
        foreach (var c in _commands) c.RunButton.Enabled = false;
        _cancel.Enabled = true;
        _cancel.Visible = true;

        cmd.Bar.Visible = false;
        cmd.Bar.Style = ProgressBarStyle.Continuous;
        cmd.Bar.Value = 0;
        _runWatch = Stopwatch.StartNew();
        ShowRunningStatus(cmd);
        cmd.StatusCode.Text = "";
        cmd.OutputCapture.Clear();
        RefreshOutputBox(cmd);

        string exePath = Path.Combine(Environment.SystemDirectory, cmd.Exe);
        AppendSessionLog("");
        AppendSessionLog($"===== {DateTime.Now:yyyy-MM-dd HH:mm:ss}  {cmd.Exe.Replace(".exe", "")} {cmd.Args} =====");
        var sw = Stopwatch.StartNew();
        int exitCode = -1;
        try
        {
            var psi = new ProcessStartInfo(exePath, cmd.Args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true,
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
            AppendSessionLog("ERROR: " + ex.Message);
        }
        finally
        {
            _proc?.Dispose();
            _proc = null;
        }
        sw.Stop();
        _runWatch?.Stop();

        cmd.Bar.Style = ProgressBarStyle.Continuous;
        string elapsed = sw.Elapsed.ToString(@"h\:mm\:ss");
        if (_cancelRequested)
        {
            cmd.Status.Text = "Cancelled";
            cmd.StatusElapsed.Text = elapsed;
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
            ApplyExplanation(cmd, cancelled, exitCode, elapsed, cancelled: true);
        }
        else
        {
            var kind = ErrorExplainer.Classify(cmd.Exe, cmd.Args);
            var explanation = ErrorExplainer.Explain(kind, exitCode, cmd.OutputCapture.ToString(), cmd.Args);
            ApplyExplanation(cmd, explanation, exitCode, elapsed, cancelled: false);
        }
        ShowPanelAfterRun(cmd);
        AppendSessionLog($"===== Finished: exit code {exitCode}, elapsed {elapsed}{(_cancelRequested ? ", CANCELLED" : "")} =====");

        _running = null;
        cmd.Bar.Visible = false;
        foreach (var c in _commands) c.RunButton.Enabled = true;
        _cancel.Enabled = false;
        _cancel.Visible = false;
        UpdateOutputPlaceholder();
    }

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
                cmd.Bar.Value = Math.Clamp((int)(pct.Value * 10), 0, cmd.Bar.Maximum);
            if (_running == cmd)
                ShowRunningStatus(cmd);
            if (!progressOnly)
            {
                AppendSessionLog(text);
                cmd.OutputCapture.AppendLine(text);
                if (_displayedOutputCommand == cmd)
                    RefreshOutputBox(cmd);
            }
        });
    }

    void ApplyExplanation(RepairCommand cmd, RepairResultExplanation explanation, int exitCode, string elapsed, bool cancelled)
    {
        var (summary, color) = UiPresentation.StatusPresentation(explanation, exitCode, cancelled);

        cmd.Status.Text = summary;
        cmd.StatusElapsed.Text = string.IsNullOrWhiteSpace(elapsed) ? "" : elapsed;
        cmd.StatusElapsed.Visible = !string.IsNullOrWhiteSpace(elapsed);
        cmd.Status.ForeColor = UiPresentation.StatusForeColorForSummary(summary, color);
        cmd.Status.Font = UiPresentation.StatusFontForSummary(summary, Font);
        cmd.Bar.Visible = false;

        if (explanation.TreatAsSuccess && !cancelled)
            cmd.Bar.Value = cmd.Bar.Maximum;

        string reason = explanation.IsKnown
            ? explanation.Reason
            : "The check reported problems or could not finish cleanly.";
        string next = explanation.NextStep ?? "";
        string code = explanation.RawCode ?? "";

        string hex = UiPresentation.StatusColumnHexCode(exitCode, explanation);
        cmd.StatusCode.Text = hex;
        string tip = !string.IsNullOrEmpty(code) ? code : hex;
        _toolTip.SetToolTip(cmd.Status, string.IsNullOrEmpty(tip) ? null : tip);

        cmd.StoredOutcome = new CommandOutcome
        {
            Explanation = explanation,
            ExitCode = exitCode,
            Elapsed = elapsed,
            Summary = summary,
            StatusColor = color,
            Reason = reason,
            NextStep = next,
            RawCode = code
        };

        if (ComponentStoreTracker.IsHealthScanArgs(cmd.Args))
            _componentStore.ApplyHealthScan(explanation);
        else if (ComponentStoreTracker.IsRestoreArgs(cmd.Args))
        {
            _componentStore.ApplyRestore(explanation, exitCode, cancelled);
            if (ComponentStoreStateRules.ShouldShowRestoreSupplement(_componentStore.State))
                RefreshHealthScanRowsAfterRestore(explanation, exitCode, elapsed);
        }

        AppendSessionLog($"Outcome: {reason}");
        if (!string.IsNullOrEmpty(next))
            AppendSessionLog($"Next: {next}");
        if (!string.IsNullOrEmpty(code))
            AppendSessionLog(code);
    }

    void ShowPanelAfterRun(RepairCommand justFinished)
    {
        _manualPanelCommand = null;
        _displayedOutputCommand = justFinished;
        RefreshOutputBox(justFinished);
        DisplayCommandOutcome(justFinished);
        RunLayoutPass();
    }

    void DisplayCommandOutcome(RepairCommand cmd)
    {
        if (cmd?.StoredOutcome == null) return;
        _panelCommand = cmd;
        var o = cmd.StoredOutcome;
        _panelReason = BuildPanelReason(cmd, o);
        _panelNext = o.NextStep ?? "";
        _panelCode = !string.IsNullOrEmpty(o.RawCode)
            ? o.RawCode
            : ErrorExplainer.FormatRawCode(cmd.StoredOutcome.ExitCode);
        _panelElapsed = o.Elapsed ?? "";
        _panelNext = "";
        _panelCode = UiPresentation.FormatOutcomeMetaLine(o.ExitCode, _panelElapsed);
        bool cancelled = string.Equals(o.Summary, "Cancelled", StringComparison.Ordinal);
        _outcomeState.Text = UiPresentation.OutcomeTitleText(o.Explanation, o.ExitCode, cancelled);
        _outcomeState.ForeColor = o.StatusColor;
        _outcomeTitleRest.Text = string.IsNullOrEmpty(_outcomeState.Text)
            ? cmd.Title
            : $"\u2014 {cmd.Title}";
        _outcomeNext.Text = "";
        _outcomeNext.Visible = false;
        _outcomeElapsed.Text = "";
        _outcomeElapsed.Visible = false;
        RelayoutOutcomeHeader();
        RelayoutOutcomePanel();
    }

    int OutcomeBodyTextInsetPx() => LayoutPx(OutcomeTextLayout.BodyLabelInsetLogicalPx);

    void OnOutcomeHeaderPaint(object sender, PaintEventArgs e)
    {
        if (_outcomeHeader == null) return;
        var ink = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        int inset = OutcomeBodyTextInsetPx();
        int boundsH = _outcomeHeader.ClientSize.Height;
        int boundsW = _outcomeHeader.ClientSize.Width;
        string state = _outcomeState.Text ?? "";
        string rest = _outcomeTitleRest.Text ?? "";

        if (rest.Length == 0)
        {
            if (state.Length > 0)
            {
                TextRenderer.DrawText(e.Graphics, state, _outcomeState.Font,
                    new Rectangle(inset, 0, Math.Max(1, boundsW - inset), boundsH), _outcomeState.ForeColor, ink);
            }

            return;
        }

        var titleFont = _outcomeState.Font;
        string full = state.Length > 0 ? state + " " + rest : rest;
        int prefixChars = state.Length > 0 ? state.Length + 1 : 0;
        int x = inset;
        if (prefixChars > 0)
        {
            string prefix = full[..prefixChars];
            x = inset + TextRenderer.MeasureText(e.Graphics, prefix, titleFont, Size.Empty, ink).Width;
            TextRenderer.DrawText(e.Graphics, state, titleFont,
                new Rectangle(inset, 0, Math.Max(1, boundsW - inset), boundsH), _outcomeState.ForeColor, ink);
        }

        TextRenderer.DrawText(e.Graphics, rest, _outcomeTitleRest.Font,
            new Rectangle(x, 0, Math.Max(1, boundsW - x), boundsH), _outcomeTitleRest.ForeColor, ink);
    }

    void RelayoutOutcomeHeader()
    {
        if (_outcomeHeader == null) return;
        int w = Math.Max(80, GetOutcomeTextWidthPx());
        using var g = _outcomeHeader.CreateGraphics();
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        int headerH = 0;
        if (!string.IsNullOrEmpty(_outcomeState.Text))
            headerH = Math.Max(headerH,
                TextRenderer.MeasureText(g, _outcomeState.Text, _outcomeState.Font, Size.Empty, flags).Height);
        if (!string.IsNullOrEmpty(_outcomeTitleRest.Text))
            headerH = Math.Max(headerH,
                TextRenderer.MeasureText(g, _outcomeTitleRest.Text, _outcomeTitleRest.Font, Size.Empty, flags).Height);
        _outcomeHeader.Height = Math.Max(LayoutPx(16), headerH);
        _outcomeHeader.Width = w;
        _outcomeHeader.Invalidate();
    }

    void RelayoutOutcomePanel()
    {
        if (_outcomePanel == null) return;
        int w = GetOutcomeTextWidthPx();
        ApplyWrappedTight(_outcomeReason, _panelReason, Font, w);
        _outcomeReason.Margin = new Padding(0, 0, 0, LayoutPx(4));
        ConfigureOutcomeDetailLine(_outcomeNext, "", w, Font);
        var metaFont = new Font("Segoe UI", 9f, FontStyle.Regular);
        ConfigureOutcomeDetailLine(_outcomeCode, _panelCode, w, metaFont);
        _outcomeCode.Margin = Padding.Empty;
        ConfigureOutcomeDetailLine(_outcomeElapsed, "", w, Font);
        foreach (var lbl in new[] { _outcomeReason, _outcomeNext })
        {
            lbl.AutoEllipsis = false;
            lbl.MaximumSize = new Size(w, 0);
        }
        CompactOutcomePanelRows();
        RelayoutOutcomeHeader();
    }

    void CompactOutcomePanelRows()
    {
        for (int i = 1; i < _outcomePanel.RowStyles.Count; i++)
            _outcomePanel.RowStyles[i] = new RowStyle(SizeType.AutoSize);

        int row = 1;
        _outcomePanel.SetCellPosition(_outcomeReason, new TableLayoutPanelCellPosition(0, row));
        row++;
        if (_outcomeNext.Visible)
        {
            _outcomePanel.SetCellPosition(_outcomeNext, new TableLayoutPanelCellPosition(0, row));
            row++;
        }
        else
        {
            _outcomePanel.SetCellPosition(_outcomeNext, new TableLayoutPanelCellPosition(0, 4));
            _outcomePanel.RowStyles[4] = new RowStyle(SizeType.Absolute, 0);
        }

        if (_outcomeCode.Visible)
        {
            _outcomePanel.SetCellPosition(_outcomeCode, new TableLayoutPanelCellPosition(0, row));
            row++;
        }

        if (_outcomeElapsed.Visible)
            _outcomePanel.SetCellPosition(_outcomeElapsed, new TableLayoutPanelCellPosition(0, row));

        _outcomePanel.PerformLayout();
    }

    void ConfigureOutcomeDetailLine(Label label, string text, int widthPx, Font font)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            label.Text = "";
            label.Visible = false;
            label.Margin = Padding.Empty;
            label.Size = new Size(widthPx, 0);
            return;
        }

        label.Visible = true;
        label.AutoEllipsis = false;
        label.UseMnemonic = false;
        label.UseCompatibleTextRendering = false;
        label.Font = font;
        label.ForeColor = UiPresentation.DescriptionForeColor;
        label.Text = text;
        label.AutoSize = true;
        label.MaximumSize = new Size(widthPx, 0);
        label.Margin = new Padding(0, 0, 0, 2);
    }

    public void RelayoutOutcomePanelForTest() => RelayoutOutcomePanel();
    public void RunLayoutPassForTest()
    {
        RunLayoutPass();
        UpdateOutputPlaceholder();
        if (_testLogicalClientW > 0)
            SyncNativeClientSizeForTest();
    }
    public RepairCommand PanelCommandForTest => _panelCommand;
    public void ShowPanelAfterRunForTest(RepairCommand justFinished) => ShowPanelAfterRun(justFinished);
    public int OutcomeBottomInsetPxForTest()
    {
        var shell = RectangleToClient(_outcomeShell.RectangleToScreen(_outcomeShell.ClientRectangle));
        return ClientSize.Height - shell.Bottom - Padding.Bottom;
    }

    public int OutcomeShellContentHeightPxForTest() =>
        MeasureOutcomeShellHeight(Math.Max(1, ClientSize.Width - Padding.Horizontal));
    public void SelectRowForTest(RepairCommand cmd) => SelectRow(cmd);

    public string OutcomeReasonTextForTest => _outcomeReason?.Text ?? "";
    public Label OutcomeReasonForTest => _outcomeReason;
    public Label OutcomeStateForTest => _outcomeState;
    public Label OutcomeTitleRestForTest => _outcomeTitleRest;
    public Label OutcomeNextForTest => _outcomeNext;
    public Label OutcomeCodeForTest => _outcomeCode;
    public Label OutcomeElapsedForTest => _outcomeElapsed;
    public IntroLabel IntroLabelForTest => _header;

    public bool RowsScrollHasVerticalScrollbarForTest =>
        _rowsScroll.IsHandleCreated && _rowsScroll.VerticalScroll.Visible;

    public bool RowsScrollNeedsVerticalScrollbarForTest =>
        _grid != null && _rowsScroll != null && _grid.Height > _rowsScroll.ClientSize.Height + LayoutPx(8);

    public int MeasureStatusColumnWidthPxForTest() => MeasureStatusColumnWidthPx();

    public string DescriptionToolTipForTest(RepairCommand cmd) =>
        cmd?.DescriptionLabel == null ? "" : _toolTip.GetToolTip(cmd.DescriptionLabel);

    public string StatusToolTipForTest(RepairCommand cmd) =>
        cmd?.Status == null ? "" : _toolTip.GetToolTip(cmd.Status);

    public bool IsSfcRowVisibleInRowsViewportForTest()
    {
        var sfc = GetCommandByTitle("SFC Scan").RunButton;
        var sfcScreen = sfc.RectangleToScreen(sfc.ClientRectangle);
        var viewScreen = _rowsScroll.RectangleToScreen(_rowsScroll.ClientRectangle);
        return viewScreen.Contains(sfcScreen) || RowsScrollHasVerticalScrollbarForTest;
    }

    public int GridToLogGapPxForTest()
    {
        var gridScreen = _grid.RectangleToScreen(new Rectangle(0, 0, _grid.Width, _grid.Height));
        var logScreen = _outputHost.RectangleToScreen(_outputHost.ClientRectangle);
        return logScreen.Top - gridScreen.Bottom;
    }

    public OutcomeHeaderPanel OutcomeHeaderForTest => _outcomeHeader;

    public int OutcomeTitleGapPxForTest()
    {
        if (_outcomeHeader == null) return 0;
        using var g = _outcomeHeader.CreateGraphics();
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        return TextRenderer.MeasureText(g, " ", _outcomeState.Font,
            new Size(int.MaxValue, int.MaxValue), flags).Width;
    }

    public int BottomBarBottomInsetPxForTest()
    {
        var bar = RectangleToClient(_bottomBar.RectangleToScreen(_bottomBar.ClientRectangle));
        return ClientSize.Height - Padding.Bottom - bar.Bottom;
    }

    public IReadOnlyList<int> CommandRowPitchPxForTest()
    {
        var tops = _commands.Select(c => c.RunButton.Top).ToList();
        var pitches = new List<int>(tops.Count - 1);
        for (int i = 1; i < tops.Count; i++)
            pitches.Add(tops[i] - tops[i - 1]);
        return pitches;
    }

    public bool IsComponentCleanupRowFullyVisibleForTest()
    {
        var btn = GetCommandByTitle("Component Cleanup").RunButton;
        var btnScreen = btn.RectangleToScreen(btn.ClientRectangle);
        var viewScreen = _rowsScroll.RectangleToScreen(_rowsScroll.ClientRectangle);
        return viewScreen.Contains(btnScreen);
    }

    public void ApplyExplanationForTest(RepairCommand cmd, RepairResultExplanation explanation, int exitCode, string elapsed)
        => ApplyExplanation(cmd, explanation, exitCode, elapsed, cancelled: false);

    public void ClearSessionLogForTest() => ClearSessionLog();

    public static int DevicePixelsFromLogical(int logicalPx, int dpi) =>
        (int)Math.Round(logicalPx * (dpi / 96.0));

    public int TestTargetDpiForTest => _testTargetDpi > 0 ? _testTargetDpi : DeviceDpi;
    public int TestLogicalClientWidthForTest => _testLogicalClientW;
    public int TestLogicalClientHeightForTest => _testLogicalClientH;

    [StructLayout(LayoutKind.Sequential)]
    struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")]
    static extern bool GetClientRect(IntPtr hWnd, out NativeRect lpRect);

    [DllImport("user32.dll")]
    static extern bool AdjustWindowRectExForDpi(ref NativeRect lpRect, uint dwStyle, bool bMenu, uint dwExStyle, uint dpi);

    public Size NativeClientSizeForTest()
    {
        if (!IsHandleCreated) return ClientSize;
        return GetClientRect(Handle, out var r)
            ? new Size(r.Right - r.Left, r.Bottom - r.Top)
            : ClientSize;
    }

    /// <summary>WinForms <see cref="Form.ClientSize"/> can diverge from the HWND at simulated test DPI on a 96 DPI host.</summary>
    public void SyncNativeClientSizeForTest()
    {
        if (_testLogicalClientW <= 0 || !IsHandleCreated) return;
        var target = TargetTestClientSize();
        if (NativeClientSizeForTest() != target)
        {
            uint dpi = (uint)Math.Max(96, _testTargetDpi > 0 ? _testTargetDpi : DeviceDpi);
            var frame = new NativeRect { Left = 0, Top = 0, Right = target.Width, Bottom = target.Height };
            if (AdjustWindowRectExForDpi(ref frame, (uint)CreateParams.Style, bMenu: false, (uint)CreateParams.ExStyle, dpi))
            {
                int outerW = frame.Right - frame.Left;
                int outerH = frame.Bottom - frame.Top;
                var b = Bounds;
                SetBounds(b.X, b.Y, outerW, outerH, BoundsSpecified.Size);
            }
        }

        if (ClientSize == target) return;
        ClientSize = target;
        PerformLayout();
        Application.DoEvents();
    }

    /// <summary>Sets client size for layout/screenshot tests at logical dimensions and target DPI.</summary>
    public void ConfigureTestViewport(int logicalClientW, int logicalClientH, int targetDpi)
    {
        AutoScaleMode = AutoScaleMode.None;
        AutoScaleDimensions = new SizeF(96F, 96F);
        ApplyTestDpi(targetDpi);
        _testLogicalClientW = logicalClientW;
        _testLogicalClientH = logicalClientH;
        MinimumSize = Size.Empty;
        MaximumSize = Size.Empty;
        _rowsScroll.AutoScroll = true;

        ClientSize = TargetTestClientSize();
        FinishTestViewportLayout();
    }

    /// <summary>Matches real minimum window: outer bounds at logical 860×660, not client-forced size.</summary>
    public void ConfigureTestMinimumOuter(int logicalOuterW, int logicalOuterH, int targetDpi)
    {
        AutoScaleMode = AutoScaleMode.None;
        AutoScaleDimensions = new SizeF(96F, 96F);
        ApplyTestDpi(targetDpi);
        int ow = DevicePixelsFromLogical(logicalOuterW, targetDpi);
        int oh = DevicePixelsFromLogical(logicalOuterH, targetDpi);
        MinimumSize = new Size(ow, oh);
        MaximumSize = new Size(ow, oh);
        Size = new Size(ow, oh);
        _rowsScroll.AutoScroll = true;
        FinishTestViewportLayout();
    }

    void ApplyTestDpi(int targetDpi)
    {
        _testTargetDpi = targetDpi;
        _testDpiScaled = targetDpi != 96;
        if (targetDpi != 96)
        {
            float uiScale = targetDpi / 96f;
            Font = new Font(Font.FontFamily, Math.Min(14f, 9.5f * uiScale), Font.Style);
            var outcomeTitle = new Font("Segoe UI", Math.Min(16f, 10f * uiScale), FontStyle.Bold);
            _outcomeState.Font = outcomeTitle;
            _outcomeTitleRest.Font = outcomeTitle;
            _outcomeCode.Font = new Font("Segoe UI", Math.Max(9f, 9f * uiScale));
            _outcomeElapsed.Font = new Font("Segoe UI", Math.Max(9f, 9f * uiScale));
        }
    }

    void RescaleCommandChromeForTestDpi()
    {
        if (_testTargetDpi <= 0) return;
        int buttonH = LayoutPx(40);
        int btnW = LayoutPx(172);
        int statusW = LayoutPx(UiPresentation.StatusColumnLogicalWidth);
        int barH = LayoutPx(20);
        int bottomBtnH = LayoutPx(32);

        foreach (var c in _commands)
        {
            c.RunButton.Height = buttonH;
            c.RunButton.MinimumSize = new Size(btnW, buttonH);
            c.RunButton.MaximumSize = new Size(btnW, buttonH);
            c.Bar.Height = barH;
            c.Status.MaximumSize = new Size(statusW, 0);
            c.StatusElapsed.MaximumSize = new Size(statusW, 0);
            c.StatusCode.MaximumSize = new Size(statusW, 0);
        }

        if (_grid?.ColumnStyles.Count >= 4)
        {
            _grid.ColumnStyles[0].Width = LayoutPx(180);
            _grid.ColumnStyles[1].Width = MeasureStartHereTagColumnWidthPx();
            _grid.ColumnStyles[3].Width = LayoutPx(UiPresentation.StatusColumnLogicalWidth);
        }

        foreach (Control child in _bottomBar.Controls)
        {
            if (child is Button btn)
                btn.Height = bottomBtnH;
        }

    }

    void FinishTestViewportLayout()
    {
        if (_testLogicalClientW > 0)
            ClientSize = TargetTestClientSize();
        RescaleCommandChromeForTestDpi();
        int contentW = Math.Max(1, ClientSize.Width - Padding.Horizontal);
        _grid.Width = contentW;
        int gridH = LayoutPx(48) * Math.Max(1, _commands.Count);
        _grid.MinimumSize = new Size(contentW, gridH);
        _grid.MaximumSize = new Size(contentW, gridH);
        PerformLayout();
        RunLayoutPass();
        for (int i = 0; i < 2; i++)
        {
            Application.DoEvents();
            PerformLayout();
            RunLayoutPass();
        }
        EnsureOutcomePrimaryTextVisible();
        ActiveControl = null;
    }

    Size TargetTestClientSize()
    {
        if (_testLogicalClientW <= 0 || _testLogicalClientH <= 0)
            return ClientSize;
        return new Size(
            DevicePixelsFromLogical(_testLogicalClientW, Math.Max(96, _testTargetDpi)),
            DevicePixelsFromLogical(_testLogicalClientH, Math.Max(96, _testTargetDpi)));
    }

    public void PrepareForClientScreenshotForTest()
    {
        InvalidateControlTree(this);
        Update();
        Refresh();
    }

    static void InvalidateControlTree(Control control)
    {
        if (control == null) return;
        control.Invalidate(true);
        foreach (Control child in control.Controls)
            InvalidateControlTree(child);
    }

    /// <summary>Scales the form for layout/screenshot tests when the runner monitor is not at target DPI.</summary>
    public void ApplyDpiScaleForTest(int targetDpi)
    {
        float factor = targetDpi / (float)Math.Max(96, DeviceDpi);
        if (!_testDpiScaled && Math.Abs(factor - 1f) > 0.02f)
        {
            Scale(new SizeF(factor, factor));
        }

        ApplyTestDpi(targetDpi);
        RescaleCommandChromeForTestDpi();
        OnFormDpiChanged();
    }

    static void ApplyWrapped(Label label, string text, Font font, int widthPx)
    {
        if (string.IsNullOrEmpty(text))
        {
            ClearWrapped(label, widthPx);
            return;
        }
        StatusTextLayout.ApplyWrappedLabel(label, text, widthPx, font);
    }

    static void ApplyWrappedTight(Label label, string text, Font font, int widthPx)
    {
        if (string.IsNullOrEmpty(text))
        {
            ClearWrapped(label, widthPx);
            return;
        }

        StatusTextLayout.ApplyWrappedLabel(label, text, widthPx, font);
        var measured = StatusTextLayout.MeasureWrapped(text, font, widthPx);
        label.Height = Math.Max(font.Height, measured.Height);
    }

    static void ClearWrapped(Label label, int widthPx)
    {
        label.Text = "";
        label.AutoEllipsis = false;
        label.AutoSize = true;
        label.MaximumSize = new Size(widthPx, 0);
        label.Size = new Size(widthPx, 0);
    }

    public void PreviewOutcomeForTest(RepairCommand cmd, RepairResultExplanation explanation, string elapsed, int exitCode = 0)
    {
        ApplyExplanation(cmd, explanation, exitCode, elapsed, cancelled: false);
        DisplayCommandOutcome(cmd);
        RunLayoutPass();
    }

    public void ApplyRowStatusForTest(RepairCommand cmd, RepairResultExplanation explanation, string elapsed, int exitCode = 0)
    {
        ApplyExplanation(cmd, explanation, exitCode, elapsed, cancelled: false);
        RunLayoutPass();
    }

    public void PreviewRunningRowForTest(RepairCommand cmd, double pct = 45.0)
    {
        cmd.Bar.Visible = false;
        cmd.Bar.Style = ProgressBarStyle.Continuous;
        cmd.Bar.Value = Math.Clamp((int)(pct * 10), 0, cmd.Bar.Maximum);
        cmd.Status.Text = "Running";
        cmd.Status.ForeColor = UiPresentation.StatusRunningForeColor;
        cmd.Status.Font = UiPresentation.StatusFontForSummary("Running", Font);
        cmd.StatusElapsed.Text = "0:01:12";
        cmd.StatusElapsed.Visible = true;
        RunLayoutPass();
    }

    public void SetSampleOutputForTest(RepairCommand cmd, string text)
    {
        cmd.OutputCapture.Clear();
        if (!string.IsNullOrEmpty(text))
            cmd.OutputCapture.Append(text);
        _displayedOutputCommand = cmd;
        RefreshOutputBox(cmd);
    }

    void ShowRunningStatus(RepairCommand cmd)
    {
        cmd.Bar.Visible = false;
        cmd.Status.Text = "Running";
        cmd.Status.ForeColor = UiPresentation.StatusRunningForeColor;
        cmd.Status.Font = UiPresentation.StatusFontForSummary("Running", Font);
        var elapsed = _runWatch?.Elapsed ?? TimeSpan.Zero;
        cmd.StatusElapsed.Text = elapsed.ToString(@"h\:mm\:ss");
        cmd.StatusElapsed.Visible = true;
        if (_grid != null)
            LayoutStatusInRow(cmd, LayoutPx(UiPresentation.RowPitchLogicalPx));
    }

    public int RowPitchPxForTest() => LayoutPx(UiPresentation.RowPitchLogicalPx);

    public Rectangle CommandRowClientBoundsForTest(RepairCommand cmd)
    {
        var btn = cmd?.RunButton;
        if (btn == null || _grid == null) return Rectangle.Empty;
        var r = RectangleToClient(btn.RectangleToScreen(btn.ClientRectangle));
        int pitch = LayoutPx(UiPresentation.RowPitchLogicalPx);
        int top = r.Top - Math.Max(0, (pitch - r.Height) / 2);
        var grid = RectangleToClient(_grid.RectangleToScreen(_grid.ClientRectangle));
        return new Rectangle(grid.Left, top, grid.Width, pitch);
    }

    public RepairCommand GetCommandByTitle(string title)
        => _commands.First(c => c.Title.Equals(title, StringComparison.Ordinal));

    void AppendSessionLog(string s)
    {
        if (_sessionLog.Length > 2_000_000) _sessionLog.Remove(0, _sessionLog.Length - 1_000_000);
        _sessionLog.Append(s);
        _sessionLog.AppendLine();
    }

    public void AppendSessionLogForTest(string s) => AppendSessionLog(s);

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
            AppendSessionLog("Cancel requested — process stopped.");
        }
        catch (Exception ex) { AppendSessionLog("Cancel failed: " + ex.Message); }
    }

    void OnFormClosing(object sender, FormClosingEventArgs e)
    {
        if (_running == null) return;
        if (MessageBox.Show(this, $"{_running.Title} is still running. Stop it and exit?", "Exit", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
        { e.Cancel = true; return; }
        try { _cancelRequested = true; _proc?.Kill(true); } catch { }
    }

    void CopySessionLog()
    {
        if (_sessionLog.Length == 0) return;
        string text = _sessionLog.ToString();
        if (CopySessionLogForTest != null)
        {
            CopySessionLogForTest(text);
            LastCopiedSessionLogForTest = text;
            return;
        }
        Clipboard.SetText(text);
        LastCopiedSessionLogForTest = text;
    }

    void ClearSessionLog()
    {
        _sessionLog.Clear();
        _outputBox.Clear();
        UpdateOutputPlaceholder();
    }

    void SaveLog()
    {
        if (_sessionLog.Length == 0) return;
        string text = _sessionLog.ToString();
        if (TrySaveSessionLogForTest != null)
        {
            TrySaveSessionLogForTest(text);
            return;
        }
        using var dlg = new SaveFileDialog { Filter = "Text file|*.txt", FileName = $"repair-log-{DateTime.Now:yyyyMMdd-HHmm}.txt" };
        if (dlg.ShowDialog(this) == DialogResult.OK) File.WriteAllText(dlg.FileName, text);
    }

    string BuildPanelReason(RepairCommand cmd, CommandOutcome o)
    {
        if (ComponentStoreTracker.IsRestoreArgs(cmd.Args)
            && ComponentStoreStateRules.ShouldShowRestoreSupplement(_componentStore.State))
        {
            return ComponentStoreStateRules.RestorePanelSupplement + Environment.NewLine + o.Reason;
        }
        if (ComponentStoreTracker.IsHealthScanArgs(cmd.Args)
            && string.Equals(o.Summary, ComponentStoreStateRules.ResolvedScanRowStatus, StringComparison.Ordinal))
        {
            return ComponentStoreStateRules.ResolvedScanRowDetail;
        }
        return o.Reason;
    }

    void RefreshHealthScanRowsAfterRestore(RepairResultExplanation restoreExplanation, int exitCode, string elapsed)
    {
        if (!restoreExplanation.TreatAsSuccess || UiPresentation.IsRestartNeeded(restoreExplanation, exitCode))
            return;
        foreach (var c in _commands)
        {
            if (!ComponentStoreTracker.IsHealthScanArgs(c.Args) || c.StoredOutcome == null)
                continue;
            if (!c.StoredOutcome.Explanation.IsComponentStoreRepairableWarning)
                continue;
            var resolved = new RepairResultExplanation
            {
                TreatAsSuccess = true,
                Reason = ComponentStoreStateRules.RestorePanelSupplement,
                NextStep = "",
                RawCode = c.StoredOutcome.RawCode,
                IsKnown = true
            };
            ApplyResolvedHealthScanRow(c, resolved, c.StoredOutcome.ExitCode, c.StoredOutcome.Elapsed);
        }
    }

    void ApplyResolvedHealthScanRow(RepairCommand cmd, RepairResultExplanation explanation, int exitCode, string elapsed)
    {
        var (summary, color) = (ComponentStoreStateRules.ResolvedScanRowStatus, UiPresentation.StatusDoneForeColor);
        cmd.Status.Text = summary;
        cmd.StatusElapsed.Text = string.IsNullOrWhiteSpace(elapsed) ? cmd.StatusElapsed.Text : elapsed;
        cmd.StatusElapsed.Visible = !string.IsNullOrWhiteSpace(cmd.StatusElapsed.Text);
        cmd.Status.ForeColor = UiPresentation.StatusForeColorForSummary(summary, color);
        cmd.Status.Font = UiPresentation.StatusFontForSummary(summary, Font);
        _toolTip.SetToolTip(cmd.Status, ComponentStoreStateRules.ResolvedScanRowDetail);
        cmd.StoredOutcome = new CommandOutcome
        {
            Explanation = explanation,
            ExitCode = exitCode,
            Elapsed = cmd.StatusElapsed.Text,
            Summary = summary,
            StatusColor = color,
            Reason = ComponentStoreStateRules.ResolvedScanRowDetail,
            NextStep = "",
            RawCode = explanation.RawCode
        };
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
