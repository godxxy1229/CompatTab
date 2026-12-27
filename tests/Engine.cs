using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

namespace CompatTab
{
    // Exercise WebOC callbacks without displaying a window, installing a host,
    // using a user's Chrome profile or changing any Windows settings.
    static class EngineCheck
    {
        static void Until(Func<bool> condition,string stage)
        {
            var watch=Stopwatch.StartNew();
            while (!condition())
            {
                Application.DoEvents();
                if (watch.ElapsedMilliseconds>8500) throw new Exception("Timed out: "+stage);
                Thread.Sleep(10);
            }
        }

        static void Check(bool ok,string stage)
        {
            if (!ok) throw new Exception(stage);
        }

        // Optional visible test. Send messages to the viewer's own filter only.
        static bool Key(Viewer viewer,Control target,Keys key,bool repeat=false)
        {
            var message=Message.Create(target.Handle,0x100,(IntPtr)(int)key,(IntPtr)(repeat ? 1<<30 : 0));
            return viewer.PreFilterMessage(ref message);
        }

        static void CheckFullscreen(Form parent, Viewer viewer, LegacyBrowser control)
        {
            foreach (int requested in new[] {16,100,350}) {
                Check(Viewer.ScreenWatchInterval(false,false,requested)==0,"hidden viewer stops polling");
                Check(Viewer.ScreenWatchInterval(false,true,requested)==Math.Max(100,requested),
                    "hidden video finishes without animation ticks");
                Check(Viewer.ScreenWatchInterval(true,true,requested)==requested &&
                    Viewer.ScreenWatchInterval(true,false,requested)==requested,"visible viewer restores timer");
            }
            parent.Text="CompatTab · Test";
            parent.ClientSize=new System.Drawing.Size(800,540);
            parent.Show();
            var layout=new Command {type="layout",visible=true,width=parent.ClientSize.Width,
                height=parent.ClientSize.Height,bar=48};
            var area=System.Drawing.Rectangle.Empty;
            Check(Native.IsWindowVisible(parent.Handle) && WindowFinder.IsViewerTab(parent.Handle) &&
                WindowFinder.GetContentRect(parent.Handle,layout,out area),"test parent and geometry");
            viewer.Receive(layout);
            Until(()=>viewer.Visible,"attached viewer");
            Check(viewer.ScreenWatchEnabled,"visible tab watches for full screen");
            var before=viewer.Bounds;
            object document=control.Document.DomDocument;
            IntPtr handle=control.Handle;
            control.Document.GetElementById("draft").SetAttribute("value","unsaved");
            Check(!Key(viewer,control,Keys.Escape) && !Key(viewer,parent,Keys.F11),"unrelated keys");
            viewer.Receive(new Command { type="fullscreen" });
            Check(viewer.Fullscreen && viewer.Bounds==Screen.FromControl(viewer).Bounds,"full monitor");
            int top=viewer.Top, center=viewer.Left+viewer.Width/2;
            var edge=new System.Drawing.Point(center,top);
            var corner=new System.Drawing.Point(viewer.Right-1,top);
            var hover=new System.Drawing.Point(center,top+18);
            var otherMonitor=new System.Drawing.Rectangle(-1100,-960,200,32);
            Check(Viewer.RevealExit(otherMonitor,-972,new System.Drawing.Point(-1000,-972),false) &&
                !Viewer.RevealExit(otherMonitor,-972,new System.Drawing.Point(-1000,-973),false),"negative monitor coordinates");
            Check(viewer.ExitVisible,"exit available immediately");
            int now=Int32.MaxValue-500;
            viewer.UpdateExitBar(viewer.Handle,top,edge,now);
            viewer.UpdateExitBar(viewer.Handle,top,corner,unchecked(now+1999));
            Check(viewer.ExitVisible,"initial hint lasts two seconds");
            viewer.UpdateExitBar(viewer.Handle,top,corner,unchecked(now+2000));
            viewer.UpdateExitBar(viewer.Handle,top,corner,unchecked(now+2180));
            Check(!viewer.ExitVisible,"top right does not keep the button visible");
            viewer.UpdateExitBar(viewer.Handle,top,hover,unchecked(now+2190));
            Check(!viewer.ExitVisible,"hidden button leaves page controls accessible");
            viewer.UpdateExitBar(viewer.Handle,top,edge,unchecked(now+2200));
            Check(viewer.ExitVisible,"top center reveals exit");
            viewer.UpdateExitBar(viewer.Handle,top,hover,unchecked(now+5200));
            Check(viewer.ExitVisible,"hover keeps exit available");
            viewer.UpdateExitBar(viewer.Handle,top,corner,unchecked(now+7200));
            viewer.UpdateExitBar(viewer.Handle,top,corner,unchecked(now+7280));
            viewer.UpdateExitBar(viewer.Handle,top,edge,unchecked(now+7290));
            Check(viewer.ExitVisible,"return during fade-out");
            viewer.UpdateExitBar(viewer.Handle,top,corner,unchecked(now+7500));
            viewer.UpdateExitBar(viewer.Handle,top,corner,unchecked(now+9300));
            viewer.UpdateExitBar(viewer.Handle,top,corner,unchecked(now+9500));
            Check(!viewer.ExitVisible,"repeated auto-hide");
            Console.Error.WriteLine("PASS exit hint, auto-hide, top center reveal, hover, timer wrap, multi-monitor offsets");
            Check(viewer.OwnedForms.Length==0 && Key(viewer,control,Keys.F11,true) && viewer.Fullscreen,"repeat and pop-up count");
            Check(Key(viewer,control,Keys.Escape) && !viewer.Fullscreen && viewer.Bounds==before,"Escape");
            Check(Key(viewer,control,Keys.F11) && viewer.Fullscreen,"F11");
            viewer.Receive(new Command {type="layout",visible=false});
            Check(!viewer.Visible && !viewer.Fullscreen,"tab switch");
            Check(!viewer.ScreenWatchEnabled,"hidden tab stops full-screen polling");
            viewer.Receive(layout);
            Check(viewer.ScreenWatchEnabled,"restored tab resumes full-screen polling");
            Check(viewer.Visible && viewer.Bounds==before && control.Handle==handle &&
                Object.ReferenceEquals(document,control.Document.DomDocument),"attached page intact");
            viewer.Receive(new Command {type="detach"});
            CheckDetachedRecovery(viewer,control);
            before=viewer.Bounds;
            viewer.WindowState=FormWindowState.Maximized;
            Check(Key(viewer,control,Keys.F11) && viewer.Fullscreen,"detached F11");
            viewer.Receive(new Command {type="attach"});
            Check(viewer.ShowInTaskbar && viewer.Fullscreen,"no attach during full screen");
            Check(Key(viewer,control,Keys.F11) && !viewer.Fullscreen &&
                viewer.WindowState==FormWindowState.Maximized && viewer.RestoreBounds==before,"maximized restore");
            Console.Error.WriteLine("PASS attached and detached full screen, Escape, repeat, tab switching, maximized restore");

            var attach=new Command {type="attach"};
            viewer.Receive(new Command {type="layout",visible=false});
            viewer.Receive(attach);
            Check(viewer.Visible && viewer.ShowInTaskbar,"a background tab cannot take the window");
            parent.Text="Other page";
            viewer.Receive(layout);
            viewer.Receive(attach);
            Check(viewer.ShowInTaskbar,"a different tab is not an owner");
            parent.Text="CompatTab · Test";
            viewer.Receive(new Command {type="layout",visible=true,width=200,height=220,bar=48});
            viewer.Receive(attach);
            Check(viewer.Visible && viewer.ShowInTaskbar,"too small to attach keeps the window");
            viewer.Receive(layout);
            CheckInterruptedReturns(viewer,layout);
            for (int attempt=0;attempt<3;attempt++)
            {
                if (attempt>0) viewer.Receive(new Command {type="detach"});
                if (attempt==1) viewer.WindowState=FormWindowState.Minimized;
                if (attempt==2) {
                    DuringVisibility(viewer,true,()=>viewer.Receive(attach),()=>{
                        viewer.Receive(new Command {type="layout",visible=false});
                        viewer.Receive(layout);
                    });
                    Until(()=>viewer.Visible && !viewer.ShowInTaskbar,"rapid reselection while returning to the tab");
                } else viewer.Receive(attach);
                Application.DoEvents();
                Check(viewer.Visible && !viewer.ShowInTaskbar && viewer.Bounds==area &&
                    viewer.WindowState==FormWindowState.Normal,"returned to Chrome content area, pass "+attempt+
                    " (visible="+viewer.Visible+", taskbar="+viewer.ShowInTaskbar+", state="+viewer.WindowState+
                    ", bounds="+viewer.Bounds+", expected="+area+")");
                Check(control.Hooked && control.Handle==handle && Object.ReferenceEquals(document,control.Document.DomDocument)
                    && control.Document.GetElementById("draft").GetAttribute("value")=="unsaved","live document and form input survived");
                viewer.Receive(new Command {type="layout",visible=false});
                Check(!viewer.Visible && !viewer.ScreenWatchEnabled,"returned viewer follows tab changes");
                viewer.Receive(layout);
            }
            Check(Key(viewer,control,Keys.F11) && viewer.Fullscreen &&
                  Key(viewer,control,Keys.Escape) && !viewer.Fullscreen && viewer.Bounds==area,"full screen after returning");
            // The tab can move or resize while an attached viewer is full screen.
            // Do not briefly paint over the old tab on the way out.
            Check(Key(viewer,control,Keys.F11) && viewer.Fullscreen,"full screen before parent resize");
            var oldBounds=parent.Bounds;
            parent.SetBounds(parent.Left+13,parent.Top+17,parent.Width-29,parent.Height-30);
            var resized=new Command {type="layout",visible=true,width=parent.ClientSize.Width,
                height=parent.ClientSize.Height,bar=82};
            viewer.Receive(resized);
            var latest=System.Drawing.Rectangle.Empty;
            Check(viewer.Fullscreen && WindowFinder.GetContentRect(parent.Handle,resized,out latest),
                "tab's new position behind full screen");
            var placements=new System.Collections.Generic.List<System.Drawing.Rectangle>();
            EventHandler changed=(s,e)=>placements.Add(viewer.Bounds);
            viewer.LocationChanged+=changed;
            try { Check(Key(viewer,control,Keys.Escape) && !viewer.Fullscreen,"Escape after parent resize"); }
            finally { viewer.LocationChanged-=changed; }
            Check(placements.Count>0 && placements.TrueForAll(r=>r.Location==latest.Location) &&
                viewer.Bounds==latest && control.Handle==handle &&
                Object.ReferenceEquals(document,control.Document.DomDocument) &&
                control.Document.GetElementById("draft").GetAttribute("value")=="unsaved",
                "returned directly to the resized content area with the same document");
            parent.Bounds=oldBounds;
            viewer.Receive(layout);
            Check(viewer.Bounds==area,"original parent restored");
            Console.Error.WriteLine("PASS Escape restores the resized tab without going through its old position");
            Console.Error.WriteLine("PASS return to original tab, input and IE document preserved, missing owner and small viewport refused");
            if (Environment.GetEnvironmentVariable("COMPATTAB_ENGINE_STRESS")=="1")
                CheckRepeatedReturns(viewer,control,layout);
            CheckWindowChanges(viewer,control,layout);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern uint GetGuiResources(IntPtr process,uint type);

        // Only this fixture's resources. Use the same collection boundary for
        // each sample and keep it outside the simulated user actions.
        static int[] ResourceCounts()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            Application.DoEvents();
            using (Process p=Process.GetCurrentProcess())
                return new[]{(int)GetGuiResources(p.Handle,0),(int)GetGuiResources(p.Handle,1),p.HandleCount};
        }

        static void CheckRepeatedReturns(Viewer viewer,LegacyBrowser control,Command layout)
        {
            object document=control.Document.DomDocument;
            IntPtr handle=control.Handle;
            var area=viewer.Bounds;
            var initial=ResourceCounts();
            Console.Error.WriteLine("Repeated returns, GDI/USER/handles at 0: "+String.Join("/",initial));
            for (int i=1;i<=100;i++) {
                viewer.Receive(new Command {type="detach"});
                Application.DoEvents();
                Check(viewer.Visible && viewer.ShowInTaskbar,"detached at "+i);
                var detached=viewer.Bounds;
                Check(Key(viewer,control,Keys.F11) && viewer.Fullscreen &&
                    Key(viewer,control,Keys.Escape) && !viewer.Fullscreen && viewer.Bounds==detached,
                    "standalone F11 and Esc at "+i);
                viewer.Receive(new Command {type="attach"});
                Application.DoEvents();
                Check(viewer.Visible && !viewer.ShowInTaskbar && Native.IsWindowVisible(viewer.Handle) &&
                    viewer.Bounds==area && control.Hooked && control.Handle==handle,"live return at "+i);
                Check(Key(viewer,control,Keys.F11) && viewer.Fullscreen &&
                    Key(viewer,control,Keys.Escape) && !viewer.Fullscreen && viewer.Bounds==area,
                    "attached F11 and Esc at "+i);
                viewer.Receive(new Command {type="layout",visible=false});
                Check(!viewer.Visible && !viewer.ScreenWatchEnabled,"hidden at "+i);
                viewer.Receive(layout);
                Application.DoEvents();
                Check(viewer.Visible && Native.IsWindowVisible(control.Handle) && viewer.Bounds==area &&
                    control.Handle==handle && Object.ReferenceEquals(document,control.Document.DomDocument) &&
                    control.Document.GetElementById("draft").GetAttribute("value")=="unsaved",
                    "one document with retained input at "+i);
                if (i%25==0) {
                    var now=ResourceCounts();
                    Console.Error.WriteLine("Repeated returns, GDI/USER/handles at "+i+": "+String.Join("/",now));
                    Check(now[0]>0 && now[1]>0 && now[2]>0,"resource counters at "+i);
                }
            }
            Console.Error.WriteLine("PASS 100 detach, return and tab switches, 200 F11/Esc pairs, same browser and draft");
        }

        // Use the fixture's own viewer to model a stale monitor position. Never
        // change the display configuration or move another application's window.
        static void CheckDetachedRecovery(Viewer viewer,LegacyBrowser control)
        {
            var focus=new Command {type="focus"};
            var original=viewer.Bounds;
            viewer.Receive(focus);
            Check(viewer.Bounds==original,"Show window preserves reachable bounds");
            var lost=original;
            lost.Y=SystemInformation.VirtualScreen.Top-lost.Height-64;
            viewer.Bounds=lost;
            viewer.Receive(focus);
            Check(viewer.WindowState==FormWindowState.Normal && Screen.FromControl(viewer).WorkingArea.Contains(viewer.Bounds),
                "Show window recovers an unreachable title");

            Check(Key(viewer,control,Keys.F11) && viewer.Fullscreen,"detached full screen before display change");
            var monitor=Screen.FromControl(viewer).Bounds;
            viewer.Bounds=System.Drawing.Rectangle.Inflate(monitor,-16,-16);
            Until(()=>viewer.Bounds==monitor,"full screen follows its own monitor");
            viewer.Receive(focus);
            Check(viewer.Fullscreen && viewer.Bounds==monitor,"Show window keeps the full monitor including the taskbar");
            typeof(Viewer).GetField("savedBounds",System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic).SetValue(viewer,lost);
            Check(Key(viewer,control,Keys.Escape) && !viewer.Fullscreen &&
                Screen.FromControl(viewer).WorkingArea.Contains(viewer.Bounds),"full screen recovered stale normal bounds");
            viewer.Bounds=original;
            Console.Error.WriteLine("PASS Show window and full screen recover stale detached bounds");
        }

        // Inject a nested command from a real callback, before Hide or Show returns.
        static void DuringVisibility(Form window,bool visible,Action transition,Action interrupt)
        {
            bool fired=false;
            EventHandler handler=(s,e)=>{
                if (fired || window.Visible!=visible) return;
                fired=true;
                interrupt();
            };
            window.VisibleChanged+=handler;
            try { transition(); }
            finally { window.VisibleChanged-=handler; }
            Check(fired,"transition reached the nested visibility change");
        }

        static void CheckInterruptedReturns(Viewer viewer,Command layout)
        {
            viewer.WindowState=FormWindowState.Normal;
            viewer.Bounds=System.Drawing.Rectangle.Inflate(viewer.Bounds,-32,-24);
            var previous=viewer.Bounds;
            var mismatch=new Command {type="layout",visible=true,width=layout.width-32,height=layout.height,bar=layout.bar};
            var detach=new Command {type="detach"};
            bool revealed=false;
            EventHandler shown=(s,e)=>{ if (viewer.Visible && !viewer.ShowInTaskbar) revealed=true; };
            viewer.VisibleChanged+=shown;
            try {
                for (int pass=0;pass<3;pass++) {
                    // Refuse on geometry changes in both placements, then move the tab
                    // while the old window still has a valid CompatTab title and size.
                    var state=pass==0 ? FormWindowState.Normal : FormWindowState.Maximized;
                    viewer.WindowState=state;
                    var nested=pass==2 ? detach : mismatch;
                    DuringVisibility(viewer,false,()=>viewer.Receive(new Command {type="attach"}),()=>viewer.Receive(nested));
                    viewer.Receive(layout);
                    Check(!revealed && viewer.Visible && viewer.ShowInTaskbar && viewer.WindowState==state &&
                        (pass==0 ? viewer.Bounds : viewer.RestoreBounds)==previous,
                        "refused return preserved the separate window, pass "+pass);
                }
                var attach=new Command {type="attach"};
                viewer.WindowState=FormWindowState.Minimized; // Maximized before minimizing.
                DuringVisibility(viewer,false,()=>viewer.Receive(attach),()=>viewer.Receive(mismatch));
                viewer.Receive(layout);
                Check(!revealed && viewer.ShowInTaskbar && viewer.WindowState==FormWindowState.Minimized,
                    "refused return keeps a minimized window minimized");
                viewer.Receive(new Command {type="focus"});
                Check(viewer.WindowState==FormWindowState.Maximized && viewer.RestoreBounds==previous,
                    "Show window preserves maximization under minimization");
                viewer.WindowState=FormWindowState.Normal;
                viewer.Top=SystemInformation.VirtualScreen.Top-viewer.Height-64;
                DuringVisibility(viewer,false,()=>viewer.Receive(attach),()=>viewer.Receive(mismatch));
                viewer.Receive(layout);
                Check(!revealed && viewer.Visible && viewer.ShowInTaskbar && viewer.WindowState==FormWindowState.Normal &&
                    Screen.FromControl(viewer).WorkingArea.Contains(viewer.Bounds),
                    "refused return recovers an unreachable normal window");
                // The first successful return also exercises a maximized window.
                viewer.WindowState=FormWindowState.Maximized;
            }
            finally { viewer.VisibleChanged-=shown; }
            Console.Error.WriteLine("PASS resize and tab move during return preserve detached placement and maximization");
        }

        static void CheckWindowChanges(Viewer viewer,LegacyBrowser control,Command layout)
        {
            var detach=new Command {type="detach"};
            var hidden=new Command {type="layout",visible=false};
            bool inPrompt=false;
            viewer.BeginInvoke(new Action(()=>{
                foreach (Form dialog in Application.OpenForms) if (dialog is SitePrompt) inPrompt=true;
                viewer.Receive(detach);
            }));
            // Use the preflight callback only. No network navigation or approval.
            Check(!control.Before("https://login.example/",true) && inPrompt,"tab move dismissed the consent prompt");
            Until(()=>viewer.Visible && viewer.ShowInTaskbar,"delayed detach");
            Check(control.Document.GetElementById("draft").GetAttribute("value")=="unsaved","moving during consent kept input");
            bool promptRevealed=false;
            viewer.BeginInvoke(new Action(()=>{
                foreach (Form dialog in Application.OpenForms) {
                    SitePrompt prompt=dialog as SitePrompt;
                    if (prompt==null) continue;
                    // Let the initial delay expire so a reset by Show window
                    // cannot be mistaken for the default state on first show.
                    Button cancel=prompt.CancelButton as Button;
                    Button allow=null;
                    foreach (Control item in cancel.Parent.Controls)
                        if (item is Button && item!=cancel) allow=(Button)item;
                    Until(()=>allow!=null && allow.Enabled,"consent delay");
                    prompt.ActiveControl=allow;
                    viewer.Receive(new Command {type="focus"});
                    promptRevealed=prompt.Visible && prompt.DialogResult==DialogResult.None &&
                        prompt.ActiveControl==cancel && !allow.Enabled;
                    prompt.DialogResult=DialogResult.Cancel;
                    return;
                }
            }));
            Check(!control.Before("https://login.example/",true) && promptRevealed,
                "Show window reveals a pending choice and keeps Cancel as the default");
            Console.Error.WriteLine("PASS Show window preserves the unanswered confirmation and resets accidental key protection");
            viewer.Receive(new Command {type="attach"});
            Check(viewer.Visible && !viewer.ShowInTaskbar,"returned after a cancelled prompt");
            Console.Error.WriteLine("PASS moving while the native site prompt is open cancels it and preserves form input");

            for (int i=0;i<2;i++)
                Check(control.OpenPopup(control.CurrentSite.AbsoluteUri,"about:blank")==null,"blocked pop-up notice");
            viewer.Receive(new Command {type="allowPopups"});
            control.Document.GetElementById("blank").InvokeMember("click");
            Until(()=>viewer.OwnedForms.Length==1,"first allowed pop-up");
            Check(control.OpenPopup(control.CurrentSite.AbsoluteUri,"about:blank")!=null,"second owned pop-up");
            Form[] children=viewer.OwnedForms;
            Check(children.Length==2,"two pop-ups");
            viewer.Receive(hidden);
            bool switched=false;
            EventHandler onShow=(s,e)=>{
                if (switched || !((Form)s).Visible) return;
                switched=true;
                viewer.Receive(hidden);
            };
            foreach (Form child in children) child.VisibleChanged+=onShow;
            viewer.Receive(layout);
            Check(switched && !viewer.Visible && !children[0].Visible && !children[1].Visible,
                "nested layout hides the viewer and all pop-ups (switched="+switched+
                ", viewer="+viewer.Visible+", children="+children[0].Visible+", "+children[1].Visible+")");
            foreach (Form child in children) child.VisibleChanged-=onShow;
            viewer.Receive(layout);
            Check(viewer.Visible && children[0].Visible && children[1].Visible,"both pop-ups returned");
            Console.Error.WriteLine("PASS nested tab switch kept two pop-ups hidden until the user returned");

            DuringVisibility(children[0],false,()=>viewer.Receive(hidden),()=>viewer.Receive(detach));
            Check(viewer.ShowInTaskbar && viewer.Visible && children[0].Visible && children[1].Visible,
                "detach during pop-up hide wins after the outer hide");
            var site=control.CurrentSite;
            viewer.Top=SystemInformation.VirtualScreen.Top-viewer.Height-64;
            viewer.Receive(new Command {type="focus"});
            Check(Screen.FromControl(viewer).WorkingArea.Contains(viewer.Bounds) &&
                children[0].Visible && children[1].Visible && control.CurrentSite==site &&
                control.Document.GetElementById("draft").GetAttribute("value")=="unsaved",
                "recovering a detached window keeps the site, both pop-ups and unsaved input");
            viewer.Receive(layout);
            bool revealed=false;
            EventHandler shown=(s,e)=>{ if (((Form)s).Visible) revealed=true; };
            viewer.VisibleChanged+=shown;
            foreach (Form child in children) child.VisibleChanged+=shown;
            try {
                DuringVisibility(viewer,false,()=>viewer.Receive(new Command {type="attach"}),()=>viewer.Receive(hidden));
                Check(!revealed && !viewer.ShowInTaskbar && !viewer.Visible && !viewer.ScreenWatchEnabled &&
                    !children[0].Visible && !children[1].Visible,"a deselected tab never shows the returning document");
            }
            finally {
                viewer.VisibleChanged-=shown;
                foreach (Form child in children) child.VisibleChanged-=shown;
            }
            viewer.Receive(layout);
            Check(viewer.Visible && children[0].Visible && children[1].Visible &&
                control.Document.GetElementById("draft").GetAttribute("value")=="unsaved",
                "selection restores the same input and both pop-ups");
            Console.Error.WriteLine("PASS detach during pop-up hide and deselection during return preserve the live windows");

            viewer.Receive(detach);
            control.PageClosed();
            Application.DoEvents();
            Check(!viewer.IsDisposed && viewer.Visible,"a closed main page leaves the work pop-ups running");
            children[0].Close();
            Application.DoEvents();
            Check(!viewer.IsDisposed && children[1].Visible,"one remaining pop-up keeps the session");
            children[1].Close();
            Until(()=>viewer.IsDisposed,"end session after final pop-up");
            Console.Error.WriteLine("PASS session stays alive until its last pop-up closes");
        }

        static void CheckWindowToolbar(Uri home)
        {
            using (var viewer=new Viewer(IntPtr.Zero,true,home))
            using (var panel=new ContainerControl()) {
                var bar=(ToolStrip)typeof(Viewer).GetField("strip",System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic).GetValue(viewer);
                panel.Controls.Add(bar);
                bar.Visible=true;
                panel.Width=2*bar.PreferredSize.Width;
                var full=bar.Items[3];
                var popup=bar.Items[4];
                Check(bar.TabStop && bar.CanSelect && panel.SelectNextControl(null,true,true,true,false) &&
                    panel.ActiveControl==bar,"window toolbar tab stop");
                Check(bar.Items[0].AccessibleName==Strings.Back && bar.Items[1].AccessibleName==Strings.Forward &&
                    bar.Items[2].Text==Strings.Reload && full.Text==Strings.Fullscreen &&
                    popup.Text==Strings.PopupsOff,"window toolbar names and order");
                popup.Select();
                Check(popup.Selected && bar.GetNextItem(full,ArrowDirection.Right)==popup,"next toolbar item");
                int x=full.Bounds.Left;
                panel.Width=full.Bounds.Right+bar.Padding.Right+bar.OverflowButton.Width+1;
                full.Select();
                foreach (string caption in new[]{Strings.PopupsOn,Strings.PopupsOff}) {
                    popup.Text=caption;
                    Check(full.Selected && full.Bounds.Left==x && full.Placement==ToolStripItemPlacement.Main &&
                        popup.Placement==ToolStripItemPlacement.Overflow &&
                        bar.GetNextItem(full,ArrowDirection.Right)==bar.OverflowButton,"narrow window toolbar");
                }
            }
            Console.Error.WriteLine("PASS keyboard access and full screen placement in a narrow separate window");
        }

        static void CheckClosedOnShow(Uri home)
        {
            using (var viewer=new Viewer(IntPtr.Zero,true,home)) {
                var browser=(LegacyBrowser)viewer.Controls[0];
                bool closed=false, requested=false;
                browser.Before=(raw,top)=>{
                    if (top && raw==home.AbsoluteUri) requested=true;
                    return raw=="about:blank";
                };
                viewer.VisibleChanged+=(s,e)=>{
                    if (!viewer.Visible || closed) return;
                    closed=true;
                    viewer.Close();
                };
                viewer.Start(new Command { type="open",navigation=true,visible=true });
                Check(closed && viewer.IsDisposed && !requested,"closed during Show skips initial navigation");
            }
            Console.Error.WriteLine("PASS closing while the window first appears skips navigation");
        }

        // Disposing a viewer that has never been shown does not raise FormClosed.
        static void CheckDirectDisposal(Uri home)
        {
            using (var viewer=new Viewer(IntPtr.Zero,true,home)) {
                const System.Reflection.BindingFlags fields=System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic;
                var follow=(System.Windows.Forms.Timer)typeof(Viewer).GetField("follow",fields).GetValue(viewer);
                var timeout=(System.Windows.Forms.Timer)typeof(Viewer).GetField("timeout",fields).GetValue(viewer);
                int disposed=0;
                follow.Disposed+=(s,e)=>disposed++;
                timeout.Disposed+=(s,e)=>disposed++;
                follow.Start();
                timeout.Start();
                Check(!viewer.IsHandleCreated && !viewer.Visible,"unshown viewer");
                viewer.Dispose();
                Check(!follow.Enabled && !timeout.Enabled && disposed==2,"direct disposal releases timers");
            }
            Console.Error.WriteLine("PASS disposing an unshown viewer releases both timers");
        }

        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                if (args.Length==1 && args[0]=="--test-owner") return WindowStack.RunOwner();
                var home=new Uri(args[0]);
                var other=new Uri(args[1]);
                Check(home.IsLoopback && other.IsLoopback,"loopback only");
                if (args.Length==3 && args[2]=="fullscreen") WindowStack.Verify(home);
                CheckWindowToolbar(home);
                CheckDirectDisposal(home);
                CheckClosedOnShow(home);
                using (var parent=new Form())
                using (var wb=new LegacyBrowser())
                {
                    parent.Controls.Add(wb);
                    IntPtr handle=parent.Handle;
                    var session=new SiteSession(home,true);
                    int topCount=0, frames=0, rejected=0, completed=0;
                    Uri current=home;
                    wb.Before=(raw,top)=>{
                        if (raw=="about:blank") return true;
                        if (top) topCount++; else frames++;
                        bool ok=session.Allow(current,SiteSession.Destination(raw),top,null);
                        if (!ok) rejected++;
                        return ok;
                    };
                    wb.Completed=(raw,top)=>{
                        if (!top || raw=="about:blank") return;
                        var next=SiteSession.Destination(raw);
                        if (session.Commit(current,next,true)) {current=next;completed++;}
                    };
                    wb.NewWindow+=(s,e)=>{ e.Cancel=true; };
                    wb.Navigate(home);
                    Until(()=>wb.ReadyState==WebBrowserReadyState.Complete && wb.Document!=null,"initial document");
                    Check(wb.Hooked && topCount>0 && completed>0,"top-level events");
                    Check(frames>0,"frame events");
                    Console.Error.WriteLine("PASS native top & frame callbacks ({0}, {1})",topCount,frames);
                    string popupUrl=null;
                    wb.OpenPopup=(context,url)=>{popupUrl=url;return null;};
                    wb.Document.GetElementById("popup").InvokeMember("click");
                    Until(()=>popupUrl!=null,"intercept a local pop-up");
                    Check(new Uri(home,popupUrl)==new Uri(home,"/popup"),"popup target");
                    Console.Error.WriteLine("PASS NewWindow3 callback and pop-up veto");
                    using (var child=new LegacyBrowser())
                    {
                        parent.Controls.Add(child);
                        child.Before=(raw,top)=>raw=="about:blank" || session.Allow(home,SiteSession.Destination(raw),top,null);
                        child.NewWindow+=(s,e)=>{ e.Cancel=true; };
                        child.Navigate("about:blank");
                        Until(()=>child.Hooked && child.Document!=null,"create pop-up control");
                        wb.OpenPopup=(context,url)=>session.AllowPopup(home,context,url,true,0,null) ?
                            child.ActiveXInstance : null;
                        wb.Document.GetElementById("allowed").InvokeMember("click");
                        Until(()=>child.Url==new Uri(home,"/accepted") && child.ReadyState==WebBrowserReadyState.Complete,"same-site pop-up");
                        Check(wb.Url==home,"opener is unchanged");
                        Check(child.ScriptError && !child.ScriptErrorsSuppressed && child.DocumentTitle=="Next script ran",
                            "only script errors handled, next script still ran");
                        Console.Error.WriteLine("PASS external script syntax error did not block pop-up");
                        wb.OpenPopup=null;
                        Console.Error.WriteLine("PASS pop-up opens in the assigned hidden control");
                    }
                    using (var blank=new LegacyBrowser())
                    {
                        parent.Controls.Add(blank);
                        bool denied=false, opened=false;
                        blank.Before=(raw,top)=>{
                            if (raw=="about:blank") return true;
                            bool allowed=session.Allow(home,SiteSession.Destination(raw),top,null);
                            if (!allowed) denied=true;
                            return allowed;
                        };
                        blank.NewWindow+=(s,e)=>{ e.Cancel=true; };
                        blank.Navigate("about:blank");
                        Until(()=>blank.Hooked && blank.Document!=null,"prepare blank pop-up");
                        wb.OpenPopup=(context,url)=>{
                            opened=session.AllowPopup(home,context,url,true,0,null);
                            return opened ? blank.ActiveXInstance : null;
                        };
                        wb.Document.GetElementById("blank").InvokeMember("click");
                        Until(()=>opened && blank.ReadyState==WebBrowserReadyState.Complete,"open blank window");
                        blank.Navigate(new Uri(other,"/unapproved"));
                        Until(()=>denied,"recheck blank pop-up destination");
                        blank.Navigate(new Uri(home,"/deferred"));
                        Until(()=>blank.Url==new Uri(home,"/deferred") && blank.ReadyState==WebBrowserReadyState.Complete,"navigate blank pop-up");
                        wb.OpenPopup=null;
                        Console.Error.WriteLine("PASS blank pop-up rechecks later navigation");
                    }
                    int previous=rejected;
                    wb.Navigate(new Uri(other,"/unapproved"));
                    Until(()=>rejected>previous,"cancel cross-port navigation");
                    Check(wb.Url==home,"cancellation kept current page");
                    previous=rejected;
                    wb.Navigate("https://127.0.0.1:"+other.Port+"/unapproved");
                    Until(()=>rejected>previous,"HTTPS destination veto");
                    Check(wb.Url==home,"HTTPS veto kept current page");
                    wb.Navigate(new Uri(home,"/next"));
                    Until(()=>current.AbsolutePath=="/next" && wb.ReadyState==WebBrowserReadyState.Complete,"next");
                    Console.Error.WriteLine("PASS original navigation, HTTP and HTTPS veto, same-site recovery");
                    // Follow the real viewer's hidden-tab path, without a Chrome desktop.
                    using (var viewer=new Viewer(handle,false,home))
                    {
                        var control=(LegacyBrowser)viewer.Controls[0];
                        int vetoes=0;
                        var preflight=control.Before;
                        control.Before=(raw,top)=>{
                            bool allowed=preflight(raw,top);
                            if (!allowed) vetoes++;
                            return allowed;
                        };
                        var messages=new List<string>();
                        Action<string,bool> callback=control.Completed;
                        control.Completed=(raw,top)=>{callback(raw,top);if(top)messages.Add(raw);};
                        viewer.Start(new Command { type="open",navigation=true,visible=false });
                        Until(()=>messages.Count>0 && control.ReadyState==WebBrowserReadyState.Complete,"hidden viewer");
                        Check(!viewer.Visible && !control.Covered && control.Hooked,"hidden host");
                        Check(!viewer.ScreenWatchEnabled,"background tab starts without full-screen polling");
                        viewer.Receive(new Command {type="fullscreen"});
                        Check(!viewer.Fullscreen && !viewer.Visible,"background viewer cannot enter full screen");
                        const string form="Content-Type: application/x-www-form-urlencoded\r\n";
                        var data=System.Text.Encoding.ASCII.GetBytes("example=local");
                        control.Navigate(new Uri(other,"/unapproved"),null,data,form);
                        Until(()=>vetoes>0,"veto POST");
                        control.Navigate(new Uri(home,"/submit"),null,data,form);
                        Until(()=>control.CurrentSite.AbsolutePath=="/submit" && control.ReadyState==WebBrowserReadyState.Complete,"local POST");
                        int before=messages.Count;
                        int count=vetoes;
                        control.Navigate(new Uri(other,"/unapproved"));
                        Until(()=>vetoes>count,"veto in viewer");
                        control.Navigate(new Uri(home,"/next"));
                        Until(()=>messages.Count>before && control.CurrentSite.AbsolutePath=="/next","viewer same origin");
                        Check(!control.Covered,"recovery");
                        control.Navigate(new Uri(home,"/redirect"));
                        Until(()=>control.Covered || vetoes>count+1,"server redirect");
                        if (control.Covered)
                        {
                            Until(()=>control.Url!=null && control.Url.AbsoluteUri=="about:blank","unload blocked page");
                            Check(!control.Before(home.AbsoluteUri,true),"covered view requires user reload");
                        }
                        viewer.Receive(new Command {type="reload"});
                        Until(()=>!control.Covered && control.CurrentSite.AbsolutePath=="/" && control.ReadyState==WebBrowserReadyState.Complete,"reload after redirect");
                        Console.Error.WriteLine("PASS real hidden viewer: navigation, redirect handling, reload");
                        if (args.Length==3 && args[2]=="fullscreen") CheckFullscreen(parent,viewer,control);
                    }
                }
                return 0;
            }
            catch (Exception e) {Console.Error.WriteLine(e); return 1;}
        }
    }
}
