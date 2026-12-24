// Draw one page with the Windows WebBrowser control and save it as an opaque PNG for tests/store.cjs.
// The control is never shown. OleDraw asks it to paint into a bitmap, so the desktop is not read.
//
//   StoreCapture.exe <loopback proxy port> <width> <height> <url> <output.png>
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal static class StoreCapture
{
    [StructLayout(LayoutKind.Sequential)]
    struct ProxyInfo { public int Access; public IntPtr Proxy, Bypass; }

    [StructLayout(LayoutKind.Sequential)]
    struct Bounds { public int Left, Top, Right, Bottom; }

    [DllImport("urlmon.dll")]
    static extern int UrlMkSetSessionOption(int option, ref ProxyInfo value, int size, int reserved);

    [DllImport("ole32.dll")]
    static extern int OleDraw([MarshalAs(UnmanagedType.IUnknown)] object source, int aspect, IntPtr target, ref Bounds bounds);

    // This applies to the current process only. Windows proxy settings stay as they are.
    static void UseProxy(int port)
    {
        const int INTERNET_OPTION_PROXY=38, INTERNET_OPEN_TYPE_PROXY=3;
        var info=new ProxyInfo {Access=INTERNET_OPEN_TYPE_PROXY,Proxy=Marshal.StringToHGlobalAnsi("127.0.0.1:"+port)};
        Marshal.ThrowExceptionForHR(UrlMkSetSessionOption(INTERNET_OPTION_PROXY,ref info,Marshal.SizeOf(info),0));
        Marshal.FreeHGlobal(info.Proxy);
    }

    static object Read(object source, string name)
    {
        return source.GetType().InvokeMember(name,BindingFlags.GetProperty,null,source,null);
    }

    static int Number(object source, string name)
    {
        return Convert.ToInt32(Read(source,name),CultureInfo.InvariantCulture);
    }

    static void Draw(WebBrowser browser, Size size, string file)
    {
        using (var bitmap=new Bitmap(size.Width,size.Height,PixelFormat.Format24bppRgb))
        {
            using (Graphics graphics=Graphics.FromImage(bitmap))
            {
                IntPtr target=graphics.GetHdc();
                try
                {
                    var bounds=new Bounds {Right=size.Width,Bottom=size.Height};
                    Marshal.ThrowExceptionForHR(OleDraw(browser.ActiveXInstance,1,target,ref bounds));
                }
                finally { graphics.ReleaseHdc(target); }
            }
            bitmap.Save(file,ImageFormat.Png);
        }
    }

    [STAThread]
    static int Main(string[] args)
    {
        try { return Run(args); }
        catch (Exception error) { Console.Error.WriteLine(error.GetType().Name+" "+error.Message); return 1; }
    }

    static int Run(string[] args)
    {
        Application.EnableVisualStyles();
        UseProxy(int.Parse(args[0],CultureInfo.InvariantCulture));
        var size=new Size(int.Parse(args[1],CultureInfo.InvariantCulture),int.Parse(args[2],CultureInfo.InvariantCulture));
        var address=new Uri(args[3]);
        Exception failure=null;
        // These options match Configure in host/Viewer.cs.
        using (var browser=new WebBrowser {Size=size,AllowWebBrowserDrop=false,IsWebBrowserContextMenuEnabled=false,ScriptErrorsSuppressed=true})
        using (var poll=new Timer {Interval=100})
        {
            var clock=Stopwatch.StartNew();
            int settled=0;
            poll.Tick += (sender,e) =>
            {
                try
                {
                    HtmlDocument page=browser.ReadyState==WebBrowserReadyState.Complete ? browser.Document : null;
                    HtmlElementCollection roots=page==null ? null : page.GetElementsByTagName("html");
                    HtmlElement root=roots!=null && roots.Count==1 ? roots[0] : null;
                    if (root!=null && root.GetAttribute("data-error").Length>0) throw new Exception("Script error, "+root.GetAttribute("data-error"));
                    if (root==null || root.GetAttribute("data-ready").Length==0)
                    {
                        if (clock.ElapsedMilliseconds>20000) throw new TimeoutException("The page did not finish loading");
                        return;
                    }
                    if (++settled<4) return;
                    poll.Stop();
                    Draw(browser,size,args[4]);
                    object document=page.DomDocument, element=Read(document,"documentElement"), body=Read(document,"body");
                    Console.WriteLine(new JavaScriptSerializer().Serialize(new {
                        mode=Number(document,"documentMode"),url=browser.Url.AbsoluteUri,title=page.Title,ready=root.GetAttribute("data-ready"),
                        version=browser.Version.ToString(),
                        width=Number(element,"clientWidth"),height=Number(element,"clientHeight"),
                        contentWidth=Math.Max(Number(element,"scrollWidth"),Number(body,"scrollWidth")),
                        contentHeight=Math.Max(Number(element,"scrollHeight"),Number(body,"scrollHeight"))}));
                    Application.ExitThread();
                }
                catch (Exception error) { failure=error; poll.Stop(); Application.ExitThread(); }
            };
            browser.Navigate(address);
            poll.Start();
            Application.Run();
        }
        if (failure!=null) throw failure;
        return 0;
    }
}
