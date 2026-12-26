using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CompatTab
{
    internal sealed partial class Viewer
    {
        // WebVideoActiveX creates a second, borderless window on this UI thread.
        // Never send input to a window or enumerate windows belonging to other apps.
        delegate bool WindowCallback(IntPtr window, IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread, WindowCallback visit, IntPtr data);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Native.RECT rect);

        const int ScreenInterval=350, EdgeInterval=100, ExitDelay=2000;
        readonly Timer screenWatch=new Timer { Interval=ScreenInterval };
        int requestedInterval=ScreenInterval;
        int exitActivity;
        sealed class ExitWindow : Form
        {
            [DllImport("user32.dll", CharSet=CharSet.Unicode)]
            static extern bool SystemParametersInfo(uint action,uint param,out int value,uint flags);
            readonly bool animate;
            bool showing;
            double startOpacity;
            int started;
            internal ExitWindow()
            {
                const uint GetClientAreaAnimation=0x1042;
                int enabled;
                animate=SystemParametersInfo(GetClientAreaAnimation,0,out enabled,0) && enabled!=0 &&
                    !SystemInformation.HighContrast && !SystemInformation.TerminalServerSession;
            }
            protected override bool ShowWithoutActivation { get { return true; } }

            // Only this small tool window is layered, never the WebOC or video.
            // A reversal starts at the current opacity, including during a fade.
            internal bool Transition(IntPtr owner,bool show,int now)
            {
                if (show!=showing) {
                    showing=show;
                    started=now;
                    startOpacity=Visible ? Opacity : 0;
                }
                double t=animate ? Math.Min(1,unchecked((uint)(now-started))/(show ? 150.0 : 180.0)) : 1;
                if (!show && (t>=1 || startOpacity==0)) {
                    if (Visible) Hide();
                    return false;
                }
                double eased=t*t*(3-2*t);
                double alpha=startOpacity+((show ? 1 : 0)-startOpacity)*eased;
                if (Opacity!=alpha) Opacity=alpha;
                if (!Visible) Show(new HwndOwner(owner));
                return t<1;
            }
        }
        ExitWindow exitBar;
        IntPtr videoWindow;
        Rectangle savedBounds;
        FormWindowState savedState;
        bool viewerFull, changingScreen, watching;
        internal bool Fullscreen { get { return viewerFull || videoWindow!=IntPtr.Zero; } }
        internal bool ScreenWatchEnabled { get { return screenWatch.Enabled; } }

        // Hidden viewers only wait for an outstanding plug-in window to close.
        // Keep the requested fade pace so showing the viewer restores it immediately.
        internal static int ScreenWatchInterval(bool visible,bool hasVideo,int requested)
        {
            if (visible) return requested;
            return hasVideo ? Math.Max(EdgeInterval,requested) : 0;
        }

        void UpdateScreenWatch()
        {
            if (!watching) return;
            int interval=ScreenWatchInterval(Visible,videoWindow!=IntPtr.Zero,requestedInterval);
            if (interval>0 && screenWatch.Interval!=interval) screenWatch.Interval=interval;
            screenWatch.Enabled=interval>0;
        }

        void SetScreenInterval(int interval)
        {
            if (requestedInterval==interval) return;
            requestedInterval=interval;
            UpdateScreenWatch();
        }

        void SetVideoWindow(IntPtr window)
        {
            videoWindow=window;
            UpdateScreenWatch();
        }

        void StartFullscreenSupport()
        {
            watching=true;
            Application.AddMessageFilter(this);
            screenWatch.Tick+=(s,e)=>CheckScreen();
            VisibleChanged+=(s,e)=>UpdateScreenWatch();
            UpdateScreenWatch();
        }

        void StopFullscreen()
        {
            if (!watching) return;
            watching=false;
            Application.RemoveMessageFilter(this);
            screenWatch.Dispose();
            CloseExitBar();
        }

        // Same-thread filter, before WebOC or a windowed control consumes the key.
        // Dialogs, pop-ups, other windows and modified key combinations are excluded.
        public bool PreFilterMessage(ref Message message)
        {
            const int KeyDown=0x100, Repeat=1<<30;
            if (message.Msg!=KeyDown || closing || prompting || !Visible || !Enabled) return false;
            Keys key=(Keys)message.WParam.ToInt32();
            if ((key!=Keys.F11 && key!=Keys.Escape) || ModifierKeys!=Keys.None) return false;
            IntPtr root=Native.GetAncestor(message.HWnd,Native.GA_ROOT);
            if (root==IntPtr.Zero) return false;
            if (root!=Handle && root!=videoWindow && !IsExitWindow(root)) {
                if (!WindowFinder.HasClass(root,"npPluginWindow")) return false;
                CheckScreen();
                if (root!=videoWindow) return false;
            }
            if (key==Keys.Escape && !Fullscreen) return false;
            if (!changingScreen && (message.LParam.ToInt64() & Repeat)==0) {
                if (Fullscreen) return LeaveFullscreen();
                ToggleFullscreen();
            }
            return true;
        }

        bool IsExitWindow(IntPtr root)
        {
            return exitBar!=null && exitBar.IsHandleCreated && exitBar.Handle==root;
        }

        void ToggleFullscreen()
        {
            if (closing || changingScreen || prompting) return;
            if (Fullscreen) { LeaveFullscreen(); return; }
            if (!VisibleForConsent(browser) || !Enabled || ended) return;
            changingScreen=true;
            try
            {
                Rectangle screen=Screen.FromHandle(Handle).Bounds;
                savedState=WindowState;
                savedBounds=savedState==FormWindowState.Normal ? Bounds : RestoreBounds;
                viewerFull=true;
                if (savedState!=FormWindowState.Normal) WindowState=FormWindowState.Normal;
                strip.Visible=false;
                FormBorderStyle=FormBorderStyle.None;
                Bounds=screen;
                Activate();
                browser.Focus();
                ShowExitBar(Handle);
            }
            finally { changingScreen=false; }
            Report(page);
        }

        bool LeaveFullscreen()
        {
            if (changingScreen) return false;
            if (!Fullscreen) return true;
            changingScreen=true;
            try
            {
                CloseExitBar();
                if (videoWindow!=IntPtr.Zero && IsVideoWindow(videoWindow)) {
                    // Let the plug-in reparent its video panes and keep its stream.
                    // Closing or hiding its HWND directly leaves an empty playback area.
                    ControlVideo(true);
                }
                // Restore the viewer even if a control finishes asynchronously.
                // Keep an exit action available until its own window disappears.
                if (videoWindow!=IntPtr.Zero && !IsVideoWindow(videoWindow)) SetVideoWindow(IntPtr.Zero);
                if (viewerFull) {
                    viewerFull=false;
                    if (detached) FormBorderStyle=FormBorderStyle.Sizable;
                    strip.Visible=detached;
                    Bounds=detached && !closing ? WindowFinder.DetachedBounds(this,savedBounds) : savedBounds;
                    if (savedState!=FormWindowState.Normal) WindowState=savedState;
                }
                if (!closing && videoWindow!=IntPtr.Zero) ShowExitBar(videoWindow);
            }
            finally { changingScreen=false; }
            Report(page);
            return videoWindow==IntPtr.Zero;
        }

        void CheckScreen()
        {
            if (!watching || changingScreen || closing) return;
            // Reuse only this tick's validation of an already tracked window.
            IntPtr tracked=videoWindow;
            Rectangle? screen=tracked==IntPtr.Zero ? null : VideoScreen(tracked);
            if (tracked!=IntPtr.Zero && !screen.HasValue) {
                SetVideoWindow(IntPtr.Zero);
                CloseExitBar();
                Report(page);
            }
            if (prompting || !Visible || !Enabled || browser.Covered || WindowState==FormWindowState.Minimized) return;
            if (videoWindow==IntPtr.Zero && mode>0) {
                IntPtr found=IntPtr.Zero;
                EnumThreadWindows(GetCurrentThreadId(),(w,data)=>{
                    if (!IsVideoWindow(w)) return true;
                    found=w;
                    return false;
                },IntPtr.Zero);
                if (found!=IntPtr.Zero && ControlVideo(false) && IsVideoWindow(found)) {
                    SetVideoWindow(found);
                    CloseExitBar();
                    Report(page);
                }
            }
            if (!Fullscreen) return;
            IntPtr target=videoWindow!=IntPtr.Zero ? videoWindow : Handle;
            ShowExitBar(target,target==tracked ? screen : null);
        }

        static bool IsVideoWindow(IntPtr window)
        {
            return VideoScreen(window).HasValue;
        }

        static Rectangle? VideoScreen(IntPtr window)
        {
            Native.RECT rect;
            if (!Native.IsWindowVisible(window) || !WindowFinder.HasClass(window,"npPluginWindow") ||
                !GetWindowRect(window,out rect)) return null;
            Rectangle screen=Screen.FromHandle(window).Bounds;
            if (Rectangle.FromLTRB(rect.Left,rect.Top,rect.Right,rect.Bottom)!=screen) return null;
            return screen;
        }

        // Verify both the document's object and the control's COM interface. No
        // script injection, site-specific URLs, global key hooks or vendor DLLs.
        bool ControlVideo(bool exit)
        {
            try
            {
                if (browser.Document==null || !Target.SameOrigin(browser.Url,browser.CurrentSite)) return false;
                HtmlElement el=browser.Document.GetElementById("PreviewActiveX");
                if (el==null || el.TagName!="OBJECT" || !String.Equals(el.GetAttribute("classid"),
                    "clsid:E7EF736D-B4E6-4A5A-BA94-732D71107808",StringComparison.OrdinalIgnoreCase)) return false;
                object dom=el.DomElement;
                object control=dom.GetType().InvokeMember("object",BindingFlags.GetProperty,null,dom,null);
                if (control==null || !Marshal.IsComObject(control)) return false;
                Guid iid=new Guid("7F79CD87-2D7A-4086-807E-D5E1A3E37BE5");
                IntPtr instance=Marshal.GetIUnknownForObject(control), result=IntPtr.Zero;
                try { if (Marshal.QueryInterface(instance,ref iid,out result)!=0) return false; }
                finally {
                    if (result!=IntPtr.Zero) Marshal.Release(result);
                    Marshal.Release(instance);
                }
                if (exit) el.InvokeMember("HWP_FullScreenDisplay",new object[]{false});
                return true;
            }
            catch (Exception) { return false; } // Document or OCX has already unloaded.
        }

        void CloseExitBar()
        {
            Form old=exitBar;
            exitBar=null;
            SetScreenInterval(ScreenInterval);
            if (old!=null && !old.IsDisposed) old.Dispose();
        }

        // All coordinates are physical pixels on the viewer's own monitor.
        // Keep the route from the top edge to the button open, but never
        // leave an invisible window covering the page when the button hides.
        internal static bool RevealExit(Rectangle bounds,int top,Point pointer,bool shown)
        {
            if (pointer.X<bounds.Left || pointer.X>=bounds.Right || pointer.Y<top) return false;
            return pointer.Y<(shown ? bounds.Bottom : bounds.Top);
        }

        internal bool ExitVisible { get { return exitBar!=null && exitBar.Visible; } }

        internal void UpdateExitBar(IntPtr target,int top,Point pointer,int now)
        {
            ExitWindow bar=exitBar;
            if (bar==null || bar.IsDisposed) return;
            if (RevealExit(bar.Bounds,top,pointer,bar.Visible)) exitActivity=now;
            // Only the full-screen window owns the button. It is never global
            // topmost and never counts against the website's pop-up limit.
            bool show=unchecked((uint)(now-exitActivity))<ExitDelay;
            bool fading=bar.Transition(target,show,now);
            if (exitBar==bar) SetScreenInterval(fading ? 16 : EdgeInterval);
        }

        void ShowExitBar(IntPtr target,Rectangle? verifiedScreen=null)
        {
            if (!Native.IsWindowVisible(target)) return;
            Rectangle screen=verifiedScreen ?? Screen.FromHandle(target).Bounds;
            if (viewerFull) {
                // An ActiveX video may cover a full-screen viewer on another monitor.
                Rectangle viewerScreen=target==Handle ? screen : Screen.FromHandle(Handle).Bounds;
                if (Bounds!=viewerScreen) Bounds=viewerScreen;
                if (closing || !Fullscreen) return;
            }
            int gap=(int)(12*Native.Scale(target));
            if (exitBar==null || exitBar.IsDisposed) {
                var button=new Button { Text=Strings.ExitFullscreen, Dock=DockStyle.Fill,
                    UseCompatibleTextRendering=true, TextAlign=ContentAlignment.MiddleCenter,
                    Padding=new Padding(0,2,0,0),
                    BackColor=Color.FromArgb(28,44,60),ForeColor=Color.White,FlatStyle=FlatStyle.Flat,
                    UseVisualStyleBackColor=false, Cursor=Cursors.Hand };
                button.FlatAppearance.BorderSize=0;
                var bar=new ExitWindow {Text="CompatTab · "+Strings.ExitFullscreen,ShowInTaskbar=false,
                    Icon=AppIcon.Shared,
                    FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,
                    AutoScaleMode=AutoScaleMode.None,Font=SystemFonts.MessageBoxFont};
                bar.Controls.Add(button);
                button.Click+=(s,e)=>BeginInvoke(new Action(()=>{
                    if (!closing && exitBar==bar) LeaveFullscreen();
                }));
                Size label=TextRenderer.MeasureText(button.Text,bar.Font);
                // Center the visible glyphs, including the shortcut's parentheses.
                bar.Size=new Size(label.Width+2*gap,(label.Height+gap+2)|1);
                bar.FormClosing+=(s,e)=>{
                    if (e.CloseReason==CloseReason.UserClosing && !closing && !changingScreen) {
                        e.Cancel=true;
                        BeginInvoke(new Action(()=>LeaveFullscreen()));
                    }
                };
                exitBar=bar;
                exitActivity=Environment.TickCount;
                SetScreenInterval(EdgeInterval);
            }
            Point position=new Point(screen.Left+(screen.Width-exitBar.Width)/2,screen.Top+gap);
            if (exitBar.Location!=position) exitBar.Location=position;
            UpdateExitBar(target,screen.Top,MousePosition,Environment.TickCount);
        }
    }
}
