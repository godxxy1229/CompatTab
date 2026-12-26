using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace CompatTab
{
    internal sealed class Command
    {
        public string type, locale;
        public Uri target;
        public bool visible, navigation;
        public int width, height, bar;
    }

    internal static class Protocol
    {
        internal const string Origin = ReleaseInfo.Origin;
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        static byte[] ReadExactly(Stream stream, int count)
        {
            byte[] data = new byte[count];
            int n = 0;
            while (n < count)
            {
                int read = stream.Read(data, n, count - n);
                if (read == 0) throw new EndOfStreamException();
                n += read;
            }
            return data;
        }

        public static Command Read(Stream input)
        {
            int count = BitConverter.ToInt32(ReadExactly(input, 4), 0);
            if (count < 1 || count > 8192) throw new InvalidDataException();
            string data = Utf8.GetString(ReadExactly(input, count));
            var json = new JavaScriptSerializer { RecursionLimit = 3, MaxJsonLength = 8192 };
            var obj = json.DeserializeObject(data) as Dictionary<string, object>;
            if (obj == null || !obj.ContainsKey("type")) throw new InvalidDataException();
            var cmd = new Command { type = obj["type"] as string };
            switch (cmd.type)
            {
                case "hello":
                    if (obj.Count != 2 || !obj.ContainsKey("locale")) throw new InvalidDataException();
                    cmd.locale = obj["locale"] as string;
                    switch (cmd.locale) {
                        case "en": case "ko": case "ja": case "zh_CN": case "zh_TW": break;
                        default: throw new InvalidDataException();
                    }
                    break;
                case "open":
                    // Only opt in when both sides support showing the actual current origin.
                    if (obj.ContainsKey("navigation"))
                    {
                        if (!Object.Equals(obj["navigation"],1)) throw new InvalidDataException();
                        cmd.navigation=true;
                    }
                    if (obj.Count != (cmd.navigation ? 8 : 7)) throw new InvalidDataException();
                    cmd.target = Target.Parse(obj["url"] as string, (bool)obj["confirmed"]);
                    if (cmd.target == null) throw new UriFormatException();
                    goto case "layout";
                case "layout":
                    if (cmd.type == "layout" && obj.Count != 5) throw new InvalidDataException();
                    cmd.visible = (bool)obj["visible"];
                    cmd.width = (int)obj["width"];
                    cmd.height = (int)obj["height"];
                    cmd.bar = (int)obj["bar"];
                    if (cmd.width < 0 || cmd.width > 32768 || cmd.height < 0 ||
                        cmd.height > 32768 || cmd.bar < 1 || cmd.bar > 4096) throw new InvalidDataException();
                    break;
                case "back": case "forward": case "reload": case "detach": case "focus": case "attach":
                case "allowPopups": case "denyPopups": case "fullscreen":
                    if (obj.Count != 1) throw new InvalidDataException();
                    break;
                default: throw new InvalidDataException();
            }
            return cmd;
        }

        public static void Send(object message)
        {
            Write(Console.OpenStandardOutput(), message);
        }

        internal static void Write(Stream output, object message)
        {
            byte[] data = Utf8.GetBytes(new JavaScriptSerializer().Serialize(message));
            if (data.Length > 8192) throw new InvalidDataException();
            output.Write(BitConverter.GetBytes(data.Length), 0, 4);
            output.Write(data, 0, data.Length);
            output.Flush();
        }
    }
}
