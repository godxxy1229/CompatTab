using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace CompatTab
{
    internal static class Target
    {
        internal const int UrlLimit=4096;
        public static bool IsPrivate(Uri u)
        {
            if (u == null || u.HostNameType != UriHostNameType.IPv4) return false;
            string[] ip = u.Host.Split('.');
            return ip[0]=="10" || (ip[0]=="192" && ip[1]=="168") ||
                (ip[0]=="172" && Int32.Parse(ip[1])>=16 && Int32.Parse(ip[1])<=31);
        }

        // Match Chrome manual entry. A login return URL inside a query is not the scheme.
        internal static Uri ParseManual(string value)
        {
            bool tooLong;
            return ParseManual(value,out tooLong);
        }

        internal static Uri ParseManual(string value,out bool tooLong)
        {
            // Check before trimming. A truncated paste could otherwise become a different valid URL.
            tooLong=value!=null && value.Length>UrlLimit;
            if (tooLong || String.IsNullOrWhiteSpace(value)) return null;
            value=value.Trim();
            // A paste can end halfway through a character. AbsoluteUri would throw.
            for (int i=0;i<value.Length;i++) {
                if (!Char.IsSurrogate(value[i])) continue;
                if (!Char.IsSurrogatePair(value,i)) return null;
                i++;
            }
            if (Regex.IsMatch(value,@"^https?//",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)) return null;
            if (!Regex.IsMatch(value,@"^[A-Za-z][A-Za-z0-9+.\-]*://")) value="http://"+value;
            if (value.Length>UrlLimit) { tooLong=true; return null; }
            Uri u=Parse(value,true);
            if (u!=null && u.HostNameType==UriHostNameType.Dns && Regex.IsMatch(u.Host,@"[^\x00-\x7f]"))
                u=ManualIdn(u,ref tooLong);
            // Navigation also checks the length after UTF-8 escaping.
            if (u!=null && u.AbsoluteUri.Length>UrlLimit) tooLong=true;
            return tooLong ? null : u;
        }

        // The launcher can receive Unicode, but navigation expects Chrome's ASCII host.
        // Convert only an already validated DNS name, leaving the port and URL suffix intact.
        static Uri ManualIdn(Uri u,ref bool tooLong)
        {
            try {
                var idn=new IdnMapping { UseStd3AsciiRules=true };
                string[] labels=u.Host.Normalize().Split('.');
                for (int i=0;i<labels.Length;i++) {
                    string label=labels[i], ascii=idn.GetAscii(label);
                    string decoded=idn.GetUnicode(ascii);
                    // Older IDN mappings can silently change a name (e.g. ß to ss).
                    if (ascii!=label && decoded!=label.ToLowerInvariant()) return null;
                    labels[i]=ascii;
                }
                string host=String.Join(".",labels);
                // Chrome won't accept a DNS name ending in an IPv4 number.
                if (host.Length>253 || Regex.IsMatch(host,@"\.(?:[0-9]+|0x[0-9a-f]*)$")) return null;
                int start=u.Scheme.Length+3;
                string asciiAddress=u.OriginalString.Remove(start,u.Host.Length).Insert(start,host);
                if (asciiAddress.Length>UrlLimit) { tooLong=true; return null; }
                Uri result=Parse(asciiAddress,true);
                return result!=null && result.HostNameType==UriHostNameType.Dns ? result : null;
            }
            catch (ArgumentException) { return null; }
        }

        public static Uri Parse(string value, bool confirmed)
        {
            Uri u;
            if (String.IsNullOrEmpty(value) || value.Length>UrlLimit ||
                Regex.IsMatch(value, @"[\s\x00-\x1f\x7f\\]") ||
                !Uri.TryCreate(value,UriKind.Absolute,out u) || !Web(u)) return null;
            // Chrome serializes a canonical host (including punycode and literal IPs).
            // Reject alternate encodings or ambiguous authority syntax in pipe input.
            string authority = Regex.Match(value,@"^https?://([^/?#]+)",RegexOptions.IgnoreCase).Groups[1].Value;
            // Older .NET Framework builds expand IPv6 addresses in Uri.Authority.
            if (u.HostNameType==UriHostNameType.IPv6)
                return confirmed && Regex.IsMatch(authority,@"^\[[a-fA-F0-9:]+\](:[0-9]+)?$") ? u : null;
            if (!String.Equals(authority, u.Authority, StringComparison.OrdinalIgnoreCase) &&
                !(u.IsDefaultPort && String.Equals(authority, u.Host+":"+u.Port, StringComparison.OrdinalIgnoreCase))) return null;
            return confirmed || IsPrivate(u) ? u : null;
        }

        static bool Web(Uri u)
        {
            return u!=null && u.IsAbsoluteUri && (u.Scheme=="http" || u.Scheme=="https") &&
                u.Port>0 && u.UserInfo.Length==0 && (u.HostNameType==UriHostNameType.Dns ||
                u.HostNameType==UriHostNameType.IPv4 || u.HostNameType==UriHostNameType.IPv6);
        }

        public static bool SameOrigin(Uri start, Uri address)
        {
            return Web(start) && Web(address) && start.Scheme==address.Scheme &&
                start.Port==address.Port && String.Equals(start.Host,address.Host,StringComparison.OrdinalIgnoreCase);
        }
    }
}
