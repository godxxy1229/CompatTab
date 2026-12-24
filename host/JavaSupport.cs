using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CompatTab
{
    // Tells the user why a Java applet stays blank. It only looks at the tags that
    // embed an applet and at the 32-bit plug-in registration. It never loads the
    // control, starts Java, changes the page or connects to anything. Callers get
    // one of three fixed words, so no address, path or version can leave this class.
    internal static class JavaSupport
    {
        internal const string Missing="missing", Registered="registered", Unknown="unknown";
        internal const int MaxElements=256, MaxFrames=16, MaxDepth=4;
        const int MaxValue=256;
        const RegexOptions Plain=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;

        // Every Java Plug-in registers the first class ID. The second one means "latest version".
        static readonly string[] Plugins={
            "{8AD9C840-044E-11D1-B3E9-00805F499D93}","{CAFEEFAC-FFFF-FFFF-FFFF-ABCDEFFEDCBA}"};

        // DEC7 is the Java Deployment Toolkit. Pages use it to look up Java versions
        // and it does not embed an applet.
        static readonly Regex PluginClass=new Regex(@"^clsid:\s*\{?(?:8AD9C840-044E-11D1-B3E9-00805F499D93|"+
            @"CAFEEFAC-(?!DEC7-)[0-9A-F]{4}-[0-9A-F]{4}-[0-9A-F]{4}-ABCDEFFEDCB[A-C])\}?\z",Plain);
        static readonly Regex AppletType=new Regex(@"^application/x-java-(?:applet|bean)\s*(?:;|\z)",Plain);
        static readonly Regex AppletParam=new Regex(@"^(?:java_)?code\z|^jnlp_href\z",Plain);
        static readonly Regex LocalPath=new Regex(@"^[a-z]:\\[^<>:""/|?*\x00-\x1f]+\z",Plain);

        // The start of IHTMLElement4 and IHTMLDOMAttribute, in vtable order. The attribute node
        // holds the value written in the page. getAttribute never returns the type of an embed tag.
        // Late binding would look names up through IDispatch, where a page script or a loaded
        // control can supply its own answer.
        [ComImport,Guid("3050F80F-98B5-11CF-BB82-00AA00BDCE0B"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
        interface IElement
        {
            void SetMouseWheel([MarshalAs(UnmanagedType.Struct)] object value);
            [return: MarshalAs(UnmanagedType.Struct)] object GetMouseWheel();
            void Normalize();
            IAttribute GetAttributeNode([MarshalAs(UnmanagedType.BStr)] string name);
        }

        [ComImport,Guid("3050F4B0-98B5-11CF-BB82-00AA00BDCE0B"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
        interface IAttribute
        {
            [return: MarshalAs(UnmanagedType.BStr)] string GetName();
            void SetValue([MarshalAs(UnmanagedType.Struct)] object value);
            [return: MarshalAs(UnmanagedType.Struct)] object GetValue();
        }

        sealed class Budget { internal int Elements=MaxElements, Frames=MaxFrames; }

        // Call on the browser's UI thread after the document has loaded.
        // Returns null without an applet, otherwise Missing, Registered or Unknown.
        internal static string Detect(HtmlDocument document)
        {
            return Detect(document,Installed);
        }

        internal static string Detect(HtmlDocument document,Func<string> installed)
        {
            try { if (document==null || !Scan(document,0,new Budget())) return null; }
            catch (Exception) { return null; }
            try { return installed(); }
            catch (Exception) { return Unknown; }
        }

        static bool Scan(HtmlDocument document,int depth,Budget budget)
        {
            foreach (string tag in new[]{"applet","object","embed"})
            {
                // The page can change or unload an element at any time. Skip what cannot be read.
                try
                {
                    HtmlElementCollection found=document.GetElementsByTagName(tag);
                    int count=found.Count;
                    for (int i=0;i<count && budget.Elements-->0;i++)
                    {
                        try { if (IsApplet(tag,found[i],budget)) return true; }
                        catch (Exception) { }
                    }
                }
                catch (Exception) { }
            }
            if (depth>=MaxDepth) return false;
            HtmlWindowCollection frames=document.Window.Frames;
            int total=frames.Count;
            for (int i=0;i<total && budget.Frames-->0;i++)
            {
                // Windows refuses access to a frame from another origin. Respect that.
                try
                {
                    HtmlDocument inner=frames[i].Document;
                    if (inner!=null && Scan(inner,depth+1,budget)) return true;
                }
                catch (Exception) { }
            }
            return false;
        }

        static bool IsApplet(string tag,HtmlElement element,Budget budget)
        {
            if (tag=="applet")
            {
                // An empty tag embeds nothing. Never read the "object" property, which is the control.
                if (Read(element,"code")!="" || Read(element,"archive")!="") return true;
                HtmlElementCollection list=element.GetElementsByTagName("param");
                int count=list.Count;
                for (int i=0;i<count && budget.Elements-->0;i++)
                    if (AppletParam.IsMatch(Read(list[i],"name"))) return true;
                return false;
            }
            return IsApplet(tag=="object" ? Read(element,"classid") : "",Read(element,"type"));
        }

        // A class ID decides which control loads, whatever type the tag claims.
        internal static bool IsApplet(string classid,string type)
        {
            if (classid!="")
                return PluginClass.IsMatch(classid) || classid.StartsWith("java:",StringComparison.OrdinalIgnoreCase);
            return AppletType.IsMatch(type);
        }

        static string Read(HtmlElement element,string name)
        {
            IAttribute node=((IElement)element.DomElement).GetAttributeNode(name);
            string value=node==null ? null : node.GetValue() as string;
            if (value==null) return "";
            return (value.Length>MaxValue ? value.Substring(0,MaxValue) : value).Trim();
        }

        static string Installed()
        {
            using (RegistryKey classes=OpenClasses())
                return Registration(id=>Server(classes,id),OnDisk);
        }

        // The viewer is a 32-bit process, so a 64-bit Java installation cannot help it.
        // HKEY_CLASSES_ROOT merges user and machine entries in the same way as COM.
        internal static RegistryKey OpenClasses()
        {
            return RegistryKey.OpenBaseKey(RegistryHive.ClassesRoot,RegistryView.Registry32);
        }

        internal static string Registration(Func<string,string> server,Func<string,bool?> onDisk)
        {
            bool unclear=false;
            foreach (string id in Plugins)
            {
                try
                {
                    string path=server(id);
                    if (path==null) continue;
                    bool? found=onDisk(path);
                    if (found==true) return Registered;
                    if (found==null) unclear=true;
                }
                catch (Exception) { unclear=true; }
            }
            return unclear ? Unknown : Missing;
        }

        // Null means that the class is not registered. An incomplete entry gives an empty path.
        internal static string Server(RegistryKey classes,string id)
        {
            using (RegistryKey entry=classes.OpenSubKey(@"CLSID\"+id))
            {
                if (entry==null) return null;
                using (RegistryKey server=entry.OpenSubKey("InprocServer32"))
                    return server==null ? "" : server.GetValue("") as string ?? "";
            }
        }

        // An uninstaller can leave its registry entry behind, which counts as no file.
        // Null means that the path cannot be judged. Network locations are never contacted.
        internal static bool? OnDisk(string path)
        {
            path=path.Trim();
            if (path.Length>1 && path[0]=='"' && path[path.Length-1]=='"') path=path.Substring(1,path.Length-2);
            if (path.Length>=260 || !LocalPath.IsMatch(path)) return null;
            DriveType drive=new DriveInfo(path.Substring(0,1)).DriveType;
            if (drive!=DriveType.Fixed && drive!=DriveType.Removable && drive!=DriveType.Ram) return null;
            try
            {
                // File.Exists would also report a file that may not be read as absent.
                if ((File.GetAttributes(path) & FileAttributes.Directory)!=0) return null;
                return true;
            }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
        }
    }
}
