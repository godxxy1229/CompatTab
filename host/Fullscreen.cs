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

        readonly Timer screenWatch=new Timer { Interval=350 };
        sealed class ExitWindow : Form
        {
            protected override bool ShowWithoutActivation { get { return true; } }
        }
        Form exitBar;
        IntPtr videoWindow;
        Rectangle savedBounds;
        FormWindowState savedState;
        bool viewerFull, changingScreen, watching;
        internal bool Fullscreen { get { return viewerFull || videoWindow!=IntPtr.Zero; } }

        void StartFullscreenSupport()
        {
            watching=true;
            Application.AddMessageFilter(this);
            screenWatch.Tick+=(s,e)=>CheckScreen();
            screenWatch.Start();
        }

        void StopFullscreen()
        {
            if (!watching) return;
            watching=false;
            Application.RemoveMessageFilter(this);
            screenWatch.Dispose();
            CloseExitBar();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) StopFullscreen();
            base.Dispose(disposing);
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
                if (WindowFinder.ClassOf(root)!="npPluginWindow") return false;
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
                if (videoWindow!=IntPtr.Zero && !IsVideoWindow(videoWindow)) videoWindow=IntPtr.Zero;
                if (viewerFull) {
                    viewerFull=false;
                    if (detached) FormBorderStyle=FormBorderStyle.Sizable;
                    strip.Visible=detached;
                    Bounds=savedBounds;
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
            if (videoWindow!=IntPtr.Zero && !IsVideoWindow(videoWindow)) {
                videoWindow=IntPtr.Zero;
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
                    videoWindow=found;
                    CloseExitBar();
                    Report(page);
                }
            }
            if (!Fullscreen) return;
            if (viewerFull && Bounds!=Screen.FromHandle(Handle).Bounds) Bounds=Screen.FromHandle(Handle).Bounds;
            ShowExitBar(videoWindow!=IntPtr.Zero ? videoWindow : Handle);
        }

        static bool IsVideoWindow(IntPtr window)
        {
            Native.RECT rect;
            if (!Native.IsWindowVisible(window) || WindowFinder.ClassOf(window)!="npPluginWindow" ||
                !GetWindowRect(window,out rect)) return false;
            return Rectangle.FromLTRB(rect.Left,rect.Top,rect.Right,rect.Bottom)==Screen.FromHandle(window).Bounds;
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
            if (old!=null && !old.IsDisposed) old.Dispose();
        }

        void ShowExitBar(IntPtr target)
        {
            if (!Native.IsWindowVisible(target)) return;
            Rectangle screen=Screen.FromHandle(target).Bounds;
            int gap=(int)(12*Native.Scale(target));
            if (exitBar==null || exitBar.IsDisposed) {
                var button=new Button { Text=Strings.ExitFullscreen, Dock=DockStyle.Fill,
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
                bar.Size=new Size(label.Width+2*gap,label.Height+gap);
                bar.FormClosing+=(s,e)=>{
                    if (e.CloseReason==CloseReason.UserClosing && !closing && !changingScreen) {
                        e.Cancel=true;
                        BeginInvoke(new Action(()=>LeaveFullscreen()));
                    }
                };
                exitBar=bar;
            }
            Point position=new Point(screen.Right-gap-exitBar.Width,screen.Top+gap);
            if (exitBar.Location!=position) exitBar.Location=position;
            // HWND owner keeps the button above this viewer only. It doesn't
            // count towards the session's limit of four website pop-ups.
            if (!exitBar.Visible) exitBar.Show(new HwndOwner(target));
        }
    }
}
