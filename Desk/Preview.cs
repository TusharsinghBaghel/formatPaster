using PasteLens.Ai;

namespace PasteLens;

sealed class Preview : Form
{
    public Stamp SourceStamp { get; }
    public StagedFormat? Staged { get; private set; }
    public Preview(IDesktop desktop, Clip clip, Target target, Point anchor, StagedFormat? previous = null, ITableModel? localModel = null)
    {
        SourceStamp = clip.Stamp;
        SuspendLayout();
        Text = "PasteLens   /   " + clip.Formats;
        AccessibleDescription = "Choose a destination. Tab to inspect the result. Enter replaces the clipboard. Escape cancels.";
        ShowIcon = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        MinimumSize = new(420, 315); ClientSize = new(508, 364);
        Font = new Font("Segoe UI", 10);
        ShowInTaskbar = false; MaximizeBox = false; MinimizeBox = false;
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(14), ColumnCount = 1, RowCount = 5 };
        Controls.Add(panel);
        panel.RowStyles.Add(new(SizeType.AutoSize));
        panel.RowStyles.Add(new(SizeType.AutoSize));
        panel.RowStyles.Add(new(SizeType.Percent, 100));
        panel.RowStyles.Add(new(SizeType.AutoSize));
        panel.RowStyles.Add(new(SizeType.AutoSize));
        var chooser = new ComboBox { TabIndex = 0, Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Destination" };
        chooser.Items.AddRange(["Plain text  /  Notepad", "Word  /  editable HTML", "Excel  /  typed cells + guarded TSV", "WhatsApp  /  draft text", "Markdown  /  convert selection", "Original text"]);
        chooser.SelectedIndex = (int)target;
        var options = new FlowLayoutPanel { TabIndex = 1, Dock = DockStyle.Top, AutoSize = true };
        var infer = new CheckBox { TabIndex = 0, Text = "&Infer loose columns", Checked = true, AutoSize = true };
        var source = new CheckBox { TabIndex = 1, Text = "Word &HTML source", AutoSize = true };
        var assist = new Button
        {
            TabIndex = 2, Text = "Local &AI suggestion", AutoSize = true, Visible = false,
            AccessibleDescription = "Asks a model running on this computer whether the first row is a header. Review the result before replacing the clipboard."
        };
        // Default preview does not probe or start a backend.
        localModel ??= Environment.GetEnvironmentVariable("PASTELENS_LOCAL_AI") == "1" ? new LoopbackModel() : null;
        var candidate = localModel != null && previous == null ? TableCandidate.Find(clip) : null;
        options.Controls.AddRange([infer, source, assist]);
        var body = new TextBox { TabIndex = 2, AccessibleDescription = "Read only. Shows up to 24,000 characters. The entire output is staged.", Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 10), AccessibleName = "Output text preview" };
        var status = new Label { UseMnemonic = false, LiveSetting = System.Windows.Forms.Automation.AutomationLiveSetting.Polite, AutoSize = true, MaximumSize = new Size(460, 0), Padding = new Padding(0, 6, 0, 6) };
        var buttons = new FlowLayoutPanel { TabIndex = 3, AutoSize = true, Dock = DockStyle.Top, FlowDirection = FlowDirection.RightToLeft };
        var copy = new Button { TabIndex = 0, AccessibleDescription = "Replaces all clipboard formats with the full result. Then use Ctrl+V.", Text = "&Replace clipboard", AutoSize = true, Padding = new Padding(8, 3, 8, 3), BackColor = SystemColors.Highlight, ForeColor = SystemColors.HighlightText };
        var cancel = new Button { TabIndex = 1, Text = "&Cancel", AutoSize = true, Padding = new Padding(8, 3, 8, 3) };
        cancel.Click += (_, _) => Close();
        buttons.Controls.AddRange([copy, cancel]); CancelButton = cancel; AcceptButton = copy;
        foreach (var c in new Control[] { chooser, options, body, status, buttons }) panel.Controls.Add(c);
        Payload? output = null;
        (Target Mode, bool Infer)? rendered = null;
        bool expired = false;
        CancellationTokenSource? pendingAssist = null;
        Payload? suggestion = null;
        void CancelAssist()
        {
            pendingAssist?.Cancel();
            pendingAssist = null;
            suggestion = null;
        }
        bool hasTabs = clip.Text.Contains('\t');
        void Expire()
        {
            CancelAssist();
            expired = true;
            output = null;
            copy.Enabled = false;
            chooser.Enabled = options.Enabled = false;
            body.Clear();
            status.Text = "Clipboard or focus changed. Reopen preview.";
            cancel.Focus();
        }
        Activated += (_, _) =>
        {
            if (!expired && SourceStamp.Valid && desktop.Current is { Valid: true } stamp && stamp != SourceStamp)
                Expire();
        };
        void UpdateView(object? sender, EventArgs e)
        {
            if (expired || chooser.SelectedIndex < 0) return;
            var mode = (Target)chooser.SelectedIndex;
            source.Visible = source.Enabled = mode == Target.Word;
            infer.Enabled = mode != Target.Original && !(mode == Target.Excel && hasTabs) &&
                !(mode == Target.Markdown && (hasTabs || clip.IncomingHtml != null));
            assist.Visible = candidate != null && TableCandidate.Supports(mode);
            assist.Enabled = pendingAssist == null;
            options.Visible = source.Enabled || infer.Enabled || assist.Visible;
            try
            {
                if (output == null || rendered != (mode, infer.Checked))
                {
                    output = PreviewContext.Render(clip, mode, infer.Checked, previous);
                    rendered = (mode, infer.Checked);
                }
                if (suggestion != null) output = suggestion;
                if (output == null)
                {
                    options.Visible = false;
                    body.Text = PreviewContext.VisibleText(clip.Text);
                    body.AccessibleName = "Current clipboard text";
                    copy.Enabled = false;
                    status.Text = previous == new StagedFormat(clip.Stamp, mode)
                        ? "Already formatted for this profile. Press Esc, then Ctrl+V. Copy the source again to revise it."
                        : "No usable text for this profile. Choose another destination or press Esc.";
                    return;
                }
                string result = source.Checked && source.Enabled ? output.Html! : output.Text;
                body.AccessibleName = mode switch
                {
                    Target.Excel => "Guarded tab-separated fallback",
                    Target.Markdown => "Markdown source",
                    Target.Word when source.Checked => "Generated Word HTML",
                    _ => "Output text preview"
                };
                body.Text = PreviewContext.VisibleText(result);
                body.SelectionStart = 0;
                copy.Enabled = true;
                string shown = mode switch
                {
                    Target.Word when !source.Checked => "Showing plain fallback.",
                    Target.Excel => "Guarded TSV shown.",
                    _ => ""
                };
                string note = (shown + " " + string.Join(" ", output.Notes)).Trim();
                status.Text = (note.Length == 0 ? "" : note + "\r\n") +
                    "Replaces all formats. Then paste with Ctrl+V.";
            }
            catch (ArgumentException ex) { output = null; body.Clear(); copy.Enabled = false; status.Text = ex.Message; }
            catch (Exception) { output = null; body.Clear(); copy.Enabled = false; status.Text = "Cannot preview this selection."; }
        }
        void ResetView(object? sender, EventArgs e)
        {
            CancelAssist();
            rendered = null;
            UpdateView(sender, e);
        }
        chooser.SelectedIndexChanged += ResetView;
        infer.CheckedChanged += ResetView;
        source.CheckedChanged += UpdateView;
        Deactivate += (_, _) =>
        {
            if (!expired && (pendingAssist != null || suggestion != null)) ResetView(null, EventArgs.Empty);
        };
        FormClosed += (_, _) => CancelAssist();
        assist.Click += async (_, _) =>
        {
            if (candidate == null || localModel == null || expired || pendingAssist != null || !ContainsFocus) return;
            var mode = (Target)chooser.SelectedIndex;
            using var operation = new CancellationTokenSource();
            pendingAssist = operation;
            suggestion = null;
            rendered = null;
            bool Current() => !IsDisposed && !expired && ContainsFocus && ReferenceEquals(pendingAssist, operation) &&
                chooser.SelectedIndex == (int)mode && desktop.Current == SourceStamp;
            body.Focus();
            UpdateView(null, EventArgs.Empty);
            status.Text = "Checking with the local model. You can still use the regular preview.";
            AssistResult result;
            try { result = await TableAssist.RequestAsync(candidate, mode, localModel, Current, operation.Token); }
            catch (Exception) { result = new(AssistState.Unavailable); }
            if (IsDisposed || !ReferenceEquals(pendingAssist, operation)) return;
            bool current = Current();
            pendingAssist = null;
            if (desktop.Current != SourceStamp) { Expire(); return; }
            suggestion = current ? result.Output : null;
            rendered = null;
            UpdateView(null, EventArgs.Empty);
            if (current && result.State != AssistState.Suggested)
                status.Text = result.State switch
                {
                    AssistState.NoSuggestion => "The local model kept the regular preview.",
                    AssistState.TimedOut => "The local model timed out. Regular preview is ready.",
                    _ => "No usable local suggestion. Regular preview is ready."
                };
        };
        copy.Click += (_, _) =>
        {
            if (output == null) return;
            pendingAssist?.Cancel();
            try
            {
                var result = desktop.Replace(new(clip, output, CanCommit: () => !expired && !IsDisposed && ContainsFocus));
                if (result.Success) { Staged = new(result.Stamp, (Target)chooser.SelectedIndex); Close(); return; }
                if (result.State == WriteState.Changed) { Expire(); return; }
                if (result.State is WriteState.Failed or WriteState.RolledBack)
                {
                    status.Text = "Could not apply formatting. Copy the original selection again.";
                    copy.Enabled = false;
                    return;
                }
            }
            catch { }
            status.Text = "Clipboard changed or unavailable. Reopen preview.";
        };
        UpdateView(null, EventArgs.Empty);
        ResumeLayout(true);
        void FitStatus() => status.MaximumSize = new(Math.Max(160, panel.ClientSize.Width - panel.Padding.Horizontal - 8), 0);
        panel.Resize += (_, _) => FitStatus();
        void Position()
        {
            var point = anchor; var area = Screen.FromPoint(point).WorkingArea;
            MinimumSize = new(Math.Min(MinimumSize.Width, area.Width), Math.Min(MinimumSize.Height, area.Height));
            Size = new(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
            FitStatus();
            Location = new Point(Math.Max(area.Left, Math.Min(point.X + 10, area.Right - Width)), Math.Max(area.Top, Math.Min(point.Y + 10, area.Bottom - Height)));
        }
        Position();
        Shown += (_, _) =>
        {
            Position();
            chooser.Focus();
        };
    }
}
