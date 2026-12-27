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
let launchId=0, selectionId=0, siteAction=0, currentOrigin="", lastView=null;
let launchMoves, startupTimer, allowShortcut=false;
let moved=false, attaching=false, attachTimer, missedHandoff=false;
let pendingReturns=0;
let siteTrigger="origin";
let downloadStep="", loadingTimer, delayed=false;
// Set for one connection when the app asks before it opens another site. Older apps never do.
let approvals=false;
// IE modes with their own app registration. The choice belongs to this tab and is never stored.
const MODES=[11,10,9,8,7];
let modes=[], mode=0, opened=null, trial=null, java="", panel="";
const navigationStops=new Set(["blocked","unverified","unsupported"]);
const warnings=new Set(["timeout","popup",...navigationStops]);
const stages=new Set(["loading","ready","closed",...warnings]);
function setText(id,value) {
  const node=$(id);
  if (node.textContent!==value) node.textContent=value;
}
function status(text,warn=false,actionable=false) {
  const button=$("statusAction");
  setText("statusText",actionable?"":text);
  setText("statusAction",actionable?text:"");
  if (button.hidden===actionable) button.hidden=!actionable;
  $("status").classList.toggle("warn",warn);
}
// A background tab left on the empty launcher can keep the Windows
// executable in use during an update. Never release a draft or a viewer.
let blankTimer;
function blankInBackground() {
  return !selected && state==="ready" && port && !trial && !pending && !missedHandoff &&
    !$("url").value && $("mode").value==="0" && $("error").hidden && $("modeError").hidden;
}
function launcherActivity() {
  clearTimeout(blankTimer);
  if (state!=="ready") return;
  // A fresh hello checks the new app. There is no URL or automatic open.
  if (selected && !port) return check();
  if (blankInBackground()) blankTimer=setTimeout(()=>{
    if (blankInBackground()) disconnect();
  },30000);
}
function disconnect() {
  clearTimeout(blankTimer);
  clearTimeout(timer);
  clearTimeout(resumeTimer);
  resetSession();
  stopTrial();
  const previous=port;
  port=null;
  allowShortcut=false;
  approvals=false;
  modes=[];
  mode=0;
  opened=null;
  previous?.disconnect();
}
function stopAttach() {
  clearTimeout(attachTimer);
  attaching=$("attach").disabled=false;
  setText("attach",t("attach"));
  $("attach").removeAttribute("aria-busy");
  $("attachError").hidden=true;
}
function resetSession() {
  pendingReturns=0;
  stopAttach();
  clearTimeout(loadingTimer);
  delayed=false;
  moved=false;
  $("attach").hidden=true;
  $("detachHere").hidden=$("navHere").hidden=true;
  setText("navFeedback","");
  currentOrigin="";
  lastView=null;
  $("siteAddress").textContent=$("originText").textContent=$("origin").title="";
  $("origin").removeAttribute("aria-label");
  guidance("");
  clearFeedback();
}
function screen(next,version) {
  stopTrial();
  state=next;
  const form=next==="ready", install=next==="setup" || next==="update";
  const confirming=form && !!pending;
  document.body.dataset.screen=confirming ? "confirm" : next;
  if (!form && next!=="checking") disconnect();
  document.title="CompatTab";
  document.body.dataset.overlay="false";
  $("actions").hidden=$("buttons").hidden=$("tools").hidden=$("session").hidden=true;
  showPanel("");
  $("launcher").hidden=false;
  $("platformLabel").textContent=t(form?"localViewer":"windows");
  $("controlNotice").textContent=t("controlWarning");
  document.querySelector("aside").hidden=!form;
  $("heading").textContent=t(form ? pending?"confirmTitle":"heading" :
    next==="checking"?"checking":next==="stopped"?"failureTitle":next+"Title");
  $("description").textContent=form ? t(missedHandoff?"handoffFailed":"intro") : t(next==="stopped"?"failureOpen":next+"Info");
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
  if (!install && next!=="checking") downloadStep="";
  $("download").hidden=$("verified").hidden=!install||!CONFIG.download;
  $("preview").hidden=!!CONFIG.download;
  $("upgrade").hidden=!install && next!=="denied";
  $("retry").hidden=form||next==="checking"||next==="unsupported";
  $("retry").textContent=t(install?"retry":"reconnect");
  downloadHint();
  $("cancel").hidden=!pending;
  $("cancel").textContent=t(confirming?"editAddress":"cancel");
  $("open").hidden=$("addressForm").hidden=!form;
  $("manual").hidden=!!pending;
  $("modes").hidden=!modes.length;
  $("modeError").hidden=true;
  $("url").required=!pending;
  clearAddressError();
  typedAddress();
  const label=form?"readyLabel":install?"waiting":next==="checking"?"checking":
    next==="unsupported"?"windows":next==="startup"?"startupTitle":"failureTitle";
  status(t(label),!form&&next!=="checking");
  if (form && !pending) $("url").focus();
  else $("heading").focus({preventScroll:true});
  if (form) launcherActivity();
}
function downloadHint() {
  const followUp=downloadStep===state;
  // Updates must keep the instruction to save work and close open viewers.
  if (followUp && state==="setup") $("description").textContent=t("installNext");
  $("download").classList.toggle("primary",!followUp);
  $("retry").classList.toggle("primary",followUp||$("download").hidden);
}
$("download").addEventListener("click",()=>{
  if (state!=="setup" && state!=="update") return;
  // Chrome owns the download. Only an actual handshake can confirm installation.
  downloadStep=state;
  downloadHint();
});
const header=document.querySelector("header");
let measuredScale, scaleQuery;
function geometry(observedHeight) {
  // Moving between monitors can change physical pixels without a CSS resize.
  // Re-arm on every new scale, including changes first reported by the app.
  if (measuredScale!==devicePixelRatio) {
    measuredScale=devicePixelRatio;
    scaleQuery?.removeEventListener("change",viewportChanged);
    scaleQuery=matchMedia("(resolution: "+measuredScale+"dppx)");
    scaleQuery.addEventListener("change",viewportChanged);
  }
  // On Windows a full-screen viewer completely covers Chrome. Chrome then
  // reports document.hidden even though this tab is still selected. The tabs
  // API tracks real tab changes, and the host checks minimization separately.
  return {type:"layout", visible:selected,
    width:Math.round(innerWidth*measuredScale),height:Math.round(innerHeight*measuredScale),
    bar:Math.ceil((observedHeight??header.getBoundingClientRect().height)*measuredScale)};
}
function send(command) {
  if (!port) return false;
  try { port.postMessage(command); return true; }
  catch { screen(state==="viewing"?"stopped":"failure"); return false; }
}
// Focus, visibility and resize often arrive together. ResizeObserver handles
// independent toolbar changes. Selection and window commands still sync at once.
function viewportChanged() {
  if (state!=="viewing") return;
  if (measuredScale===devicePixelRatio && selected===lastLayout.visible &&
      Math.round(innerWidth*measuredScale)===lastLayout.width &&
      Math.round(innerHeight*measuredScale)===lastLayout.height) return;
  layout();
}
function layout(observedHeight) {
  if (state!=="viewing") return;
  const cmd=geometry(observedHeight);
  if (lastLayout.visible===cmd.visible && lastLayout.width===cmd.width &&
    lastLayout.height===cmd.height && lastLayout.bar===cmd.bar) return;
  lastLayout=cmd;
  send(cmd);
}
function popupState(allowed) {
  allowPopups=allowed;
  $("popups").setAttribute("aria-pressed",String(allowed));
  $("popups").title=t(allowed?"popupBlockHint":approvals?"popupHintApproved":"popupHint");
  popupLabel(false);
  if (panel==="modeConfirm") setText("panelText",t(allowed?"modeConfirmPopups":"modeConfirm"));
}
function popupLabel(blocked) {
  const text=t(allowPopups?"popupOn":blocked?"popupAllow":"popupOff");
  setText("popupLabel",text);
  if ($("popups").getAttribute("aria-label")!==text) $("popups").setAttribute("aria-label",text);
  $("popups").classList.toggle("suggest",blocked && !allowPopups);
}
function guidance(page,supported) {
  const popup=page==="popup", slow=page==="timeout";
  const recovery=navigationStops.has(page);
  const help=popup ? t(!supported?"popupsUnavailableHelp":allowPopups?"popupLimitHelp":"popupHelp") :
    slow ? t("timeoutHelp") : recovery ? t("navHelp") : delayed ? t("slowHelp") : "";
  if ($("status").title===help) return;
  $("siteDetails").dataset.recovery=String(recovery);
  $("status").title=help;
  setText("siteHelp",help);
  $("siteHelp").hidden=!help;
  // Make the same next step available from its control, even with the panel closed.
  $("popups").removeAttribute("aria-describedby");
  $("reload").removeAttribute("aria-describedby");
  if (slow || (popup && supported)) $(popup?"popups":"reload").setAttribute("aria-describedby","siteHelp");
}
// Older apps leave supportsFullscreen out and reject the command. F11 and Esc belong to Chrome and the app.
function fullscreenState(available,active) {
  const button=$("fullscreen");
  button.hidden=!available;
  button.dataset.active=String(active);
  button.title=t(active?"fullscreenExit":"fullscreen");
  button.setAttribute("aria-label",button.title);
}
// Older apps leave the list out. Anything unknown in it is ignored.
function offered(msg) {
  return Number.isInteger(msg.profile) && Array.isArray(msg.modes) ? MODES.filter(n=>msg.modes.includes(n)) : [];
}
function accept(msg) {
  approvals=msg.navigation===1;
  modes=offered(msg);
  mode=modes.length ? msg.profile : 0;
  const choice=$("mode").value;
  for (const id of ["mode","sessionMode"]) {
    $(id).replaceChildren(...[0,...modes].map(n=>new Option(n?"IE "+n:t("modeDefault"),n)));
  }
  $("mode").value=modes.includes(Number(choice)) ? choice : "0";
  $("choices").replaceChildren(...[...$("sessionMode").options].map(option=>{
    const button=document.createElement("button");
    button.textContent=option.text;
    button.setAttribute("aria-pressed",String(option.value===String(mode)));
    button.onclick=()=>{
      $("sessionMode").value=option.value;
      askMode();
      $(panel ? "dismiss" : "sessionMode").focus();
    };
    return button;
  }));
}
// This row is part of the header, so the native viewer moves down and never covers it.
function showPanel(name) {
  if (panel==="siteInfo") clearFeedback();
  panel=name;
  const checking=name==="checking", asking=name==="modeConfirm", choosing=name==="modeLabel", ending=name==="stopConfirm";
  $("panel").hidden=!name;
  $("panelText").textContent=name ? t(asking&&allowPopups?"modeConfirmPopups":name) : "";
  $("panelText").hidden=name==="siteInfo";
  $("origin").setAttribute("aria-expanded",String(name==="siteInfo"));
  $("statusAction").setAttribute("aria-expanded",String(name==="siteInfo"));
  $("statusAction").disabled=$("origin").disabled=checking;
  $("siteDetails").hidden=name!=="siteInfo";
  if (name==="siteInfo") siteDetails();
  $("reopen").hidden=!asking;
  if (asking) {
    const next=Number($("sessionMode").value);
    setText("reopen",next ? t("modeReopenIn").replace("{mode}","IE "+next) : t("modeReopen"));
  }
  $("stop").setAttribute("aria-expanded",String(ending));
  $("endNow").hidden=!ending;
  $("choices").hidden=!choosing;
  $("dismiss").textContent=t(ending?"keepViewing":asking||checking||choosing?"cancel":"dismiss");
  $("sessionMode").disabled=$("java").disabled=checking;
  if (!asking && !checking) $("sessionMode").value=String(mode);
  $("java").setAttribute("aria-expanded",String(name.startsWith("java")));
}
function askMode() {
  showPanel(Number($("sessionMode").value)===mode ? "" : "modeConfirm");
}
// Chrome opens a list in a window of its own, and the native viewer can cover that window.
// While the viewer is shown, offer the same choices in the header.
function openModes(event) {
  if (document.body.dataset.overlay!=="true" || $("sessionMode").disabled) return;
  event.preventDefault();
  if (panel==="modeLabel") {
    showPanel("");
    $("sessionMode").focus();
    return;
  }
  showPanel("modeLabel");
  $("choices").querySelector("[aria-pressed=true]").focus();
}
function javaInfo() {
  return java==="missing" ? "javaMissingInfo" : java ? "javaUnknownInfo" : "";
}
// A registered plug-in may still be blocked or fail, so the header makes no claim about it.
function javaState(value) {
  java=value==="missing" || value==="unknown" ? value : "";
  const button=$("java");
  button.hidden=!java;
  button.title=java ? t(java==="missing"?"javaMissing":"javaUnknown") : "";
  button.setAttribute("aria-label",button.title);
  $("sessionMode").hidden=!modes.length;
  $("tools").hidden=!java && !modes.length;
  if (panel.startsWith("java") && panel!==javaInfo()) showPanel(javaInfo());
}
// The app reports where the main window is now. Accept only a bare canonical origin, so that
// a path, a query or a sign-in name can never reach the header or the tab title.
function showOrigin(value) {
  if (typeof value!=="string" || value.length>4096) return;
  try {
    const url=new URL(value);
    if (!/^https?:$/.test(url.protocol) || url.origin!==value) return;
    $("originText").textContent=$("origin").title=value;
    $("origin").setAttribute("aria-label",t("siteInfo")+" · "+value);
    document.title="CompatTab · "+url.host;
    return value;
  } catch {} // Keep the last confirmed site.
}
function clearFeedback() {
  siteAction++;
  $("siteFeedback").textContent="";
}
function siteDetails() {
  const actual=lastView?.mode;
  setText("siteLabel",t(currentOrigin?"currentSite":"requested"));
  // A page may finish loading while the user is selecting this address.
  setText("siteAddress",currentOrigin||$("origin").title);
  $("copySite").hidden=!currentOrigin;
  $("chosenRow").hidden=!modes.length;
  setText("chosenMode",mode?"IE "+mode:t("modeDefault"));
  $("actualRow").hidden=!actual;
  setText("actualMode",actual?"IE "+actual:"");
}
function attachFailed(timedOut=false) {
  // The host processes return requests in order, with one refusal per
  // failed attempt. A UI timeout does not cancel the command on the wire.
  if (!timedOut && pendingReturns>0) {
    pendingReturns--;
    if (pendingReturns>0) return;
  }
  if (!attaching) return;
  stopAttach();
  setText("attachError",t(timedOut?"attachDelayed":"attachFailed"));
  $("attachError").hidden=false;
  // Disabling the pending button moves focus to the body. Leave an intervening
  // click or Tab key alone when the reply takes a while.
  if (document.activeElement===document.body) $("attach").focus({preventScroll:true});
}
// Windows normally reports a page timeout after 20s. A busy plug-in can
// prevent that UI timer from running. Give guidance without restarting it.
function slowLoading() {
  if (state!=="viewing" || lastView?.page!=="loading") return;
  delayed=true;
  viewNotice(lastView);
}
function viewNotice(msg) {
  const obscured=!msg.window && msg.shown===false && !msg.fullscreen;
  const stopped=navigationStops.has(msg.page);
  let key=stages.has(msg.page)?msg.page:"loading";
  if (key==="popup") key=!msg.supportsPopups?"popupsUnavailable":allowPopups?"popupFailed":"popup";
  popupLabel(key==="popup");
  if (key==="ready" && obscured) key="smallWindow";
  if (delayed) key="timeout";
  status((msg.mode?"IE "+msg.mode+" · ":"")+t(key),warnings.has(msg.page)||key==="smallWindow"||delayed,
    warnings.has(msg.page)||delayed);
  guidance(msg.page,msg.supportsPopups);
  const waiting=key==="loading", help=$("siteHelp").textContent;
  setText("sessionTitle",t(msg.window?"windowTitle":help||waiting?key:"hiddenTitle"));
  setText("detail",msg.window?t("windowInfo"):help||(waiting?"":t("hiddenInfo")));
  $("detachHere").hidden=!obscured || !!help || waiting || moved;
  $("navHere").hidden=!obscured || !stopped;
  if ($("navHere").hidden) setText("navFeedback","");
}
function showState(msg) {
  // Keep the last rendered values. IE can emit several notifications for a single
  // navigation. ResizeObserver handles actual changes to toolbar height.
  const previous=lastView;
  let originChanged=false;
  // The app initializes CurrentSite from the request, even if the first page
  // times out. A different origin is reported only after a committed navigation.
  if (approvals && msg.origin!==currentOrigin &&
      (currentOrigin || msg.page==="ready" || msg.origin!==$("origin").title)) {
    const origin=showOrigin(msg.origin);
    if (origin) {
      currentOrigin=origin;
      clearFeedback();
      originChanged=true;
    }
  }
  const changed=key=>!previous || previous[key]!==msg[key];
  const windowChanged=changed("window"), visibilityChanged=windowChanged || changed("shown");
  const obscured=!msg.window && msg.shown===false && !msg.fullscreen;
  const focus=windowChanged ? document.activeElement?.id : "";
  if (visibilityChanged) document.body.dataset.overlay=String(!!msg.shown&&!msg.window);
  if (changed("back")) $("back").disabled=!msg.back;
  if (changed("forward")) $("forward").disabled=!msg.forward;
  if (windowChanged) {
    if (!msg.window) pendingReturns=0;
    $("detach").hidden=!!msg.window;
    $("focus").hidden=!msg.window;
    if (msg.window && ["detach","detachHere","fullscreen"].includes(focus)) $("focus").focus({preventScroll:true});
    const returning=attaching && (focus==="attach" || document.activeElement===document.body);
    if (!msg.window && (focus==="focus" || returning)) $("detach").focus({preventScroll:true});
  }
  if (windowChanged || changed("canAttach")) {
    $("attach").hidden=msg.window!==true || msg.canAttach!==true || moved;
    if ($("attach").hidden) stopAttach();
  }
  if (windowChanged || changed("supportsFullscreen") || changed("fullscreen"))
    fullscreenState(msg.supportsFullscreen===true && !msg.window,msg.fullscreen===true);
  if (visibilityChanged || changed("fullscreen")) {
    if (obscured && document.activeElement===$("fullscreen")) $("detach").focus({preventScroll:true});
    $("fullscreen").disabled=obscured;
  }
  if (changed("supportsPopups")) $("popups").disabled=!msg.supportsPopups;
  if (changed("popups")) popupState(!!msg.popups);
  if (changed("java")) javaState(msg.java);
  if (changed("page")) {
    clearTimeout(loadingTimer);
    delayed=false;
    if (msg.page==="loading") loadingTimer=setTimeout(slowLoading,25000);
  }
  if (visibilityChanged || changed("mode") || changed("page") || changed("popups") ||
      changed("supportsPopups") || changed("fullscreen")) viewNotice(msg);
  lastView=msg;
  if (panel==="siteInfo" && (originChanged || changed("mode"))) siteDetails();
  // A monitor change can reach the Windows viewer before Chrome reports it.
  if (visibilityChanged && obscured && selected && measuredScale!==devicePixelRatio) layout();
}
function start(target) {
  if (state!=="ready" || !port) return;
  resetSession();
  state="viewing";
  document.body.dataset.screen="viewing";
  document.body.dataset.overlay="false";
  pending=null;
  // Only another IE mode needs the address again. It stays in memory until the session ends.
  opened=modes.length ? target : null;
  $("site").textContent=$("url").value="";
  typedAddress();
  $("mode").value="0";
  $("launcher").hidden=true;
  $("actions").hidden=$("buttons").hidden=$("session").hidden=false;
  $("back").disabled=$("forward").disabled=$("popups").disabled=$("focus").hidden=true;
  $("detach").hidden=false;
  fullscreenState(false,false);
  popupState(false);
  javaState("");
  showPanel("");
  $("sessionTitle").textContent=t("loading");
  $("detail").textContent="";
  showOrigin(target.origin);
  status(t("loading"));
  // Leave Enter unbound while the user is still releasing the Open key.
  header.focus({preventScroll:true});
  const first=geometry();
  lastLayout=first;
  timer=setTimeout(()=>screen("stopped"),15000);
  const open={...first,type:"open",url:target.href,confirmed:!target.local};
  // Older apps reject an open message with any extra field.
  if (approvals) open.navigation=1;
  // A mode check can still fail or be cancelled. Remember first use only
  // after the selected app accepted the connection and we posted the address.
  if (send(open) && !accepted()) {
    try { localStorage.setItem("confirmed.v1","1"); } catch {}
  }
}
function accepted() {
  try { return localStorage.getItem("confirmed.v1")==="1"; } catch { return false; }
}
function stopTrial() {
  const previous=trial;
  trial=null;
  clearTimeout(previous?.timer);
  previous?.port.disconnect();
}
// Start the app for another IE mode beside the current connection. It gets only the hello message
// until it has proved its version and mode, so a failure leaves the open page and its input alone.
function tryMode(next,target) {
  stopTrial();
  if (identity?.windowId===null) return failMode();
  if (next && !modes.includes(next)) return failMode();
  try {
    trial={mode:next,target,port:connect(next),timer:setTimeout(failMode,8000)};
    trial.port.postMessage({type:"hello",locale});
  } catch { failMode(); }
}
function failMode() {
  stopTrial();
  if (state==="viewing") return showPanel("modeFailed");
  $("mode").value="0";
  screen("ready");
  $("modeError").hidden=false;
}
function finishMode(msg) {
  // Even a successful reply cannot take over while Cancel is being pressed.
  if (trial.withdrawing) {
    stopTrial();
    if (state==="viewing") showPanel("modeConfirm");
    else screen("ready");
    return;
  }
  const {mode:next,target,port:connection}=trial;
  if (compatibility(msg)!=="ready" || msg.profile!==next || (next && !offered(msg).includes(next))) return failMode();
  clearTimeout(trial.timer);
  trial=null;
  disconnect();
  port=connection;
  accept(msg);
  state="ready";
  start(target);
}
function connect(next) {
  const connection=chrome.runtime.connectNative(next ? CONFIG.host+".ie"+next : CONFIG.host);
  connection.onDisconnect.addListener(()=>{
    const error=chrome.runtime.lastError?.message||"";
    if (trial?.port===connection) return failMode();
    if (port!==connection) return;
    if (state==="viewing") screen("stopped");
    else if (/forbidden|denied|not allowed|blocked|disabled by/i.test(error)) screen("denied");
    else if (/native messaging host not found|host is not registered/i.test(error)) screen("setup");
    else screen("failure");
  });
  connection.onMessage.addListener(msg=>{
    if (trial?.port===connection) return finishMode(msg);
    if (port!==connection) return;
    if (state==="checking") {
      clearTimeout(timer);
      let result=compatibility(msg);
      if (result==="ready" && msg.profile!==undefined && msg.profile!==0) result="mismatch";
      if (result==="ready") accept(msg);
      screen(result,result==="update"?msg.version:"");
      if (result==="ready" && allowShortcut && pending?.local && accepted()) start(pending);
    } else if (state==="viewing" && msg?.type==="state") {
      clearTimeout(timer);
      showState(msg);
    }
    else if (state==="viewing" && msg?.type==="attachFailed") attachFailed();
    else if (state==="viewing" && msg?.type==="close") check();
    else screen(state==="viewing"?"stopped":"mismatch");
  });
  return connection;
}
function check(shortcut=false) {
  disconnect();
  screen("checking");
  if (identity?.windowId===null) {
    // Wait for onAttached, but leave an escape route if Chrome loses the event.
    timer=setTimeout(()=>{ identity=null; screen("startup"); },8000);
    return;
  }
  try {
    port=connect(0);
    allowShortcut=shortcut;
    timer=setTimeout(()=>screen("failure"),8000);
    send({type:"hello",locale});
  } catch {screen("failure");}
}
$("addressForm").onsubmit=e=>{
  e.preventDefault();
  if (state!=="ready") return;
  const problem={};
  const target=pending||parseTarget($("url").value,true,problem);
  if (!target) {
    setText("error",t(problem.tooLong?"addressTooLong":"invalid"));
    $("error").hidden=false;
    $("url").setAttribute("aria-invalid","true");
    $("url").setAttribute("aria-describedby","error");
    $("url").focus();
    return;
  }
  const next=Number($("mode").value);
  if (!modes.includes(next)) return start(target);
  screen("checking");
  $("cancel").hidden=false;
  tryMode(next,target);
};
function clearAddressError() {
  $("error").hidden=true;
  $("url").removeAttribute("aria-invalid");
  $("url").removeAttribute("aria-describedby");
}
function typedAddress() {
  // Show the resolved site for a missing scheme or a non-ASCII hostname.
  // Never duplicate the path, query or fragment, even for a pasted sign-in URL.
  const input=$("url").value,value=input.trim();
  const target=state==="ready" && !pending && value && !/^(h|ht|htt|https?)$/i.test(value) ? parseTarget(input,true) : null;
  const origin=target && (!/^https?:\/\//i.test(value) || target.origin.includes("xn--")) ? target.origin : "";
  setText("typedOrigin",origin);
  $("typed").hidden=!origin;
  if (origin) $("url").setAttribute("aria-describedby","typed");
}
$("url").oninput=()=>{
  if (missedHandoff) {
    missedHandoff=false;
    $("description").textContent=t("intro");
  }
  clearAddressError();
  typedAddress();
};
// A mouse click or Space is delivered on release. By then a late handshake
// could have sent an address or replaced a live document. Withdraw permission
// on press, leaving the actual cancel action and any unsent draft to the click.
for (const id of ["cancel","dismiss","stop"]) {
  const withdraw=event=>{
    if (event.defaultPrevented || event.isComposing) return;
    if (event.type==="pointerdown" ? event.button!==0 : !["Enter"," "].includes(event.key)) return;
    if (id==="cancel" && state==="checking") allowShortcut=false;
    if (trial && (id==="cancel" || panel==="checking")) trial.withdrawing=true;
  };
  $(id).addEventListener("pointerdown",withdraw);
  $(id).addEventListener("keydown",withdraw);
}
$("cancel").onclick=()=>{
  pending=null;
  // The first connection is still open while another IE mode is being checked.
  if (state==="ready" || trial) screen("ready");
  else screen(state,$("current").textContent);
};
$("retry").onclick=()=>identity ? check() : launch(false);
for (const type of ["back","forward","fullscreen","detach","focus"]) $(type).onclick=()=>send({type});
$("detachHere").onclick=()=>{
  if (state==="viewing" && !moved && !$("detachHere").hidden) send({type:"detach"});
};
$("reload").onclick=event=>{
  if (event.detail>1) return;
  send({type:"reload"});
};
$("popups").onclick=()=>send({type:allowPopups?"denyPopups":"allowPopups"});
$("stop").onclick=()=>{
  if (state!=="viewing") return;
  if (panel==="stopConfirm") return dismissPanel();
  // Never let a pending mode handshake replace the document during confirmation.
  stopTrial();
  showPanel("stopConfirm");
  $("dismiss").focus({preventScroll:true});
};
$("endNow").onclick=()=>{
  if (state==="viewing" && panel==="stopConfirm") check();
};
// Moving on to another action withdraws the destructive choice.
document.addEventListener("click",event=>{
  if (panel==="stopConfirm" && !event.target.closest("#panel,#stop")) showPanel("");
},true);
$("mode").onchange=()=>{ $("modeError").hidden=true; };
// Arrow keys change a closed list one step at a time, so keep the focus there.
$("sessionMode").onchange=askMode;
$("sessionMode").onmousedown=event=>{ if (event.button===0) openModes(event); };
$("sessionMode").onkeydown=event=>{
  if (event.defaultPrevented) return;
  if (["Enter"," ","F4"].includes(event.key) || (event.altKey && ["ArrowDown","ArrowUp"].includes(event.key))) openModes(event);
};
// Focus can move from Cancel to the address field or from a mode to its confirmation.
// Require a fresh press before activating the next control in the extension.
window.addEventListener("keydown",event=>{
  if (event.repeat && event.key==="Enter" && !event.isComposing) event.preventDefault();
},true);
$("reopen").onclick=()=>{
  if (state!=="viewing" || !opened || panel!=="modeConfirm") return;
  showPanel("checking");
  $("dismiss").focus();
  tryMode(Number($("sessionMode").value),opened);
};
$("java").onclick=()=>showPanel(panel.startsWith("java") ? "" : javaInfo());
$("statusAction").onclick=$("origin").onclick=event=>{
  if (panel==="siteInfo") return dismissPanel();
  siteTrigger=event.currentTarget.id;
  showPanel("siteInfo");
};
$("copySite").onclick=async()=>{
  // Never copy a path, credentials, the starting URL, or an unconfirmed site.
  if (!currentOrigin || panel!=="siteInfo") return;
  const action=++siteAction;
  try {
    await navigator.clipboard.writeText(currentOrigin);
    if (action===siteAction) $("siteFeedback").textContent=t("copied");
  } catch {
    if (action!==siteAction) return;
    window.getSelection()?.selectAllChildren($("siteAddress"));
    $("siteFeedback").textContent=t("copyHint");
  }
};
$("navHere").onclick=$("newTab").onclick=async event=>{
  const recovery=event.currentTarget===$("navHere");
  if (state!=="viewing" || (recovery ? $("navHere").hidden : panel!=="siteInfo") ||
      $("newTab").getAttribute("aria-disabled")==="true") return;
  // Keep keyboard focus and guard the request even if the panel is reopened.
  for (const id of ["newTab","navHere"]) $(id).setAttribute("aria-disabled","true");
  const feedback=recovery?"navFeedback":"siteFeedback";
  setText(feedback,"");
  const action=++siteAction;
  try {
    await chrome.tabs.create({url:chrome.runtime.getURL("viewer.html")});
    if (action===siteAction && panel==="siteInfo") dismissPanel();
  } catch {
    if (action===siteAction && (!recovery || !$("navHere").hidden)) setText(feedback,t("newTabFailed"));
  } finally {
    for (const id of ["newTab","navHere"]) $(id).removeAttribute("aria-disabled");
  }
};
$("attach").onclick=()=>{
  if (state!=="viewing" || attaching || moved || $("attach").hidden) return;
  $("attachError").hidden=true;
  attaching=$("attach").disabled=true;
  setText("attach",t("attaching"));
  $("attach").setAttribute("aria-busy","true");
  pendingReturns++;
  attachTimer=setTimeout(()=>attachFailed(true),8000);
  layout();
  send({type:"attach"});
};
function dismissPanel() {
  const trigger=$(panel==="siteInfo" ? siteTrigger : panel==="stopConfirm" ? "stop" :
    panel.startsWith("java") ? "java" : "sessionMode");
  stopTrial();
  showPanel("");
  (trigger.hidden?$("origin"):trigger).focus();
}
$("dismiss").onclick=dismissPanel;
window.addEventListener("keydown",event=>{
  if (event.key!=="Escape" || event.defaultPrevented || event.isComposing || !panel) return;
  event.preventDefault();
  dismissPanel();
});
// The port belongs to the Chrome window that created it. Invalidate any
// unfinished handshake as soon as the tab starts moving, even if a reply
// arrives before Chrome tells us which window the tab has joined.
function leaveWindow() {
  if (identity.windowId===null) return;
  launchMoves?.add(identity.id);
  identity.windowId=null;
  selectionId++;
  selected=false;
  clearTimeout(resumeTimer);
  if (state==="viewing") {
    moved=true;
    $("detachHere").hidden=true;
    stopAttach();
    $("attach").hidden=true;
    if (trial || panel==="stopConfirm") { stopTrial(); showPanel(""); }
    send({type:"detach"});
  } else if (state==="checking" || state==="ready") {
    check();
  }
}
chrome.tabs.onDetached.addListener((tabId,{oldWindowId})=>{
  if (!identity) { selectionId++; launchMoves?.add(tabId); return; }
  if (tabId===identity.id && oldWindowId===identity.windowId) leaveWindow();
});
chrome.tabs.onActivated.addListener(event=>{
  if (!identity) { selectionId++; return; }
  if (event.tabId===identity.id && event.windowId!==identity.windowId) return leaveWindow();
  if (event.windowId===identity.windowId) {
    selectionId++;
    selected=event.tabId===identity.id;
    launcherActivity();
    if (!selected && panel==="stopConfirm") dismissPanel();
    layout();
  }
});
chrome.tabs.onAttached.addListener((tabId,{newWindowId})=>{
  if (!identity) { selectionId++; launchMoves?.add(tabId); return; }
  if (tabId!==identity.id) return;
  leaveWindow();
  identity.windowId=newWindowId;
  const selection=++selectionId;
  selected=!document.hidden;
  // Activation can precede attachment, including when the destination is minimized.
  chrome.tabs.getCurrent().then(tab=>{
    if (tab && selectionId===selection && identity?.windowId===newWindowId && tab.windowId===newWindowId) {
      selected=tab.active;
      launcherActivity();
      layout();
    }
  }).catch(()=>{}); // Closing the tab invalidates the extension context.
  if (state==="checking" || state==="ready") check();
});
let resumeTimer;
function resume() {
  clearTimeout(resumeTimer);
  viewportChanged();
  if (document.hidden || (state!=="setup" && state!=="update")) return;
  // Window focus precedes the click that activated it. Keep the controls stable for that click.
  resumeTimer=setTimeout(()=>{
    if (!document.hidden && (state==="setup"||state==="update")) check();
  },450);
}
for (const control of ["download","cancel","retry"]) {
  for (const type of ["pointerdown","keydown"]) $(control).addEventListener(type,()=>clearTimeout(resumeTimer));
}
window.addEventListener("pagehide",()=>{
  launchId++;
  clearTimeout(startupTimer);
  selectionId++;
  identity=null;
  launchMoves=null;
  selected=false;
  pending=null;
  missedHandoff=false;
  $("site").textContent=$("url").value="";
  $("mode").value="0";
  state="";
  downloadStep="";
  typedAddress();
  disconnect();
  document.title="CompatTab";
  showPanel("");
});
window.addEventListener("pageshow",event=>{
  if (event.persisted) launch();
});
window.addEventListener("resize",viewportChanged);
window.addEventListener("focus",resume);
document.addEventListener("visibilitychange",resume);
// Use the border box (including the line directly above the native window).
new ResizeObserver(([entry])=>layout(entry.borderBoxSize?.[0]?.blockSize)).observe(header,{box:"border-box"});
async function launch(shortcut=true) {
  const id=++launchId;
  screen("checking");
  // A stalled Chrome API must not leave a blank tab. Late responses no
  // longer own the page and a retry never consumes the same handoff twice.
  const unavailable=()=>{
    if (id!==launchId) return;
    launchId++;
    clearTimeout(startupTimer);
    launchMoves=identity=null;
    selected=false;
    if (location.hash) {
      history.replaceState(null,"",location.pathname);
      missedHandoff=true;
    }
    screen("startup");
  };
  startupTimer=setTimeout(unavailable,8000);
  // A move may finish before either startup query resolves. Ask again only
  // if this tab moved, without treating another tab's activation as a move.
  const moves=launchMoves=new Set();
  try {
    if (location.hash) {
      let address;
      try { address=await chrome.runtime.sendMessage("take"); } catch {}
      if (id!==launchId) return;
      pending=parseTarget(address);
      missedHandoff=!pending;
      history.replaceState(null,"",location.pathname);
    }
    let seen=selectionId;
    const [initial,platform]=await Promise.all([chrome.tabs.getCurrent(),chrome.runtime.getPlatformInfo()]);
    if (id!==launchId) return;
    if (platform.os!=="win") {screen("unsupported");return;}
    // An activation or window move may have overtaken this first snapshot.
    // Once the tab ID is known, the normal listeners handle subsequent changes.
    let tab=initial;
    while (seen!==selectionId) {
      seen=selectionId;
      tab=await chrome.tabs.getCurrent();
      if (id!==launchId) return;
    }
    if (!Number.isInteger(tab?.id) || !Number.isInteger(tab?.windowId)) return unavailable();
    identity=tab;
    selected=!!identity.active;
    check(shortcut && !moves.has(identity.id));
  } catch {
    unavailable();
  } finally {
    if (id===launchId) {
      clearTimeout(startupTimer);
      launchMoves=null;
    }
  }
}
launch();
