using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

public sealed partial class App : Form
{
    readonly TextBox input = new TextBox { AccessibleName = "Command", MaxLength = 400 };
    readonly ComboBox names = new ComboBox { AccessibleName = "Routine name", MaxLength = 32 };
    readonly VoiceOrb listen = new VoiceOrb();
    readonly Button wake = new Pill { Text = "&Hey VoiceDesk" };
    readonly Button run = new Pill { Text = "&Review" };
    readonly Button stop = new Pill { Text = "&Stop   Esc", Enabled = false };
    readonly Button save = new Pill { Text = "Save &routine" };
    readonly Button remove = new Pill { Text = "&Delete" };
    readonly Button cancelTimer = new Pill { Text = "Cancel &timer", Enabled = false };
    readonly Button suggest = new Pill { Text = "AI &proposal" };
    readonly CheckBox speak = new VoiceToggle { Text = "Speak results" };
    readonly Label mic = new Label { Text = "Microphone off", AutoSize = true };
    readonly Label timer = new Label { Text = "No timer running", AutoSize = true };
    readonly TextBox preview = PanelText("Plan");
    readonly TextBox status = PanelText("Activity");
    readonly Stopwatch elapsed = new Stopwatch();
    readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 250 };
    TimeSpan duration;
    CancellationTokenSource active;
    bool listening;
    Routines routines;

    static TextBox PanelText(string name)
    {
        return new TextBox { AccessibleName = name, Multiline = true, ReadOnly = true,
            ScrollBars = ScrollBars.Vertical, BackColor = SystemColors.Window };
    }

    [STAThread]
    public static void Main()
    {
        Application.EnableVisualStyles();
        Application.Run(new App());
    }

    public App()
    {
        BuildStudio();
        AcceptButton = run;
        CancelButton = stop;
        try
        {
            routines = new Routines(Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData), "VoiceDesk", "routines.txt"));
            names.Items.AddRange(routines.Names);
            status.Text = "Ready for voice or text.";
        }
        catch (Exception)
        {
            names.Enabled = save.Enabled = remove.Enabled = false;
            status.Text = "Cannot load routines. Check the local routines file. Commands are still available.";
        }
        input.TextChanged += delegate { UpdatePlan(); };
        names.SelectionChangeCommitted += delegate { input.Text = routines.Get((string)names.SelectedItem); };
        save.Click += delegate { Edit(false); };
        remove.Click += delegate { Edit(true); };
        suggest.Click += async delegate { await Propose(); };
        run.Click += async delegate { await Review(); };
        listen.Click += async delegate { if (listening) Cancel(); else await CaptureVoice(false); };
        wake.Click += async delegate { await CaptureVoice(true); };
        stop.Click += delegate { Cancel(); };
        Deactivate += delegate { if (listening) Cancel(); };
        Microsoft.Win32.SystemEvents.SessionSwitch += SessionChanged;
        FormClosing += delegate
        {
            Cancel();
            tick.Dispose();
            pulse.Dispose();
            Microsoft.Win32.SystemEvents.SessionSwitch -= SessionChanged;
        };
        tick.Tick += delegate
        {
            TimeSpan remaining = duration - elapsed.Elapsed;
            if (remaining <= TimeSpan.Zero)
            {
                StopTimer("Time is up!");
                System.Media.SystemSounds.Exclamation.Play();
            }
            else timer.Text = "Focus timer   " + remaining.ToString(@"mm\:ss");
        };
        cancelTimer.Click += delegate { StopTimer("Timer canceled."); };
        UpdatePlan();
    }

    void SessionChanged(object sender, Microsoft.Win32.SessionSwitchEventArgs e)
    {
        if (!IsDisposed && IsHandleCreated) BeginInvoke((Action)Cancel);
    }

    Plan Current()
    {
        string source = input.Text.Trim();
        if (routines != null && source.StartsWith("run ", StringComparison.OrdinalIgnoreCase))
            source = routines.Get(source.Substring(4).Trim().ToLowerInvariant());
        return Plan.Parse(source);
    }

    void UpdatePlan()
    {
        Plan plan = Current();
        preview.Text = plan != null ? plan.Preview : input.Text.Length == 0
            ? "Your steps will appear here before you approve them."
            : "Check the wording. Use up to five distinct actions. Put the alarm last and include AM or PM.";
        run.Enabled = active == null && plan != null;
    }

    bool Confirm(string text)
    {
        return MessageBox.Show(this, text, "VoiceDesk | Allow once?", MessageBoxButtons.YesNo,
            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }

    void Edit(bool delete)
    {
        string name = names.Text.Trim().ToLowerInvariant();
        string old = routines.Get(name);
        if (delete && old == null) { status.Text = "Select a saved routine."; return; }
        if (!delete && Plan.Parse(input.Text) == null) { status.Text = "Enter steps directly before saving."; return; }
        if (old != null && !Confirm((delete ? "Delete " : "Replace ") + name + "?\n" + old)) return;
        try
        {
            routines.Change(name, delete ? null : input.Text.Trim());
            names.Items.Clear();
            names.Items.AddRange(routines.Names);
            names.Text = delete ? "" : name;
            status.Text = delete ? "Routine deleted." : "Saved. Say or type: run " + name;
            UpdatePlan();
        }
        catch (ArgumentException e) { status.Text = e.Message; }
        catch (Exception) { status.Text = "Could not save routine. Check local storage."; }
    }

    void StopTimer(string message)
    {
        tick.Stop();
        elapsed.Reset();
        pause.Visible = false;
        cancelTimer.Enabled = false;
        timer.Text = message;
    }

    Task<string> Dispatch(Command c, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (c.Kind != Operation.Timer) return Task.Run(() => Desktop.Run(c, token));
        duration = TimeSpan.FromMinutes(Int32.Parse(c.Target));
        elapsed.Restart();
        tick.Start();
        pause.Text = "Pause";
        pause.Visible = true;
        cancelTimer.Enabled = true;
        timer.Text = "Starting timer...";
        return Task.FromResult("Timer started for " + c.Target + " min. Keep VoiceDesk open.");
    }

    void Cancel()
    {
        if (active == null) return;
        active.Cancel();
        status.Text = "Stopping...";
    }

    CancellationToken Begin(string message)
    {
        active = new CancellationTokenSource();
        input.Enabled = run.Enabled = listen.Enabled = wake.Enabled = speak.Enabled = suggest.Enabled = false;
        names.Enabled = save.Enabled = remove.Enabled = false;
        SetTools(false);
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
        SetTools(true);
        stop.Enabled = false;
        input.Enabled = listen.Enabled = wake.Enabled = speak.Enabled = suggest.Enabled = true;
        names.Enabled = save.Enabled = remove.Enabled = routines != null;
        input.Focus();
        UpdatePlan();
    }

    async Task Propose()
    {
        if (active != null) return;
        if (String.IsNullOrWhiteSpace(input.Text) || Array.Exists(input.Text.ToCharArray(), Char.IsControl))
        {
            status.Text = "Type a single-line request first, for example: help me take notes for 20 minutes.";
            return;
        }
        Planner request;
        string key;
        using (var dialog = new ProposalDialog(input.Text))
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            request = dialog.Request;
            key = dialog.TakeKey();
        }
        var token = Begin("Waiting for " + request.Model + ". Stop cancels waiting, not data already sent.");
        try
        {
            string source = await request.Suggest(key, token);
            if (token.IsCancellationRequested || IsDisposed) return;
            input.Text = source;
            status.Text = "AI proposal only. Check every step and time before choosing Review.";
        }
        catch (Exception)
        {
            if (!IsDisposed) status.Text = token.IsCancellationRequested ? "AI request canceled." :
                "No usable plan. Check your key, access, network or wording. No action was run.";
        }
        finally
        {
            key = null;
            if (!IsDisposed && token.IsCancellationRequested) status.Text = "AI request canceled.";
            End();
        }
    }

    async Task Review()
    {
        if (active != null) return;
        var plan = Current();
        if (plan == null) return;
        if (plan.HasTimer && cancelTimer.Enabled)
        {
            status.Text = "Cancel the current timer before starting this plan.";
            return;
        }
        var token = Begin("Reviewing plan...");
        try
        {
            var outcome = await plan.Run(p => Confirm("Run these steps once?\n\n" + p),
                c => Dispatch(c, token), message => status.Text = message, token);
            if (IsDisposed) return;
            status.Text = outcome;
            if (speak.Checked && !token.IsCancellationRequested)
            {
                listen.Speaking = true;
                title.Text = "Speaking...";
                try { await Task.Run(() => Voice.Speak(outcome, token)); }
                catch (Exception) { if (!IsDisposed) status.AppendText("\r\nSpeech unavailable."); }
                listen.Speaking = false;
                if (!IsDisposed && token.IsCancellationRequested) status.Text = outcome;
            }
        }
        finally { End(); }
    }
}
