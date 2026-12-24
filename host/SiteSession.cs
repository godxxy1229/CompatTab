using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace CompatTab
{
    // One instance per viewer, never shared with another tab or written to disk.
    // Approvals apply to top-level destinations, not subframes or network resources.
    internal sealed class SiteSession
    {
        readonly HashSet<string> approved = new HashSet<string>(StringComparer.Ordinal);
        readonly bool enabled;
        internal Uri Home { get; private set; }

        internal SiteSession(Uri home, bool enabled)
        {
            Home=home;
            this.enabled=enabled;
        }

        internal static string Origin(Uri site)
        {
            return site.GetLeftPart(UriPartial.Authority);
        }

        // Only display canonical ASCII authorities. Never put a path, query, fragment
        // or user information into an approval dialog or send it back to the extension.
        internal static Uri Destination(string raw)
        {
            if (String.IsNullOrEmpty(raw) || raw.Length>4096 ||
                Regex.IsMatch(raw, @"[\x00-\x1f\x7f\\]")) return null;
            if (!Regex.IsMatch(raw,@"^https?://[a-z0-9_.\-:\[\]]+(?:[/?#]|$)",
                               RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)) return null;
            // The browser may hand us an unescaped space in a path.
            return Target.Parse(raw.Replace(" ","%20"),true);
        }

        static bool Upgrade(Uri from, Uri to)
        {
            return from.Scheme=="http" && from.IsDefaultPort &&
                   to.Scheme=="https" && to.IsDefaultPort &&
                   String.Equals(from.Host,to.Host,StringComparison.OrdinalIgnoreCase);
        }

        internal bool Known(Uri destination)
        {
            return destination!=null && (Target.SameOrigin(Home,destination) ||
                (enabled && approved.Contains(Origin(destination))));
        }

        // Only BeforeNavigate2 / NewWindow3 may request consent. Completion events
        // can reject an unexpected redirect but must never grant a new permission.
        internal bool Allow(Uri from, Uri to, bool top, Func<string,string,bool> ask)
        {
            if (from==null || to==null || !Known(from)) return false;
            if (Target.SameOrigin(from,to)) return true;
            if (!top || !enabled || to.Scheme!="https") return false;
            if (Upgrade(from,to) || Known(to)) return true;
            if (ask==null || !ask(Origin(from),Origin(to))) return false;
            approved.Add(Origin(to));
            return true;
        }

        internal bool AllowPopup(Uri from, string context, string url, bool popupsOn, int count,
                                 Func<string,string,bool> ask)
        {
            if (!popupsOn || count>=4 || !Known(from)) return false;
            if (!String.IsNullOrEmpty(context) && context!="about:blank" &&
                !Target.SameOrigin(from,Destination(context))) return false;
            // An empty window inherits its opener's origin. Its first navigation
            // still goes through BeforeNavigate2 on the new browser control.
            if (String.IsNullOrEmpty(url) || url=="about:blank") return true;
            // Older pages sometimes supply a relative link. Resolve only local
            // paths here. Absolute URLs must pass the same checks as navigation.
            Uri to=Destination(url);
            if (to==null && url.Length<=4096 && !url.StartsWith("//",StringComparison.Ordinal) &&
                !Regex.IsMatch(url,@"[\x00-\x1f\x7f\\]|^[^/?#]*:") && Uri.TryCreate(from,url,out to))
                return Target.SameOrigin(from,to);
            return Allow(from,to,true,ask);
        }

        // The primary document and each pop-up track their own committed origin.
        // A pop-up upgrading to TLS must not strand its HTTP opener.
        internal bool Commit(Uri from, Uri to, bool main)
        {
            if (!Allow(from,to,true,null)) return false;
            if (enabled && Upgrade(Home,to)) {
                if (main) Home=new UriBuilder(Home) { Scheme="https", Port=-1 }.Uri;
                else approved.Add(Origin(to));
            }
            return true;
        }
    }
}
