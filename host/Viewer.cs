using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CompatTab
{
    internal sealed class LegacyBrowser : WebBrowser
    {
        public Action PageClosed;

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

    internal sealed class Viewer : Form
    {
        // Follow a moving Chrome window closely, then return to an inexpensive poll.
        const int IdleInterval=120, MovingInterval=15, SettleTicks=30, ParentGraceMs=1000;
        readonly LegacyBrowser browser = new LegacyBrowser();
        readonly Timer follow = new Timer { Interval = IdleInterval };
        readonly Timer timeout = new Timer { Interval = 20000 };
        readonly IntPtr parent;
        readonly HwndOwner owner;
        readonly bool standalone;
        readonly Uri start;
        readonly ToolStrip strip = new ToolStrip { Visible=false, GripStyle=ToolStripGripStyle.Hidden };
        readonly ToolStripLabel status = new ToolStripLabel();
        readonly ToolStripButton back = new ToolStripButton("←"), forward = new ToolStripButton("→");
        readonly ToolStripButton popupButton = new ToolStripButton(Strings.PopupsOff);
        PopupHandler hook;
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
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            strip.Padding = new Padding(8,4,8,4);
            back.AccessibleName = back.ToolTipText = Strings.Back;
            forward.AccessibleName = forward.ToolTipText = Strings.Forward;
            popupButton.ToolTipText = Strings.PopupsHint;
            back.Click += (s,e) => browser.GoBack();
            forward.Click += (s,e) => browser.GoForward();
            var reload = new ToolStripButton(Strings.Reload);
            reload.Click += (s,e) => Navigate();
            popupButton.Click += (s,e) => SetPopups(!allowPopups);
            strip.Items.AddRange(new ToolStripItem[]{back,forward,reload,popupButton,new ToolStripSeparator(),status});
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
                if (!Target.SameOrigin(start,e.Url) || e.Url!=browser.Url) return;
                timeout.Stop();
                try
                {
                    // Plain late binding avoids loading the C# runtime binder for one property.
                    object doc = browser.Document.DomDocument;
                    mode = Convert.ToInt32(doc.GetType().InvokeMember("documentMode",
                        BindingFlags.GetProperty,null,doc,null),CultureInfo.InvariantCulture);
                }
                catch { mode = 0; }
                Report("ready");
            };
            browser.CanGoBackChanged += (s,e) => Report(page);
            browser.CanGoForwardChanged += (s,e) => Report(page);
            Controls.Add(browser);
            Controls.Add(strip);
            follow.Tick += (s,e) => Sync();
            FormClosing += (s,e) => { closing=true; };
            FormClosed += (s,e) =>
            {
                follow.Dispose();
                timeout.Dispose();
                if (hook!=null) hook.Dispose();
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

        void Configure(WebBrowser wb)
        {
            bool covered=false;
            wb.Dock=DockStyle.Fill;
            wb.AllowWebBrowserDrop=false;
            wb.IsWebBrowserContextMenuEnabled=false;
            wb.WebBrowserShortcutsEnabled=true;
            wb.Navigating += (s,e) =>
            {
                if (e.Url!=null && e.Url.OriginalString=="about:blank") return;
                if (!Target.SameOrigin(start,e.Url)) { e.Cancel=true; Report("blocked"); }
            };
            wb.Navigated += (s,e) =>
            {
                if (e.Url==null || e.Url.OriginalString=="about:blank" || e.Url!=wb.Url) return;
                if (!Target.SameOrigin(start,e.Url))
                {
                    covered=true;
                    wb.Visible=false;
                    wb.Stop();
                    Report("blocked");
                    return;
                }
                // Back, forward or reload has returned to an allowed page.
                if (covered) { covered=false; wb.Visible=true; }
                try
                {
                    HtmlDocument doc=wb.Document;
                    if (doc!=null && doc.Window!=null)
                        doc.Window.Error += (sender,error) => { error.Handled=true; };
                }
                catch (COMException) { }
                catch (InvalidCastException) { }
                catch (UnauthorizedAccessException) { }
            };
            // Never let a popup escape to the default browser. NewWindow3 handles the opt-in case.
            wb.NewWindow += (s,e) => { e.Cancel=true; if (!allowPopups) Report("popup"); };
        }

        object Popup(WebBrowser source, string url)
        {
            if (!allowPopups || closing || OwnedForms.Length>=4 || !Visible ||
                !Target.SameOrigin(start,browser.Url)) { Report("popup"); return null; }
            Uri uri;
            if (!String.IsNullOrEmpty(url) && url!="about:blank" &&
                (!Uri.TryCreate(source.Url ?? browser.Url,url,out uri) || !Target.SameOrigin(start,uri)))
            { Report("blocked"); return null; }

            Rectangle desktop=Screen.FromHandle(Handle).WorkingArea;
            Size size=Fit(desktop,900,680,Native.Scale(Handle));
            var child = new Form {Text=Text+" · "+Strings.Popup,AutoScaleMode=AutoScaleMode.None,Size=size,
                StartPosition=FormStartPosition.Manual,Location=new Point(
                    Clamp(Left+(Width-size.Width)/2,desktop.Left,desktop.Right-size.Width),
                    Clamp(Top+(Height-size.Height)/2,desktop.Top,desktop.Bottom-size.Height))};
            var popup = new LegacyBrowser();
            try
            {
                Configure(popup);
                child.Controls.Add(popup);
                child.Show(this);
                bool scheduled=false;
                popup.PageClosed=()=>{
                    if (scheduled || !child.IsHandleCreated || child.Disposing || child.IsDisposed) return;
                    scheduled=true;
                    child.BeginInvoke(new Action(child.Close));
                };
                var events = new PopupHandler(popup,link=>Popup(popup,link),popup.PageClosed);
                child.FormClosed += (s,e)=>{
                    popup.PageClosed=null;
                    events.Dispose();
                    if (ended && !closing) BeginInvoke(new Action(EndSession));
                };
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
            allowPopups=enabled && hook!=null;
            Report(page=="popup" ? (mode==0 ? "loading" : "ready") : page);
        }

        void Report(string stage)
        {
            if (closing || IsDisposed) return;
            page=stage;
            bool canBack=browser.CanGoBack, canForward=browser.CanGoForward;
            if (detached)
            {
                back.Enabled=canBack;
                forward.Enabled=canForward;
                popupButton.Enabled=hook!=null;
                popupButton.Text=allowPopups ? Strings.PopupsOn : Strings.PopupsOff;
                popupButton.Checked=allowPopups;
                status.Text=(mode>0 ? "IE "+mode+"  ·  " : "")+Strings.Status(page);
            }
            bool shown=Visible && IsHandleCreated && Native.IsWindowVisible(Handle);
            // WebBrowser raises several events per navigation. Send only actual changes.
            string state=String.Join("|",page,mode,canBack,canForward,allowPopups,hook!=null,detached,shown);
            if (state==lastState) return;
            lastState=state;
            Send(new {type="state",page,mode,back=canBack,forward=canForward,
                popups=allowPopups,supportsPopups=hook!=null,window=detached,shown});
        }

        public void Start(Command first)
        {
            layout = first;
            // The tab may be in the background already. Without an HWND, closing it
            // would skip FormClosed and leave the process running.
            if (!IsHandleCreated) CreateHandle();
            if (parent==IntPtr.Zero) Detach();
            else { follow.Enabled=first.visible; Sync(); }
            Navigate();
            try { hook=new PopupHandler(browser,link=>Popup(browser,link)); }
            catch (COMException) { }
            catch (InvalidCastException) { }
            Report(page);
        }

        void Navigate()
        {
            string previous=page;
            int previousMode=mode;
            mode=0;
            timeout.Stop();
            timeout.Start();
            Report("loading");
            try { browser.Navigate(start); }
            catch (COMException)
            {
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
            switch (cmd.type)
            {
                case "layout": layout=cmd; follow.Enabled=!detached && cmd.visible; Sync(); break;
                case "reload": Navigate(); break;
                case "back": if (browser.CanGoBack) browser.GoBack(); break;
                case "forward": if (browser.CanGoForward) browser.GoForward(); break;
                case "allowPopups": SetPopups(true); break;
                case "denyPopups": SetPopups(false); break;
                case "detach": Detach(); break;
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
                // Minimizing Chrome has already hidden this window, but not its pop-ups.
                foreach (Form child in OwnedForms) child.Hide();
                Hide();
                Report(page);
                return;
            }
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
