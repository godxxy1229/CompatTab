// Exercise the toolbar handler, extension page and real native host with a loopback-only fixture.
"use strict";
const {chromium} = require("playwright");
const http = require("node:http");
const path = require("node:path");
const assert = require("node:assert/strict");
const {once} = require("node:events");
const root = path.resolve(process.argv[2] || path.join(__dirname,".."));
const folder = path.join(root,"extension");
const {id}=require("../tools/release.cjs");
const noHost = process.argv.includes("--unregistered");
// Opt in only on PCs without the 32-bit plug-in. No Java code or JAR is served.
const missingJava = process.argv.includes("--java-missing");
const requests = [], reports = [];
let command = "", base, other;

const fixture = http.createServer((req,res)=>{
  const url = new URL(req.url,base);
  res.setHeader("Cache-Control","no-store");
  if (url.pathname==="/poll") {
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
  res.end('<!doctype html><html><head><title>CompatTab self-test</title></head><body><h1>CompatTab</h1>'+
    (missingJava && url.pathname==="/start" ? '<object type="application/x-java-applet" width="1" height="1"></object>' : '')+
    '<script>var state="unavailable";try{var doc=new ActiveXObject("Msxml2.DOMDocument.6.0");'+
    'if(doc.loadXML("<test/>"))state="ok";}catch(err){}'+
    'var pixel=new Image();pixel.src="/report?mode="+document.documentMode+"&control="+state+"&page="+location.pathname+"&fragment="+location.hash.slice(1);'+
    'setInterval(function(){var x=new XMLHttpRequest();x.open("GET","/poll?t="+Date.now(),true);'+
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
      const event=ctx.waitForEvent("page",{timeout:8000});
      await worker.evaluate(url=>openViewer({url}),address);
      const p=await event;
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
    if (process.argv.includes("--move")) {
      // The confirmation tab has a live native port bound to the previous Chrome window.
      await page.evaluate(async()=>{
        const tab=await chrome.tabs.getCurrent();
        await chrome.windows.create({tabId:tab.id,focused:true,width:1150,height:740});
      });
      await page.bringToFront();
      await page.waitForSelector("#open");
      assert.equal(await page.innerText("#site"),base);
      assert.deepEqual(requests,[]);
    }
    await page.click("#open");
    const status=()=>page.innerText("#status");
    const overlay=()=>page.getAttribute("body","data-overlay");
    await wait(async()=>/IE 11/.test(await status()) && await overlay()==="true" && reports.length,"IE11 overlay",15000);
    console.log("First page",await status(),reports[0]);
    assert.equal(reports[0].mode,"11");
    assert.equal(reports[0].control,"ok");
    assert.equal(reports[0].fragment,"section");
    const background=await ctx.newPage();
    await background.bringToFront();
    await wait(async()=>await overlay()==="false","hide on tab change");
    await page.bringToFront();
    await wait(async()=>await overlay()==="true","restore overlay");
    await background.close();
    console.log("PASS tab visibility");
    command="other";
    await wait(async()=>/차단|blocked/i.test(await status()),"navigation blocked");
    assert.equal(externalVisits,0);
    command="popup";
    await wait(async()=>/팝업|pop-up/i.test(await status()),"popup blocked");
    assert.ok(!requests.includes("/popup"));
    await page.click("#popups");
    await wait(async()=>await page.getAttribute("#popups","aria-pressed")==="true","popup toggle");
    command="popup";
    await wait(()=>requests.includes("/popup"),"same-origin popup");
    // Only four simultaneous popups are permitted. Opening six in a row checks window.close().
    for (let i=2;i<=6;i++) {
      await page.waitForTimeout(300);
      command="popup";
      await wait(()=>requests.filter(x=>x==="/popup").length>=i,"popup "+i);
    }
    console.log("PASS popup consent, close, reopen and different-port block");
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
    await page.click("#reload");
    await wait(()=>requests.filter(x=>x==="/start").length>=2,"initial page reloaded");
    await page.click("#detach");
    await page.waitForSelector("#focus");
    await page.bringToFront();
    await page.click("#stop");
    await page.waitForSelector("#url");
    assert.deepEqual(errors,[]);
    console.log("PASS browser history, reload, detach, end session");
    if (!process.argv.includes("--move")) {
      await page.close();
      const sessions=[];
      for(const n of [7,8,9,10,11]){
        page=await open(base+"/mode"+n);
        await page.selectOption("#mode",String(n));
        await page.click("#open");
        await wait(async()=>reports.some(x=>x.page==="/mode"+n && x.mode===String(n)) &&
          (await status()).includes("IE "+n+" "),"IE "+n+" profile",15000);
        sessions.push(page);
      }
      page=sessions[1];
      await page.bringToFront();
      await wait(async()=>await overlay()==="true","attached profile viewer");
      async function chooseIE10(){
        await page.click("#sessionMode");
        await page.locator("#choices").getByText("IE 10",{exact:true}).first().click();
      }
      await chooseIE10();
      await page.click("#dismiss");
      assert.equal(await page.inputValue("#sessionMode"),"8");
      await chooseIE10();
      await page.click("#reopen");
      await wait(async()=>reports.some(x=>x.page==="/mode8" && x.mode==="10") &&
        (await status()).includes("IE 10 "),"IE 8 to 10",15000);
      for(const [i,p] of sessions.entries()){
        assert.equal(await p.inputValue("#sessionMode"),String(i===1?10:7+i));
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
