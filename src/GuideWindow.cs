using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;

// A grant is for one window instance. Never fall back to another window with the same name.
internal interface IGuideWindow
{
    string Name { get; }
    int Remaining { get; }
    bool InView(IntPtr panel);
    bool AtTarget(Rect area);
    GuideWindow.Hit[] Find(string query, IntPtr panel, CancellationToken stop);
    void CheckKeys(string keys, IntPtr panel, CancellationToken stop);
    Rect Press(char key, IntPtr panel, CancellationToken stop);
}

internal sealed class GuideWindow : IGuideWindow
{
    const string CalculatorFamily = "Microsoft.WindowsCalculator_8wekyb3d8bbwe";
    readonly IntPtr handle;
    readonly int pid;
    readonly long started;
    readonly Stopwatch age = Stopwatch.StartNew();
    public string Name { get; private set; }
    public int Remaining { get { return Math.Max(0, 300 - (int)age.Elapsed.TotalSeconds); } }

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int id);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint flag);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(System.Drawing.Point point);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint rights, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr process);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
    static extern int GetPackageFamilyName(IntPtr process, ref uint size, StringBuilder name);

    static int Owner(IntPtr h)
    {
        int id;
        return GetWindowThreadProcessId(h, out id) == 0 ? 0 : id;
    }

    internal static bool IsCalculator(int processId)
    {
        var process = OpenProcess(0x1000, false, processId); // PROCESS_QUERY_LIMITED_INFORMATION
        if (process == IntPtr.Zero) return false;
        try
        {
            uint size = 256;
            var name = new StringBuilder((int)size);
            return GetPackageFamilyName(process, ref size, name) == 0 && name.ToString() == CalculatorFamily;
        }
        finally { CloseHandle(process); }
    }

    internal GuideWindow(IntPtr h, Process process)
    {
        handle = h;
        pid = process.Id;
        started = process.StartTime.ToFileTimeUtc();
        Name = LiveRequest.SafeLabel(process.ProcessName);
        if (Name.Length == 0) throw new InvalidOperationException();
    }

    internal static GuideWindow Pick(IntPtr panel)
    {
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero || h == panel || !IsWindowVisible(h) || IsIconic(h)) return null;
        var id = Owner(h);
        if (id == 0 || id == Owner(panel)) return null;
        using (var process = Process.GetProcessById(id)) return new GuideWindow(h, process);
    }

    public bool InView(IntPtr panel)
    {
        var focus = GetForegroundWindow();
        return Remaining > 0 && (focus == handle || focus == panel) && Owner(handle) == pid &&
            IsWindowVisible(handle) && !IsIconic(handle);
    }

    public bool AtTarget(Rect r)
    {
        return GetAncestor(HitWindow(r), 2) == handle; // GA_ROOT
    }

    static IntPtr HitWindow(Rect r)
    {
        return WindowFromPoint(new System.Drawing.Point((int)(r.Left + r.Width / 2), (int)(r.Top + r.Height / 2)));
    }

    void Validate(IntPtr panel, CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();
        if (!InView(panel)) throw new InvalidOperationException("Selected window is no longer active.");
        using (var p = Process.GetProcessById(pid))
            if (p.StartTime.ToFileTimeUtc() != started) throw new InvalidOperationException("Window process changed.");
    }

    internal sealed class Hit
    {
        internal Rect Area;
        internal int Score;
        internal char Key;
    }

    static bool Visible(Rect r, Rect parent)
    {
        return !r.IsEmpty && r.Width >= 3 && r.Height >= 3 && r.Width <= 8192 && r.Height <= 4096 &&
            parent.Contains(new Point(r.Left + r.Width / 2, r.Top + r.Height / 2));
    }

    // Walk only this app's control view, on a worker thread. No edit values, document
    // text, screenshots, clipboard, raw keystrokes or UI labels leave this adapter.
    public Hit[] Find(string query, IntPtr panel, CancellationToken stop)
    {
        Validate(panel, stop);
        var matches = MatchControls(AutomationElement.FromHandle(handle), query, () => InView(panel), stop);
        Validate(panel, stop);
        return matches;
    }

    internal Hit[] MatchControls(AutomationElement root, string query, Func<bool> stillVisible, CancellationToken stop)
    {
        var bounds = root.Current.BoundingRectangle;
        var queue = new Queue<AutomationElement>();
        var list = new List<Hit>();
        var walker = TreeWalker.ControlViewWalker;
        queue.Enqueue(root);
        int budget = 500;
        while (queue.Count > 0 && budget > 0)
        {
            stop.ThrowIfCancellationRequested();
            var node = walker.GetFirstChild(queue.Dequeue());
            while (node != null && budget-- > 0)
            {
                stop.ThrowIfCancellationRequested();
                if (!stillVisible()) throw new InvalidOperationException();
                var info = node.Current;
                var type = info.ControlType;
                if (type != ControlType.Edit && !info.IsPassword && !info.IsOffscreen)
                {
                    queue.Enqueue(node);
                    if (type == ControlType.Button || type == ControlType.TabItem || type == ControlType.CheckBox ||
                        type == ControlType.MenuItem || type == ControlType.RadioButton || type == ControlType.Hyperlink)
                    {
                        int score = LiveRequest.Score(info.Name, query);
                        char key = type == ControlType.Button ? CalculatorKeys.Key(info.AutomationId) : '\0';
                        if (key != '\0' && (query == key.ToString().ToLowerInvariant() ||
                            query == CalculatorKeys.Display(key.ToString()).ToLowerInvariant())) score = 4;
                        if (score > 0)
                        {
                            var area = info.BoundingRectangle;
                            if (Visible(area, bounds) && AtTarget(area))
                                list.Add(new Hit { Area = area, Score = score, Key = key });
                        }
                    }
                }
                if (budget > 0) node = walker.GetNextSibling(node);
            }
        }
        return list.OrderByDescending(x => x.Score).ThenBy(x => x.Area.Top).ThenBy(x => x.Area.Left).Take(20).ToArray();
    }

    // Only a real Microsoft Calculator control under this window can be invoked.
    // No generic click, editable field, focus transfer or coordinate-based fallback.
    InvokePattern Resolve(char key, IntPtr panel, CancellationToken stop, out Rect area)
    {
        Validate(panel, stop);
        var id = CalculatorKeys.Id(key);
        if (id == null) throw new InvalidOperationException();
        var root = AutomationElement.FromHandle(handle);
        var buttons = root.FindAll(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, id));
        if (buttons.Count != 1) throw new InvalidOperationException();
        var button = buttons[0];
        var info = button.Current;
        area = info.BoundingRectangle;
        if (info.ControlType != ControlType.Button || info.IsOffscreen || !info.IsEnabled || info.IsPassword ||
            !Visible(area, root.Current.BoundingRectangle) || !AtTarget(area) || !IsCalculator(info.ProcessId) ||
            (pid != info.ProcessId && Owner(HitWindow(area)) != info.ProcessId))
            throw new InvalidOperationException();
        return (InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern);
    }

    public void CheckKeys(string keys, IntPtr panel, CancellationToken stop)
    {
        if (!CalculatorKeys.Valid(keys)) throw new InvalidOperationException();
        Rect area;
        foreach (char key in keys.Distinct()) Resolve(key, panel, stop, out area);
    }

    public Rect Press(char key, IntPtr panel, CancellationToken stop)
    {
        Rect area;
        var invoke = Resolve(key, panel, stop, out area);
        Validate(panel, stop);
        if (!AtTarget(area)) throw new InvalidOperationException();
        stop.ThrowIfCancellationRequested();
        invoke.Invoke();
        return area;
    }
}
