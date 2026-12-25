using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FocusMode
{
    internal partial class Desktop
    {
        const int WM_NCCALCSIZE = 0x83, WM_GETMINMAXINFO = 0x24, WM_SYSCOMMAND = 0x112;
        const int WM_WINDOWPOSCHANGED = 0x47;
        const int SC_SIZE = 0xF000, SC_MOVE = 0xF010, SC_MINIMIZE = 0xF020,
            SC_MAXIMIZE = 0xF030, SC_RESTORE = 0xF120;

        [StructLayout(LayoutKind.Sequential)]
        struct MinMaxInfo { public Point reserved, maxSize, maxPosition, minTrack, maxTrack; }

        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern IntPtr GetSystemMenu(IntPtr hwnd, bool revert);
        [DllImport("user32.dll")] static extern uint EnableMenuItem(IntPtr menu, int command, uint flags);
        [DllImport("user32.dll")] static extern int TrackPopupMenu(IntPtr menu, uint flags, int x, int y,
            int reserved, IntPtr hwnd, IntPtr rect);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref uint value, int size);

        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                // Retain Windows resizing, snapping and taskbar commands without WS_CAPTION.
                p.Style = (p.Style & ~0x00C00000) | 0x00040000 | 0x00080000 | 0x00030000;
                return p;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            uint noBorder = 0xFFFFFFFE;
            DwmSetWindowAttribute(Handle, 34, ref noBorder, sizeof(uint));
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == WM_NCCALCSIZE)
            {
                message.Result = IntPtr.Zero;
                return;
            }
            if (message.Msg == WM_WINDOWPOSCHANGED)
            {
                // Native minimize/restore also happens through the taskbar. Remember
                // the last real bounds before WinForms adds its invisible frame.
                bool restore = wasIconic && !IsIconic(message.HWnd) && !IsZoomed(message.HWnd);
                var previous = normalBounds;
                wasIconic = IsIconic(message.HWnd);
                base.WndProc(ref message);
                if (restore && !previous.IsEmpty && Bounds != previous &&
                    Screen.GetWorkingArea(previous).IntersectsWith(previous)) Bounds = previous;
                if (!wasIconic && !IsZoomed(message.HWnd)) normalBounds = Bounds;
                return;
            }
            base.WndProc(ref message);
            if (message.Msg == WM_GETMINMAXINFO)
            {
                var monitorScreen = Screen.FromHandle(message.HWnd);
                var work = fullscreen ? monitorScreen.Bounds : monitorScreen.WorkingArea;
                var info = (MinMaxInfo)Marshal.PtrToStructure(message.LParam, typeof(MinMaxInfo));
                info.maxPosition = new Point(work.X - monitorScreen.Bounds.X, work.Y - monitorScreen.Bounds.Y);
                info.maxSize = new Point(work.Width, work.Height);
                Marshal.StructureToPtr(info, message.LParam, false);
            }
        }

        Rectangle windowedBounds, normalBounds;
        bool wasIconic;
        bool fullscreen, returnToMaximized;

        void ToggleFullscreen()
        {
            if (!fullscreen)
            {
                returnToMaximized = WindowState == FormWindowState.Maximized;
                if (returnToMaximized) ToggleWindow();
                fullscreen = true;
                ToggleWindow();
            }
            else
            {
                fullscreen = false;
                if (WindowState == FormWindowState.Maximized) ToggleWindow();
                if (returnToMaximized) ToggleWindow();
            }
            ReportFrame();
        }

        void ToggleWindow()
        {
            if (WindowState != FormWindowState.Maximized)
            {
                windowedBounds = Bounds;
                WindowState = FormWindowState.Maximized;
                return;
            }
            // WinForms includes an invisible WS_THICKFRAME inset when restoring.
            // Reapply the original outer rectangle so repeated toggles don't grow it.
            var target = windowedBounds.IsEmpty ? RestoreBounds : windowedBounds;
            WindowState = FormWindowState.Normal;
            if (!target.IsEmpty && Screen.GetWorkingArea(target).IntersectsWith(target)) Bounds = target;
        }

        // Run native modal move/resize/menu loops outside the WebView message callback.
        void FrameAction(string action, int edge)
        {
            if (IsDisposed || Disposing || WindowState == FormWindowState.Minimized) return;
            bool maximized = WindowState == FormWindowState.Maximized;
            var point = Cursor.Position;
            int cmd;
            switch (action)
            {
                case "minimize":
                    WindowState = FormWindowState.Minimized;
                    return;
                case "fullscreen":
                    ToggleFullscreen();
                    return;
                case "close":
                    Close();
                    return;
                case "toggle":
                    if (fullscreen) ToggleFullscreen(); else ToggleWindow();
                    return;
                case "menu":
                    var menu = GetSystemMenu(Handle, false);
                    if (menu == IntPtr.Zero) return;
                    EnableMenuItem(menu, SC_RESTORE, maximized ? 0u : 1u);
                    foreach (int item in new[]{ SC_SIZE, SC_MOVE, SC_MAXIMIZE })
                        EnableMenuItem(menu, item, maximized ? 1u : 0u);
                    EnableMenuItem(menu, SC_MINIMIZE, 0);
                    cmd = TrackPopupMenu(menu, 0x102, point.X, point.Y, 0, Handle, IntPtr.Zero);
                    if (cmd == 0) return;
                    if (cmd == SC_MAXIMIZE || cmd == SC_RESTORE) {
                        if (fullscreen) ToggleFullscreen(); else ToggleWindow();
                        return;
                    }
                    break;
                case "drag":
                    if (fullscreen) return;
                    if ((Control.MouseButtons & MouseButtons.Left) == 0) return;
                    if (maximized)
                    {
                        var fraction = (point.X - Left) / (double)Math.Max(1, Width);
                        int offset = point.Y - Top;
                        ToggleWindow();
                        Location = new Point(point.X - (int)(Width * fraction), point.Y - offset);
                    }
                    cmd = SC_MOVE + 2; // HTCAPTION
                    break;
                case "resize":
                    if (maximized || edge < 1 || edge > 8 || (Control.MouseButtons & MouseButtons.Left) == 0) return;
                    cmd = SC_SIZE + edge;
                    break;
                default: return;
            }
            ReleaseCapture();
            SendMessage(Handle, WM_SYSCOMMAND, (IntPtr)cmd, (IntPtr)((point.X & 65535) | (point.Y << 16)));
        }

        internal static string HideScrollbars(string page)
        {
            return page.Replace("</head>", "<style>*{scrollbar-width:none!important}" +
                "*::-webkit-scrollbar{display:none!important;width:0!important;height:0!important}</style></head>");
        }
    }
}
