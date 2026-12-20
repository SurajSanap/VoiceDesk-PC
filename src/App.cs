using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

public sealed partial class App
{
    readonly Window window;
    readonly Aurora art = new Aurora();
    readonly DispatcherTimer beat = new DispatcherTimer();
    readonly Stopwatch timer = new Stopwatch();
    TimeSpan length;
    bool closed, capturing, background, modal, speaking, timerActive;
    string page = "Assistant";
    CancellationTokenSource active;
    Routines routines;
    Func<Task> accept;
    Planner request;
    readonly TextBox input;
    readonly string[] tabs = { "Assistant", "Routines", "Activity", "Settings" };

    [STAThread]
    public static void Main()
    {
        var host = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        var app = new App();
        host.Run(app.window);
    }

    public Window View { get { return window; } }
    T Get<T>(string id) where T : class { return (T)window.FindName(id); }
    FrameworkElement Node(string id) { return Get<FrameworkElement>(id); }
    TextBlock Label(string id) { return Get<TextBlock>(id); }
    Button Btn(string id) { return Get<Button>(id); }
    bool On(string id) { return Get<CheckBox>(id).IsChecked == true; }
    void Show(string id, bool visible) { Node(id).Visibility = visible ? Visibility.Visible : Visibility.Collapsed; }
    void Click(string id, Action action) { Btn(id).Click += delegate { action(); }; }
    void Choose(Button b, bool selected)
    {
        b.Background = selected ? new SolidColorBrush(Color.FromRgb(49,42,79)) : Brushes.Transparent;
        b.Foreground = selected ? new SolidColorBrush(Color.FromRgb(207,193,255)) : Brushes.LightGray;
    }

    public App()
    {
        using (var xaml = Assembly.GetExecutingAssembly().GetManifestResourceStream("Workspace.xaml"))
            window = (Window)XamlReader.Load(xaml);
        var area = SystemParameters.WorkArea;
        window.Width = Math.Min(area.Width*.94, window.Width);
        window.Height = Math.Min(area.Height*.94, window.Height);
        Get<Grid>("Waves").Children.Add(art);
        input = Get<TextBox>("Input");
        SetupMenu();
        Click("Winmin", () => window.WindowState = WindowState.Minimized);
        Click("Winexpand", () => window.WindowState = window.WindowState == WindowState.Maximized ?
            WindowState.Normal : WindowState.Maximized);
        Click("Winclose", window.Close);
        foreach (var name in tabs) Click("Tab"+name, () => Navigate(name));
        window.SizeChanged += delegate { Adapt(window.ActualWidth,window.ActualHeight); };
        window.Loaded += delegate { Adapt(window.ActualWidth,window.ActualHeight); input.Focus(); };
        window.PreviewKeyDown += Keys;
        window.Deactivated += delegate { if (capturing && !background && !floating) Stop(); };
        window.Closed += delegate
        {
            closed = true;
            Stop();
            beat.Stop();
            CloseAccess();
            Microsoft.Win32.SystemEvents.SessionSwitch -= Session;
            Microsoft.Win32.SystemEvents.PowerModeChanged -= Power;
        };
        Microsoft.Win32.SystemEvents.SessionSwitch += Session;
        Microsoft.Win32.SystemEvents.PowerModeChanged += Power;
        input.TextChanged += delegate { Preview(); };
        Click("CardFocus", () => Example("start a 25 minute timer"));
        Click("CardAlarm", () => Example("set an alarm for 7 AM"));
        Click("CardNotes", () => Example("open notepad"));
        Click("CardPower", () => Example("battery status"));
        Click("Morning", () => CompleteTime("am"));
        Click("Evening", () => CompleteTime("pm"));
        Click("Dismiss", () => { input.Clear(); Preview(); });
        Click("Review", async () => {
            if (Current() == null && Node("Clarify").Visibility != Visibility.Visible) await AskLocal();
            else await Review();
        });
        Click("Yes", Confirm);
        Click("No", CloseDialog);
        Click("AI", () => { Navigate("Assistant"); Propose(); });
        Click("OpenAI", () => SetProvider(false));
        Click("Gemini", () => SetProvider(true));
        Get<PasswordBox>("Key").PasswordChanged += delegate {
            if (request != null) Btn("Yes").IsEnabled = Get<PasswordBox>("Key").SecurePassword.Length > 0;
        };
        Click("Clear", ClearHistory);
        Click("EndTimer", () => FinishTimer(false));
        Click("Pause", () => {
            if (timer.IsRunning) timer.Stop(); else timer.Start();
            Btn("Pause").Content = timer.IsRunning ? "Pause" : "Resume";
            UpdateTimer();
        });
        Click("Stop", Stop);
        Click("Listen", async () => { if (active != null) Stop(); else await Capture(false,false); });
        Click("Dictate", async () => { Navigate("Assistant"); await Capture(false,true); });
        Click("Wake", () => { Navigate("Assistant"); WakeOptions(); });
        Click("Here", async () => { CloseDialog(); await Capture(false,false,true); });
        SetupAccess();
        SetupRoutines();
        SetupEngines();
        ClearHistory();
        Navigate("Assistant");
        Preview();
        beat.Tick += delegate { Animate(); UpdateTimer(); };
        beat.Interval = TimeSpan.FromMilliseconds(90);
        beat.Start();
    }

    void Adapt(double w, double h)
    {
        double height = Math.Max(116, Math.Min(360, h - (h < 620 ? 345 : 400)));
        if (input.Text.Trim().Length != 0) height = Math.Max(96, height - 92);
        Node("Artwork").Height = height;
        Btn("Listen").Width = Btn("Listen").Height = height * .53;
        Label("Headline").FontSize = w < 750 || h < 620 ? 31 : 40;
        Node("Stage").Margin = new Thickness(0,0,0,h < 620 ? 12 : 50);
        Node("QuickPanel").Margin = new Thickness(0, h < 620 ? 8 : 16,0,0);
        Node("Composer").Margin = new Thickness(0, h < 620 ? 14 : 30,0,0);
        Node("Strip").Margin = new Thickness(0,h < 620 ? 8 : 22,0,0);
    }

    void Navigate(string name)
    {
        if (modal || active != null) return;
        if (menuOpen) Menu(false);
        page = name;
        foreach (var tab in tabs) { Show(tab,tab==name); Choose(Btn("Tab"+tab), tab==name); }
        Get<ScrollViewer>("Scroll").ScrollToTop();
        if (name == "Assistant") input.Focus();
        if (name == "Routines" && Get<TextBox>("Steps").Text.Length==0)
            Get<TextBox>("Steps").Text = input.Text;
    }

    void Keys(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (menuOpen) Menu(false);
            else if (modal) CloseDialog();
            else if (active != null) Stop();
            else if (page != "Assistant") Navigate("Assistant");
            else { input.Clear(); Preview(); }
            e.Handled = true;
        }
        if (modal || menuOpen) return;
        if (e.Key == Key.L && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            if (!e.IsRepeat) ShowLive();
        }
        else if (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            if (!e.IsRepeat) StartShortcut();
        }
        else if (e.Key == Key.Enter && input.IsKeyboardFocusWithin && !e.IsRepeat)
        {
            e.Handled = true;
            if (Btn("Review").IsEnabled) Btn("Review").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
    }

    void Example(string value)
    {
        input.Text = value;
        input.Focus();
        input.SelectAll();
    }

    Plan Current()
    {
        var source = input.Text.Trim();
        if (routines != null && source.StartsWith("run ", StringComparison.OrdinalIgnoreCase))
            return Plan.Parse(routines.Get(source.Substring(4).Trim().ToLowerInvariant()));
        return Plan.Parse(Language.Normalize(source));
    }

    void CompleteTime(string period)
    {
        if (modal || active!=null || Node("Clarify").Visibility!=Visibility.Visible) return;
        string value = input.Text.Trim() + " " + period;
        if (Plan.Parse(Language.Normalize(value))!=null) Example(value);
    }

    void Preview()
    {
        Plan plan = Current();
        bool empty = String.IsNullOrWhiteSpace(input.Text);
        bool missingTime = !empty && plan==null && input.Text.Length<=396 &&
            Plan.Parse(Language.Normalize(input.Text.Trim()+" am"))!=null &&
            Plan.Parse(Language.Normalize(input.Text.Trim()+" pm"))!=null;
        if (window.ActualWidth > 0 && (Node("QuickPanel").Visibility == Visibility.Visible) != empty)
            Adapt(window.ActualWidth,window.ActualHeight);
        Show("Clarify",missingTime);
        Show("Placeholder", input.Text.Length == 0);
        Btn("Review").IsEnabled = active == null && !empty && !missingTime;
        Btn("Review").ToolTip = plan == null ? "Plan locally (Enter)" : "Review command (Enter)";
        Label("PlanText").Text = empty ? "" : missingTime ? "Did you mean AM or PM for the alarm?" : plan == null ?
            (localReady ? "Press Enter to plan this request with Qwen3 on this PC." : "Press Enter to set up local AI, or choose Ask cloud AI in the menu.") : plan.Preview;
        Label("Result").Text = "";
        Show("ResultPanel", !empty);
        Show("QuickPanel", empty);
    }

    void Report(string message, bool keepPlan = false)
    {
        if (closed) return;
        if (!keepPlan) Label("PlanText").Text = "";
        Label("Result").Text = message;
        Show("ResultPanel", true);
    }

    void Dialog(string title, string body, string ok, Func<Task> yes, bool cloud = false)
    {
        if (active != null || modal) return;
        modal = true;
        accept = yes;
        Node("Full").IsEnabled = Node("Bar").IsEnabled = false;
        Label("DialogTitle").Text = title;
        Label("Body").Text = body;
        Btn("Yes").Content = ok;
        Btn("Yes").IsEnabled = !cloud;
        Show("Cloud",cloud);
        Show("Shade",true);
        Btn("No").Focus();
    }

    void CloseDialog()
    {
        modal = false;
        accept = null;
        request = null;
        Get<PasswordBox>("Key").Clear();
        Label("Prompt").Text = "";
        Show("Shade",false);
        Show("Here",false);
        Node("Full").IsEnabled = Node("Bar").IsEnabled = true;
        if (page=="Assistant") input.Focus();
    }

    async void Confirm()
    {
        if (accept == null || !Btn("Yes").IsEnabled) return;
        var action = accept;
        accept = null;
        await action();
    }

    CancellationToken Begin(string text)
    {
        active = new CancellationTokenSource();
        foreach (var name in new[] { "Tabs","Menu","Composer","QuickPanel","Dictate","Wake","Mini","Live","Speak","Dismiss" })
            Node(name).IsEnabled = false;
        Show("Stop",true);
        Show("MicSymbol",false);
        Show("StopSymbol",true);
        Label("Headline").Text = text;
        Label("Hint").Text = "Press Esc to stop";
        return active.Token;
    }

    void End()
    {
        active.Dispose();
        active = null;
        if (closed) return;
        foreach (var name in new[] { "Tabs","Menu","Composer","QuickPanel","Dictate","Wake","Mini","Live","Speak","Dismiss" })
            Node(name).IsEnabled = true;
        Show("Stop",false);
        Show("MicSymbol",true);
        Show("StopSymbol",false);
        Label("Headline").Text = "How can I help?";
        Label("Hint").Text = "Click the orb or press Ctrl + Space to speak";
        Btn("Review").IsEnabled = input.Text.Trim().Length > 0 && Node("Clarify").Visibility != Visibility.Visible;
        Label("State").Text = Device();
        Label("Mic").Text = "  ·  Mic off";
        if (window.IsActive) input.Focus();
    }

    void Stop()
    {
        if (active != null) active.Cancel();
    }

    async Task Review()
    {
        if (active != null || modal || page!="Assistant") return;
        Plan plan = Current();
        if (plan == null) { Preview(); return; }
        if (plan.HasTimer && timerActive) { Report("Finish or cancel the current timer first."); return; }
        if (plan.NeedsApproval)
        {
            Dialog("Run these steps?",plan.Preview,"Allow once", async () => {
                CloseDialog();
                await Execute(plan,plan.Preview);
            });
            return;
        }
        await Execute(plan,null);
    }

    async Task Execute(Plan plan,string approvedPreview)
    {
        var token = Begin("Working...");
        try
        {
            var result = await plan.Run(p => !closed && !token.IsCancellationRequested && p==approvedPreview,
                c => Dispatch(c,token), s => Report(s),token);
            if (closed) return;
            AddHistory(result);
            Report(result);
            if (On("Speak") && !token.IsCancellationRequested)
            {
                Label("Headline").Text = "Speaking...";
                speaking = true;
                try { await Task.Run(() => Voice.Speak(result,token)); }
                catch (Exception) { Report(result + "\nVoice playback unavailable."); }
            }
        }
        finally { speaking = false; End(); }
    }

    Task<string> Dispatch(Command command,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (command.Kind != Operation.Timer) return Task.Run(() => Desktop.Run(command,token));
        length = TimeSpan.FromMinutes(Int32.Parse(command.Target));
        timerActive = true;
        timer.Restart();
        Btn("Pause").Content = "Pause";
        Btn("EndTimer").Content = "Cancel timer";
        Show("Pause",true);
        Show("TimerPanel",true);
        UpdateTimer();
        return Task.FromResult("Timer started for " + command.Target + " min. Keep VoiceDesk open.");
    }

    void UpdateTimer()
    {
        if (!timerActive) return;
        int seconds = (int)Math.Ceiling((length-timer.Elapsed).TotalSeconds);
        if (seconds <= 0) { FinishTimer(true); return; }
        Label("TimerText").Text = (timer.IsRunning ? "Focus timer    " : "Paused    ") +
            (seconds/60).ToString("00") + ":" + (seconds%60).ToString("00");
    }

    void FinishTimer(bool expired)
    {
        timerActive = false;
        timer.Reset();
        Show("TimerPanel",expired);
        if (!expired) return;
        Label("TimerText").Text = "Time is up!";
        Show("Pause",false);
        Btn("EndTimer").Content = "Dismiss";
        System.Media.SystemSounds.Exclamation.Play();
    }

    void Propose()
    {
        if (active != null || modal) return;
        if (String.IsNullOrWhiteSpace(input.Text) || input.Text.Any(Char.IsControl) || input.Text.Length>400)
        { Report("Type a single-line request first. Use up to 400 characters."); return; }
        Dialog("Ask AI for a plan","Send the visible prompt and a personal API key to the selected provider. Fees and provider policies may apply. No audio or files are sent.","Send once", Send, true);
        SetProvider(false);
    }

    void SetProvider(bool google)
    {
        Get<PasswordBox>("Key").Clear();
        request = new Planner(google,input.Text);
        Label("Target").Text = request.Model + "   /   " + new Uri(request.Endpoint).Host;
        Label("Prompt").Text = request.Prompt;
        Choose(Btn("OpenAI"),!google);
        Choose(Btn("Gemini"),google);
    }

    async Task Send()
    {
        var approved = request;
        var key = Get<PasswordBox>("Key").Password;
        CloseDialog();
        var token = Begin("Waiting for " + approved.Model);
        Label("Hint").Text = "Cancel stops waiting. It cannot recall sent data.";
        try
        {
            var source = await approved.Suggest(key,token);
            token.ThrowIfCancellationRequested();
            if (closed) return;
            input.Text = source;
            Preview();
            Report("AI suggestion only. Check every step and time before review.",true);
        }
        catch (Exception) { Report(token.IsCancellationRequested ? "AI request canceled." : "No usable proposal. Check your key, connection and wording."); }
        finally { key = null; End(); }
    }
}
