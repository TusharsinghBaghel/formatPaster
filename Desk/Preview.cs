namespace PasteLens;

sealed class Preview : Form
{
    public Preview(Desktop desktop, Clip clip, Target target)
    {
        Text = "PasteLens   /   " + clip.Formats;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.Dpi;
        MinimumSize = new(500, 365); ClientSize = new(550, 410);
        Font = new Font("Segoe UI", 10);
        ShowInTaskbar = false; MaximizeBox = false; MinimizeBox = false;
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 1, RowCount = 5 };
        Controls.Add(panel);
        panel.RowStyles.Add(new(SizeType.AutoSize));
        panel.RowStyles.Add(new(SizeType.AutoSize));
        panel.RowStyles.Add(new(SizeType.Percent, 100));
        panel.RowStyles.Add(new(SizeType.AutoSize));
        panel.RowStyles.Add(new(SizeType.AutoSize));
        var chooser = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Destination" };
        chooser.Items.AddRange(["Plain text  /  Notepad", "Word  /  editable HTML", "Excel  /  guarded text cells", "WhatsApp  /  chat", "Markdown  /  compatible Notepad", "Original text"]);
        chooser.SelectedIndex = (int)target;
        var options = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        var infer = new CheckBox { Text = "&Infer loose columns", Checked = true, AutoSize = true };
        var source = new CheckBox { Text = "Word &HTML source", AutoSize = true };
        options.Controls.AddRange([infer, source]);
        var body = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 10), AccessibleName = "Output text preview" };
        var status = new Label { AutoSize = true, MaximumSize = new Size(490, 0), Padding = new Padding(0, 6, 0, 6) };
        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, FlowDirection = FlowDirection.RightToLeft };
        var copy = new Button { Text = "&Replace clipboard", AutoSize = true, Padding = new Padding(8, 3, 8, 3), BackColor = SystemColors.Highlight, ForeColor = SystemColors.HighlightText };
        var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel, Padding = new Padding(8, 3, 8, 3) };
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
                body.Text = result.Length > 24000 ? result[..24000] + "\r\n… preview truncated" : result;
                copy.Enabled = true;
                status.Text = (mode == Target.Word && !source.Checked ? "Showing plain fallback. " : "") + string.Join(" ", output.Notes)
                    + "\r\nReplaces all clipboard formats. Then paste with Ctrl+V.";
            }
            catch (ArgumentException ex) { output = null; body.Clear(); copy.Enabled = false; status.Text = ex.Message; }
        }
        chooser.SelectedIndexChanged += UpdateView; infer.CheckedChanged += UpdateView; source.CheckedChanged += UpdateView;
        copy.Click += (_, _) =>
        {
            if (output == null) return;
            try
            {
                uint v = desktop.Replace(clip.Version, output, null);
                if (v != 0) { desktop.Staged = v; Close(); return; }
            }
            catch { }
            status.Text = "Clipboard changed or unavailable. Reopen preview.";
        };
        UpdateView(null, EventArgs.Empty);
        Shown += (_, _) =>
        {
            var point = Cursor.Position; var area = Screen.FromPoint(point).WorkingArea;
            Location = new Point(Math.Max(area.Left, Math.Min(point.X + 10, area.Right - Width)), Math.Max(area.Top, Math.Min(point.Y + 10, area.Bottom - Height)));
            chooser.Focus();
        };
    }
}
