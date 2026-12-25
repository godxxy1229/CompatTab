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
            parent.Text="CompatTab · Test";
            parent.ClientSize=new System.Drawing.Size(800,540);
            parent.Show();
            var layout=new Command {type="layout",visible=true,width=parent.ClientSize.Width,
                height=parent.ClientSize.Height,bar=48};
            System.Drawing.Rectangle area;
            Check(Native.IsWindowVisible(parent.Handle) && WindowFinder.IsViewerTab(parent.Handle) &&
                WindowFinder.GetContentRect(parent.Handle,layout,out area),"test parent and geometry");
            viewer.Receive(layout);
            Until(()=>viewer.Visible,"attached viewer");
            Check(viewer.ScreenWatchEnabled,"visible tab watches for full screen");
            var before=viewer.Bounds;
            object document=control.Document.DomDocument;
            IntPtr handle=control.Handle;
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
            before=viewer.Bounds;
            viewer.WindowState=FormWindowState.Maximized;
            Check(Key(viewer,control,Keys.F11) && viewer.Fullscreen,"detached F11");
            Check(Key(viewer,control,Keys.F11) && !viewer.Fullscreen &&
                viewer.WindowState==FormWindowState.Maximized && viewer.RestoreBounds==before,"maximized restore");
            Console.Error.WriteLine("PASS attached and detached full screen, Escape, repeat, tab switching, maximized restore");
        }

        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                var home=new Uri(args[0]);
                var other=new Uri(args[1]);
                Check(home.IsLoopback && other.IsLoopback,"loopback only");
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
