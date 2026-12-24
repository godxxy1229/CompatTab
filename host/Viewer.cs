using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CompatTab
{
    [ComVisible(true),Guid("B722BCCB-4E68-101B-A2BC-00AA00404770"),
        InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IOleCommandTarget
    {
        [PreserveSig] int QueryStatus(IntPtr group,uint count,IntPtr commands,IntPtr text);
        [PreserveSig] int Exec(IntPtr group,uint id,uint options,IntPtr input,IntPtr output);
    }

    internal sealed class LegacyBrowser : WebBrowser
    {
        // WebOC can raise a parser error before HtmlWindow.Error is attached,
        // especially when NewWindow3 supplies a fresh browser. Handle only that
        // dialog. Leave certificate, security, login and page dialogs to Windows.
        [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
        sealed class ScriptSite : WebBrowserSite, IOleCommandTarget
        {
            static readonly Guid DocHost=new Guid("F38BC242-B950-11D1-8918-00C04FC2C836");
            const int Unsupported=unchecked((int)0x80040100);
            const uint ShowScriptError=40;
            readonly LegacyBrowser browser;
            internal ScriptSite(LegacyBrowser browser) : base(browser) { this.browser=browser; }
            public int QueryStatus(IntPtr group,uint count,IntPtr commands,IntPtr text) { return Unsupported; }
            public int Exec(IntPtr group,uint id,uint options,IntPtr input,IntPtr output)
            {
                if (id!=ShowScriptError || group==IntPtr.Zero || output==IntPtr.Zero ||
                    (Guid)Marshal.PtrToStructure(group,typeof(Guid))!=DocHost) return Unsupported;
                Marshal.GetNativeVariantForObject(true,output);
                browser.NoteScriptError();
                return 0;
            }
        }

        protected override WebBrowserSiteBase CreateWebBrowserSiteBase()
        {
            return new ScriptSite(this);
        }
        internal bool ScriptError;
        internal void NoteScriptError()
        {
            if (ScriptError || IsDisposed || Disposing) return;
            ScriptError=true;
            Form window=FindForm();
            if (window!=null && window.Visible && !Covered)
                window.Text+=" · "+Strings.ScriptWarning;
        }
        public Action PageClosed;
        internal Func<string,bool,bool> Before;
        internal Action<string,bool> Completed;
        internal Func<string,string,object> OpenPopup;
        internal Uri CurrentSite;
        internal bool Covered, Recovering;
        PopupHandler events;
        internal bool Hooked { get { return events!=null; } }

        // Reattach after a window handle is recreated (e.g. when detaching).
        protected override void CreateSink()
        {
            base.CreateSink();
            try { events=new PopupHandler(this); }
            catch (COMException) { }
            catch (InvalidCastException) { }
        }

        protected override void DetachSink()
        {
            if (events!=null) { events.Dispose(); events=null; }
            base.DetachSink();
        }

        protected override void WndProc(ref Message message)
        {
            // In some versions the WebOC tears down its child HWND directly
            // on window.close(), without first sending WindowClosing.
            const int WM_PARENTNOTIFY=0x0210, WM_DESTROY=0x0002;
            bool closed = message.Msg==WM_PARENTNOTIFY &&
                (message.WParam.ToInt64() & 0xffff)==WM_DESTROY &&
                PageClosed!=null && !Disposing && !IsDisposed && !RecreatingHandle &&
                WindowFinder.ClassOf(message.LParam)=="Shell Embedding";
            base.WndProc(ref message);
            if (closed && PageClosed!=null) PageClosed();
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keys)
        {
            // Preserve normal editing (Ctrl+C/V/A/X/Z, Delete) in legacy forms.
            var key=keys & Keys.KeyCode;
            if ((keys & Keys.Control)!=0 && (key==Keys.N || key==Keys.O || key==Keys.L)) return true;
            if (keys==(Keys.Control|Keys.W)) {
                Form owner=FindForm();
                if (owner!=null) owner.BeginInvoke(new Action(owner.Close));
                return true;
            }
            return base.ProcessCmdKey(ref message,keys);
        }
    }

    internal sealed partial class Viewer : Form, IMessageFilter
    {
        // Follow a moving Chrome window closely, then return to an inexpensive poll.
        const int IdleInterval=120, MovingInterval=15, SettleTicks=30, ParentGraceMs=1000;
        readonly LegacyBrowser browser = new LegacyBrowser();
        readonly Label stopped = new Label { Dock=DockStyle.Fill, Visible=false, TextAlign=ContentAlignment.MiddleCenter,
            Padding=new Padding(24), BackColor=SystemColors.Window, ForeColor=SystemColors.WindowText };
        readonly Timer follow = new Timer { Interval = IdleInterval };
        readonly Timer timeout = new Timer { Interval = 20000 };
        readonly IntPtr parent;
        readonly HwndOwner owner;
        readonly bool standalone;
        readonly Uri start;
        readonly ToolStrip strip = new ToolStrip { Visible=false, GripStyle=ToolStripGripStyle.Hidden };
        readonly ToolStripLabel status = new ToolStripLabel();
        readonly ToolStripLabel javaNotice = new ToolStripLabel { Visible=false, ToolTipText=Strings.JavaHint };
        string java;
        readonly ToolStripButton back = new ToolStripButton("←"), forward = new ToolStripButton("→");
        readonly ToolStripButton popupButton = new ToolStripButton(Strings.PopupsOff);
        SiteSession sites;
        bool prompting, navigation;
        int epoch;
        Command layout;
        bool detached, allowPopups, closing, ended;
        int mode, settle;
        int? parentGone;
        string lastState;
        string page = "loading";
        protected override bool ShowWithoutActivation { get { return !detached; } }

        public Viewer(IntPtr chrome, bool standalone, Uri address)
        {
            this.standalone = standalone;
            parent = chrome;
            owner = new HwndOwner(chrome);
            start = address;
            Text = "CompatTab · " + start.GetLeftPart(UriPartial.Authority);
            Icon = AppIcon.Shared;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            strip.Padding = new Padding(8,4,8,4);
            back.AccessibleName = back.ToolTipText = Strings.Back;
            forward.AccessibleName = forward.ToolTipText = Strings.Forward;
            back.Click += (s,e) => { if (!browser.Covered) browser.GoBack(); };
            forward.Click += (s,e) => { if (!browser.Covered) browser.GoForward(); };
            var reload = new ToolStripButton(Strings.Reload);
            reload.Click += (s,e) => Navigate();
            popupButton.Click += (s,e) => SetPopups(!allowPopups);
            var fullscreenButton=new ToolStripButton(Strings.Fullscreen);
            fullscreenButton.Click += (s,e)=>ToggleFullscreen();
            strip.Items.AddRange(new ToolStripItem[]{back,forward,reload,popupButton,fullscreenButton,new ToolStripSeparator(),status,javaNotice});
            timeout.Tick += (s,e) => { timeout.Stop(); if (page=="loading") Report("timeout"); };
            Configure(browser);
            // A page that closes itself destroys the engine, so even Reload cannot bring it back.
            browser.PageClosed = () =>
            {
                if (closing || Disposing || !IsHandleCreated) return;
                ended=true;
                BeginInvoke(new Action(EndSession));
            };
            browser.DocumentCompleted += (s,e) =>
            {
                if (browser.Covered || !Target.SameOrigin(browser.CurrentSite,e.Url) || e.Url!=browser.Url) return;
                timeout.Stop();
                try
                {
                    // Plain late binding avoids loading the C# runtime binder for one property.
                    object doc = browser.Document.DomDocument;
                    mode = Convert.ToInt32(doc.GetType().InvokeMember("documentMode",
                        BindingFlags.GetProperty,null,doc,null),CultureInfo.InvariantCulture);
                }
                catch { mode = 0; }
                java = null;
                try { java = JavaSupport.Detect(browser.Document); }
                catch (COMException) { }
                catch (InvalidCastException) { }
                catch (UnauthorizedAccessException) { }
                Report("ready");
            };
            browser.CanGoBackChanged += (s,e) => Report(page);
            browser.CanGoForwardChanged += (s,e) => Report(page);
            Controls.Add(browser);
            Controls.Add(stopped);
            Controls.Add(strip);
            follow.Tick += (s,e) => Sync();
            FormClosing += (s,e) => { closing=true; LeaveFullscreen(); StopFullscreen(); };
            FormClosed += (s,e) =>
            {
                follow.Dispose();
                timeout.Dispose();
                Send(new { type="close" });
            };
        }

        // Chrome closes both pipes when its tab closes. The command reader handles that by ending
        // the session. Throwing here would skip cleanup, or skip the cancellation of a navigation.
        void Send(object message)
        {
            if (standalone) return;
            try { Protocol.Send(message); } catch (IOException) { }
        }

        // Login pages often open the real application in a pop-up and close themselves.
        // Keep the session until the last pop-up is closed.
        void EndSession()
        {
            if (ended && !closing && OwnedForms.Length==0) Close();
        }

        protected override void WndProc(ref Message message)
        {
            // Windows hides this window with a minimized Chrome and would show it again on restore,
            // even if another tab is in front by then. Sync checks the tab before showing it.
            const int WM_SHOWWINDOW=0x0018, SW_PARENTOPENING=3;
            if (message.Msg==WM_SHOWWINDOW && message.WParam!=IntPtr.Zero &&
                message.LParam.ToInt64()==SW_PARENTOPENING && !detached) return;
            base.WndProc(ref message);
        }

        bool VisibleForConsent(LegacyBrowser source)
        {
            return !closing && !source.Covered && !source.IsDisposed && source.Visible &&
                Visible && !IsDisposed && IsHandleCreated && Native.IsWindowVisible(Handle) &&
                !Native.IsIconic(Handle) && (detached || (layout!=null && layout.visible &&
                    Native.IsWindow(parent) && !Native.IsIconic(parent) && WindowFinder.IsViewerTab(parent)));
        }

        bool Ask(LegacyBrowser source, string from, string destination, bool popup)
        {
            if (prompting || !VisibleForConsent(source)) return false;
            if (!LeaveFullscreen()) return false;
            Form window=source.FindForm();
            if (window==null || !window.Visible || window.WindowState==FormWindowState.Minimized) return false;
            int saved=epoch;
            prompting=true;
            bool accepted;
            try { accepted=SitePrompt.Confirm(window,from,destination,popup,SiteSession.Origin(start)); }
            finally { prompting=false; }
            // A modal dialog runs a nested event loop. The tab can close, switch
            // windows or navigate while it is open. Never accept a stale answer.
            return accepted && saved==epoch && VisibleForConsent(source) && !window.IsDisposed &&
                window.Visible && (!popup || allowPopups) && SiteSession.Origin(source.CurrentSite)==from;
        }

        void Block(LegacyBrowser wb, string reason)
        {
            if (wb==browser) timeout.Stop();
            if (reason!="blocked" && !standalone && !navigation) reason="blocked";
            Report(reason);
        }

        bool Before(LegacyBrowser wb,string raw,bool top)
        {
            if (closing || prompting || sites==null) return false;
            if (raw=="about:blank") return true;
            if (wb.Covered && !wb.Recovering) return false;
            Uri target=SiteSession.Destination(raw);
            bool popup=wb!=browser;
            bool allow=sites.Allow(wb.CurrentSite,target,top,(from,to)=>Ask(wb,from,to,popup));
            if (!allow) Block(wb,target==null ? "unsupported" : "blocked");
            return allow;
        }

        void Cover(LegacyBrowser wb)
        {
            epoch++;
            wb.Covered=true;
            wb.Recovering=false;
            wb.Visible=false;
            if (wb==browser) {
                LeaveFullscreen();
                mode=0;
                java=null;
                stopped.Text=Strings.Status(navigation ? "unverified" : "blocked")+"\r\n\r\n"+
                    (sites.Allow(browser.CurrentSite,sites.Home,true,null) ? Strings.RetryHome : Strings.NewSession);
                stopped.Visible=true;
            }
            try { wb.Stop(); } catch (COMException) { }
            Block(wb,"unverified");
            // Leave the callback before unloading an unconfirmed document.
            // Only an explicit reload can bring the main view back.
            if (!wb.IsHandleCreated || wb.IsDisposed) return;
            wb.BeginInvoke(new Action(()=>{
                if (closing || wb.IsDisposed || !wb.Covered || wb.Recovering) return;
                if (wb!=browser) { if (wb.PageClosed!=null) wb.PageClosed(); return; }
                try { wb.Navigate("about:blank"); } catch (COMException) { }
            }));
        }

        void Completed(LegacyBrowser wb,string raw,bool top)
        {
            if (closing || sites==null || raw=="about:blank" || (wb.Covered && !wb.Recovering)) return;
            Uri target=SiteSession.Destination(raw);
            // A completion without a corresponding preflight is never a reason
            // to prompt. Stop and cover the control for an unknown destination.
            if (top ? !sites.Commit(wb.CurrentSite,target,wb==browser) : !Target.SameOrigin(wb.CurrentSite,target))
            {
                Cover(wb);
                return;
            }
            if (!top) return;
            if (wb==browser && !Target.SameOrigin(wb.CurrentSite,target)) LeaveFullscreen();
            epoch++;
            wb.CurrentSite=target;
            wb.ScriptError=false;
            if (wb.Covered) {
                if (wb==browser) stopped.Visible=false;
                wb.Covered=wb.Recovering=false;
                wb.Visible=true;
            }
            Form window=wb.FindForm();
            if (window!=null)
                window.Text="CompatTab · "+SiteSession.Origin(target)+(wb==browser ? "" : " · "+Strings.Popup);
            if (wb==browser) {
                java=null;
                Report(page);
            }
        }

        void Configure(LegacyBrowser wb)
        {
            wb.Dock=DockStyle.Fill;
            wb.AllowWebBrowserDrop=false;
            wb.IsWebBrowserContextMenuEnabled=false;
            wb.WebBrowserShortcutsEnabled=true;
            wb.CurrentSite=start;
            wb.Before=(raw,top)=>Before(wb,raw,top);
            wb.Completed=(raw,top)=>Completed(wb,raw,top);
            wb.OpenPopup=(context,url)=>Popup(wb,context,url);
            // Without the COM sink the managed event cannot distinguish a
            // frame from a main document. Fall back to same-origin only.
            wb.Navigating += (s,e) =>
            {
                if (wb.Hooked || (e.Url!=null && e.Url.OriginalString=="about:blank")) return;
                if (wb.Covered && !wb.Recovering) { e.Cancel=true; return; }
                if (!Target.SameOrigin(wb.CurrentSite,e.Url)) { e.Cancel=true; Block(wb,"blocked"); }
            };
            wb.Navigated += (s,e) =>
            {
                if (e.Url==null || e.Url.OriginalString=="about:blank" || e.Url!=wb.Url) return;
                if (!wb.Hooked)
                {
                    if (!Target.SameOrigin(wb.CurrentSite,e.Url)) { Cover(wb); return; }
                    Completed(wb,e.Url.AbsoluteUri,true);
                }
                try
                {
                    HtmlDocument doc=wb.Document;
                    if (doc!=null && doc.Window!=null)
                        doc.Window.Error += (sender,error) => { error.Handled=true; wb.NoteScriptError(); };
                }
                catch (COMException) { }
                catch (InvalidCastException) { }
                catch (UnauthorizedAccessException) { }
            };
            wb.NewWindow += (s,e) => { e.Cancel=true; if (!allowPopups) Report("popup"); };
        }

        object Popup(LegacyBrowser source,string context,string url)
        {
            if (!allowPopups || prompting || closing || OwnedForms.Length>=4 || !VisibleForConsent(source))
            { Report("popup"); return null; }
            if (!sites.AllowPopup(source.CurrentSite,context,url,allowPopups,OwnedForms.Length,
                (from,dest)=>Ask(source,from,dest,true)))
            { Block(source,"blocked"); return null; }

            Rectangle desktop=Screen.FromHandle(Handle).WorkingArea;
            Size size=Fit(desktop,900,680,Native.Scale(Handle));
            var child = new Form {Text="CompatTab · "+SiteSession.Origin(source.CurrentSite)+" · "+Strings.Popup,AutoScaleMode=AutoScaleMode.None,Size=size,
                Icon=AppIcon.Shared,
                StartPosition=FormStartPosition.Manual,Location=new Point(
                    Clamp(Left+(Width-size.Width)/2,desktop.Left,desktop.Right-size.Width),
                    Clamp(Top+(Height-size.Height)/2,desktop.Top,desktop.Bottom-size.Height))};
            var popup = new LegacyBrowser();
            try
            {
                Configure(popup);
                popup.CurrentSite=source.CurrentSite;
                child.Controls.Add(popup);
                bool scheduled=false;
                popup.PageClosed=()=>{
                    if (scheduled || !child.IsHandleCreated || child.Disposing || child.IsDisposed) return;
                    scheduled=true;
                    child.BeginInvoke(new Action(child.Close));
                };
                child.FormClosed += (s,e)=>{
                    popup.PageClosed=null;
                    if (ended && !closing) BeginInvoke(new Action(EndSession));
                };
                child.Show(this);
                if (!popup.Hooked) { child.Close(); return null; }
            }
            catch { child.Close(); child.Dispose(); return null; }
            return popup.ActiveXInstance;
        }

        static Size Fit(Rectangle desktop,int width,int height,float scale)
        {
            return new Size(Math.Min(desktop.Width,(int)(width*scale)),Math.Min(desktop.Height,(int)(height*scale)));
        }

        static int Clamp(int value,int low,int high) { return Math.Max(low,Math.Min(value,high)); }

        void SetPopups(bool enabled)
        {
            allowPopups=enabled && browser.Hooked;
            Report(page=="popup" ? (mode==0 ? "loading" : "ready") : page);
        }

        void Report(string stage)
        {
            if (closing || IsDisposed) return;
            page=stage;
            bool canBack=!browser.Covered && browser.CanGoBack, canForward=!browser.Covered && browser.CanGoForward;
            if (detached)
            {
                back.Enabled=canBack;
                forward.Enabled=canForward;
                popupButton.Enabled=browser.Hooked;
                popupButton.Text=allowPopups ? Strings.PopupsOn : Strings.PopupsOff;
                popupButton.Checked=allowPopups;
                status.Text=(mode>0 ? "IE "+mode+"  ·  " : "")+Strings.Status(page);
                javaNotice.Text=java=="missing" ? Strings.JavaMissing : Strings.JavaCheck;
                javaNotice.Visible=java=="missing" || java=="unknown";
            }
            bool shown=Visible && IsHandleCreated && Native.IsWindowVisible(Handle);
            // WebBrowser raises several events per navigation. Send only actual changes.
            string origin=navigation ? SiteSession.Origin(browser.CurrentSite) : null;
            bool fullscreen=Fullscreen;
            string state=String.Join("|",page,mode,canBack,canForward,allowPopups,browser.Hooked,detached,shown,origin,fullscreen,java);
            if (state==lastState) return;
            lastState=state;
            Send(new {type="state",page,mode,java,back=canBack,forward=canForward,
                popups=allowPopups,supportsPopups=browser.Hooked,window=detached,shown,origin,
                supportsFullscreen=true,fullscreen});
        }

        public void Start(Command first)
        {
            navigation=standalone || first.navigation;
            sites=new SiteSession(start,navigation);
            popupButton.ToolTipText=navigation ? Strings.PopupsHint : Strings.LocalPopupsHint;
            layout = first;
            // The tab may be in the background already. Without an HWND, closing it
            // would skip FormClosed and leave the process running.
            if (!IsHandleCreated) CreateHandle();
            StartFullscreenSupport();
            if (parent==IntPtr.Zero) Detach();
            else { follow.Enabled=first.visible; Sync(); }
            Navigate();
            Report(page);
        }

        void Navigate()
        {
            if (!sites.Allow(browser.CurrentSite,sites.Home,true,null)) {
                Report(browser.Covered ? "unverified" : "blocked");
                return;
            }
            string previous=page;
            int previousMode=mode;
            mode=0;
            timeout.Stop();
            timeout.Start();
            Report("loading");
            browser.Recovering=browser.Covered;
            try { browser.Navigate(sites.Home); }
            catch (COMException)
            {
                browser.Recovering=false;
                // The engine is busy, usually because the page has a dialog open. Keep that page.
                if (previous=="loading") return;
                timeout.Stop();
                mode=previousMode;
                Report(previous);
            }
        }

        public void Receive(Command cmd)
        {
            if (closing) return;
            // Revoking pop-up permission must also work while a Windows
            // confirmation is waiting for an answer.
            if (prompting && cmd.type!="layout" && cmd.type!="denyPopups") return;
            switch (cmd.type)
            {
                case "layout": layout=cmd; follow.Enabled=!detached && cmd.visible; Sync(); break;
                case "reload": Navigate(); break;
                case "back": if (!browser.Covered && browser.CanGoBack) browser.GoBack(); break;
                case "forward": if (!browser.Covered && browser.CanGoForward) browser.GoForward(); break;
                case "allowPopups": SetPopups(true); break;
                case "denyPopups": SetPopups(false); break;
                case "detach": Detach(); break;
                case "fullscreen": ToggleFullscreen(); break;
                case "focus":
                    if (!detached) break;
                    // SW_RESTORE also returns a maximized window to its maximized size.
                    if (WindowState==FormWindowState.Minimized) Native.ShowWindow(Handle,9);
                    Activate();
                    break;
            }
        }

        void Sync()
        {
            if (detached || closing || IsDisposed) return;
            if (!Native.IsWindow(parent))
            {
                LeaveFullscreen();
                // Moving the only tab to another window destroys the old one, possibly
                // before the extension's detach request arrives. Wait briefly for it.
                if (parentGone==null) { parentGone=Environment.TickCount; SetPace(IdleInterval); }
                else if (unchecked(Environment.TickCount-parentGone.Value)>=ParentGraceMs) Close();
                return;
            }
            Rectangle area;
            if (!layout.visible || !Native.IsWindowVisible(parent) || Native.IsIconic(parent) ||
                !WindowFinder.IsViewerTab(parent) || !WindowFinder.GetContentRect(parent,layout,out area))
            {
                SetPace(IdleInterval);
                if (prompting) epoch++;
                LeaveFullscreen();
                // Minimizing Chrome has already hidden this window, but not its pop-ups.
                foreach (Form child in OwnedForms) child.Hide();
                Hide();
                Report(page);
                return;
            }
            if (viewerFull && Visible) { SetPace(IdleInterval); return; }
            if (Bounds!=area) { Bounds=area; settle=SettleTicks; SetPace(MovingInterval); }
            else if (settle>0 && --settle==0) SetPace(IdleInterval);
            if (!Visible) {
                Show(owner);
                ShowPopups();
                Report(page);
            }
            EnsureShown();
        }

        void SetPace(int interval)
        {
            if (interval==IdleInterval) settle=0;
            if (follow.Interval!=interval) follow.Interval=interval;
        }

        void ShowPopups()
        {
            foreach (Form child in OwnedForms) child.Show();
        }

        void EnsureShown()
        {
            if (Visible && !Native.IsWindowVisible(Handle))
            {
                Native.ShowWindow(Handle,4);
                Report(page);
            }
        }

        void Detach()
        {
            if (detached) return;
            LeaveFullscreen();
            follow.Stop();
            detached=true;
            Hide();
            // WinForms reuses the owner whenever it recreates the HWND. Release it so this window
            // is independent of Chrome's, which may already be gone after a tab was moved.
            owner.Release();
            FormBorderStyle=FormBorderStyle.Sizable;
            strip.Visible=true;
            ShowInTaskbar=true;
            IntPtr source=Native.IsWindow(parent) ? parent : Handle;
            Rectangle desktop=Screen.FromHandle(source).WorkingArea;
            Size size=Fit(desktop,1360,860,Native.Scale(source));
            Bounds=new Rectangle(desktop.Left+(desktop.Width-size.Width)/2,desktop.Top+(desktop.Height-size.Height)/2,size.Width,size.Height);
            Show();
            EnsureShown();
            ShowPopups();
            Activate();
            Report(page);
        }

        protected override bool ProcessCmdKey(ref Message msg,Keys keys)
        {
            if (keys==(Keys.Control|Keys.W)) { Close(); return true; }
            if (keys==Keys.F5) { Navigate(); return true; }
            return base.ProcessCmdKey(ref msg,keys);
        }
    }
}
