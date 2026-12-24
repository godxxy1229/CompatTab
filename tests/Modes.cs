using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace CompatTab
{
    // The process owns this temporary hive. Never change the real user's
    // emulation values, their Chrome registrations or the installed viewer.
    internal static class ModeCheck
    {
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegLoadAppKey(string file, out SafeRegistryHandle key, int access, int options, int reserved);
        [DllImport("advapi32.dll")]
        static extern int RegOverridePredefKey(IntPtr root, IntPtr key);

        static void Check(bool ok, string label)
        {
            if (!ok) throw new Exception(label);
        }

        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                var home = new Uri(args[0]);
                Check(home.Scheme=="http" && home.Host=="127.0.0.1", "Only the local fixture is allowed.");
                int n = Int32.Parse(args[1]);
                Check(Profiles.Current==n, "profile name");
                string folder = AppDomain.CurrentDomain.BaseDirectory;
                string hive = Path.Combine(folder,"test-"+n+".hiv");
                SafeRegistryHandle handle;
                Check(RegLoadAppKey(hive, out handle, 0xF003F, 0, 0)==0, "test hive");
                using (var root=RegistryKey.FromHandle(handle))
                {
                    using (var key=root.CreateSubKey(@"Software\Microsoft\Internet Explorer\Main\FeatureControl\FEATURE_BROWSER_EMULATION"))
                    {
                        key.SetValue("CompatTab.exe",11001);
                        foreach (int m in ModeProfiles.Modes)
                        {
                            string host=ModeProfiles.HostName(m);
                            using (var h=root.CreateSubKey(@"Software\Google\Chrome\NativeMessagingHosts\"+host))
                                h.SetValue("",Path.Combine(folder,host+".json"));
                            key.SetValue(ModeProfiles.FileName(m),ModeProfiles.Emulation(m));
                        }
                        Check(Profiles.Available(root,folder).SequenceEqual(ModeProfiles.Modes),"catalog");
                        key.SetValue("CompatTabIE8.exe",11001);
                        Check(!Profiles.Available(root,folder).Contains(8),"wrong value");
                        key.SetValue("CompatTabIE8.exe",8888);
                    }
                    using (var stream=new MemoryStream())
                    {
                        Strings.SetLanguage("ko");
                        var address=new Uri(home,"/path?q=test#sample");
                        Profiles.WriteSelection(stream,address);
                        stream.Position=0;
                        Check(Protocol.Read(stream).locale=="ko" && Protocol.Read(stream).target==address,"window handoff");
                    }
                    IntPtr currentUser=new IntPtr(unchecked((int)0x80000001));
                    Check(RegOverridePredefKey(currentUser,handle.DangerousGetHandle())==0,"isolate user settings");
                    try
                    {
                        Check(Profiles.Available().Length==5,"isolated HKCU");
                        Run(home);
                    }
                    finally { RegOverridePredefKey(currentUser,IntPtr.Zero); }
                }
                return 0;
            }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }

        static void Run(Uri home)
        {
            using (var parent=new Form())
            using (var viewer=new Viewer(parent.Handle,false,home))
            {
                var web=(LegacyBrowser)viewer.Controls[0];
                viewer.Start(new Command {type="open",visible=false,navigation=true});
                foreach (string path in new[]{"standard","meta8","header9","again"})
                {
                    var next=new Uri(home,path);
                    if (next!=home) web.Navigate(next);
                    var timer=Stopwatch.StartNew();
                    do {
                        Application.DoEvents();
                        Check(timer.ElapsedMilliseconds<10000,"document timed out");
                        Thread.Sleep(10);
                    } while (web.Url!=next || web.ReadyState!=WebBrowserReadyState.Complete ||
                             web.Document==null || web.Document.GetElementById(path)==null);
                    Check(!viewer.Visible && web.Hooked && !web.Covered,"viewer state");
                    Console.Error.WriteLine("{0} {1} {2}",Profiles.Current,path,web.DocumentTitle);
                }
                viewer.Close();
            }
        }
    }
}
