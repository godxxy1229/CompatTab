using System;
using System.IO;
using System.Text;
using CompatTab;

internal static class Offline
{
    static int count;
    static void Check(bool value) { count++; if (!value) throw new Exception("Unexpected result at check "+count); }
    static Command Read(string json)
    {
        byte[] data=Encoding.UTF8.GetBytes(json);
        var stream=new MemoryStream();
        stream.Write(BitConverter.GetBytes(data.Length),0,4);
        stream.Write(data,0,data.Length);
        stream.Position=0;
        return Protocol.Read(stream);
    }
    static void Refuse(string json)
    {
        try {Read(json);}
        catch (InvalidDataException) {return;}
        catch (UriFormatException) {return;}
        throw new Exception("Accepted invalid message");
    }
    public static int Main()
    {
        try { return Run(); }
        catch(Exception e) { Console.Error.WriteLine(e.GetType().Name+" "+e.Message); return 1; }
    }
    static void CheckInternationalAddress(string input,string address)
    {
        Uri site=Target.ParseManual(input);
        Check(site!=null && site.AbsoluteUri==address && !Target.IsPrivate(site));
        Check(Target.SameOrigin(site,SiteSession.Destination(address)));
        Check(Target.SameOrigin(site,Target.Parse(address,true)));
        Check(Target.Parse(address,false)==null);
    }
    static void CheckSites()
    {
        CheckInternationalAddress(" 사내망:8080/결재 ","http://xn--220bt7omtf:8080/%EA%B2%B0%EC%9E%AC");
        CheckInternationalAddress("https://예시.한국:443/a%20b?next=/home#1","https://xn--vv4b11d.xn--3e0b707e/a%20b?next=/home#1");
        CheckInternationalAddress("예시.한국".Normalize(System.Text.NormalizationForm.FormD),"http://xn--vv4b11d.xn--3e0b707e/");
        CheckInternationalAddress("예시.xn--3e0b707e","http://xn--vv4b11d.xn--3e0b707e/");
        CheckInternationalAddress("xn--vv4b11d.한국","http://xn--vv4b11d.xn--3e0b707e/");
        CheckInternationalAddress("例え.テスト:8443","http://xn--r8jz45g.xn--zckzah:8443/");
        CheckInternationalAddress("https://例子.测试","https://xn--fsqu00a.xn--0zwm56d/");
        CheckInternationalAddress("https://例子.測試","https://xn--fsqu00a.xn--g6w251d/");
        CheckInternationalAddress("office/📄","http://office/%F0%9F%93%84");
        foreach (string bad in new[]{"https//office","HTTP//intranet/","//예시.한국","https://@예시.한국/",
            "https://예시.한국/a b","https://예시.한국:0/","https://예시.123/","https://예시_1.한국/",
            "https://ｅｘａｍｐｌｅ.test/","office/\ud83d","office/\udcc4","https://예시.한국/q#\ud83d"})
            Check(Target.ParseManual(bad)==null);
        string limit="http://office/"+new string('가',453)+"12345";
        Check(Target.ParseManual(limit).AbsoluteUri.Length==4096 && Target.ParseManual(limit+"6")==null);
        bool tooLong;
        Check(Target.ParseManual(limit+"6",out tooLong)==null && tooLong);
        Check(Target.ParseManual("http://office/".PadRight(4096,'a')+" ",out tooLong)==null && tooLong);
        Check(Target.ParseManual("office/".PadRight(4095,'a'),out tooLong)==null && tooLong);
        Check(Target.ParseManual("https://예시.한국/".PadRight(4096,'a'),out tooLong)==null && tooLong);
        Check(Target.ParseManual("two words",out tooLong)==null && !tooLong);
        Check(Target.ParseManual("https://예시.한국/"+new string('가',452))==null);
        Check(Target.Parse("사내망:8080/결재",true)==null && Target.Parse("https://예시.한국",false)==null);
        Check(SiteSession.Destination("https://예시.한국")==null);
        Check(Target.IsPrivate(Target.ParseManual("192.168.1.2:8080/결재")));
        var start=new Uri("http://office:80/tasks?type=active#current");
        Check(Target.ParseManual(" office:8080/login?next=https://office/home ").AbsoluteUri=="http://office:8080/login?next=https://office/home");
        Check(Target.ParseManual("HTTPS://office:8443/").Scheme=="https");
        Check(Target.ParseManual("ftp://office/home")==null);
        Check(Target.ParseManual("wrong@office:8080/login?next=https://office/home")==null);
        Check(Target.Parse("office:8080/login?next=https://office/home",true)==null);
        var secure=new Uri("https://office/");
        var other=new Uri("https://login.example.org:8443/authorize?user=demo#return");
        var back=new Uri("http://office/tasks");
        var old=new SiteSession(start,false);
        int prompts=0;
        Func<string,string,bool> yes=(from,to)=>{
            prompts++;
            Check(from=="https://office" && to=="https://login.example.org:8443");
            return true;
        };
        Check(!old.Allow(start,secure,true,yes));
        Check(!old.Allow(start,other,true,yes));
        Check(!old.Commit(start,secure,true));
        var session=new SiteSession(start,true);
        Check(session.Allow(start,back,true,null));
        Check(session.Allow(start,secure,true,null));
        Check(!session.Allow(start,secure,false,null));
        Check(!session.Allow(start,new Uri("https://office:8443/"),true,null));
        Check(!new SiteSession(new Uri("http://office:8080"),true).Known(secure));
        Check(!session.Allow(start,new Uri("http://other.test"),true,yes));
        Check(!session.Commit(start,other,true));
        var viaLogin=new SiteSession(start,true);
        Check(viaLogin.Allow(start,other,true,(from,to)=>true));
        Check(!viaLogin.Commit(other,secure,true));
        Check(!viaLogin.Allow(other,back,true,yes));
        Check(!viaLogin.Allow(other,secure,true,null));
        Check(viaLogin.Commit(start,secure,true));
        Check(session.Commit(start,secure,false) && session.Home==start);
        Check(!session.Allow(secure,back,true,yes));
        Check(session.Commit(start,secure,true));
        Check(session.Home.AbsoluteUri=="https://office/tasks?type=active#current");
        Check(!session.Known(start));
        Check(!session.Commit(secure,back,true));
        Check(!session.Allow(secure,other,false,yes));
        Check(!session.Allow(secure,other,true,(from,to)=>false));
        Check(!session.Commit(secure,other,true));
        Check(prompts==0);
        Check(session.Allow(secure,other,true,yes));
        Check(session.Commit(secure,other,true));
        Check(session.Allow(other,secure,true,null));
        Check(!session.Allow(secure,other,false,yes));
        Check(session.Allow(secure,new Uri(other,"/popup"),true,yes));
        Check(!session.Allow(secure,new Uri("https://login.example.org"),true,null));
        Check(!session.Allow(secure,new Uri("https://files.example.org:8443"),true,null));
        Check(!session.Allow(other,new Uri("http://login.example.org:8443"),true,yes));
        Check(!session.Commit(other,new Uri("https://elsewhere.test"),false));
        Check(!new SiteSession(secure,true).Known(other));
        Check(prompts==1);
        string opener=secure.AbsoluteUri, url=other.AbsoluteUri;
        Check(!session.AllowPopup(secure,opener,url,false,0,yes));
        Check(!session.AllowPopup(secure,opener,url,true,4,yes));
        Check(session.AllowPopup(secure,opener,url,true,3,yes));
        Check(!session.AllowPopup(secure,url,opener,true,1,yes));
        Check(session.AllowPopup(secure,opener,"/local",true,0,yes));
        Check(session.AllowPopup(secure,opener,"other.html",true,0,yes));
        Check(session.AllowPopup(other,url,"about:blank",true,0,yes));
        Check(session.AllowPopup(secure,opener,"",true,0,yes));
        Check(!session.AllowPopup(secure,opener,"about:blank",false,0,yes));
        Check(!session.AllowPopup(secure,opener,"//other.example",true,0,yes));
        Check(!session.AllowPopup(secure,opener,"file:///c:/x",true,0,yes));
        Check(!session.AllowPopup(secure,opener,"http://office",true,0,yes));
        Check(session.Allow(other,secure,true,null));
        Check(prompts==1);
        var popupFirst=new SiteSession(secure,true);
        Check(!popupFirst.AllowPopup(secure,opener,url,true,0,(a,b)=>false));
        Check(!popupFirst.Known(other));
        Check(popupFirst.AllowPopup(secure,opener,url,true,0,yes));
        Check(popupFirst.Allow(secure,other,true,null));
        Check(!popupFirst.AllowPopup(secure,opener,url,false,0,yes));
        Check(prompts==2);
        Check(!new SiteSession(secure,true).AllowPopup(secure,opener,url,true,0,null));
        Check(!old.AllowPopup(start,start.AbsoluteUri,url,true,0,yes));
        foreach (string s in new[]{"about:blank","file:///c:/x","javascript:void(0)","ftp://example.org",
            "https://guest@office","https://office:0","https://@office","https://off ice",
            "https://office\\bad","https://office%20.example","http://10.1","https://office/\r\n"})
            Check(SiteSession.Destination(s)==null);
        foreach (string s in new[]{"http://office/","https://[::1]:8443","https://office:443/a b",
            "https://xn--bcher-kva.example/", "https://127.0.0.1/"})
            Check(SiteSession.Destination(s)!=null);
    }
    static int Run()
    {
        foreach(string s in new[]{"file:///a","about:blank","http://10.1","http://a:b@office","https://office:0/","http://office\\other","https://@office","http://0x0A000001","https://example.org/foo\nbar"}) Check(Target.Parse(s,true)==null);
        foreach(string s in new[]{"http://10.1.2.3","http://172.16.0.1:8010","https://192.168.1.2/","https://172.31.0.1"}) Check(Target.Parse(s,false)!=null);
        foreach(string s in new[]{"https://[::1]:8443/","https://intranet:443","http://172.32.1.1","http://localhost","https://example.org:8070"}) {
            Check(Target.Parse(s,false)==null);
            Check(Target.Parse(s,true)!=null);
        }
        Uri start=Target.Parse("https://office",true);
        Check(Target.SameOrigin(start,new Uri("https://OFFICE:443/next")));
        foreach(string s in new[]{"http://office","https://office:444","https://office.example.org","file:///test"}) Check(!Target.SameOrigin(start,new Uri(s)));
        const string first=@"{""type"":""open"",""url"":""https://office"",""confirmed"":true,""visible"":true,""width"":1200,""height"":680,""bar"":56}";
        Check(Read(@"{""type"":""hello"",""locale"":""zh_TW""}").locale=="zh_TW");
        Refuse(@"{""type"":""hello"",""locale"":""fr""}");
        Refuse(@"{""type"":""hello"",""locale"":""en"",""url"":""https://office""}");
        Check(Read(first).target==start);
        Check(!Read(first).navigation);
        Check(Read(first.Replace("\"type\"","\"navigation\":1,\"type\"")).navigation);
        Refuse(first.Replace("\"type\"","\"navigation\":2,\"type\""));
        Refuse(first.Replace("\"type\"","\"navigation\":true,\"type\""));
        CheckSites();
        Check(Read(@"{""type"":""back""}").type=="back");
        Check(Read(@"{""type"":""fullscreen""}").type=="fullscreen");
        Check(Read(@"{""type"":""attach""}").type=="attach");
        Refuse(@"{""type"":""attach"",""window"":42}");
        Refuse(@"{""type"":""attach"",""url"":""https://office""}");
        Refuse(@"{""type"":""fullscreen"",""target"":1}");
        Refuse(first.Replace("true","false"));
        Refuse(first.Replace("1200","-200"));
        Refuse(@"{""type"":""reload"",""url"":""http://office""}");
        Refuse(@"{""type"":""unknown""}");
        Refuse(new string('a',8200));
        Console.WriteLine("PASS native URL validation, consent, navigation and message framing ({0} checks)",count);
        return 0;
    }
}
