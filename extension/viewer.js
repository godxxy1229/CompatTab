"use strict";
const $=id=>document.getElementById(id);
const t=name=>chrome.i18n.getMessage(name);
const language=t("@@ui_locale").replace("-","_");
const locale=/^zh_(TW|HK|MO|Hant)/i.test(language) ? "zh_TW" :
  /^zh/i.test(language) ? "zh_CN" : /^(ko|ja)/i.test(language) ? language.slice(0,2).toLowerCase() : "en";
document.documentElement.lang=locale.replace("_","-");
for (const el of document.querySelectorAll("[data-text]")) el.textContent=t(el.dataset.text);
for (const el of document.querySelectorAll("[data-tip]")) {
  el.title=t(el.dataset.tip);
  el.setAttribute("aria-label",el.title);
}
if (CONFIG.download) $("download").href=CONFIG.download;
let identity, selected=false, pending=null, port=null, state="", timer, lastLayout, allowPopups=false;
// Set for one connection when the app asks before it opens another site. Older apps never do.
let approvals=false;
const warnings=new Set(["timeout","blocked","popup","unverified","unsupported"]);
const stages=new Set(["loading","ready","closed",...warnings]);
function status(text,warn=false) {
  $("status").textContent=text;
  $("status").classList.toggle("warn",warn);
}
function disconnect() {
  clearTimeout(timer);
  clearTimeout(resumeTimer);
  const previous=port;
  port=null;
  approvals=false;
  previous?.disconnect();
}
function screen(next,version) {
  state=next;
  const form=next==="ready", install=next==="setup" || next==="update";
  const confirming=form && !!pending;
  document.body.dataset.screen=confirming ? "confirm" : next;
  if (!form && next!=="checking") disconnect();
  document.title="CompatTab";
  document.body.dataset.overlay="false";
  $("actions").hidden=$("buttons").hidden=$("session").hidden=true;
  $("launcher").hidden=false;
  $("platformLabel").textContent=t(form?"localViewer":"windows");
  $("controlNotice").textContent=t("controlWarning");
  document.querySelector("aside").hidden=!form;
  $("originText").textContent=$("origin").title="";
  $("heading").textContent=t(form ? pending?"confirmTitle":"heading" :
    next==="checking"?"checking":next==="stopped"?"failureTitle":next+"Title");
  $("description").textContent=form ? t("intro") : t(next==="stopped"?"failureOpen":next+"Info");
  $("description").hidden=confirming;
  $("scope").hidden=!confirming;
  $("scope").textContent=t(approvals?"originHintApproved":"originHint");
  $("limits").textContent=t(approvals?"limitsApproved":"limits");
  $("addressInfo").hidden=$("privateInfo").hidden=!form;
  $("agreement").hidden=!form || accepted();
  $("site").textContent=pending?.origin||"";
  $("requested").hidden=!pending;
  $("versions").hidden=next!=="update";
  $("current").textContent=version||"";
  $("required").textContent=CONFIG.minimum;
  $("installation").hidden=!install;
  $("download").hidden=$("verified").hidden=!install||!CONFIG.download;
  $("preview").hidden=!!CONFIG.download;
  $("upgrade").hidden=!install && next!=="denied";
  $("retry").hidden=form||next==="checking"||next==="unsupported";
  $("retry").textContent=t(install?"retry":"reconnect");
  $("retry").classList.toggle("primary",!install||!CONFIG.download);
  $("cancel").hidden=!pending;
  $("open").hidden=$("addressForm").hidden=!form;
  $("manual").hidden=!!pending;
  $("url").required=!pending;
  clearAddressError();
  status(t(form?"readyLabel":install?"waiting":next==="checking"?"checking":next==="unsupported"?"windows":"failureTitle"),!form&&next!=="checking");
  if (form && !pending) $("url").focus();
  else $("heading").focus({preventScroll:true});
}
function geometry() {
  // On Windows a full-screen viewer completely covers Chrome. Chrome then
  // reports document.hidden even though this tab is still selected. The tabs
  // API tracks real tab changes, and the host checks minimization separately.
  return {type:"layout", visible:selected,
    width:Math.round(innerWidth*devicePixelRatio),height:Math.round(innerHeight*devicePixelRatio),
    bar:Math.ceil(document.querySelector("header").getBoundingClientRect().height*devicePixelRatio)};
}
function send(command) {
  if (!port) return;
  try { port.postMessage(command); }
  catch { screen(state==="viewing"?"stopped":"failure"); }
}
function layout() {
  if (state!=="viewing") return;
  const cmd=geometry(), key=JSON.stringify(cmd);
  if (lastLayout!==key) {lastLayout=key;send(cmd);}
}
function popupState(allowed) {
  allowPopups=allowed;
  $("popups").setAttribute("aria-pressed",String(allowed));
  $("popups").title=t(allowed?"popupBlockHint":approvals?"popupHintApproved":"popupHint");
  $("popupLabel").textContent=t(allowed?"popupOn":"popupOff");
}
// Older apps leave supportsFullscreen out and reject the command. F11 and Esc belong to Chrome and the app.
function fullscreenState(available,active) {
  const button=$("fullscreen");
  button.hidden=!available;
  button.dataset.active=String(active);
  button.title=t(active?"fullscreenExit":"fullscreen");
  button.setAttribute("aria-label",button.title);
}
// The app reports where the main window is now. Accept only a bare canonical origin, so that
// a path, a query or a sign-in name can never reach the header or the tab title.
function showOrigin(value) {
  if (typeof value!=="string" || value.length>4096) return;
  try {
    const url=new URL(value);
    if (!/^https?:$/.test(url.protocol) || url.origin!==value) return;
    $("originText").textContent=$("origin").title=value;
    document.title="CompatTab · "+url.host;
  } catch {} // Keep the last confirmed site.
}
function showState(msg) {
  const switchingWindow=["detach","fullscreen"].includes(document.activeElement?.id) && msg.window;
  showOrigin(msg.origin);
  $("back").disabled=!msg.back;
  $("forward").disabled=!msg.forward;
  $("detach").hidden=!!msg.window;
  $("focus").hidden=!msg.window;
  fullscreenState(msg.supportsFullscreen===true && !msg.window,msg.fullscreen===true);
  if (switchingWindow) $("focus").focus({preventScroll:true});
  $("popups").disabled=!msg.supportsPopups;
  popupState(!!msg.popups);
  status((msg.mode?"IE "+msg.mode+" · ":"")+t(stages.has(msg.page)?msg.page:"loading"),
    warnings.has(msg.page));
  document.body.dataset.overlay=String(!!msg.shown&&!msg.window);
  $("sessionTitle").textContent=t(msg.window?"windowTitle":msg.page==="loading"?"loading":"hiddenTitle");
  $("detail").textContent=msg.window?t("windowInfo"):msg.page==="loading"?"":t("hiddenInfo");
  layout();
}
function start(target) {
  if (state!=="ready" || !port) return;
  state="viewing";
  document.body.dataset.screen="viewing";
  pending=null;
  $("site").textContent=$("url").value="";
  $("launcher").hidden=true;
  $("actions").hidden=$("buttons").hidden=$("session").hidden=false;
  $("back").disabled=$("forward").disabled=$("popups").disabled=$("focus").hidden=true;
  $("detach").hidden=false;
  fullscreenState(false,false);
  popupState(false);
  $("sessionTitle").textContent=t("loading");
  $("detail").textContent="";
  showOrigin(target.origin);
  status(t("loading"));
  // Leave Enter unbound while the user is still releasing the Open key.
  document.querySelector("header").focus({preventScroll:true});
  const first=geometry();
  lastLayout=JSON.stringify(first);
  timer=setTimeout(()=>screen("stopped"),15000);
  const open={...first,type:"open",url:target.href,confirmed:!target.local};
  // Older apps reject an open message with any extra field.
  if (approvals) open.navigation=1;
  send(open);
}
function accepted() {
  try { return localStorage.getItem("confirmed.v1")==="1"; } catch { return false; }
}
function check(shortcut=false) {
  disconnect();
  screen("checking");
  try {
    const connection=chrome.runtime.connectNative(CONFIG.host);
    port=connection;
    connection.onDisconnect.addListener(()=>{
      const error=chrome.runtime.lastError?.message||"";
      if (port!==connection) return;
      if (state==="viewing") screen("stopped");
      else if (/forbidden|denied|not allowed|blocked|disabled by/i.test(error)) screen("denied");
      else if (/native messaging host not found|host is not registered/i.test(error)) screen("setup");
      else screen("failure");
    });
    connection.onMessage.addListener(msg=>{
      if (port!==connection) return;
      clearTimeout(timer);
      if (state==="checking") {
        const result=compatibility(msg);
        approvals=result==="ready" && msg.navigation===1;
        screen(result,result==="update"?msg.version:"");
        if (result==="ready" && shortcut && pending?.local && accepted()) start(pending);
      } else if (state==="viewing" && msg?.type==="state") showState(msg);
      else if (state==="viewing" && msg?.type==="close") check();
      else screen(state==="viewing"?"stopped":"mismatch");
    });
    timer=setTimeout(()=>screen("failure"),8000);
    send({type:"hello",locale});
  } catch {screen("failure");}
}
$("addressForm").onsubmit=e=>{
  e.preventDefault();
  if (state!=="ready") return;
  const target=pending||parseTarget($("url").value,true);
  if (!target) {
    $("error").hidden=false;
    $("url").setAttribute("aria-invalid","true");
    $("url").setAttribute("aria-describedby","error");
    $("url").focus();
    return;
  }
  try { localStorage.setItem("confirmed.v1","1"); } catch {}
  start(target);
};
function clearAddressError() {
  $("error").hidden=true;
  $("url").removeAttribute("aria-invalid");
  $("url").removeAttribute("aria-describedby");
}
$("url").oninput=clearAddressError;
$("cancel").onclick=()=>{
  pending=null;
  if (state==="ready") screen("ready");
  else screen(state,$("current").textContent);
};
$("retry").onclick=()=>check();
for (const type of ["back","forward","reload","fullscreen","detach","focus"]) $(type).onclick=()=>send({type});
$("popups").onclick=()=>send({type:allowPopups?"denyPopups":"allowPopups"});
$("stop").onclick=()=>check();
chrome.tabs.onActivated.addListener(event=>{
  if (identity && event.windowId===identity.windowId) {
    selected=event.tabId===identity.id;
    layout();
  }
});
chrome.tabs.onAttached.addListener((tabId,{newWindowId})=>{
  if (!identity || tabId!==identity.id) return;
  identity.windowId=newWindowId;
  selected=!document.hidden;
  // Activation can precede attachment, including when the destination is minimized.
  chrome.tabs.getCurrent().then(tab=>{
    if (tab && identity.windowId===newWindowId && tab.windowId===newWindowId) {
      selected=tab.active;
      layout();
    }
  }).catch(()=>{}); // Closing the tab invalidates the extension context.
  // Chrome supplies the parent HWND when the native port is created. A live
  // session can detach, but a still-unopened port must bind to the new window.
  if (state==="viewing") send({type:"detach"});
  else if (state==="checking" || state==="ready") check();
});
let resumeTimer;
function resume() {
  clearTimeout(resumeTimer);
  layout();
  if (document.hidden || (state!=="setup" && state!=="update")) return;
  // Window focus precedes the click that activated it. Keep the controls stable for that click.
  resumeTimer=setTimeout(()=>{
    if (!document.hidden && (state==="setup"||state==="update")) check();
  },450);
}
for (const control of ["download","cancel","retry"]) {
  $(control).addEventListener("pointerdown",()=>clearTimeout(resumeTimer));
}
window.addEventListener("pagehide",()=>{
  pending=null;
  $("url").value="";
  state="";
  disconnect();
});
window.addEventListener("pageshow",event=>{
  if (event.persisted) launch().catch(()=>screen("failure"));
});
window.addEventListener("resize",layout);
window.addEventListener("focus",resume);
document.addEventListener("visibilitychange",resume);
new ResizeObserver(layout).observe(document.querySelector("header"));
async function launch() {
  if (location.hash) {
    try { pending=parseTarget(await chrome.runtime.sendMessage("take")); } catch {}
    history.replaceState(null,"",location.pathname);
  }
  identity=await chrome.tabs.getCurrent();
  selected=!!identity?.active;
  const platform=await chrome.runtime.getPlatformInfo();
  if (platform.os!=="win") {screen("unsupported");return;}
  check(true);
}
launch().catch(()=>screen("failure"));
