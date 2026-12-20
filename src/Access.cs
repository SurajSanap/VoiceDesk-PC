using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

public sealed partial class App
{
    const int ShortcutId = 0x5644;
    bool registered, floating;
    IntPtr hwnd;
    Window mini;
    LiveSession live;
    Button miniListen;
    TextBlock miniStatus;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window,int id);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();

    void SetupAccess()
    {
        window.SourceInitialized += delegate {
            hwnd = new WindowInteropHelper(window).Handle;
            HwndSource.FromHwnd(hwnd).AddHook(OnMessage);
        };
        Get<CheckBox>("Shortcut").Click += delegate {
            if (On("Shortcut"))
            {
                registered = RegisterHotKey(hwnd, ShortcutId, 0x4003, (uint)KeyInterop.VirtualKeyFromKey(Key.Space));
                Get<CheckBox>("Shortcut").IsChecked = registered;
                Label("ShortcutNote").Text = registered ? "Shortcut enabled until you turn it off or exit." :
                    "Shortcut already in use. Use Ctrl + Space inside VoiceDesk.";
            }
            else
            {
                if (registered) UnregisterHotKey(hwnd,ShortcutId);
                registered = false;
                Label("ShortcutNote").Text = "Global voice shortcut off.";
            }
        };
        Click("Mini", () => { Navigate("Assistant"); ShowMini(); });
        Click("Live", ShowLive);
        window.PreviewKeyDown += delegate(object sender,KeyEventArgs e) {
            if (e.Key==Key.System && e.SystemKey==Key.F4 && modal) { CloseDialog(); e.Handled=true; }
        };
    }

    IntPtr OnMessage(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (registered && msg==0x0312 && w.ToInt32()==ShortcutId)
        {
            handled = true;
            window.Dispatcher.BeginInvoke((Action)StartShortcut);
        }
        return IntPtr.Zero;
    }

    void ShowLive()
    {
        if (closed || active != null || modal || floating || live != null) return;
        live = new LiveSession(language, value =>
            localReady || Plan.Parse(Language.Normalize(value)) != null || value.TrimStart().StartsWith("run ",StringComparison.OrdinalIgnoreCase),
            ReturnFromLive);
        window.Hide();
        live.Open();
    }

    void ReturnFromLive(string text)
    {
        live = null;
        if (closed) return;
        Restore();
        if (text == null) return;
        Navigate("Assistant");
        Example(text);
        if (Current() != null) Report("Check the request before review.", true);
    }

    async void StartShortcut()
    {
        if (closed || modal || menuOpen) return;
        if (live != null) { live.Shortcut(); return; }
        if (active != null) { Stop(); return; }
        Restore();
        Navigate("Assistant");
        if (GetForegroundWindow()!=hwnd) { Report("Click the mic when VoiceDesk has focus."); return; }
        await Capture(false,false);
    }

    void CloseAccess()
    {
        if (registered) UnregisterHotKey(hwnd,ShortcutId);
        if (mini!=null) mini.Close();
        if (live!=null) live.Close();
    }

    void Session(object sender,SessionSwitchEventArgs e) { Suspend(); }
    void Power(object sender,PowerModeChangedEventArgs e) { if (e.Mode==PowerModes.Suspend) Suspend(); }
    void Suspend()
    {
        if (!window.Dispatcher.HasShutdownStarted) window.Dispatcher.BeginInvoke((Action)delegate {
            if (closed) return;
            if (modal) CloseDialog();
            if (live != null) live.Close();
            Stop();
        });
    }

    void BuildMini()
    {
        mini = new Window { Title="VoiceDesk Mini", Width=414, Height=84,
            WindowStyle=WindowStyle.None, ResizeMode=ResizeMode.NoResize, AllowsTransparency=true,
            Background=Brushes.Transparent, Topmost=true, ShowInTaskbar=true,
            WindowStartupLocation=WindowStartupLocation.Manual };
        var area=SystemParameters.WorkArea;
        mini.Top=area.Bottom-mini.Height-28;
        mini.Left=area.Left+(area.Width-mini.Width)/2;
        var dock=new DockPanel();
        var frame=new Border { CornerRadius=new CornerRadius(24), Background=new SolidColorBrush(Color.FromRgb(22,21,37)),
            BorderBrush=new SolidColorBrush(Color.FromRgb(110,94,179)), BorderThickness=new Thickness(1),
            Padding=new Thickness(14), Child=dock };
        mini.Content=frame;
        miniListen = new Button { Content="Speak", Style=(Style)window.FindResource("Primary"), VerticalAlignment=VerticalAlignment.Center };
        var back = new Button { Content="Expand", Style=(Style)window.FindResource("Soft"), VerticalAlignment=VerticalAlignment.Center };
        DockPanel.SetDock(back,Dock.Right);
        dock.Children.Add(back);
        dock.Children.Add(miniListen);
        var text = new StackPanel { Margin=new Thickness(14,0,8,0), VerticalAlignment=VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text="VoiceDesk", Foreground=Brushes.White, FontWeight=FontWeights.SemiBold, FontSize=15 });
        miniStatus = new TextBlock { Foreground=Brushes.Lavender, FontSize=13, TextTrimming=TextTrimming.CharacterEllipsis, Margin=new Thickness(0,3,0,0) };
        text.Children.Add(miniStatus);
        dock.Children.Add(text);
        text.MouseLeftButtonDown += delegate { if (Mouse.LeftButton == MouseButtonState.Pressed) mini.DragMove(); };
        miniListen.Click += async delegate {
            if (active != null) Stop();
            else await Capture(false,false);
        };
        back.Click += delegate { Stop(); Restore(); };
        mini.KeyDown += delegate(object sender, KeyEventArgs e) {
            if (e.Key==Key.Escape) { if (active!=null) Stop(); else Restore(); }
        };
        mini.Closing += delegate(object sender,System.ComponentModel.CancelEventArgs e) {
            if (closed) return;
            e.Cancel=true;
            Stop();
            Restore();
        };
        mini.Deactivated += delegate { if (floating && capturing && !background) Stop(); };
        mini.StateChanged += delegate { if (mini.WindowState==WindowState.Minimized) { Stop(); Restore(); } };
    }

    void ShowMini()
    {
        if (mini==null) BuildMini();
        floating=true;
        miniStatus.Text="Mic off";
        miniListen.Content="Speak";
        mini.Show();
        window.Hide();
        mini.Activate();
    }

    void Restore()
    {
        floating=false;
        if (mini!=null) mini.Hide();
        if (!window.IsVisible) window.Show();
        if (window.WindowState==WindowState.Minimized) window.WindowState=WindowState.Normal;
        window.Activate();
    }
}
