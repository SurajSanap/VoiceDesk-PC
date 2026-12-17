using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

public sealed partial class App
{
    readonly Timer pulse = new Timer { Interval = 55 };
    readonly Label title = new Label();
    readonly Label hint = new Label();
    readonly Label brand = new Label();
    readonly AudioMark mark = new AudioMark();
    readonly Label placeholder = new Label();
    readonly Pill dictate = new Pill { Text = "Di&ctate" };
    readonly Pill library = new Pill { Text = "Ro&utines" };
    readonly VoiceToggle quick = new VoiceToggle { Text = "Global Ctrl + Alt + Space", AccessibleName = "Enable global Ctrl Alt Space voice shortcut" };
    readonly Pill pause = new Pill { Text = "Pause", Visible = false };
    readonly Surface composer = new Surface { Accent = true };
    readonly Surface planBox = new Surface();
    readonly Surface activity = new Surface();
    readonly Panel studio = new Panel();
    readonly Label planLabel = new Label(), activityLabel = new Label();
    readonly Pill[] samples = { new Pill { Text = "Open Notepad" }, new Pill { Text = "Set a timer" }, new Pill { Text = "Set an alarm" } };
    bool editing;
    Stopwatch clock;
    long follow;
    int limit;
    double level;
    bool armed;
    bool dictating;

    static void Style(Label label, string text, float size, Color color, bool center)
    {
        label.AutoSize = false;
        label.Text = text;
        label.TextAlign = center ? ContentAlignment.MiddleCenter : ContentAlignment.MiddleLeft;
        label.Font = new Font("Segoe UI", size, size >= 14 ? FontStyle.Bold : FontStyle.Regular);
        label.ForeColor = color;
        label.AutoEllipsis = true;
    }

    void BuildStudio()
    {
        Text = "VoiceDesk";
        Font = new Font("Segoe UI", 10);
        ClientSize = new Size(820, 696);
        MinimumSize = new Size(650, 515);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Palette.Night;
        ForeColor = Palette.Light;
        AutoScroll = true;
        DoubleBuffered = true;
        KeyPreview = true;
        Controls.Add(studio);
        studio.Controls.AddRange(new Control[] { mark, brand, mic, speak, library, suggest, listen, title, hint, quick, pause,
            wake, dictate, stop, composer, names, save, remove, planBox, activity, timer, cancelTimer });
        studio.Controls.AddRange(samples);
        Style(brand, "VoiceDesk", 15, Palette.Light, false);
        Style(mic, "Microphone off", 10, Palette.Soft, false);
        Style(title, "How can I help?", 20, Palette.Light, true);
        Style(hint, "Click the orb or press Ctrl + Space to speak", 10, Palette.Soft, true);
        Style(planLabel, "PLAN", 9, Palette.Mint, false);
        Style(activityLabel, "ACTIVITY", 9, Color.FromArgb(195,182,255), false);
        Style(timer, "No timer running", 10, Palette.Soft, false);
        planBox.Controls.AddRange(new Control[] { planLabel, preview });
        activity.Controls.AddRange(new Control[] { activityLabel, status });
        composer.Controls.AddRange(new Control[] { placeholder, input, run });
        Style(placeholder, "Command", 10, Palette.Soft, false);
        placeholder.BackColor = planLabel.BackColor = activityLabel.BackColor = Palette.Panel;
        placeholder.Cursor = Cursors.IBeam;
        placeholder.Click += delegate { input.Focus(); };
        ((Pill)run).Primary = true;
        ((Pill)stop).Danger = true;
        foreach (var t in new[] { input, status, preview })
        {
            t.BorderStyle = BorderStyle.None;
            t.BackColor = Palette.Panel;
            t.ForeColor = Palette.Light;
            if (t != input)
            {
                t.ScrollBars = ScrollBars.None;
                t.TextChanged += delegate { FitText(t); };
                t.SizeChanged += delegate { FitText(t); };
            }
        }
        input.Font = new Font("Segoe UI", 12);
        names.HandleCreated += delegate { SetCue(names.Handle, 0x1703, IntPtr.Zero, "Routine name"); };
        names.BackColor = Palette.Panel;
        names.ForeColor = Palette.Light;
        names.FlatStyle = FlatStyle.Flat;
        library.Click += delegate
        {
            editing = !editing;
            library.Text = editing ? "Done" : "Ro&utines";
            LayoutStudio();
            if (editing)
            {
                status.Text = "Select a routine or type a name to save the current steps.";
                names.Focus();
            }
        };
        samples[0].Click += delegate { SetExample("open notepad"); };
        samples[1].Click += delegate { SetExample("start a 25 minute timer"); };
        samples[2].Click += delegate { SetExample("set an alarm for 7:30 AM"); };
        dictate.Click += async delegate { await CaptureVoice(false, true); };
        quick.CheckedChanged += delegate { SetShortcut(); };
        pause.Click += delegate
        {
            if (elapsed.IsRunning)
            {
                elapsed.Stop();
                tick.Stop();
                timer.Text = timer.Text.Replace("Focus timer", "Paused");
                pause.Text = "Resume";
            }
            else
            {
                elapsed.Start();
                tick.Start();
                pause.Text = "Pause";
            }
        };
        KeyDown += async delegate(object sender, KeyEventArgs e)
        {
            if (e.KeyData != (Keys.Control | Keys.Space)) return;
            e.SuppressKeyPress = true;
            if (listening) Cancel();
            else if (active == null) await CaptureVoice(false);
        };
        pulse.Tick += delegate
        {
            if (WindowState == FormWindowState.Minimized) return;
            bool motion = SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast;
            pulse.Interval = listening || listen.Speaking ? 48 : 125;
            if (motion) listen.Phase += listening || listen.Speaking ? .12 : .047;
            listen.Energy = motion ? level : 0;
            level *= .76;
            if (motion || listening) listen.Invalidate();
            if (!listening || clock == null) return;
            long ms = clock.ElapsedMilliseconds;
            if (follow > 0 && ms >= follow)
            {
                follow = 0;
                title.Text = "Say Hey VoiceDesk";
            }
            int left = Math.Max(0, limit - (int)(ms / 1000));
            mic.Text = "Mic on   " + left + "s";
            hint.Text = "Input " + (int)(level * 100) + "%    /    " +
                (armed && follow == 0 ? "Say Hey VoiceDesk, then a command" :
                dictating ? "Dictating locally" : "Say a command or cancel") + "    /    Esc to stop";
        };
        pulse.Start();
        ClientSizeChanged += delegate { LayoutStudio(); };
        LayoutStudio();
    }

    static void FitText(TextBox box)
    {
        if (box.Width < 50 || box.Height < 20) return;
        int height = TextRenderer.MeasureText(box.Text, box.Font, new Size(box.Width-6, 5000),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
        box.ScrollBars = height > box.Height - 4 ? ScrollBars.Vertical : ScrollBars.None;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "SendMessageW")]
    static extern IntPtr SetCue(IntPtr hwnd, int message, IntPtr flags, string text);

    void SetExample(string text)
    {
        input.Text = text;
        input.Focus();
        input.SelectAll();
    }

    void LayoutStudio()
    {
        if (WindowState == FormWindowState.Minimized) return;
        studio.SuspendLayout();
        int w = Math.Max(620, ClientSize.Width - (ClientSize.Height < 640 ? 20 : 0));
        int h = Math.Max(640, ClientSize.Height);
        studio.Size = new Size(w,h);
        int pad = Math.Max(18, (w - 900) / 2);
        int width = w - 2 * pad;
        int mid = w / 2;
        mark.SetBounds(pad+5,16,32,32);
        brand.SetBounds(pad + 46,12,110,40);
        mic.SetBounds(pad + 160,12,115,40);
        mic.Visible = width >= 640;
        if (!mic.Visible) brand.Text = listening ? "Mic on" : "VoiceDesk";
        else brand.Text = "VoiceDesk";
        speak.SetBounds(w-pad-351,12,128,40);
        speak.AutoSize = false;
        speak.CheckAlign = ContentAlignment.MiddleLeft;
        library.SetBounds(w-pad-218,14,100,36);
        suggest.SetBounds(w-pad-112,14,112,36);
        int hero = Math.Min(268, h-480);
        listen.SetBounds(mid-236,53,472,hero);
        int y = 53 + hero;
        title.SetBounds(pad,y-5,width,46);
        hint.SetBounds(pad,y+40,width,25);
        wake.SetBounds(mid-188,y+75,148,39);
        dictate.SetBounds(mid-32,y+75,97,39);
        stop.SetBounds(mid+73,y+75,115,39);
        int x = pad + 4;
        int span = width - 8;
        composer.SetBounds(x,y+130,span,60);
        input.SetBounds(102,(60-input.PreferredHeight)/2,span-245,input.PreferredHeight);
        placeholder.SetBounds(18,12,82,36);
        run.SetBounds(span-129,9,119,42);
        for (int i = 0; i < samples.Length; i++)
        {
            samples[i].Visible = !editing;
            samples[i].SetBounds(mid-213 + i*144, y+202,138,34);
        }
        names.Visible = save.Visible = remove.Visible = editing;
        names.SetBounds(x+4,y+207,span-248,30);
        save.SetBounds(x+span-232,y+201,130,36);
        remove.SetBounds(x+span-96,y+201,96,36);
        int panelWidth = (span-12)/2;
        int panelHeight = h-y-303;
        planBox.SetBounds(x,y+250,panelWidth,panelHeight);
        activity.SetBounds(x+panelWidth+12,y+250,panelWidth,panelHeight);
        foreach (var box in new[] { planBox, activity })
        {
            box.Controls[0].SetBounds(16,8,panelWidth-32,22);
            box.Controls[1].SetBounds(16,34,panelWidth-32,panelHeight-43);
        }
        quick.SetBounds(x+6,h-48,205,38);
        timer.SetBounds(x+215,h-48,span-457,38);
        pause.SetBounds(x+span-232,h-46,88,34);
        cancelTimer.SetBounds(x+span-140,h-46,140,34);
        studio.ResumeLayout();
    }

    void SetTools(bool enabled)
    {
        dictate.Enabled = library.Enabled = quick.Enabled = enabled;
        foreach (var example in samples) example.Enabled = enabled;
        if (enabled)
        {
            listen.Live = false;
            listen.AccessibleName = "Listen once";
            listen.Invalidate();
            title.Text = "How can I help?";
            hint.Text = "Click the orb or press Ctrl + Space to speak";
        }
    }

    async Task CaptureVoice(bool useWake, bool free = false)
    {
        if (active != null) return;
        var token = Begin("Starting the local speech recognizer...");
        listening = true;
        LayoutStudio();
        armed = useWake;
        dictating = free;
        clock = null;
        follow = 0;
        level = 0;
        limit = armed ? 60 : 15;
        mic.Text = "Mic starting";
        mic.ForeColor = Palette.Mint;
        title.Text = "Getting ready...";
        listen.Live = listen.Enabled = true;
        listen.AccessibleName = "Stop listening";
        bool query = false;
        var progress = new Progress<SoundUpdate>(update =>
        {
            if (IsDisposed || !listening || token.IsCancellationRequested || active == null || active.Token != token) return;
            if (update.Started != null)
            {
                clock = update.Started;
                title.Text = armed ? "Say Hey VoiceDesk" : free ? "Dictating..." : "Listening...";
                status.Text = free ? "Dictation fills the text box only." : "Listening locally. Unclear phrases can be repeated.";
            }
            if (update.Level >= 0) level = Math.Max(level, update.Level / 100.0);
            if (update.Caption != null) title.Text = update.Caption;
            if (update.FollowUntil > 0) follow = update.FollowUntil;
        });
        try
        {
            var saved = routines == null ? null : routines.Names;
            var text = await Task.Run(() => Voice.Listen(token, armed, saved, free, progress));
            if (token.IsCancellationRequested || IsDisposed) return;
            if (text == "cancel" || text == "stop listening") { status.Text = "Listening canceled."; return; }
            if (String.IsNullOrWhiteSpace(text)) { status.Text = "No clear match. Retry in a quieter place or type instead."; return; }
            input.Text = text;
            var plan = Current();
            query = !free && plan != null && !plan.NeedsApproval;
            status.Text = free ? "Dictated locally. Edit the text before using it." : "Check the plan and choose Review.";
        }
        catch (InvalidDataException e) { if (!IsDisposed) status.Text = e.Message; }
        catch (Exception) { if (!IsDisposed) status.Text = "Check the default microphone, desktop microphone access and en-US speech pack."; }
        finally
        {
            listening = false;
            if (!IsDisposed)
            {
                LayoutStudio();
                mic.Text = "Microphone off";
                mic.ForeColor = Palette.Soft;
                if (token.IsCancellationRequested) status.Text = "Listening canceled.";
            }
            End();
        }
        if (query && !IsDisposed) await Review();
    }
}
