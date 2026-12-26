using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace CompatTab
{
    // A Form on the viewer's own UI thread masks a real-world failure. After
    // a handle change an owned viewer can be visible but *behind* the browser.
    // The second process stands in for Chrome. No screenshots or real tabs.
    static class WindowStack
    {
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window,uint command);
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetWindowLong(IntPtr window,int index);

        public static int RunOwner()
        {
            using (var owner=new Form { Text="CompatTab · Local test",ClientSize=new Size(800,540),
                StartPosition=FormStartPosition.CenterScreen,BackColor=Color.White })
            using (var cover=new Form { Text="Other window",Size=new Size(200,200),
                StartPosition=FormStartPosition.Manual })
            {
                owner.Shown+=(s,e)=>{
                    Console.WriteLine(owner.Handle);
                    var reader=new Thread(()=>{
                        for (;;) {
                            string request=Console.ReadLine();
                            if (request==null) { owner.BeginInvoke(new Action(owner.Close)); return; }
                            bool overlap=request=="overlap";
                            owner.BeginInvoke(new Action(()=>{
                                cover.Hide();
                                owner.Activate();
                                owner.BringToFront();
                                if (overlap) {
                                    cover.Location=owner.PointToScreen(new Point(20,160));
                                    cover.Show();
                                    cover.BringToFront();
                                }
                                Console.WriteLine(overlap ? cover.Handle : IntPtr.Zero);
                            }));
                        }
                    });
                    reader.IsBackground=true;
                    reader.Start();
                };
                Application.Run(owner);
            }
            return 0;
        }

        static IntPtr ReadHandle(Process owner)
        {
            // The owner's activation can synchronously message this UI thread.
            var read=owner.StandardOutput.ReadLineAsync();
            Wait(()=>read.IsCompleted,"owner response");
            return new IntPtr(Int32.Parse(read.Result));
        }

        static void Wait(Func<bool> ready,string label)
        {
            var timer=Stopwatch.StartNew();
            while (!ready()) {
                Application.DoEvents();
                if (timer.ElapsedMilliseconds>4000) throw new Exception("Window stacking: "+label);
                Thread.Sleep(10);
            }
        }

        static IntPtr RootAt(Point point)
        {
            return Native.GetAncestor(WindowFromPoint(point),Native.GA_ROOT);
        }

        public static void Verify(Uri home)
        {
            const uint Owner=4;
            const int ExtendedStyle=-20, Topmost=8;
            var start=new ProcessStartInfo(Application.ExecutablePath,"--test-owner") {
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true };
            using (var process=Process.Start(start)) {
                try {
                    IntPtr owner=ReadHandle(process);
                    var layout=new Command {type="layout",visible=true,navigation=true,width=800,height=540,bar=48};
                    using (var viewer=new Viewer(owner,false,home)) {
                        var web=(LegacyBrowser)viewer.Controls[0];
                        viewer.Start(layout);
                        Wait(()=>web.Document!=null && web.Document.GetElementById("draft")!=null &&
                            web.ReadyState==WebBrowserReadyState.Complete,"local document");
                        object document=web.Document.DomDocument;
                        Point middle=viewer.PointToScreen(new Point(400,240));
                        Point side=viewer.PointToScreen(new Point(110,220));
                        for (int pass=0;pass<3;pass++) {
                            viewer.Receive(new Command {type="detach"});
                            if (!viewer.Visible || !viewer.ShowInTaskbar) throw new Exception("Viewer did not detach");
                            if (pass==1) viewer.WindowState=FormWindowState.Maximized;
                            if (pass==2) viewer.WindowState=FormWindowState.Minimized;
                            // Drain the first Show's posted activation before simulating
                            // a click on the other process. Only arrange the test windows
                            // before the command, never after returning the viewer.
                            Application.DoEvents();
                            if (pass!=2) viewer.SendToBack();
                            process.StandardInput.WriteLine(pass==2 ? "overlap" : "raise");
                            IntPtr cover=ReadHandle(process);
                            Wait(()=>RootAt(middle)==owner && (cover==IntPtr.Zero || RootAt(side)==cover),
                                "bring the test owner in front of the detached viewer");
                            viewer.Receive(new Command {type="attach"});
                            // Check before reactivating or resizing anything: either
                            // operation can fix a bad return and hide the regression.
                            Wait(()=>viewer.Visible && !viewer.ShowInTaskbar && GetWindow(viewer.Handle,Owner)==owner &&
                                RootAt(middle)==viewer.Handle,"viewer stayed behind the owner on return "+pass);
                            if ((GetWindowLong(viewer.Handle,ExtendedStyle)&Topmost)!=0 ||
                                (cover!=IntPtr.Zero && RootAt(side)!=cover) ||
                                !Object.ReferenceEquals(document,web.Document.DomDocument))
                                throw new Exception("Return changed the desktop order or reloaded the document");
                        }
                        viewer.Close();
                    }
                    Console.Error.WriteLine("PASS cross-process return above owner, below another app, original IE document");
                }
                finally {
                    process.StandardInput.Close();
                    Wait(()=>process.HasExited,"test owner exit");
                }
            }
        }
    }
}
