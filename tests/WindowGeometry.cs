// Compile with host/WindowFinder.cs alone (/platform:x86 /codepage:65001).
// Use a message-only HWND without launching a browser or displaying a window.
using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace CompatTab
{
    internal sealed class Command { public int width, height, bar; }

    internal static class WindowGeometry
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr CreateWindowEx(int ex, string cls, string text, int style,
            int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool SetWindowText(IntPtr window, string text);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after,
            int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr window);

        const int Child = 0x40000000;
        const int X = -1100, Y = -900, Width = 1000, Height = 2400;
        const string Marker = "CompatTab · ";

        static void Check(bool ok, string name)
        {
            if (!ok) throw new Exception(name);
        }

        static void Title(IntPtr window, string text, bool expected)
        {
            Check(SetWindowText(window, text), "set test title");
            Check(WindowFinder.IsViewerTab(window) == expected, "title " + text);
        }

        static void Area(IntPtr window, int width, int offset, int bar, bool valid)
        {
            var layout = new Command { width = width, height = Height - offset, bar = bar };
            Rectangle actual;
            bool found = WindowFinder.GetContentRect(window, layout, out actual);
            int top = Math.Max(0, offset) + bar;
            var expected = valid ? new Rectangle(X, Y + top, Width, Height - top) : Rectangle.Empty;
            Check(found == valid && actual == expected, "area " + width + "/" + offset + "/" + bar);
        }

        static void Resize(IntPtr messageOnly)
        {
            const int LayoutRtl = 0x00400000, Border = 0x00800000;
            const uint NoZOrder = 4, NoActivate = 0x10;
            IntPtr window = CreateWindowEx(LayoutRtl, "STATIC", "", Child | Border, X, Y, Width, Height,
                messageOnly, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            try
            {
                Check(window != IntPtr.Zero && !Native.IsWindowVisible(window), "mirrored message-only window");
                Native.RECT client;
                Check(Native.GetClientRect(window, out client), "bordered client size");
                int left = X + (Width - client.Right) / 2, top = Y + (Height - client.Bottom) / 2;
                const int Offset = 120;
                var layout = new Command { width = client.Right, height = client.Bottom - Offset, bar = 48 };
                Rectangle area;
                var expected = new Rectangle(left, top + Offset + layout.bar, client.Right, layout.height - layout.bar);
                Check(WindowFinder.GetContentRect(window, layout, out area) && area == expected,
                    "mirrored client starts at the physical left edge inside the border");

                // Drag the top and left edges, leaving the right and bottom fixed.
                Check(SetWindowPos(window, IntPtr.Zero, X + 8, Y + 80, Width - 8, Height - 80,
                    NoZOrder | NoActivate), "resize message-only window");
                layout.width -= 8;
                layout.height -= 80;
                Check(WindowFinder.GetContentRect(window, layout, out area) &&
                    area == Rectangle.FromLTRB(left + 8, expected.Top + 80, expected.Right, expected.Bottom),
                    "resize uses the current client edges");
            }
            finally { if (window != IntPtr.Zero) DestroyWindow(window); }
        }

        // Physical pixels, with a top taskbar on the main display and a left
        // taskbar on the higher display. No screen queries or HWNDs are needed.
        static void Detached()
        {
            var main = new Rectangle(0, 40, 1920, 1000);
            var left = new Rectangle(-1552, -200, 1552, 1000);
            var both = new[] { main, left };
            var single = new[] { main };
            var original = new Rectangle(-1500, 120, 1000, 650);
            Check(WindowFinder.DetachedBounds(original, 8, 24, left, both) == original,
                "reachable negative monitor");
            var recovered = WindowFinder.DetachedBounds(original, 8, 24, main, single);
            Check(recovered == new Rectangle(0, 120, 1000, 650) &&
                WindowFinder.DetachedBounds(recovered, 8, 24, main, single) == recovered,
                "removed monitor, keep size and vertical position, recover once");

            var spanning = new Rectangle(-160, -50, 1400, 800);
            Check(WindowFinder.DetachedBounds(spanning, 8, 24, main, both) == spanning,
                "caption on the second monitor while most of the window is on the first");
            var wide = new Rectangle(-100, 60, 2400, 1200);
            Check(WindowFinder.DetachedBounds(wide, 8, 24, main, single) == wide,
                "keep oversized windows with a reachable caption");
            var above = new Rectangle(240, 4, 800, 600);
            Check(WindowFinder.DetachedBounds(above, 8, 24, main, single) == new Rectangle(240, 40, 800, 600),
                "body visible but caption behind top taskbar");
            Check(WindowFinder.DetachedBounds(above, 12, 36, main, single) == above,
                "same position with a reachable higher-DPI caption");
            var below = new Rectangle(180, 1034, 800, 600);
            Check(WindowFinder.DetachedBounds(below, 8, 24, main, single) == new Rectangle(180, 440, 800, 600),
                "only the resize border above the bottom taskbar");
            var edge = new Rectangle(1864, 200, 800, 500);
            Check(WindowFinder.DetachedBounds(edge, 8, 24, main, single) == edge,
                "keep a usable caption at the right edge");
            edge.X = 1910;
            Check(WindowFinder.DetachedBounds(edge, 8, 24, main, single) == new Rectangle(1120, 200, 800, 500),
                "a two-pixel sliver is not a usable caption");
            var outside = new Rectangle(-3000, -1500, 2200, 1300);
            Check(WindowFinder.DetachedBounds(outside, 8, 24, left, new[] { left }) == left,
                "smaller remaining monitor with negative origin and left taskbar");
            Check(WindowFinder.DetachedBounds(original, 8, 24, Rectangle.Empty, single) == original,
                "no usable work area during a display change");
            Console.WriteLine("PASS detached title reachability, monitor removal, taskbars and mixed DPI");
        }

        static int Main(string[] args)
        {
            try { Detached(); }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
            if (args.Length == 1 && args[0] == "--geometry-only") return 0;
            IntPtr messageOnly = new IntPtr(-3);
            IntPtr window = CreateWindowEx(0, "STATIC", "", Child, X, Y, Width, Height,
                messageOnly, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            try
            {
                Check(window != IntPtr.Zero, "message-only window");
                Check(!Native.IsWindowVisible(window), "hidden");
                Title(window, Marker + "example.test", true);
                Check(WindowFinder.HasClass(window, "Static"), "class after title");
                Check(!WindowFinder.HasClass(window, "STATIC") && !WindowFinder.HasClass(window, "Stati") &&
                    !WindowFinder.HasClass(window, "Static2") && !WindowFinder.HasClass(IntPtr.Zero, "Static"),
                    "class name is an exact ordinal match");
                Title(window, "다른 탭", false);
                Title(window, "日本語 - " + Marker + "中文", true);
                Title(window, "", false);
                Title(window, "compattab · example.test", false);
                Title(window, "CompatTab ·", false);
                Title(window, new string('x', 255 - Marker.Length) + Marker, true);
                Title(window, new string('x', 256 - Marker.Length) + Marker, false);

                int limit = (int)(350 * Native.Scale(window));
                Area(window, Width, 0, 48, true);
                Area(window, Width - 8, 120, 72, true);
                Area(window, Width + 8, -2, 72, true);
                Area(window, Width - 9, 120, 72, false);
                Area(window, Width + 9, 120, 72, false);
                Area(window, Width - 300, 120, 72, false);
                Area(window, Width, -3, 72, false);
                Area(window, Width, limit, 72, true);
                Area(window, Width, limit + 1, 72, false);
                Area(window, Width, 120, Height - 120 - 240, true);
                Area(window, Width, 120, Height - 120 - 239, false);
                Resize(messageOnly);
                Console.WriteLine("PASS titles, negative coordinates, side panels, DPI bounds and mirrored resize");
                return 0;
            }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
            finally { if (window != IntPtr.Zero) DestroyWindow(window); }
        }
    }
}
