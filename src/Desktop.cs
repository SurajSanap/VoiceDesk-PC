using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

public static class Desktop
{
    public static string Battery()
    {
        var power = SystemInformation.PowerStatus;
        if (power.BatteryChargeStatus == BatteryChargeStatus.Unknown)
            return "Battery information unavailable.";
        if ((power.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) != 0)
            return "Windows reports no battery.";
        float value = power.BatteryLifePercent;
        string source = power.PowerLineStatus == PowerLineStatus.Online ? "Plugged in." :
            power.PowerLineStatus == PowerLineStatus.Offline ? "On battery power." : "Power source unknown.";
        return (value >= 0 && value <= 1 ? "Battery " + Math.Round(value * 100) + "%. " : "Battery level unknown. ") + source;
    }

    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
    static extern int GetPackageFamilyName(IntPtr process, ref uint size, StringBuilder name);

    static bool IsClock(int pid)
    {
        using (Process p = Process.GetProcessById(pid))
        {
            uint size = 256;
            var name = new StringBuilder((int)size);
            return GetPackageFamilyName(p.Handle, ref size, name) == 0
                && name.ToString() == "Microsoft.WindowsAlarms_8wekyb3d8bbwe";
        }
    }

    static AutomationElement Find(AutomationElement root, string id)
    {
        var list = root.FindAll(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, id));
        if (list.Count == 0) return null;
        if (list.Count != 1 || !IsClock(list[0].Current.ProcessId))
            throw new InvalidOperationException();
        return list[0];
    }

    static AutomationElement WaitFor(Func<AutomationElement> find, CancellationToken stop)
    {
        for (int i = 0; i < 40; i++)
        {
            stop.ThrowIfCancellationRequested();
            var item = find();
            if (item != null) return item;
            Thread.Sleep(100);
        }
        throw new TimeoutException();
    }

    static AutomationElement Window()
    {
        foreach (var p in Process.GetProcessesByName("ApplicationFrameHost"))
        using (p)
        {
            if (p.MainWindowTitle == "Clock" && p.MainWindowHandle != IntPtr.Zero)
                return AutomationElement.FromHandle(p.MainWindowHandle);
        }
        return null;
    }

    static ValuePattern Picker(AutomationElement dialog, string id)
    {
        return (ValuePattern)Find(dialog, id).GetCurrentPattern(ValuePattern.Pattern);
    }

    public static string Run(Command command, CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();
        if (command.Kind == Operation.Explorer)
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = false });
            return "File Explorer launch requested.";
        }
        string settings = null;
        switch (command.Kind)
        {
            case Operation.Display: settings = "ms-settings:display"; break;
            case Operation.Sound: settings = "ms-settings:sound"; break;
            case Operation.Bluetooth: settings = "ms-settings:bluetooth"; break;
            case Operation.Wifi: settings = "ms-settings:network-wifi"; break;
        }
        if (settings != null)
        {
            Process.Start(new ProcessStartInfo(settings) { UseShellExecute = true });
            return command.Describe() + " requested. Make any changes yourself.";
        }
        if (command.Kind == Operation.Calculator || command.Kind == Operation.Notepad)
        {
            string exe = command.Kind == Operation.Calculator ? "calc.exe" : "notepad.exe";
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe))
                { UseShellExecute = false });
            return command.Kind + " launch requested.";
        }
        if (command.Kind != Operation.Alarm && command.Kind != Operation.Clock)
            throw new InvalidOperationException();
        // URI activation can dismiss an unsaved flyout before the post-launch check.
        var existing = Window();
        if (existing != null && Find(existing, "EditFlyout") != null)
            throw new ClockException("Finish the existing Clock dialog first.");
        stop.ThrowIfCancellationRequested();
        Process.Start(new ProcessStartInfo("ms-clock:") { UseShellExecute = true });
        if (command.Kind == Operation.Clock) return "Clock launch requested.";

        var window = WaitFor(Window, stop);
        var tab = WaitFor(() => Find(window, "AlarmButton"), stop);
        if (Find(window, "EditFlyout") != null)
            throw new ClockException("Finish the existing Clock dialog first.");
        stop.ThrowIfCancellationRequested();
        ((SelectionItemPattern)tab.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
        var add = WaitFor(() => Find(window, "AddAlarmButton"), stop);
        if (!add.Current.IsEnabled || Find(window, "EditFlyout") != null)
            throw new ClockException("Clock is busy. Check the existing dialog.");
        stop.ThrowIfCancellationRequested();
        ((InvokePattern)add.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        var dialog = WaitFor(() => Find(window, "EditFlyout"), stop);
        WaitFor(() => Find(dialog, "DurationPicker"), stop);
        var time = Picker(dialog, "DurationPicker");
        stop.ThrowIfCancellationRequested();
        time.SetValue(command.Target);
        Thread.Sleep(300);
        DateTimeOffset read;
        if (!DateTimeOffset.TryParse(time.Current.Value, out read)
            || read.ToString("HH:mm", CultureInfo.InvariantCulture) != command.Target)
            throw new ClockException("Time unverified. Cancel the draft or correct it manually in Clock.");
        return "Draft at " + command.Target + ". Check time and AM/PM in Clock, then choose Save. No alarm saved yet.";
    }
}

public sealed class ClockException : Exception
{
    public ClockException(string message) : base(message) {}
}
