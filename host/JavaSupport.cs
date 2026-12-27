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
        const int MaxValue=256, MimeLimit=128;
        const RegexOptions Plain=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;

        // Every Java Plug-in registers the first class ID. The second one means "latest version".
        static readonly string[] Plugins={
            "{8AD9C840-044E-11D1-B3E9-00805F499D93}","{CAFEEFAC-FFFF-FFFF-FFFF-ABCDEFFEDCBA}"};

        static Lazy<Regex> Pattern(string expression)
        {
            return new Lazy<Regex>(()=>new Regex(expression,Plain));
        }

        // DEC7 is the Java Deployment Toolkit. Pages use it to look up Java versions
        // and it does not embed an applet.
        static readonly Lazy<Regex> PluginClass=Pattern(@"^clsid:\s*\{?(?:8AD9C840-044E-11D1-B3E9-00805F499D93|"+
            @"CAFEEFAC-(?!DEC7-)[0-9A-F]{4}-[0-9A-F]{4}-[0-9A-F]{4}-ABCDEFFEDCB[A-C])\}?\z");
        static readonly Lazy<Regex> AppletType=Pattern(@"^application/x-java-(?:applet|bean)\s*(?:;|\z)");
        static readonly Lazy<Regex> AppletParam=Pattern(@"^(?:java_)?code\z|^jnlp_href\z");
        static readonly Lazy<Regex> LocalPath=Pattern(@"^[a-z]:\\[^<>:""/|?*\x00-\x1f]+\z");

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

        sealed class Budget
        {
            internal int Elements=MaxElements, Frames=MaxFrames;
            internal bool Found;
            internal Guid? Required;
        }

        // Call on the browser's UI thread after the document has loaded.
        // Returns null without an applet, otherwise Missing, Registered or Unknown.
        internal static string Detect(HtmlDocument document)
        {
            return Detect(document,Installed);
        }

        internal static string Detect(HtmlDocument document,Func<Guid?,string> installed)
        {
            if (document==null) return null;
            var budget=new Budget();
            try { Scan(document,0,budget); }
            catch (Exception) { } // Keep earlier matches if a frame disappears.
            if (!budget.Found) return null;
            try { return installed(budget.Required); }
            catch (Exception) { return Unknown; }
        }

        // A generic applet can be fallback markup for a versioned object.
        // Within the same traversal limits, prefer the first explicit version.
        static void Scan(HtmlDocument document,int depth,Budget budget)
        {
            foreach (string tag in new[]{"applet","object","embed"})
            {
                // Once we have a generic match, only an object can change the
                // result. Save the remaining visits for those, even in frames.
                bool canSpecifyVersion=tag=="object";
                if (budget.Found && !canSpecifyVersion) continue;
                // The page can change or unload an element at any time. Skip what cannot be read.
                try
                {
                    HtmlElementCollection found=document.GetElementsByTagName(tag);
                    int count=found.Count;
                    for (int i=0;i<count && budget.Elements>0;i++)
                    {
                        budget.Elements--;
                        try
                        {
                            if (!IsApplet(tag,found[i],budget)) continue;
                            budget.Found=true;
                            if (budget.Required.HasValue) return;
                            if (!canSpecifyVersion) break;
                        }
                        catch (Exception) { }
                    }
                }
                catch (Exception) { }
                // All tags and frames share this limit. No later match can be inspected.
                if (budget.Elements<=0) return;
            }
            if (depth>=MaxDepth || budget.Frames<=0) return;
            HtmlWindowCollection frames=document.Window.Frames;
            int total=frames.Count;
            for (int i=0;i<total && budget.Frames>0;i++)
            {
                budget.Frames--;
                // Windows refuses access to a frame from another origin. Respect that.
                try
                {
                    HtmlDocument inner=frames[i].Document;
                    if (inner!=null) Scan(inner,depth+1,budget);
                    if (budget.Required.HasValue) return;
                }
                catch (Exception) { }
                if (budget.Elements<=0) return;
            }
        }

        static bool IsApplet(string tag,HtmlElement element,Budget budget)
        {
            if (tag=="applet")
            {
                // An empty tag embeds nothing. Never read the "object" property, which is the control.
                if (Read(element,"code")!="" || Read(element,"archive")!="") return true;
                if (budget.Elements<=0) return false;
                HtmlElementCollection list=element.GetElementsByTagName("param");
                int count=list.Count;
                for (int i=0;i<count && budget.Elements>0;i++)
                {
                    budget.Elements--;
                    if (AppletParam.Value.IsMatch(Read(list[i],"name"))) return true;
                }
                return false;
            }
            string cls=tag=="object" ? Read(element,"classid") : "";
            if (cls==null) return false;
            if (cls=="") return !budget.Found && IsApplet("",Read(element,"type"));
            if (!IsApplet(cls,"")) return false;
            // Only an allowlisted Java CLSID can become a registry key. Keep
            // the two generic IDs on the existing shared registration path.
            Guid? required=null;
            if (cls.StartsWith("clsid:",StringComparison.OrdinalIgnoreCase))
            {
                Guid id;
                if (!Guid.TryParse(cls.Substring(6),out id)) return false;
                if (Array.IndexOf(Plugins,id.ToString("B").ToUpperInvariant())<0) required=id;
            }
            if (budget.Found && !required.HasValue) return false;
            // As before, skip a candidate if its type can no longer be read.
            Read(element,"type");
            budget.Required=required;
            return true;
        }

        // A class ID decides which control loads, whatever type the tag claims.
        internal static bool IsApplet(string classid,string type)
        {
            if (classid!="")
                return PluginClass.Value.IsMatch(classid) || classid.StartsWith("java:",StringComparison.OrdinalIgnoreCase);
            return AppletType.Value.IsMatch(type);
        }

        static string Read(HtmlElement element,string name)
        {
            IAttribute node=((IElement)element.DomElement).GetAttributeNode(name);
            string value=node==null ? null : node.GetValue() as string;
            if (value==null) return "";
            // MSHTML can expose just the first 128 chars of an object/embed
            // type. Without a semicolon the end of the token is unconfirmed.
            if (name=="type" && value.Length>=MimeLimit && value.IndexOf(';',0,MimeLimit)<0) return "";
            if (value.Length<=MaxValue) return value.Trim();
            // A cut-off class ID must also block fallback to the MIME type.
            if (name=="classid") return null;
            // Trimming a prefix can turn "code   ...other" into "code".
            if (name=="name") return "";
            return value.Substring(0,MaxValue).Trim();
        }

        static string Installed(Guid? required)
        {
            using (RegistryKey classes=OpenClasses())
                return Registration(id=>Server(classes,id),OnDisk,required);
        }

        // The viewer is a 32-bit process, so a 64-bit Java installation cannot help it.
        // HKEY_CLASSES_ROOT merges user and machine entries in the same way as COM.
        internal static RegistryKey OpenClasses()
        {
            return RegistryKey.OpenBaseKey(RegistryHive.ClassesRoot,RegistryView.Registry32);
        }

        internal static string Registration(Func<string,string> server,Func<string,bool?> onDisk,Guid? required=null)
        {
            bool unclear=false;
            foreach (string id in required.HasValue ? new[]{required.Value.ToString("B").ToUpperInvariant()} : Plugins)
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
            if (path.Length>=260 || !LocalPath.Value.IsMatch(path)) return null;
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
