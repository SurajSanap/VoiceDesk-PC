using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

internal sealed class LiveSession
{
    readonly Window view;
    readonly TextBox box;
    readonly string language;
    readonly Action<string> returnToWorkspace;
    readonly DispatcherTimer pulse = new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(200) };
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly GuideOutline outline = new GuideOutline();
    IntPtr panel;
    readonly Func<string,bool> workspaceRequest;
    IGuideWindow target, pendingWindow;
    char lastKey;
    internal Window View { get { return view; } }
    CancellationTokenSource current;
    Action approve;
    string query = "";
    int index;
    long pickingUntil, highlightUntil;
    bool listening, closed;

    T Get<T>(string name) where T:class { return (T)view.FindName(name); }
    Button Button(string name) { return Get<Button>(name); }
    TextBlock Label(string name) { return Get<TextBlock>(name); }
    void Show(string id, bool visible)
    {
        Get<FrameworkElement>(id).Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }

    internal LiveSession(string language, Func<string,bool> workspaceRequest, Action<string> onExit)
    {
        this.language = language;
        this.workspaceRequest = workspaceRequest;
        returnToWorkspace = onExit;
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Live.xaml"))
            view = (Window)XamlReader.Load(stream);
        box = Get<TextBox>("Request");
        var area = SystemParameters.WorkArea;
        view.Width = Math.Min(view.Width, Math.Max(380, area.Width - 20));
        view.Left = area.Left + (area.Width - view.Width)/2;
        view.SizeChanged += delegate(object sender, SizeChangedEventArgs e) {
            // Grow upward when the approval card opens near the bottom of the screen.
            if (Double.IsNaN(view.Top)) view.Top = area.Bottom - e.NewSize.Height - 28;
            else if (e.HeightChanged && e.PreviousSize.Height > 0)
            {
                var screen = System.Windows.Forms.Screen.FromHandle(panel);
                if (screen.Primary && view.Top >= area.Top && view.Top < area.Bottom)
                    view.Top = Math.Max(area.Top, Math.Min(view.Top, area.Bottom - e.NewSize.Height - 12));
            }
        };
        Get<FrameworkElement>("Handle").MouseLeftButtonDown += delegate {
            if (Mouse.LeftButton == MouseButtonState.Pressed) view.DragMove();
        };
        view.Loaded += delegate {
            panel = new WindowInteropHelper(view).Handle;
            view.Top = area.Bottom - view.ActualHeight - 28;
            box.Focus();
            pulse.Start();
        };
        view.Closed += delegate {
            closed = true;
            pulse.Stop();
            if (current != null) current.Cancel();
            outline.Close();
            target = null;
            returnToWorkspace(exitRequest);
        };
        view.Deactivated += delegate { if (listening) Cancel(); };
        view.PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
            if (e.Key == Key.Escape) { e.Handled = true; if (!e.IsRepeat) Escape(); }
            else if (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.Control)
            { e.Handled = true; if (!e.IsRepeat) Shortcut(); }
            else if (e.Key == Key.Enter && box.IsKeyboardFocusWithin)
            { e.Handled = true; if (!e.IsRepeat) Submit(box.Text); }
        };
        Button("Talk").Click += delegate { Shortcut(); };
        Button("Stop").Click += delegate { Escape(); };
        Button("Expand").Click += delegate { view.Close(); };
        Button("Pick").Click += delegate { Pick(); };
        Button("Submit").Click += delegate { Submit(box.Text); };
        Button("Next").Click += delegate { Submit("next"); };
        Button("Reject").Click += delegate { Cancel(); };
        Button("Allow").Click += delegate {
            var run = approve;
            approve = null;
            pendingWindow = null;
            Show("Notice",false);
            if (run != null) run();
            Refresh();
        };
        box.TextChanged += delegate {
            Show("Placeholder", box.Text.Length == 0);
            if (box.IsKeyboardFocusWithin && current == null && approve == null) Show("Notice",false);
        };
        pulse.Tick += delegate { Tick(); };
        Refresh();
    }

    string exitRequest;
    internal void Open() { view.Show(); view.Activate(); }
    internal void Close() { if (!closed) view.Close(); }

    void Message(string title, string body, Action action = null, string ok = "Allow once")
    {
        if (closed) return;
        approve = action;
        Label("Heading").Text = title;
        Label("Detail").Text = body;
        Show("Notice",true);
        Show("Options",action != null);
        Button("Allow").Content = ok;
        Refresh();
        if (action != null) Button("Reject").Focus();
    }

    void Refresh()
    {
        if (closed) return;
        bool idle = current == null && approve == null && pickingUntil == 0;
        box.IsEnabled = Button("Submit").IsEnabled = Button("Next").IsEnabled = idle;
        Button("Pick").IsEnabled = idle;
        Button("Talk").IsEnabled = idle || listening;
        Label("WindowName").Text = target == null ? "Choose window" : "Disconnect";
        Label("Placeholder").Text = target == null ? "What would you like to do?" : "Try “show me settings”";
        Label("Hint").Text = pickingUntil != 0 ? "Select a window now" : target == null ?
            (language == "" ? "Windows Speech" : "Whisper " + Whisper.ModelName + " · " + language.ToUpperInvariant()) +
            "   ·   Ctrl + Space" : target.Name + "   ·   " +
            TimeSpan.FromSeconds(target.Remaining).ToString(@"m\:ss") + " left";
        if (!listening) Label("Status").Text = "Mic off";
        Get<System.Windows.Shapes.Ellipse>("Lamp").Fill = listening ? Brushes.HotPink : Brushes.LightSlateGray;
        Show("Square",listening);
        Show("Mic",!listening);
    }

    void ResetMatch()
    {
        outline.Hide();
        Show("Next",false);
        query = "";
        index = 0;
        lastKey = '\0';
    }

    void Escape()
    {
        if (current != null || approve != null || pickingUntil != 0 || query.Length > 0) Cancel();
        else Close();
    }

    void Cancel()
    {
        if (closed) return;
        if (current != null) current.Cancel();
        pickingUntil = 0;
        pendingWindow = null;
        approve = null;
        ResetMatch();
        Show("Notice",false);
        Refresh();
        box.Focus();
    }

    void Pick()
    {
        Cancel();
        if (target != null)
        {
            target = null;
            box.Clear();
            Refresh();
            return;
        }
        pickingUntil = clock.ElapsedMilliseconds + 15000;
        Message("Switch to the window you want to use",
            "Click it or use Alt + Tab within 15 seconds. You’ll confirm before VoiceDesk reads any controls.");
    }

    void Tick()
    {
        if (pickingUntil != 0)
        {
            try
            {
                if (clock.ElapsedMilliseconds >= pickingUntil) { Cancel(); return; }
                var selection = GuideWindow.Pick(panel);
                if (selection == null) return;
                pickingUntil = 0;
                Offer(selection);
            }
            catch (Exception) { Cancel(); Message("Window unavailable", "Choose another visible app."); }
        }
        MonitorTarget();
    }

    internal void Offer(IGuideWindow selection)
    {
        pendingWindow = selection;
        Message("Guide this window?  ·  " + selection.Name,
            "For up to five minutes, see visible control labels and positions on request. Only Calculator keys can be pressed, with separate approval. No screenshots or uploads.",
            () => {
                if (!selection.InView(panel)) { Cancel(); return; }
                target = selection;
                Message("Window connected", "Try “show me settings” or “show me history”. In Calculator, try “calculate 12 times 8”.");
                box.Focus();
            }, "Connect");
    }

    internal void MonitorTarget()
    {
        if (pendingWindow != null && !pendingWindow.InView(panel))
        {
            Cancel();
            Message("Selection expired", "Choose a visible window again.");
            return;
        }
        if (target == null) return;
        if (!target.InView(panel))
        {
            target = null;
            Cancel();
            box.Clear();
            Message("Window disconnected", "The session expired or the active window changed. Choose a window to reconnect.");
            return;
        }
        if (!outline.Area.IsEmpty && (clock.ElapsedMilliseconds >= highlightUntil || !target.AtTarget(outline.Area)))
            outline.Hide();
        Refresh();
    }

    // A stopped or expired operation cannot update the panel or approve a later task.
    async void Work(Func<CancellationToken,Task> action, int timeout, Action completed = null)
    {
        if (current != null || closed || approve != null || pickingUntil != 0) return;
        using (var source = new CancellationTokenSource())
        {
            current = source;
            Refresh();
            source.CancelAfter(timeout);
            var token = source.Token;
            bool success = false;
            try { await action(token); success = true; }
            catch (OperationCanceledException) { if (!closed) Message("Stopped", "Check the app for any completed steps."); }
            catch (System.IO.InvalidDataException e) { if (!closed) Message("Check your recording", e.Message); }
            catch (Exception)
            {
                if (!closed) Message(listening ? "Voice unavailable" : "Couldn’t verify the control",
                    listening ? "Check the selected speech engine and default microphone, or type instead." :
                    "Keep the window visible and move the panel away from the controls. Check for partial steps before retrying.");
            }
            finally
            {
                current = null;
                listening = false;
                if (!closed)
                {
                    Refresh();
                    if (approve == null && view.IsActive) { box.Focus(); box.SelectAll(); }
                }
            }
            if (success && !closed && !token.IsCancellationRequested && completed != null) completed();
        }
    }

    internal void Shortcut()
    {
        if (current != null || approve != null || pickingUntil != 0) { Cancel(); return; }
        if (closed || (!view.IsActive && !view.Activate()) || !view.IsActive) return;
        listening = true;
        Label("Status").Text = "Starting…";
        Message(language == "" ? "Preparing microphone" : "Checking Whisper " + Whisper.ModelName, "Wait for Listening, then speak. Esc cancels.");
        string transcript = null;
        Work(async token => {
            string text;
            if (language == "")
            {
                var progress = new Progress<SoundUpdate>(u => {
                    if (closed || !listening || token.IsCancellationRequested) return;
                    if (u.Started != null) Label("Heading").Text = "Listening…";
                    if (u.Level >= 0) Label("Status").Text = "Mic " + u.Level + "%";
                    if (u.Caption != null) Label("Detail").Text = u.Caption;
                });
                text = await Task.Run(() => Voice.Listen(token,false,null,true,progress,live:true));
            }
            else
            {
                var progress = new Progress<int>(p => {
                    if (closed || !listening || token.IsCancellationRequested) return;
                    Label("Heading").Text = p < 0 ? "Transcribing locally…" : "Listening…";
                    Label("Status").Text = p < 0 ? "Mic off" : "Mic " + p + "%";
                });
                text = await Whisper.TranscribeAsync(language,progress,token);
            }
            token.ThrowIfCancellationRequested();
            if (closed || !view.IsActive) return;
            if (String.IsNullOrWhiteSpace(text)) { Message("No clear match", "Please repeat or type a request."); return; }
            box.Text = text;
            transcript = text;
        }, 65000, () => {
            // Only the final transcript can start a new operation, after releasing the mic.
            if (transcript != null && view.IsActive) Submit(transcript);
        });
    }

    void Submit(string text)
    {
        if (current != null || approve != null || pickingUntil != 0 || closed) return;
        if (String.IsNullOrWhiteSpace(text)) { box.Focus(); return; }
        var request = LiveRequest.Parse(text);
        if (request.Intent == LiveIntent.Stop) { Cancel(); return; }
        if (request.Intent == LiveIntent.Other)
        {
            if (workspaceRequest(text))
            {
                exitRequest = text;
                Close();
                return;
            }
            Message("Try a different request", "Use “show me” with a visible button name, or try “open Calculator”.");
            return;
        }
        if (target == null)
        {
            Message("Choose a window first", "Connect the window you want help with, then press Enter again.");
            return;
        }

        var selected = target;
        bool followUp = request.Intent == LiveIntent.Press && request.Target == "";
        char previous = lastKey;
        lastKey = '\0';
        outline.Hide();
        if (request.Intent == LiveIntent.Calculate)
        {
            ResetMatch();
            Prepare(selected, request.Target);
            return;
        }
        if (request.Target != "")
        {
            ResetMatch();
            query = request.Target;
        }
        if (query.Length == 0) { Message("Which control?", "Try “show me the plus button” first."); return; }
        int delta = request.Intent == LiveIntent.Next ? 1 : request.Intent == LiveIntent.Previous ? -1 : 0;
        string wanted = query;
        Message("Looking for a match…", "Checking visible controls in the connected window.");
        Work(async token => {
            var found = await Task.Run(() => selected.Find(wanted,panel,token));
            token.ThrowIfCancellationRequested();
            if (found.Length == 0)
            {
                Show("Next",false);
                Message("No visible match", "Try a shorter name. Move the panel if it covers the control.");
                return;
            }
            index = (index + delta + found.Length) % found.Length;
            var hit = found[index];
            if (!selected.InView(panel) || !selected.AtTarget(hit.Area)) throw new InvalidOperationException();
            Show("Next", found.Length > 1);
            Highlight(hit.Area, 5500);
            if (request.Intent != LiveIntent.Press)
            {
                if (found.Length == 1) lastKey = hit.Key;
                Message("Highlighted  " + (index + 1) + " of " + found.Length,
                    lastKey != '\0' ? "In Microsoft Calculator, say “press it” to review the key." :
                    "Select the outlined control yourself, or ask me to show it again.");
                return;
            }
            if (hit.Key == '\0' || found.Length != 1 || (followUp && hit.Key != previous))
            {
                Message("Guide only", "Only a unique, verified Calculator key can be pressed. Select other controls yourself.");
                return;
            }
            await CheckAndOffer(selected, hit.Key.ToString(), token);
        }, 9000);
    }

    void Highlight(Rect area, int ms)
    {
        highlightUntil = clock.ElapsedMilliseconds + ms;
        if (view.IsVisible) outline.Show(area);
    }

    void Prepare(IGuideWindow selected, string keys)
    {
        Message("Checking Calculator…", "Keep the Standard keypad visible.");
        Work(token => CheckAndOffer(selected, keys, token), 9000);
    }

    async Task CheckAndOffer(IGuideWindow selected, string keys, CancellationToken token)
    {
        await Task.Run(() => selected.CheckKeys(keys,panel,token));
        token.ThrowIfCancellationRequested();
        if (target != selected || !selected.InView(panel)) return;
        string preview = CalculatorKeys.Display(keys);
        if (keys[0] == 'C') preview += "\nThis clears the current calculation.";
        Message("Run in Microsoft Calculator?", preview, () => {
            if (target != selected || !selected.InView(panel)) { Cancel(); return; }
            ResetMatch();
            Work(async stop => {
                await Task.Run(() => selected.CheckKeys(keys,panel,stop));
                for (int i = 0; i < keys.Length; i++)
                {
                    stop.ThrowIfCancellationRequested();
                    if (!selected.InView(panel)) throw new InvalidOperationException();
                    Message("Pressing " + CalculatorKeys.Display(keys[i].ToString()) + "   ·   " + (i + 1) + " of " + keys.Length,
                        CalculatorKeys.Display(keys));
                    char key = keys[i];
                    var area = await Task.Run(() => selected.Press(key,panel,stop));
                    stop.ThrowIfCancellationRequested();
                    if (selected.InView(panel) && selected.AtTarget(area)) Highlight(area, 500);
                    await Task.Delay(320, stop);
                }
                Message("Key presses requested", "Check the result in Calculator.");
            }, 15000);
        });
    }
}
