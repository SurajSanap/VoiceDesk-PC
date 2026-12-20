using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

// UI Automation reports physical pixels, even on displays with different scaling.
internal sealed class GuideOutline
{
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int index, int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after,
        int x, int y, int width, int height, uint flags);

    Window ring;
    IntPtr hwnd;
    internal Rect Area { get; private set; }

    internal void Show(Rect area)
    {
        if (ring == null)
        {
            ring = new Window {
                WindowStyle=WindowStyle.None, ResizeMode=ResizeMode.NoResize,
                Background=Brushes.Transparent, AllowsTransparency=true, ShowActivated=false,
                Topmost=true, ShowInTaskbar=false, Focusable=false, IsHitTestVisible=false,
                Width=1, Height=1, Title="VoiceDesk highlight",
                Content=new Border {
                    BorderThickness=new Thickness(2), BorderBrush=Brushes.MidnightBlue,
                    CornerRadius=new CornerRadius(11),
                    Child=new Border { BorderThickness=new Thickness(3), BorderBrush=Brushes.Aquamarine,
                        CornerRadius=new CornerRadius(9), Background=new SolidColorBrush(Color.FromArgb(28,85,255,211)) }
                }
            };
            hwnd = new WindowInteropHelper(ring).EnsureHandle();
            // Click-through, no activation. Never intercept input to the highlighted app.
            int style = GetWindowLong(hwnd, -20) | 0x20 | 0x08000000;
            SetWindowLong(hwnd, -20, style);
            if ((GetWindowLong(hwnd, -20) & style) != style) { Close(); return; }
        }
        Area = area;
        ring.Show();
        if (!SetWindowPos(hwnd, new IntPtr(-1), (int)area.X - 7, (int)area.Y - 7,
            (int)Math.Ceiling(area.Width) + 14, (int)Math.Ceiling(area.Height) + 14, 0x0010))
            Hide();
    }

    internal void Hide()
    {
        Area = Rect.Empty;
        if (ring != null) ring.Hide();
    }

    internal void Close()
    {
        if (ring != null) ring.Close();
        ring = null;
        Area = Rect.Empty;
    }
}
