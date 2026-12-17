using System;
using System.Drawing;
using System.Windows.Forms;

public sealed class ProposalDialog : Form
{
    readonly ComboBox provider = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly TextBox key = new TextBox { UseSystemPasswordChar = true, MaxLength = 512, AccessibleName = "API key" };
    readonly TextBox prompt = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
        AccessibleName = "Outgoing prompt" };
    readonly Label target = new Label { AutoSize = true };
    readonly Button send = new Button { Text = "Send once", Enabled = false };
    public Planner Request { get; private set; }

    public ProposalDialog(string text)
    {
        Text = "VoiceDesk  /  Optional cloud proposal";
        Font = new Font("Segoe UI", 10);
        ClientSize = new Size(650, 495);
        MinimumSize = Size;
        StartPosition = FormStartPosition.CenterParent;
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 2, RowCount = 7 };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        for (int i = 0; i < 7; i++) grid.RowStyles.Add(i == 3 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
        Controls.Add(grid);
        Add(grid, new Label { AutoSize = true, Text = "Choose a provider. API fees and provider data policies may apply." }, 0);
        provider.Items.AddRange(new[] { "OpenAI API", "Google Gemini API" });
        provider.AccessibleName = "Provider";
        Add(grid, provider, 1);
        Add(grid, target, 2);
        Add(grid, prompt, 3);
        Add(grid, new Label { AutoSize = true, Text = "The prompt above and your API key go to this provider. No audio or files.\nUse a personal API key for one request. VoiceDesk does not save it." }, 4);
        Add(grid, key, 5);
        var dismiss = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Dock = DockStyle.Fill, Height = 36 };
        CancelButton = dismiss;
        grid.Controls.Add(dismiss, 0, 6);
        send.Dock = DockStyle.Fill;
        grid.Controls.Add(send, 1, 6);
        provider.SelectedIndexChanged += delegate
        {
            key.Clear();
            Request = new Planner(provider.SelectedIndex == 1, text);
            target.Text = Request.Model + "  /  " + new Uri(Request.Endpoint).Host;
            prompt.Text = Request.Prompt;
        };
        key.TextChanged += delegate { send.Enabled = !String.IsNullOrWhiteSpace(key.Text); };
        send.Click += delegate { DialogResult = DialogResult.OK; };
        provider.SelectedIndex = 0;
    }

    public string TakeKey()
    {
        string value = key.Text;
        key.Clear();
        return value;
    }

    static void Add(TableLayoutPanel grid, Control item, int row)
    {
        item.Dock = DockStyle.Fill;
        item.Margin = new Padding(4, 6, 4, 6);
        grid.Controls.Add(item, 0, row);
        grid.SetColumnSpan(item, 2);
    }
}
