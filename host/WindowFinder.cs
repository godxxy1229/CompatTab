// Window geometry and interop adapted from XXXOneChen/ie-helper (MIT, see LICENSE).
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace CompatTab
{
    internal static class Native
    {
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr hWnd, uint gaFlags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hWnd, StringBuilder buf, int maxCount);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder buf, int maxCount);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int command);
        [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hWnd, ref POINT pt);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X, Y; }

        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hWnd);
        public const uint GA_ROOT = 2;

        public static float Scale(IntPtr hWnd)
        {
            try
            {
                uint dpi = GetDpiForWindow(hWnd);
                return dpi == 0 ? 1f : dpi / 96f;
            }
            catch (EntryPointNotFoundException) { return 1f; } // Before Windows 10 1607.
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
        public static string ClassOf(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return "";
            StringBuilder sb = new StringBuilder(256);
            Native.GetClassName(hWnd, sb, sb.Capacity);
            return sb.ToString();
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
                    if (ClassOf(root) == "Chrome_WidgetWin_1") return root;
                }
            }
            return IntPtr.Zero;
        }

        public static bool IsViewerTab(IntPtr parent)
        {
            var title = new StringBuilder(256);
            Native.GetWindowText(parent, title, title.Capacity);
            return title.ToString().Contains("CompatTab · ");
        }

        // Renderer HWNDs can be hidden or stale. Use the extension's measured viewport
        // in physical pixels, exclude its controls and reject ambiguous side panels.
        public static bool GetContentRect(IntPtr browser, Command layout, out Rectangle result)
        {
            result = Rectangle.Empty;
            Native.RECT client;
            if (!Native.GetClientRect(browser, out client)) return false;
            int cw = client.Right - client.Left;
            int ch = client.Bottom - client.Top;
            int topOffset = ch - layout.height;
            // Chrome's tab and bookmarks bars grow in physical pixels with Windows scaling.
            if (Math.Abs(cw - layout.width) > 8 || topOffset < -2 || topOffset > 350 * Native.Scale(browser) ||
                layout.width < 480 || layout.height - layout.bar < 240) return false;

            Native.POINT origin;
            origin.X = 0;
            origin.Y = 0;
            if (!Native.ClientToScreen(browser, ref origin)) return false;
            int top = Math.Max(0, topOffset) + layout.bar;
            result = new Rectangle(origin.X, origin.Y + top, cw, ch - top);
            return true;
        }
    }
}
