namespace PasteLens;

sealed class Preview : Form
{
    public Stamp? Staged { get; private set; }
    public Preview(Desktop desktop, Clip clip, Target target, Point anchor)
    {
        Text = "PasteLens   /   " + clip.Formats;
        AccessibleDescription = "Choose a destination. Tab to inspect the result. Enter replaces the clipboard. Escape cancels.";
        ShowIcon = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.Dpi;
        MinimumSize = new(420, 315); ClientSize = new(508, 364);
        Font = new Font("Segoe UI", 10);
        ShowInTaskbar = false; MaximizeBox = false; MinimizeBox = false;
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 1, RowCount = 5 };
        Controls.Add(panel);
        panel.RowStyles.Add(new(SizeType.AutoSize));
        panel.RowStyles.Add(new(SizeType.AutoSize));
        panel.RowStyles.Add(new(SizeType.Percent, 100));
        panel.RowStyles.Add(new(SizeType.AutoSize));
        panel.RowStyles.Add(new(SizeType.AutoSize));
        var chooser = new ComboBox { TabIndex = 0, Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Destination" };
        chooser.Items.AddRange(["Plain text  /  Notepad", "Word  /  editable HTML", "Excel  /  guarded text cells", "WhatsApp  /  chat", "Markdown  /  compatible Notepad", "Original text"]);
        chooser.SelectedIndex = (int)target;
        var options = new FlowLayoutPanel { TabIndex = 1, Dock = DockStyle.Top, AutoSize = true };
        var infer = new CheckBox { Text = "&Infer loose columns", Checked = true, AutoSize = true };
        var source = new CheckBox { Text = "Word &HTML source", AutoSize = true };
        options.Controls.AddRange([infer, source]);
        var body = new TextBox { TabIndex = 2, AccessibleDescription = "Read only. Shows up to 24,000 characters. The entire output is staged.", Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 10), AccessibleName = "Output text preview" };
        var status = new Label { LiveSetting = System.Windows.Forms.Automation.AutomationLiveSetting.Polite, AutoSize = true, MaximumSize = new Size(460, 0), Padding = new Padding(0, 6, 0, 6) };
        var buttons = new FlowLayoutPanel { TabIndex = 3, AutoSize = true, Dock = DockStyle.Top, FlowDirection = FlowDirection.RightToLeft };
        var copy = new Button { AccessibleDescription = "Replaces all clipboard formats with the full result. Then use Ctrl+V.", Text = "&Replace clipboard", AutoSize = true, Padding = new Padding(8, 3, 8, 3), BackColor = SystemColors.Highlight, ForeColor = SystemColors.HighlightText };
        var cancel = new Button { Text = "Cancel", AutoSize = true, Padding = new Padding(8, 3, 8, 3) };
        cancel.Click += (_, _) => Close();
        buttons.Controls.AddRange([copy, cancel]); CancelButton = cancel; AcceptButton = copy;
        foreach (var c in new Control[] { chooser, options, body, status, buttons }) panel.Controls.Add(c);
        Payload? output = null;
        void UpdateView(object? sender, EventArgs e)
        {
            var mode = (Target)chooser.SelectedIndex;
            source.Enabled = mode == Target.Word;
            infer.Enabled = mode is not (Target.Markdown or Target.Original);
            try
            {
                output = Writer.Make(clip.Text, mode, infer.Checked);
                string result = source.Checked && source.Enabled ? output.Html! : output.Text;
                int limit = result.Length > 24000 && char.IsHighSurrogate(result[23999]) ? 23999 : 24000;
                body.Text = result.Length > 24000 ? result[..limit] + "\r\n… preview truncated" : result;
                body.SelectionStart = 0;
                copy.Enabled = true;
                string note = ((mode == Target.Word && !source.Checked ? "Showing plain fallback. " : "") + string.Join(" ", output.Notes)).Trim();
                status.Text = (note.Length == 0 ? "" : note + "\r\n") +
                    "Replaces all formats. Then paste with Ctrl+V.";
            }
            catch (ArgumentException ex) { output = null; body.Clear(); copy.Enabled = false; status.Text = ex.Message; }
            catch (Exception) { output = null; body.Clear(); copy.Enabled = false; status.Text = "Cannot preview this selection."; }
        }
        chooser.SelectedIndexChanged += UpdateView; infer.CheckedChanged += UpdateView; source.CheckedChanged += UpdateView;
        copy.Click += (_, _) =>
        {
            if (output == null) return;
            try
            {
                var result = desktop.Replace(new(clip, output));
                if (result.Success) { Staged = result.Stamp; Close(); return; }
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
        void Position()
        {
            var point = anchor; var area = Screen.FromPoint(point).WorkingArea;
            MinimumSize = new(Math.Min(MinimumSize.Width, area.Width), Math.Min(MinimumSize.Height, area.Height));
            Size = new(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
            status.MaximumSize = new(Math.Max(240, panel.ClientSize.Width - panel.Padding.Horizontal - 8), 0);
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
