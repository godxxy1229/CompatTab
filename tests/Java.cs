using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace CompatTab
{
    // A WebOC for inert markup. MSHTML asks the site for ambient property -5512 and
    // then leaves scripts, Java, ActiveX and every download switched off.
    [ComVisible(true)]
    public class InertBrowser : WebBrowser
    {
        internal int Asked;

        [ComVisible(true)]
        protected class InertSite : WebBrowserSite, IReflect
        {
            const int NoScripts=0x80, NoJava=0x100, NoRunActiveX=0x200, NoDownloadActiveX=0x400,
                ForceOffline=0x10000000, NoClientPull=0x20000000, Silent=0x40000000;
            readonly InertBrowser browser;
            public InertSite(InertBrowser browser) : base(browser) { this.browser=browser; }
            public object InvokeMember(string name,BindingFlags flags,Binder binder,object target,object[] args,
                ParameterModifier[] modifiers,CultureInfo culture,string[] names)
            {
                if (name!="[DISPID=-5512]") throw new MissingMemberException();
                browser.Asked++;
                return NoScripts|NoJava|NoRunActiveX|NoDownloadActiveX|ForceOffline|NoClientPull|Silent;
            }
            public Type UnderlyingSystemType { get { return typeof(InertSite); } }
            public FieldInfo GetField(string name,BindingFlags flags) { return null; }
            public FieldInfo[] GetFields(BindingFlags flags) { return new FieldInfo[0]; }
            public MemberInfo[] GetMember(string name,BindingFlags flags) { return new MemberInfo[0]; }
            public MemberInfo[] GetMembers(BindingFlags flags) { return new MemberInfo[0]; }
            public MethodInfo GetMethod(string name,BindingFlags flags) { return null; }
            public MethodInfo GetMethod(string name,BindingFlags flags,Binder binder,Type[] types,ParameterModifier[] modifiers) { return null; }
            public MethodInfo[] GetMethods(BindingFlags flags) { return new MethodInfo[0]; }
            public PropertyInfo[] GetProperties(BindingFlags flags) { return new PropertyInfo[0]; }
            public PropertyInfo GetProperty(string name,BindingFlags flags) { return null; }
            public PropertyInfo GetProperty(string name,BindingFlags flags,Binder binder,Type type,Type[] types,ParameterModifier[] modifiers) { return null; }
        }

        protected override WebBrowserSiteBase CreateWebBrowserSiteBase() { return new InertSite(this); }
    }

    static class JavaCheck
    {
        const string Dynamic="8AD9C840-044E-11D1-B3E9-00805F499D93", Latest="CAFEEFAC-FFFF-FFFF-FFFF-ABCDEFFEDCBA";
        [DllImport("advapi32.dll",CharSet=CharSet.Unicode)]
        static extern int RegLoadAppKey(string file,out SafeRegistryHandle key,int access,int options,int reserved);

        static int count, failures;
        static void Check(bool ok,string name)
        {
            count++;
            if (!ok) { failures++; Console.WriteLine("FAIL "+name); }
        }

        static void Same(string expected,string actual,string name)
        {
            Check(expected==actual,name+" (expected "+(expected ?? "null")+", got "+(actual ?? "null")+")");
        }

        static void Load(InertBrowser browser,string mode,string body,string root="body")
        {
            bool done=false;
            WebBrowserDocumentCompletedEventHandler handler=(s,e)=>done=true;
            browser.DocumentCompleted+=handler;
            browser.DocumentText=(mode=="5" ? "" : "<!doctype html>")+"<html><head>"+
                "<meta http-equiv=\"X-UA-Compatible\" content=\"IE="+mode+"\"><title>Inert</title>"+
                "<script>document.title='Script ran';</script></head><"+root+">"+body+"</"+root.Split(' ')[0]+"></html>";
            var watch=Stopwatch.StartNew();
            while (!done || browser.ReadyState!=WebBrowserReadyState.Complete)
            {
                Application.DoEvents();
                if (watch.ElapsedMilliseconds>8000) throw new Exception("Timed out loading inert markup");
                Thread.Sleep(2);
            }
            browser.DocumentCompleted-=handler;
        }

        static int Mode(HtmlDocument document)
        {
            object raw=document.DomDocument;
            return Convert.ToInt32(raw.GetType().InvokeMember("documentMode",BindingFlags.GetProperty,null,raw,null),CultureInfo.InvariantCulture);
        }

        static string Object(string attributes) { return "<object "+attributes+" width=10 height=10></object>"; }

        static void Markup(InertBrowser browser)
        {
            var applets=new[]{
                "<applet code='Main.class' width=10 height=10></applet>",
                "<APPLET CODE=Main.class ARCHIVE=a.jar></APPLET>",
                "<applet archive='a.jar'></applet>",
                "<applet width=10 height=10><param name='jnlp_href' value='a.jnlp'></applet>",
                Object("classid='clsid:"+Dynamic+"'"),
                Object("classid='CLSID:"+Dynamic.ToLowerInvariant()+"'"),
                Object("classid='clsid:CAFEEFAC-0018-0000-0000-ABCDEFFEDCBA'"),
                Object("classid='clsid:CAFEEFAC-0015-0000-FFFF-ABCDEFFEDCBA'"),
                Object("classid='clsid:"+Latest+"'"),
                Object("type='application/x-java-applet'"),
                Object("type='application/x-java-applet;version=1.6'"),
                Object("type='Application/X-Java-Bean'"),
                "<embed type='application/x-java-applet;jpi-version=1.6.0_10' code='Main.class'>",
                "<p>Text</p>"+Object("classid='clsid:D27CDB6E-AE6D-11CF-96B8-444553540000'")+"<div><applet code='Main.class'></applet></div>"
            };
            var others=new[]{
                "<p>&lt;applet code='Main.class'&gt; application/x-java-applet clsid:"+Dynamic+"</p>",
                "<!-- <applet code='Main.class'></applet> -->",
                "<textarea><applet code='Main.class'></applet></textarea>",
                "<script type='text/plain'><applet code='Main.class'></applet></script>",
                "<div class='applet' id='applet' title='clsid:"+Dynamic+"' code='Main.class'>applet</div>",
                "<a href='a.jar' type='application/x-java-applet'>Download</a>",
                "<applet></applet>",
                "<applet code='' archive=' '><param name='color' value='code'></applet>",
                Object("classid='clsid:CAFEEFAC-DEC7-0000-0000-ABCDEFFEDCBA'"),
                Object("type='application/java-deployment-toolkit'"),
                Object("type='application/x-java-jnlp-file'"),
                Object("type='application/x-java-applets'"),
                Object("classid='clsid:D27CDB6E-AE6D-11CF-96B8-444553540000'"),
                Object("classid='clsid:D27CDB6E-AE6D-11CF-96B8-444553540000' type='application/x-java-applet'"),
                Object("classid='clsid:8AD9C840-044E-11D1-B3E9-00805F499D94'"),
                Object("type='application/pdf'"),
                "<embed type='application/x-shockwave-flash' code='Main.class'>"
            };
            foreach (string mode in new[]{"5","7","8","9","10","11"})
            {
                foreach (string html in applets)
                {
                    Load(browser,mode,html);
                    string before=browser.Document.GetElementsByTagName("html")[0].OuterHtml;
                    Same("fake",JavaSupport.Detect(browser.Document,required=>"fake"),"IE "+mode+" applet "+html);
                    Check(before==browser.Document.GetElementsByTagName("html")[0].OuterHtml,"IE "+mode+" page unchanged");
                }
                foreach (string html in others)
                {
                    Load(browser,mode,html);
                    bool asked=false;
                    Same(null,JavaSupport.Detect(browser.Document,required=>{asked=true;return "fake";}),"IE "+mode+" other "+html);
                    Check(!asked,"IE "+mode+" registry is not read without an applet");
                }
                string incomplete="application/x-java-applet"+new string(' ',256)+"other";
                foreach (var markup in new[]{Object("type='"+incomplete+"'"),"<embed type='"+incomplete+"' />"})
                {
                    Load(browser,mode,markup);
                    Same(null,JavaSupport.Detect(browser.Document,required=>"unexpected"),"IE "+mode+" incomplete media type");
                }
                Same(mode,Mode(browser.Document).ToString(),"document mode");
                Check(browser.DocumentTitle=="Inert","IE "+mode+" scripts stay off");
            }
            Check(browser.Asked>0,"inert browser settings were requested");
            Console.WriteLine("PASS stage: {0} applet and {1} other samples in six document modes",applets.Length,others.Length);
        }

        static HtmlDocument Fill(HtmlDocument outer,int index,string html)
        {
            var watch=Stopwatch.StartNew();
            bool filled=false;
            while (true)
            {
                Application.DoEvents();
                HtmlDocument inner=outer.Window.Frames[index].Document;
                if (!filled && inner.Body!=null) { inner.Body.InnerHtml=html; filled=true; }
                if (filled && (!html.StartsWith("<iframe>") || inner.Window.Frames.Count>0)) return inner;
                if (watch.ElapsedMilliseconds>3000) throw new Exception("Timed out filling a frame");
                Thread.Sleep(2);
            }
        }

        static void VersionedObject(InertBrowser browser)
        {
            const string version="CAFEEFAC-0018-0000-0000-ABCDEFFEDCBA";
            string exact="{"+version+"}";
            string markup=Object("classid='CLSID:{"+version.ToLowerInvariant()+"}'");
            Load(browser,"11","<applet code='Main.class'></applet>"+markup);
            int reads=0;
            Same("missing",JavaSupport.Detect(browser.Document,required=>JavaSupport.Registration(id=>{
                reads++;
                Same(exact,id,"only the requested Java class is checked");
                return id==exact ? null : "generic.dll";
            },path=>true,required)),"generic registration cannot satisfy a pinned version");
            Check(reads==1,"one versioned registration lookup");
            Load(browser,"8",Object("classid='clsid:"+version+"'"));
            Same("registered",JavaSupport.Detect(browser.Document,required=>JavaSupport.Registration(
                id=>id==exact ? "exact.dll" : null,path=>true,required)),"exact registration alone");
            Same("unknown",JavaSupport.Detect(browser.Document,required=>JavaSupport.Registration(
                id=>{throw new SecurityException();},path=>true,required)),"unreadable versioned registration");
            foreach (string generic in new[]{Dynamic,Latest})
            {
                Load(browser,"11",Object("classid='clsid:"+generic+"'"));
                Same("generic",JavaSupport.Detect(browser.Document,required=>required.HasValue ? "specific" : "generic"),
                    "shared lookup for "+generic);
            }
            Load(browser,"11",Object("classid='clsid:"+version+@"\Other'"));
            Same(null,JavaSupport.Detect(browser.Document,required=>"unexpected"),"no lookup for a class with a path");

            Fallbacks((html,child)=>{
                Load(browser,"11",html);
                if (child!=null) Fill(browser.Document,0,child);
                return JavaSupport.Detect(browser.Document,required=>
                    required.HasValue ? required.Value.ToString("B").ToUpperInvariant() : "generic");
            });
        }

        // Supply a detector for the document and optional first frame so these
        // fixtures can also run on an in-memory DOM without a WebBrowser.
        static void Fallbacks(Func<string,string,string> detect)
        {
            const string version="CAFEEFAC-0016-0000-FFFF-ABCDEFFEDCBA", mime="application/x-java-applet";
            string pinned=Object("classid='clsid:"+version+"'"), exact="{"+version+"}";
            string applet="<applet>"+Repeat("<param name='color' value='red' />",11)+
                "<param name='java_code' value='Main.class' /></applet>";
            string many=Repeat(applet,20); // 260 visits if every fallback is inspected.
            Same(exact,detect(many+pinned,null),"repeated applet parameters cannot hide a versioned object");
            string embeds="<embed type='"+mime+"' />"+Repeat("<embed type='application/pdf' />",JavaSupport.MaxElements);
            Same(exact,detect(embeds+"<iframe></iframe>",many+pinned),"keep looking for a version across frames");

            string filler=Repeat(Object("type='application/pdf'"),JavaSupport.MaxElements-1);
            Same("generic",detect("<applet code='Main.class'></applet>"+filler+pinned,null),
                "a generic match does not reset the element limit");
            string padding=new string(' ',256);
            Same(null,detect(Object("type='"+mime+padding+"other'"),null),"truncated MIME token");
            Same(null,detect("<applet><param name='code"+padding+"other' value='x' /></applet>",null),
                "truncated parameter name");
            Same("generic",detect(Object("type='"+mime+";version=1.6;extra="+new string('x',300)+"'"),null),
                "complete MIME token with long parameters");
        }

        static void Limits(InertBrowser browser)
        {
            const string applet="<applet code='Main.class'></applet>", frame="<iframe></iframe>";
            Load(browser,"11",frame+frame);
            Same(null,JavaSupport.Detect(browser.Document,required=>"fake"),"empty frames");
            Fill(browser.Document,1,applet);
            Same("fake",JavaSupport.Detect(browser.Document,required=>"fake"),"applet in second frame");
            Load(browser,"5","<frame><frame>","frameset cols='*,*'");
            Fill(browser.Document,1,applet);
            Same("fake",JavaSupport.Detect(browser.Document,required=>"fake"),"applet in frameset");

            foreach (int depth in new[]{JavaSupport.MaxDepth,JavaSupport.MaxDepth+1})
            {
                Load(browser,"11",frame);
                HtmlDocument inner=browser.Document;
                for (int i=1;i<=depth;i++) inner=Fill(inner,0,i==depth ? applet : frame);
                Same(depth>JavaSupport.MaxDepth ? null : "fake",JavaSupport.Detect(browser.Document,required=>"fake"),"frame depth "+depth);
            }
            foreach (int index in new[]{JavaSupport.MaxFrames-1,JavaSupport.MaxFrames})
            {
                Load(browser,"11",Repeat(frame,JavaSupport.MaxFrames+1));
                Fill(browser.Document,index,applet);
                Same(index<JavaSupport.MaxFrames ? "fake" : null,JavaSupport.Detect(browser.Document,required=>"fake"),"frame number "+(index+1));
            }
            string filler=Object("type='application/pdf'"), java=Object("type='application/x-java-applet'");
            Load(browser,"11",Repeat(filler,JavaSupport.MaxElements-1)+java);
            Same("fake",JavaSupport.Detect(browser.Document,required=>"fake"),"last element within the limit");
            Load(browser,"11",Repeat(filler,3000)+java);
            var watch=Stopwatch.StartNew();
            Same(null,JavaSupport.Detect(browser.Document,required=>"fake"),"element limit");
            Console.WriteLine("PASS stage: frames and limits, 3001 objects scanned to the limit in {0} ms",watch.ElapsedMilliseconds);

            Load(browser,"11",Object("classid='clsid:"+Dynamic+new string('0',100000)+"'")+Object("type='"+new string('x',100000)+"'"));
            Same(null,JavaSupport.Detect(browser.Document,required=>"fake"),"oversized attributes");
            Load(browser,"11",applet);
            Same("unknown",JavaSupport.Detect(browser.Document,required=>{throw new SecurityException("private detail");}),"failure stays inside");
            string real=JavaSupport.Detect(browser.Document);
            Check(real=="missing" || real=="registered" || real=="unknown","public result");
            Console.WriteLine("INFO this PC, read-only: "+real);
            Same(null,JavaSupport.Detect(null),"no document");
            HtmlDocument stale=browser.Document;
            browser.Dispose();
            string late=JavaSupport.Detect(stale,required=>"fake");
            Check(late==null || late=="fake","document of a closed browser");
        }

        static string Repeat(string text,int times)
        {
            var all=new System.Text.StringBuilder(text.Length*times);
            for (int i=0;i<times;i++) all.Append(text);
            return all.ToString();
        }

        static void Text()
        {
            Check(JavaSupport.IsApplet("clsid:{"+Dynamic+"}",""),"braces");
            Check(JavaSupport.IsApplet("java:Main.class",""),"java: class");
            Check(!JavaSupport.IsApplet(Dynamic,""),"class ID without its scheme");
            Check(!JavaSupport.IsApplet("clsid:"+Dynamic+"\n",""),"trailing newline");
            Check(!JavaSupport.IsApplet("clsid:CAFEEFAC-0018-0000-0000-ABCDEFFEDCBD",""),"unrelated suffix");
            Check(!JavaSupport.IsApplet("","text/html; application/x-java-applet"),"type inside a parameter");
            Check(!JavaSupport.IsApplet("",""),"no attributes");
        }

        static void Registration(string folder)
        {
            string dll=Path.Combine(folder,"한글 & x","jp2iexp.dll");
            Directory.CreateDirectory(Path.GetDirectoryName(dll));
            File.WriteAllText(dll,"test only");
            string gone=Path.Combine(folder,"gone","jp2iexp.dll");
            Check(JavaSupport.OnDisk(dll)==true,"file");
            Check(JavaSupport.OnDisk(" \""+dll+"\" ")==true,"quoted file");
            Check(JavaSupport.OnDisk(gone)==false,"missing folder");
            Check(JavaSupport.OnDisk(dll+"x")==false,"missing file");
            foreach (string path in new[]{"","\"","jp2iexp.dll",@"\jp2iexp.dll","C:jp2iexp.dll",@"%ProgramFiles%\Java\jp2iexp.dll",
                @"\\server.invalid\share\jp2iexp.dll",@"\\?\C:\jp2iexp.dll","http://server.invalid/a.dll",@"C:\a|b.dll",
                @"C:\"+new string('a',300),folder})
                Check(JavaSupport.OnDisk(path)==null,"path that cannot be judged: "+(path.Length>60 ? path.Length+" characters" : path));

            Same("missing",JavaSupport.Registration(id=>null,p=>true),"nothing registered");
            Same("registered",JavaSupport.Registration(id=>"x",p=>true),"fake registration");
            Same("missing",JavaSupport.Registration(id=>"x",p=>false),"leftover registration");
            Same("unknown",JavaSupport.Registration(id=>"x",p=>null),"unclear path");
            Same("unknown",JavaSupport.Registration(id=>{throw new SecurityException();},p=>true),"registry access denied");
            Same("unknown",JavaSupport.Registration(id=>"x",p=>{throw new UnauthorizedAccessException();}),"file access denied");
            Same("registered",JavaSupport.Registration(id=>{if (id.Contains(Dynamic)) throw new IOException();return "x";},p=>true),"second class ID is enough");
            Same("unknown",JavaSupport.Registration(id=>{if (id.Contains(Dynamic)) throw new IOException();return null;},p=>true),"one unreadable entry");

            // A private registry file. Nothing is written to the user's or machine's registry.
            SafeRegistryHandle handle;
            int error=RegLoadAppKey(Path.Combine(folder,"classes.hiv"),out handle,0xF003F,0,0);
            if (error!=0) throw new Exception("Private registry file failed: "+error);
            using (RegistryKey hive=RegistryKey.FromHandle(handle))
            {
                Same("missing",Lookup(hive,"none"),"empty registry");
                Put(hive,"other","D27CDB6E-AE6D-11CF-96B8-444553540000",dll);
                Same("missing",Lookup(hive,"other"),"another control");
                Put(hive,"toolkit","CAFEEFAC-DEC7-0000-0000-ABCDEFFEDCBA",dll);
                Same("missing",Lookup(hive,"toolkit"),"deployment toolkit only");
                Put(hive,"java",Dynamic,dll);
                Same("registered",Lookup(hive,"java"),"registered plug-in");
                Put(hive,"latest",Latest,dll);
                Same("registered",Lookup(hive,"latest"),"latest-version class only");
                Put(hive,"left",Dynamic,gone);
                Same("missing",Lookup(hive,"left"),"file was removed");
                Put(hive,"both",Dynamic,gone);
                Put(hive,"both",Latest,dll);
                Same("registered",Lookup(hive,"both"),"one working entry");
                Put(hive,"network",Dynamic,@"\\server.invalid\share\jp2iexp.dll");
                Same("unknown",Lookup(hive,"network"),"network path");
                hive.CreateSubKey(@"bare\CLSID\{"+Dynamic+"}").Dispose();
                Same("unknown",Lookup(hive,"bare"),"entry without a server");
                using (RegistryKey key=hive.CreateSubKey(@"number\CLSID\{"+Dynamic+@"}\InprocServer32")) key.SetValue("",1);
                Same("unknown",Lookup(hive,"number"),"wrong value type");
                Environment.SetEnvironmentVariable("COMPATTAB_JAVA_TEST",Path.GetDirectoryName(dll));
                using (RegistryKey key=hive.CreateSubKey(@"expand\CLSID\{"+Dynamic+@"}\InprocServer32"))
                    key.SetValue("",@"%COMPATTAB_JAVA_TEST%\jp2iexp.dll",RegistryValueKind.ExpandString);
                Same("registered",Lookup(hive,"expand"),"expandable path");
            }
            using (RegistryKey classes=JavaSupport.OpenClasses()) Check(classes.View==RegistryView.Registry32,"32-bit registry view");
            Check(IntPtr.Size==4,"32-bit test process");
            Console.WriteLine("PASS stage: registration with fakes and a private registry file");
        }

        static void Put(RegistryKey hive,string name,string id,string path)
        {
            using (RegistryKey key=hive.CreateSubKey(name+@"\CLSID\{"+id+@"}\InprocServer32")) key.SetValue("",path);
        }

        static string Lookup(RegistryKey hive,string name)
        {
            hive.CreateSubKey(name).Dispose();
            using (RegistryKey classes=hive.OpenSubKey(name))
                return JavaSupport.Registration(id=>JavaSupport.Server(classes,id),JavaSupport.OnDisk);
        }

        [STAThread]
        static int Main()
        {
            string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"java-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                Text();
                Registration(folder);
                using (var parent=new Form())
                using (var browser=new InertBrowser())
                {
                    parent.Controls.Add(browser);
                    IntPtr handle=parent.Handle;
                    Markup(browser);
                    VersionedObject(browser);
                    Limits(browser);
                }
            }
            catch (Exception e) { failures++; Console.WriteLine(e); }
            finally
            {
                try { Directory.Delete(folder,true); }
                catch (IOException) { Console.WriteLine("INFO left behind "+folder); }
                catch (UnauthorizedAccessException) { Console.WriteLine("INFO left behind "+folder); }
            }
            Console.WriteLine("{0} checks, {1} failures",count,failures);
            return failures==0 ? 0 : 1;
        }
    }
}
