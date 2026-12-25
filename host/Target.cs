using System;
using System.Text.RegularExpressions;

namespace CompatTab
{
    internal static class Target
    {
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
            if (String.IsNullOrWhiteSpace(value)) return null;
            value=value.Trim();
            if (value.Length>4096) return null;
            if (!Regex.IsMatch(value,@"^[A-Za-z][A-Za-z0-9+.\-]*://")) value="http://"+value;
            return Parse(value,true);
        }

        public static Uri Parse(string value, bool confirmed)
        {
            Uri u;
            if (String.IsNullOrEmpty(value) || value.Length>4096 ||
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
