using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public sealed partial class App
{
    const int ShortcutId = 0x5644;
    const int HotKeyMessage = 0x0312;
    const uint AltControlNoRepeat = 0x4003;
    bool registered;

    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr window, int id);
    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();

    void SetShortcut()
    {
        if (!quick.Checked)
        {
            if (registered) UnregisterHotKey(Handle, ShortcutId);
            registered = false;
            status.Text = "Global voice shortcut off.";
            return;
        }
        registered = RegisterHotKey(Handle, ShortcutId, AltControlNoRepeat, (uint)Keys.Space);
        if (!registered)
        {
            quick.Checked = false;
            status.Text = "Shortcut unavailable. Use Ctrl + Space inside VoiceDesk.";
            return;
        }
        status.Text = "Ctrl + Alt + Space brings VoiceDesk forward and listens once. Toggle off to release.";
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (registered)
        {
            UnregisterHotKey(Handle, ShortcutId);
            registered = false;
            quick.Checked = false;
        }
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == HotKeyMessage && m.WParam.ToInt32() == ShortcutId && registered)
        {
            if (listening) Cancel();
            else if (active == null && Enabled && Visible && ActiveFormIsSafe())
            {
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                Activate();
                BeginInvoke((Action)StartShortcut);
            }
            return;
        }
        base.WndProc(ref m);
    }

    bool ActiveFormIsSafe()
    {
        return OwnedForms.Length == 0 && !names.DroppedDown;
    }

    async void StartShortcut()
    {
        if (IsDisposed || !registered || !Enabled || !Visible || active != null || !ActiveFormIsSafe()) return;
        if (WindowState == FormWindowState.Minimized || GetForegroundWindow() != Handle)
        {
            status.Text = "VoiceDesk needs focus to listen. Click the orb.";
            return;
        }
        await CaptureVoice(false);
    }
}
