// Exercise the toolbar handler, extension page and real native host with a loopback-only fixture.
"use strict";
const {chromium} = require("playwright");
const http = require("node:http");
const path = require("node:path");
const assert = require("node:assert/strict");
const {once} = require("node:events");
const root = path.resolve(process.argv.slice(2).find(arg=>!arg.startsWith("--")) || path.join(__dirname,".."));
const folder = path.join(root,"extension");
// All supported companions expect this store ID. Running a test must not generate release files.
const id="bhekndcladimmpioiinnpjlcofeoeiio";
const noHost = process.argv.includes("--unregistered");
const move = process.argv.includes("--move");
const requireAttach = !move && process.argv.includes("--require-attach");
const testFullscreen = process.argv.includes("--fullscreen");
// Opt in only on PCs without the 32-bit plug-in. No Java code or JAR is served.
const missingJava = process.argv.includes("--java-missing");
const requests = [], reports = [], polls = new Map();
const startLoads=()=>requests.filter(x=>x==="/start").length;
let command = "", base, other, pollingDocument;

const fixture = http.createServer((req,res)=>{
  const url = new URL(req.url,base);
  res.setHeader("Cache-Control","no-store");
  if (url.pathname==="/poll") {
    pollingDocument=url.searchParams.get("doc");
    polls.set(pollingDocument,(polls.get(pollingDocument)||0)+1);
    res.setHeader("Content-Type","text/plain");
    res.end(command);
    command="";
    return;
  }
  requests.push(url.pathname);
  if (url.pathname==="/report") {
    reports.push(Object.fromEntries(url.searchParams));
    return res.end("");
  }
  res.setHeader("Content-Type","text/html; charset=utf-8");
  if (/^\/mode\d+$/.test(url.pathname)) return res.end('<!doctype html><title>Selected mode</title>'+
    '<script>var i=new Image();i.src="/report?mode="+document.documentMode+"&page="+location.pathname;</script>');
  if (url.pathname==="/popup") return res.end('<!doctype html><title>Popup</title><script>setTimeout(function(){window.close()},80);</script>');
  // Identify the document on its existing poll, so a stale toolbar alone cannot pass a move.
  const docId=requests.length;
  res.end('<!doctype html><html><head><title>CompatTab self-test</title></head><body><h1>CompatTab</h1>'+
    (missingJava && url.pathname==="/start" ? '<object type="application/x-java-applet" width="1" height="1"></object>' : '')+
    '<script>var state="unavailable";try{var doc=new ActiveXObject("Msxml2.DOMDocument.6.0");'+
    'if(doc.loadXML("<test/>"))state="ok";}catch(err){}'+
    'var pixel=new Image();pixel.src="/report?doc='+docId+'&mode="+document.documentMode+"&control="+state+"&page="+location.pathname+"&fragment="+location.hash.slice(1);'+
    'setInterval(function(){var x=new XMLHttpRequest();x.open("GET","/poll?doc='+docId+'&t="+Date.now(),true);'+
    'x.onload=function(){switch(x.responseText){case "popup":window.open("/popup","_blank");break;'+
    'case "next":location.href="/second";break;case "other":location.href="'+other+'/other";break;}};x.send();},180);'+
    '</script></body></html>');
});
let externalVisits = 0;
const second = http.createServer((req,res)=>{ externalVisits++;res.end("Other port"); });
async function listen(server) {
  server.listen(0,"127.0.0.1");
  await once(server,"listening");
  return "http://127.0.0.1:"+server.address().port;
}
async function wait(fn,desc,ms=6000) {
  for(const until=Date.now()+ms;Date.now()<until;) {
    if (await fn()) return;
    await new Promise(r=>setTimeout(r,90));
  }
  throw new Error("Timed out waiting for "+desc);
}
async function moveTab(page){
  const {sameTab,changedWindow}=await page.evaluate(async()=>{
    const tab=await chrome.tabs.getCurrent();
    const dest=await chrome.windows.create({tabId:tab.id,focused:true,width:1150,height:740});
    const current=await chrome.tabs.getCurrent();
    return {sameTab:current.id===tab.id,changedWindow:current.windowId===dest.id && dest.id!==tab.windowId};
  });
  assert.ok(sameTab && changedWindow,"the same tab moved to a different Chrome window");
  await page.bringToFront();
}
async function main(){
  base=await listen(fixture);
  other=await listen(second);
  const ctx=await chromium.launchPersistentContext("",{
    executablePath:process.env.COMPATTAB_TEST_CHROME||undefined,
    headless:false,viewport:null,
    args:["--disable-extensions-except="+folder,"--load-extension="+folder,"--no-first-run","--window-size=1280,860"]
  });
  let page;
  const errors=[];
  ctx.on("page",p=>p.on("pageerror",e=>errors.push(e.message)));
  try {
    const worker=ctx.serviceWorkers()[0]||await ctx.waitForEvent("serviceworker",{timeout:8000});
    assert.equal(worker.url(),"chrome-extension://"+id+"/worker.js");
    async function open(address) {
      const [p]=await Promise.all([ctx.waitForEvent("page",{timeout:8000}),
        worker.evaluate(url=>openViewer({url}),address)]);
      p.setDefaultTimeout(5500);
      await p.bringToFront();
      await p.waitForURL("chrome-extension://"+id+"/viewer.html");
      return p;
    }
    const address=base+"/start?x=demo#section";
    page=await open("chrome://newtab/");
    if (noHost) {
      await page.waitForSelector("#installation");
      await page.close();
      for(const example of [address,"http://10.0.0.1/demo"]) {
        page=await open(example);
        await page.waitForSelector("#installation");
        assert.equal(await page.innerText("#site"),new URL(example).origin);
        assert.ok(!page.url().includes("demo"));
        assert.deepEqual(requests,[]);
        await page.click("#retry");
        await page.waitForSelector("#installation");
        await page.close();
      }
      console.log("PASS missing host, retry, preserved origin and no web requests");
      return;
    }
    await page.locator("#url").waitFor();
    assert.equal(await page.locator("#url").inputValue(),"");
    if (process.argv.includes("--idle")) {
      // This fixture owns a temporary browser profile and the extension under test.
      // A blank launcher must not keep an unused Windows app open indefinitely.
      const probe=()=>page.evaluate(()=>({active:selected,connected:!!port}));
      assert.deepEqual(await probe(),{active:true,connected:true});
      const [blank]=await Promise.all([ctx.waitForEvent("page",{timeout:8000}),page.evaluate(async()=>{
        const tab=await chrome.tabs.getCurrent();
        await chrome.tabs.create({windowId:tab.windowId,url:"about:blank"});
      })]);
      await blank.bringToFront();
      await wait(async()=>!(await probe()).active,"blank launcher hidden");
      await wait(async()=>!(await probe()).connected,"idle native connection to close",50000);
      assert.deepEqual(requests,[]);
      await page.bringToFront();
      await wait(async()=>(await probe()).connected,"new connection after showing blank tab");
      await page.locator("#url").waitFor();
      assert.equal(await page.inputValue("#url"),"");
      assert.deepEqual(requests,[]);
      await blank.close();
      console.log("PASS hidden blank launcher disconnects and reconnects without opening a site");
    }
    if (process.env.COMPATTAB_PREVIEW) await page.screenshot({path:process.env.COMPATTAB_PREVIEW});
    await page.fill("#url","file:///C:/example");
    await page.click("button.primary[type=submit]");
    assert.equal(await page.isVisible("#error"),true);
    await page.close();
    page=await open(address);
    await page.waitForSelector("#open");
    assert.equal(await page.innerText("#site"),base);
    assert.ok(!page.url().includes("demo"));
    assert.deepEqual(requests,[]);
    if (move) {
      // The confirmation tab has a live native port bound to the previous Chrome window.
      await moveTab(page);
      await page.waitForSelector("#open");
      assert.equal(await page.innerText("#site"),base);
      assert.deepEqual(requests,[]);
    }
    // Read the choices and consent text for this connection. Site reporting (1.1.5)
    // and registered IE profiles (1.2.0) are independent capabilities.
    const labels=await page.evaluate(()=>Object.fromEntries(
      ["originHint","originHintApproved","requested","currentSite","ready","blocked","popup",
        "popupsUnavailable","popupsUnavailableHelp","windowTitle","modeDefault"]
        .map(key=>[key,chrome.i18n.getMessage(key)])));
    assert.ok(labels.ready && labels.blocked && labels.popup && labels.windowTitle,"missing localized viewer text");
    const scope=await page.textContent("#scope");
    const reportsOrigin=scope===labels.originHintApproved;
    if (!reportsOrigin) assert.equal(scope,labels.originHint);
    const hasModes=await page.isVisible("#mode");
    const modes=hasModes ? await page.locator("#mode").evaluate(select=>
      [...select.options].filter(o=>!o.hidden && !o.disabled && o.value!=="0").map(o=>o.value).sort((a,b)=>a-b)) : [];
    assert.equal(modes.length>0,hasModes,"a visible mode selector must offer an IE profile");
    await page.click("#open");
    const status=()=>page.innerText("#status");
    const overlay=()=>page.getAttribute("body","data-overlay");
    const ready=async()=>await status()==="IE 11 · "+labels.ready && await overlay()==="true";
    await wait(async()=>reports.length && await ready(),"IE11 overlay",15000);
    console.log("First page",await status(),reports[0]);
    assert.equal(reports[0].mode,"11");
    assert.equal(reports[0].control,"ok");
    assert.equal(reports[0].fragment,"section");
    assert.equal(await page.innerText("#originText"),base);
    assert.equal(await page.isVisible("#sessionMode"),hasModes);
    if (await page.isVisible("div#origin")) {
      // The 1.2.1 extension displays the origin without a site panel.
      assert.equal(labels.currentSite,"","expected an interactive site control");
      console.log("PASS read-only site header on the older extension");
    } else {
      await page.click("button#origin");
      await page.waitForSelector("#siteDetails");
      assert.equal(await page.innerText("#siteLabel"),reportsOrigin?labels.currentSite:labels.requested);
      // Check availability without clicking Copy or touching the user's clipboard.
      assert.equal(await page.isVisible("#copySite"),reportsOrigin,"only a reported site can be copied");
      if (reportsOrigin) assert.ok(await page.isEnabled("#copySite"));
      assert.equal(await page.innerText("#siteAddress"),base);
      assert.equal(await page.innerText("#actualMode"),"IE 11");
      assert.equal(await page.isVisible("#chosenRow"),hasModes);
      const [fresh]=await Promise.all([ctx.waitForEvent("page",{timeout:8000}),page.click("#newTab")]);
      try {
        await fresh.waitForSelector("#url",{timeout:8000});
        assert.equal(fresh.url(),"chrome-extension://"+id+"/viewer.html");
        assert.equal(await fresh.inputValue("#url"),"");
        await wait(async()=>await overlay()==="false","hide while entering another address");
      } finally { await fresh.close(); }
      await page.bringToFront();
      await wait(async()=>await overlay()==="true","keep original session");
      assert.equal(startLoads(),1);
      console.log("PASS",reportsOrigin?"current site and copy control":"requested site without copy",
        "with actual mode, fresh tab and preserved session");
    }
    // Keep the source window alive during the live move. Losing its HWND could
    // otherwise disable Return to tab even if the extension missed the move.
    const liveMove=move && hasModes;
    const [background]=await Promise.all([ctx.waitForEvent("page",{timeout:8000}),page.evaluate(async()=>{
      const tab=await chrome.tabs.getCurrent();
      await chrome.tabs.create({windowId:tab.windowId,url:"about:blank"});
    })]);
    await background.bringToFront();
    await wait(async()=>await overlay()==="false","hide on tab change");
    await page.bringToFront();
    await wait(async()=>await overlay()==="true","restore overlay");
    if (!liveMove) await background.close();
    console.log("PASS tab visibility");
    command="other";
    await wait(async()=>(await status()).endsWith(labels.blocked),"navigation blocked");
    assert.equal(externalVisits,0);
    const supportsPopups=await page.isEnabled("#popups");
    assert.equal(await page.getAttribute("#popups","aria-pressed"),"false");
    command="popup";
    const popupStatus=supportsPopups ? labels.popup : labels.popupsUnavailable || labels.popup;
    await wait(async()=>(await status()).endsWith(popupStatus),"popup blocked");
    assert.ok(!requests.includes("/popup"));
    if (supportsPopups) {
      await page.click("#popups");
      await wait(async()=>await page.getAttribute("#popups","aria-pressed")==="true","popup toggle");
      // Only four simultaneous popups are permitted. Opening six in a row checks window.close().
      for (let i=1;i<=6;i++) {
        if (i>1) await page.waitForTimeout(300);
        command="popup";
        await wait(()=>requests.filter(x=>x==="/popup").length>=i,"popup "+i);
      }
      console.log("PASS popup consent, close, reopen and different-port block");
    } else {
      if (labels.popupsUnavailableHelp) assert.equal(await page.getAttribute("#status","title"),labels.popupsUnavailableHelp);
      console.log("PASS unavailable pop-ups stayed blocked with a disabled control");
    }
    if (missingJava) {
      await page.click("#java");
      const expected=await worker.evaluate(()=>chrome.i18n.getMessage("javaMissingInfo"));
      assert.ok(expected.includes("32") && expected.includes("Java"));
      assert.equal(await page.innerText("#panelText"),expected);
      await page.click("#dismiss");
    }
    command="next";
    await wait(async()=>reports.some(x=>x.page==="/second") && await page.isEnabled("#back"),"same-origin navigation");
    if (missingJava) {
      await page.locator("#java").waitFor({state:"hidden"});
      console.log("PASS missing Java plug-in notice and reset on navigation");
    }
    await page.click("#back");
    await wait(async()=>await page.isEnabled("#forward"),"back");
    await page.click("#forward");
    await wait(async()=>!await page.isEnabled("#forward"),"forward");
    // Back may already have fetched /start again. Wait for a fresh report from
    // this reload and for the native viewer to finish loading before moving it.
    const beforeReload=requests.length, loads=startLoads();
    await page.click("#reload");
    const reloaded=()=>reports.find(r=>r.page==="/start" && Number(r.doc)>beforeReload);
    await wait(async()=>reloaded() && await ready(),"initial page reloaded",15000);
    const documentId=reloaded().doc;
    assert.equal(startLoads(),loads+1);
    // The native viewer covers the browser in full screen. Observe what the
    // companion reports to the toolbar and what the same IE page is doing.
    // The Windows tests separately exercise the exit hint and keyboard input.
    async function fullScreenCycle(step) {
      const toggle=page.locator("#fullscreen");
      await toggle.click();
      await page.locator('#fullscreen[data-active="true"]').waitFor();
      const entered=Date.now(), before=polls.get(documentId)||0;
      await wait(async()=>{
        assert.equal(await toggle.getAttribute("data-active"),"true","full screen ended early");
        assert.equal(startLoads(),loads+1,"full screen reloaded the page");
        return Date.now()-entered>=10000 && (polls.get(documentId)||0)>=before+3;
      },"full screen and live page for ten seconds",16000);
      await toggle.click();
      await page.locator('#fullscreen[data-active="false"]').waitFor();
      const after=polls.get(documentId)||0;
      await wait(async()=>await ready() && polls.get(documentId)>after,"same live document after full screen");
      assert.equal(startLoads(),loads+1,"leaving full screen reloaded the page");
      console.log("PASS full screen",step,"for at least 10 seconds, live document preserved");
    }
    if (testFullscreen) await fullScreenCycle("before detach");
    if (liveMove) await moveTab(page);
    else await page.click("#detach");
    await page.waitForSelector("#focus");
    await page.bringToFront();
    assert.equal(await overlay(),"false");
    assert.equal(await page.isVisible("#detach"),false);
    assert.equal(await page.innerText("#sessionTitle"),labels.windowTitle);
    assert.ok(await page.isEnabled("#focus"),"Show window must remain usable");
    if (liveMove) {
      assert.equal(await page.isVisible("#attach"),false,"cannot return to the old Chrome window");
    } else if (await page.isVisible("#attach")) {
      await page.click("#attach");
      await wait(async()=>await overlay()==="true" && await page.isVisible("#detach"),"return to the original tab");
      assert.equal(await page.isVisible("#focus"),false);
      console.log("PASS original tab restored");
      if (testFullscreen) await fullScreenCycle("after return");
    } else {
      assert.ok(!requireAttach,"expected a companion with return-to-tab support");
      console.log("INFO no return button offered");
    }
    pollingDocument=null;
    await wait(()=>pollingDocument===documentId || startLoads()!==loads+1,"same IE document still polling after the window change");
    assert.equal(startLoads(),loads+1,"window change reloaded the starting page");
    assert.equal(await page.getAttribute("#popups","aria-pressed"),String(supportsPopups),"pop-up permission changed");
    if (liveMove) {
      assert.ok(await page.isVisible("#focus"));
      assert.equal(await page.isVisible("#attach"),false,"a late state must not offer reattachment");
      assert.equal(await page.inputValue("#sessionMode"),"0");
    }
    assert.ok(await page.isEnabled("#stop"),"Stop must remain usable");
    // Only the released 1.2.1 extension ends immediately. The current extension
    // must ask even when connected to an older Windows app.
    const legacyStop=await page.evaluate(()=>chrome.runtime.getManifest().version==="1.2.1");
    const beforeStop=reports.length, detached=await page.isVisible("#focus");
    await page.click("#stop");
    if (!legacyStop) {
      await page.waitForSelector("#panel #dismiss:focus");
      await page.keyboard.press("Escape");
      await page.locator("#panel").waitFor({state:"hidden"});
      pollingDocument=null;
      await wait(()=>pollingDocument===documentId,"original IE document still polling after Escape");
      assert.equal(startLoads(),loads+1,"cancelling Stop reloaded the starting page");
      assert.equal(reports.length,beforeStop,"cancelling Stop replaced the document");
      assert.ok(await page.isVisible(detached?"#focus":"#detach"),"viewer still in its original window or tab");
      await page.click("#stop");
      await page.click("#endNow");
    }
    await page.waitForSelector("#url");
    assert.equal(await page.inputValue("#url"),"");
    if (liveMove) await background.close();
    assert.deepEqual(errors,[]);
    console.log("PASS history, reload,",liveMove?"live tab move and automatic detach,":"manual detach,",
      "preserved document and end session");
    if (!hasModes) console.log("INFO no IE profiles offered, tested the default session only");
    if (!move && hasModes) {
      await page.close();
      const sessions=new Map();
      for(const n of modes){
        page=await open(base+"/mode"+n);
        await page.selectOption("#mode",n);
        await page.click("#open");
        await wait(async()=>reports.some(x=>x.page==="/mode"+n && x.mode===n) &&
          (await status()).includes("IE "+n+" "),"IE "+n+" profile",15000);
        sessions.set(n,page);
      }
      // Prefer IE 8 to 10 on a full installation. A single registered profile
      // can still be switched back to the default app.
      const from=sessions.has("8")?"8":modes[0];
      const to=sessions.has("10") && from!=="10"?"10":modes.find(n=>n!==from)||"0";
      const target=to==="0"?labels.modeDefault:"IE "+to;
      const actual=to==="0"?reports[0].mode:to;
      page=sessions.get(from);
      await page.bringToFront();
      await wait(async()=>await overlay()==="true","attached profile viewer");
      async function chooseMode(){
        await page.click("#sessionMode");
        await page.locator("#choices").getByText(target,{exact:true}).click();
      }
      await chooseMode();
      await page.click("#dismiss");
      assert.equal(await page.inputValue("#sessionMode"),from);
      await chooseMode();
      const beforeSwitch=reports.length;
      await page.click("#reopen");
      await wait(async()=>reports.slice(beforeSwitch).some(x=>x.page==="/mode"+from && x.mode===actual) &&
        (await status()).includes("IE "+actual+" "),"IE "+from+" to "+target,15000);
      for(const [n,p] of sessions){
        assert.equal(await p.inputValue("#sessionMode"),n===from?to:n);
        await p.close();
      }
      assert.deepEqual(errors,[]);
      console.log("PASS independent IE profiles, cancel and reopen");
    }
  } catch(err) {
    if (page&&!page.isClosed()) console.error("Viewer",await page.innerText("body").catch(()=>""),requests,reports,errors);
    throw err;
  } finally {await ctx.close();}
}
main().catch(e=>{console.error(e);process.exitCode=1;}).finally(()=>{
  for(const server of [fixture,second]) {server.close();server.closeAllConnections();}
});
