"use strict";
importScripts("target.js");

// A short-lived, one-use handoff. The extension requests no browsing-history or cookie access.
const tickets = new Map();
// Hold the source tab ID only while Chrome is creating its viewer.
const launching = new Set();
const viewer = chrome.runtime.getURL("viewer.html");
chrome.action.onClicked.addListener(openViewer);
async function openViewer(tab) {
  const source = tab.id;
  if (launching.has(source)) return;
  const target = parseTarget(tab.url);
  let dest = viewer;
  if (target) {
    dest += "#" + crypto.randomUUID();
    tickets.set(dest, {address:target.href, expires:Date.now()+25000});
    setTimeout(() => tickets.delete(dest), 25000);
  } else if (/^https?:/i.test(tab.url)) {
    // Explain rejected web addresses without copying them into a ticket.
    dest += "#invalid";
  }
  if (Number.isInteger(source) && source>=0) launching.add(source);
  try { await chrome.tabs.create({url:dest}); }
  catch { tickets.delete(dest); }
  finally { launching.delete(source); }
}
chrome.runtime.onMessage.addListener((message,sender,reply) => {
  if (message !== "take" || sender.id !== chrome.runtime.id || !sender.tab || sender.frameId !== 0) return;
  const item = tickets.get(sender.url);
  tickets.delete(sender.url);
  reply(item && item.expires > Date.now() ? item.address : null);
});
