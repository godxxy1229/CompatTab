// Window geometry and interop adapted from XXXOneChen/ie-helper (MIT, see LICENSE).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CompatTab
{
    internal static class Native
    {
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr hWnd, uint gaFlags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hWnd, [Out] char[] buf, int maxCount);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, [Out] char[] buf, int maxCount);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int command);
        [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] static extern bool GetWindowInfo(IntPtr hWnd, ref WINDOWINFO info);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, uint command);
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetWindowLong(IntPtr window,int index);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);

        // Show(owner) can leave a newly recreated HWND behind its owner even
        // with WS_VISIBLE set. Insert just above Chrome, below any other app
        // already in front. Never activate the viewer or promote it to topmost.
        internal static bool PlaceAboveOwner(IntPtr window,IntPtr owner)
        {
            const uint Previous=3, Owner=4;
            const int ExtendedStyle=-20, Topmost=0x0008;
            const uint NoSize=1, NoMove=2, NoActivate=0x10, NoOwnerZOrder=0x200;
            if (owner==IntPtr.Zero || GetWindow(window,Owner)!=owner) return false;
            // The adjacent window may disappear between GetWindow and SetWindowPos.
            for (int attempt=0;attempt<2;attempt++) {
                IntPtr above=GetWindow(owner,Previous);
                if (above==window) return true;
                // HWND_TOP inserts at the top of the non-topmost group. Using a
                // topmost window as an insertion point can change the group.
                if (above!=IntPtr.Zero && (GetWindowLong(above,ExtendedStyle)&Topmost)!=0)
                    above=IntPtr.Zero;
                if (SetWindowPos(window,above,0,0,0,0,NoSize|NoMove|NoActivate|NoOwnerZOrder)) return true;
            }
            return false;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        struct WINDOWINFO
        {
            public int cbSize;
            public RECT rcWindow, rcClient;
            public uint dwStyle, dwExStyle, dwWindowStatus, cxWindowBorders, cyWindowBorders;
            public ushort atomWindowType, wCreatorVersion;
        }
        static readonly int WindowInfoSize = Marshal.SizeOf(typeof(WINDOWINFO));

        // A top/left resize can move the origin between GetClientRect and
        // ClientToScreen. rcClient also uses screen-left for mirrored windows.
        internal static bool GetClientScreenRect(IntPtr hWnd, out RECT rect)
        {
            var info = new WINDOWINFO { cbSize = WindowInfoSize };
            bool ok = GetWindowInfo(hWnd, ref info);
            rect = info.rcClient;
            return ok;
        }

        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hWnd);
        public const uint GA_ROOT = 2;
        static bool missingDpiForWindow;

        public static float Scale(IntPtr hWnd)
        {
            if (missingDpiForWindow) return 1f;
            try
            {
                uint dpi = GetDpiForWindow(hWnd);
                return dpi == 0 ? 1f : dpi / 96f;
            }
            catch (EntryPointNotFoundException)
            {
                // Before Windows 10 1607 the API is absent for the life of the process.
                // Never cache a window's DPI, which can change between polls.
                missingDpiForWindow = true;
                return 1f;
            }
        }
    }

    internal class HwndOwner : IWin32Window
    {
        private IntPtr handle;
        public HwndOwner(IntPtr h) { handle = h; }
        public void Release() { handle = IntPtr.Zero; }
        public IntPtr Handle { get { return handle; } }
    }

    internal static class WindowFinder
    {
        const string ViewerMarker = "CompatTab · ";
        [ThreadStatic] static char[] textBuffer;

        // GetWindowText can dispatch WM_GETTEXT in-process. A nested call needs its own buffer.
        static char[] TakeBuffer()
        {
            char[] buffer = textBuffer ?? new char[256];
            textBuffer = null;
            return buffer;
        }

        static void ReturnBuffer(char[] buffer, int length)
        {
            // Clear the characters written, or the entire buffer if the read failed.
            Array.Clear(buffer, 0, length > 0 && length < buffer.Length ? length : buffer.Length);
            textBuffer = buffer;
        }

        public static bool HasClass(IntPtr hWnd, string expected)
        {
            if (hWnd == IntPtr.Zero) return false;
            char[] name = TakeBuffer();
            int length = 0;
            try
            {
                length = Native.GetClassName(hWnd, name, name.Length);
                if (length == 0 || length != expected.Length) return false;
                for (int i = 0; i < length; i++) if (name[i] != expected[i]) return false;
                return true;
            }
            finally { ReturnBuffer(name, length); }
        }

        // Only use the HWND Chrome supplied to this extension page. Never enumerate unrelated windows.
        public static IntPtr Parent(string[] args)
        {
            const string prefix = "--parent-window=";
            foreach (string arg in args)
            {
                long value;
                if (arg.StartsWith(prefix, StringComparison.Ordinal) &&
                    long.TryParse(arg.Substring(prefix.Length), out value) && value > 0 && value <= uint.MaxValue)
                {
                    IntPtr root = Native.GetAncestor(new IntPtr(unchecked((int)value)), Native.GA_ROOT);
                    if (HasClass(root, "Chrome_WidgetWin_1")) return root;
                }
            }
            return IntPtr.Zero;
        }

        public static bool IsViewerTab(IntPtr parent)
        {
            char[] title = TakeBuffer();
            int length = 0;
            try
            {
                length = Native.GetWindowText(parent, title, title.Length);
                if (length < ViewerMarker.Length || length >= title.Length) return false;
                // Same ordinal substring check even when Chrome prefixes the tab title.
                for (int i = 0; i <= length - ViewerMarker.Length; i++)
                {
                    int j = 0;
                    while (j < ViewerMarker.Length && title[i + j] == ViewerMarker[j]) j++;
                    if (j == ViewerMarker.Length) return true;
                }
                return false;
            }
            finally { ReturnBuffer(title, length); }
        }

        static IEnumerable<Rectangle> WorkAreas()
        {
            foreach (Screen screen in Screen.AllScreens) yield return screen.WorkingArea;
        }

        // Called only with the normal, sizable frame in place. Measure its actual
        // non-client area so the resize border alone never counts as a caption.
        internal static Rectangle DetachedBounds(Form viewer, Rectangle bounds)
        {
            Rectangle nearest = Screen.FromRectangle(bounds).WorkingArea;
            if (nearest.Contains(bounds)) return bounds;
            Point client = viewer.PointToScreen(Point.Empty);
            int frame = Math.Max(0, client.X - viewer.Left);
            int caption = client.Y - viewer.Top - frame;
            return DetachedBounds(bounds, frame, caption, nearest, WorkAreas());
        }

        internal static Rectangle DetachedBounds(Rectangle bounds, int frame, int caption,
            Rectangle nearest, IEnumerable<Rectangle> workAreas)
        {
            if (bounds.Width <= 2 * frame || bounds.Height <= 0 || caption <= 0 ||
                nearest.Width <= 0 || nearest.Height <= 0)
                return bounds;
            var title = new Rectangle(bounds.Left + frame, bounds.Top + frame, bounds.Width - 2 * frame, caption);
            // Keep deliberate overhangs, including windows spanning different work
            // areas. A thin sliver of the caption is hard to grab with the mouse.
            int gripWidth = Math.Min(title.Width, 2 * caption);
            int gripHeight = Math.Max(1, caption / 3);
            foreach (Rectangle area in workAreas)
            {
                Rectangle visible = Rectangle.Intersect(title, area);
                if (visible.Width >= gripWidth && visible.Height >= gripHeight) return bounds;
            }

            // Only an unreachable window is fitted to one remaining work area.
            int width = Math.Min(bounds.Width, nearest.Width), height = Math.Min(bounds.Height, nearest.Height);
            return new Rectangle(Math.Max(nearest.Left, Math.Min(bounds.Left, nearest.Right - width)),
                Math.Max(nearest.Top, Math.Min(bounds.Top, nearest.Bottom - height)), width, height);
        }

        // Renderer HWNDs can be hidden or stale. Use the extension's measured viewport
        // in physical pixels, exclude its controls and reject ambiguous side panels.
        public static bool GetContentRect(IntPtr browser, Command layout, out Rectangle result)
        {
            result = Rectangle.Empty;
            if (layout.width < 480 || layout.height - layout.bar < 240) return false;
            Native.RECT client;
            if (!Native.GetClientScreenRect(browser, out client)) return false;
            int cw = client.Right - client.Left;
            int ch = client.Bottom - client.Top;
            int topOffset = ch - layout.height;
            // Chrome's tab and bookmarks bars grow in physical pixels with Windows scaling.
            if (Math.Abs(cw - layout.width) > 8 || topOffset < -2 ||
                (topOffset > 0 && topOffset > 350 * Native.Scale(browser))) return false;

            int top = Math.Max(0, topOffset) + layout.bar;
            result = new Rectangle(client.Left, client.Top + top, cw, ch - top);
            return true;
        }
    }
}
