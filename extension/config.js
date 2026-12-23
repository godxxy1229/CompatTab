"use strict";
// The store packager substitutes a versioned HTTPS link. Source builds work offline.
const CONFIG = Object.freeze({
  host:"org.compattab.viewer", minimum:"1.1.0", protocol:1, download:""
});

function compatibility(msg) {
  if (msg?.type !== "hello" || msg.protocol !== CONFIG.protocol ||
      typeof msg.version !== "string" || !/^(0|[1-9]\d{0,4})(\.(0|[1-9]\d{0,4})){2}$/.test(msg.version)) return "mismatch";
  const parts=msg.version.split(".").map(Number);
  if (parts.some(n=>n>65535)) return "mismatch";
  const floor=CONFIG.minimum.split(".").map(Number);
  for (let i=0;i<3;i++) if (parts[i]!==floor[i]) return parts[i]<floor[i] ? "update" : "ready";
  return "ready";
}
if (typeof module!=="undefined") module.exports={CONFIG,compatibility};
