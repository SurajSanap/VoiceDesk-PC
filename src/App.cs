using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

public sealed class App : Form
{
    readonly TextBox input = new TextBox { AccessibleName = "Command", MaxLength = 100 };
    readonly Button listen = new Button { Text = "&Listen once" };
    readonly Button run = new Button { Text = "&Review" };
    readonly Button stop = new Button { Text = "&Stop (Esc)", Enabled = false };
    readonly TextBox status = new TextBox { Multiline = true, ReadOnly = true,
        AccessibleName = "Activity", Text = "Microphone off. Type a command or choose Listen once." };
    CancellationTokenSource active;

    [STAThread]
    public static void Main()
    {
        Application.EnableVisualStyles();
        Application.Run(new App());
    }

    public App()
    {
        Text = "VoiceDesk  /  Local commands";
        Font = new Font("Segoe UI", 11);
        ClientSize = new Size(590, 345);
        MinimumSize = Size;
        StartPosition = FormStartPosition.CenterScreen;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16),
            ColumnCount = 3, RowCount = 5 };
        for (int i = 0; i < 3; i++) layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        Controls.Add(layout);
        AddRow(layout, new Label { Text = "What would you like to do?", AutoSize = true }, 0);
        AddRow(layout, input, 1);
        int column = 0;
        foreach (Button b in new[] { run, listen, stop })
        {
            b.Height = 42;
            b.Dock = DockStyle.Top;
            layout.Controls.Add(b, column++, 2);
        }
        AddRow(layout, new Label { AutoSize = true, Text =
            "Open Clock   /   Open Calculator   /   What time is it?\nSet an alarm for seven AM   /   Type minutes as 7:35 PM" }, 3);
        AddRow(layout, status, 4);
        AcceptButton = run;
        CancelButton = stop;
        run.Click += async delegate { await Review(); };
        listen.Click += async delegate { await CaptureVoice(); };
        stop.Click += delegate { if (active != null) { active.Cancel(); status.Text = "Stopping..."; } };
        FormClosing += delegate { if (active != null) active.Cancel(); };
    }

    static void AddRow(TableLayoutPanel layout, Control item, int row)
    {
        item.Dock = DockStyle.Fill;
        item.Margin = new Padding(3, 7, 3, 7);
        layout.Controls.Add(item, 0, row);
        layout.SetColumnSpan(item, 3);
    }

    CancellationToken Begin(string message)
    {
        active = new CancellationTokenSource();
        run.Enabled = input.Enabled = listen.Enabled = false;
        stop.Enabled = true;
        stop.Focus();
        status.Text = message;
        return active.Token;
    }

    void End()
    {
        active.Dispose();
        active = null;
        if (IsDisposed) return;
        stop.Enabled = false;
        run.Enabled = input.Enabled = listen.Enabled = true;
        input.Focus();
    }

    async Task CaptureVoice()
    {
        input.Clear();
        var token = Begin("Listening once (up to 10 seconds). Press Escape to stop.");
        try
        {
            var text = await Task.Run(() => Voice.Listen(token));
            if (token.IsCancellationRequested || IsDisposed) return;
            input.Text = text ?? "";
            status.Text = text == null ? "No clear match. Type or try again."
                : "Microphone off. Check the command above and choose Review.";
        }
        catch (Exception) { if (!IsDisposed) status.Text = "Voice unavailable. Check the microphone, Windows privacy access and en-US speech pack. Typing still works."; }
        finally
        {
            if (token.IsCancellationRequested && !IsDisposed) status.Text = "Listening canceled.";
            End();
        }
    }

    async Task Review()
    {
        var command = Command.Parse(input.Text);
        if (command == null)
        {
            status.Text = "Unknown command. Try an example above. Include AM or PM.";
            return;
        }
        Task<string> work = null;
        string result = command.Execute(
            question => MessageBox.Show(this, question, "Allow once?", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes,
            approved => {
                var token = Begin("Working on " + approved.Kind + "...");
                work = Task.Run(() => Desktop.Run(approved, token));
                return null;
            });
        if (work == null) { status.Text = result; return; }
        try
        {
            string outcome = await work;
            if (!IsDisposed) status.Text = outcome;
        }
        catch (Exception)
        {
            if (!IsDisposed) status.Text = active.IsCancellationRequested
                ? "Stopped. Check the app for partial changes."
                : "Could not verify " + command.Kind + ". Check the app manually. No automatic retry.";
        }
        finally { End(); }
    }
}
