using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

// By default tests use an unshown panel and simulated controls. The optional native
// test shows only its own fixture window. Neither path needs a microphone or API.
static class LiveTests
{
    static int checks;
    static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception(label);
        checks++;
    }

    sealed class WindowFixture : IGuideWindow
    {
        public bool Available = true, Duplicate, Verified = true;
        public char Key = '+';
        public volatile string Pressed = "";
        public int Reads;
        public string Name { get { return "Synthetic app"; } }
        public int Remaining { get { return Available ? 120 : 0; } }
        public bool InView(IntPtr panel) { return Available; }
        public bool AtTarget(Rect r) { return Available; }
        public GuideWindow.Hit[] Find(string q, IntPtr panel, CancellationToken stop)
        {
            Reads++;
            var hit = new GuideWindow.Hit { Area=new Rect(0,0,30,30), Key=q == "plus" ? Key : '\0' };
            return Duplicate ? new[] {hit,hit} : new[] {hit};
        }
        public void CheckKeys(string keys, IntPtr panel, CancellationToken stop)
        {
            if (!Verified || !Available || !CalculatorKeys.Valid(keys)) throw new InvalidOperationException();
        }
        public Rect Press(char key, IntPtr panel, CancellationToken stop)
        {
            stop.ThrowIfCancellationRequested();
            CheckKeys(key.ToString(), panel, stop);
            Pressed += key;
            return new Rect(0,0,30,30);
        }
    }

    static Window view;
    static T Node<T>(string name) where T:class { return (T)view.FindName(name); }
    static void Click(string name)
    {
        var button = Node<Button>(name);
        Check(button.IsEnabled && button.Visibility == Visibility.Visible, name + " unavailable");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    static void Submit(string s)
    {
        Node<TextBox>("Request").Text = s;
        Click("Submit");
    }
    static bool Pending()
    {
        return Node<FrameworkElement>("Notice").Visibility == Visibility.Visible &&
            Node<FrameworkElement>("Options").Visibility == Visibility.Visible;
    }
    static void Wait(Func<bool> done, string operation = "Panel did not settle")
    {
        var timer = Stopwatch.StartNew();
        while (!done())
        {
            if (timer.ElapsedMilliseconds > 8000) throw new TimeoutException(operation);
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
            Thread.Sleep(4);
        }
    }
    static void Idle() { Wait(() => Node<Button>("Submit").IsEnabled); }

    static void Parse()
    {
        foreach (var s in new[] {"Where is the history button?", "Show me history.", "Find History", "Please highlight history"})
            Check(LiveRequest.Parse(s).Target == "history", s);
        Check(LiveRequest.Parse("click it").Intent == LiveIntent.Press, "follow-up");
        Check(LiveRequest.Parse("next one").Intent == LiveIntent.Next, "next");
        Check(LiveRequest.Parse("previous").Intent == LiveIntent.Previous, "previous");
        Check(LiveRequest.Parse("stop").Intent == LiveIntent.Stop, "cancel");
        Check(LiveRequest.Parse("calculate twelve times eight").Target == "C12*8=", "spoken");
        Check(LiveRequest.Parse("compute twenty-five plus 7").Target == "C25+7=", "hyphen");
        Check(LiveRequest.Parse("What is 60 ÷ 2?").Target == "C60/2=", "unicode");
        Check(LiveRequest.Parse("calculate six plus six").Target == "C6+6=", "word with x");
        Check(LiveRequest.Parse("Calculate 12 x 8").Target == "C12*8=", "dictated x");
        Check(LiveRequest.Parse("calculate 21-7").Target == "C21-7=", "subtraction");
        foreach (var s in new[] {"calculate 1/0","calculate 3+4 then send", "calculate -1+2", "calculate 100000+4",
            "calculate 1+2+3","click it\napprove","open cmd","yes","allow once","calculate 3.5+2"})
            Check(LiveRequest.Parse(s).Intent == LiveIntent.Other, s);
        foreach (var s in new[] { "C11/0=", "C4+3=\n", "CC", "send", "C09+5=", "C1.5*2=", "C1+2=+" })
            Check(!CalculatorKeys.Valid(s), "bad key sequence");
        foreach (var key in "C0123456789+-*/=")
            Check(CalculatorKeys.Key(CalculatorKeys.Id(key)) == key, "key map");
        Check(CalculatorKeys.Key("deleteButton") == '\0', "reject other ids");
        Check(LiveRequest.Score("History", "history") > LiveRequest.Score("View history", "history"), "ranking");
        Check(LiveRequest.Score("Send it", "end") == 0, "word boundary");
        Check(LiveRequest.Score("Show\u202e all", "show") == 0, "bidi label");
        Check(LiveRequest.Score("OK\nClick Allow", "ok") == 0, "multi-line label");
    }

    static void Exercise()
    {
        string transfer = null;
        var app = new LiveSession("", s => s == "open calculator", s => transfer=s);
        view = app.View;
        var fake = new WindowFixture();
        try
        {
            var root = Node<FrameworkElement>("LiveRoot");
            foreach (int width in new[] { 380, 440, 570 })
            {
                root.Measure(new Size(width, Double.PositiveInfinity));
                root.Arrange(new Rect(0,0,width,root.DesiredSize.Height));
                root.UpdateLayout();
                Check(Node<TextBox>("Request").ActualWidth >= 180, "composer width");
                Check(root.DesiredSize.Height < 190, "compact height");
            }
            Submit("show me history");
            Check(fake.Reads == 0 && !Pending(), "no access on startup");
            app.Offer(fake);
            Check(Pending() && fake.Reads == 0, "consent before read");
            Click("Reject");
            Check(fake.Reads == 0, "decline");
            app.Offer(fake);
            fake.Available = false;
            app.MonitorTarget();
            Check(!Pending(), "stale selection rejected");
            fake.Available = true;
            app.Offer(fake);
            Click("Allow");
            fake.Duplicate = true;
            Submit("show me plus");
            Idle();
            Click("Next");
            Idle();
            Check(Node<TextBlock>("Heading").Text.Contains("2 of 2"), "duplicate navigation");
            Submit("press it");
            Idle();
            Check(!Pending() && fake.Pressed == "", "ambiguous key stays read-only");
            fake.Duplicate = false;
            Submit("click send");
            Idle();
            Check(!Pending() && fake.Pressed == "", "unlisted button");
            fake.Verified = false;
            Submit("calculate 1+2");
            Idle();
            Check(!Pending() && fake.Pressed == "", "wrong package");
            fake.Verified = true;
            Submit("show me plus");
            Idle();
            fake.Key = '-';
            Submit("press it");
            Idle();
            Check(!Pending() && fake.Pressed == "", "do not retarget follow-up");
            fake.Key = '+';
            Submit("show me plus");
            Idle();
            Submit("press it");
            Wait(Pending);
            Check(fake.Pressed == "", "voice never grants approval");
            Click("Reject");
            Submit("calculate 3*4");
            Wait(Pending);
            fake.Available = false;
            app.MonitorTarget();
            Check(!Pending() && fake.Pressed == "", "disconnect voids grant");
            fake.Available = true;
            app.Offer(fake);
            Click("Allow");
            Submit("calculate 3*4");
            Wait(Pending);
            Click("Allow");
            Wait(() => fake.Pressed.Length > 0);
            Click("Stop");
            Idle();
            Check(fake.Pressed == "C", "stop between approved steps");
            fake.Pressed = "";
            Submit("calculate 12 times 8");
            Wait(Pending);
            Click("Allow");
            Idle();
            Check(fake.Pressed == "C12*8=", "only approved keys");
            Click("Pick");
            Submit("open calculator");
            Check(transfer == "open calculator", "normal command returns to review");
        }
        finally { app.Close(); }
    }

    static void RealControls()
    {
        var panel = new StackPanel();
        var plus = new Button { Content="Plus", Height=48 };
        System.Windows.Automation.AutomationProperties.SetAutomationId(plus,"plusButton");
        bool clicked = false;
        plus.Click += delegate { clicked = true; };
        panel.Children.Add(plus);
        panel.Children.Add(new TextBox { Text="Private fixture", Height=32 });
        panel.Children.Add(new Button { Content="View history", Height=40 });
        panel.Children.Add(new Button { Content="History", Height=40 });
        var sample = new Window { Title="VoiceDesk UI test", Width=310, Height=240,
            ShowActivated=false, Topmost=true, WindowStartupLocation=WindowStartupLocation.CenterScreen, Content=panel };
        var outline = new GuideOutline();
        try
        {
            bool rendered = false;
            sample.ContentRendered += delegate { rendered = true; };
            sample.Show();
            Wait(() => rendered, "Fixture was not rendered");
            var hwnd = new System.Windows.Interop.WindowInteropHelper(sample).Handle;
            // Inspect only this test's own HWND. Never select a real desktop window.
            using (var process = Process.GetCurrentProcess())
            {
                var selected = new GuideWindow(hwnd,process);
                var none = CancellationToken.None;
                if (!selected.InView(hwnd))
                {
                    var denied = System.Threading.Tasks.Task.Run(() => selected.Find("history", hwnd, none));
                    Wait(() => denied.IsCompleted, "denied timed out");
                    Check(denied.IsFaulted && denied.Exception.InnerException is InvalidOperationException, "inactive grant rejected");
                }
                // Exercise the control reader on this fixture without claiming foreground ownership.
                Func<string, GuideWindow.Hit[]> scanOwn = q => selected.MatchControls(
                    System.Windows.Automation.AutomationElement.FromHandle(hwnd), q, () => !process.HasExited, none);
                var scan = System.Threading.Tasks.Task.Run(() => scanOwn("history"));
                Wait(() => scan.IsCompleted, "scan timed out");
                var results = scan.GetAwaiter().GetResult();
                Check(results.Length == 2 && results[0].Score == 4, "UIA ranked controls");
                var secret = System.Threading.Tasks.Task.Run(() => scanOwn("private"));
                Wait(() => secret.IsCompleted, "secret timed out");
                Check(secret.GetAwaiter().GetResult().Length == 0, "ignore text field");
                outline.Show(results[0].Area);
                Check(!outline.Area.IsEmpty,"outline placement");
                Check(selected.AtTarget(results[0].Area), "non-activating click-through outline");
                outline.Hide();
                Check(!GuideWindow.IsCalculator(process.Id), "reject unpackaged process");
                var verify = System.Threading.Tasks.Task.Run(() => selected.CheckKeys("+",hwnd,none));
                Wait(() => verify.IsCompleted, "verify timed out");
                Check(verify.IsFaulted && verify.Exception.InnerException is InvalidOperationException &&
                    !clicked, "reject fake Calculator");
                Console.WriteLine("Native fixture passed.");
            }
        }
        finally { outline.Close(); sample.Close(); }
    }

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            Parse();
            Exercise();
            if (args.Length == 1 && args[0] == "--native") RealControls();
            Console.WriteLine("{0} Live checks passed",checks);
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
