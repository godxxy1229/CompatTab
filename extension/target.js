"use strict";
// Keep target URLs in memory. Neither the address nor its query belongs in a tab URL.
function parseTarget(value, manual = false, problem) {
  if (typeof value !== "string") return null;
  // Reject a truncated paste before trimming can turn it into a valid prefix.
  if (manual && value.length > 4096) {
    if (problem) problem.tooLong = true;
    return null;
  }
  let input = value.trim();
  if (!input || input.length > 4096 || /[\u0000-\u0020\u007f\\]/.test(input)) return null;
  if (manual) {
    // Reject a paste cut in the middle of a surrogate pair.
    if (/[\ud800-\udfff]/u.test(input)) return null;
    // Don't turn a missing colon in https//office into a request to the host "https".
    if (/^https?\/\//i.test(input)) return null;
    // A legacy login page can include a full return URL in its query.
    if (!/^[a-z][a-z0-9+.-]*:\/\//i.test(input)) input = "http://" + input;
  }
  const authority = /^https?:\/\/([^/?#]+)/i.exec(input)?.[1];
  if (!authority || /[@%]/.test(authority) || authority.endsWith(":")) return null;
  try {
    const url = new URL(input);
    if (!url.hostname || url.username || url.password || url.port === "0") return null;
    if (url.href.length > 4096) {
      if (problem) problem.tooLong = true;
      return null;
    }
    // Reject shortened, octal and hex IPv4 input before deciding whether to auto-open.
    const literal = authority.replace(/:\d+$/, "");
    if (/^\d+(\.\d+){3}$/.test(url.hostname) && literal !== url.hostname) return null;
    if (!url.hostname.startsWith("[") && !url.hostname.split(".").every(label =>
      /^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$/i.test(label))) return null;
    const [a,b] = url.hostname.split(".").map(Number);
    const local = /^\d+(\.\d+){3}$/.test(url.hostname) &&
      (a === 10 || a === 192 && b === 168 || a === 172 && b >= 16 && b <= 31);
    return {href:url.href, origin:url.origin, local};
  } catch { return null; }
}
if (typeof module !== "undefined") module.exports = parseTarget;
