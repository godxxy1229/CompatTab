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
        Check(Read(@"{""type"":""back""}").type=="back");
        Refuse(first.Replace("true","false"));
        Refuse(first.Replace("1200","-200"));
        Refuse(@"{""type"":""reload"",""url"":""http://office""}");
        Refuse(@"{""type"":""unknown""}");
        Refuse(new string('a',8200));
        Console.WriteLine("PASS native URL validation, navigation and message framing");
        return 0;
    }
}
