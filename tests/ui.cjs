// Check the extension page in headless Chromium with a stubbed chrome.* API and a fake companion app.
// The extension is not installed. No Chrome profile, native host or remote site is used, and nothing
// here proves that IE or ActiveX renders. tests/chrome.cjs covers the real host.
//
//   $env:COMPATTAB_TEST_CHROME = "<chrome.exe>"; $env:NODE_PATH = "<node_modules>"; node .\tests\ui.cjs
//
// Set COMPATTAB_TEST_SHOTS to a folder to keep the screenshots apart from bin/screenshots.
"use strict";
const {chromium}=require("playwright");
const assert=require("node:assert/strict");
const fs=require("node:fs");
const http=require("node:http");
const path=require("node:path");
const vm=require("node:vm");
const {once}=require("node:events");

const root=path.join(__dirname,"..");
const reference=process.argv.includes("--study") && process.env.COMPATTAB_STUDY_SOURCE;
const folder=reference ? path.resolve(reference) : path.join(root,"extension");
const shots=path.resolve(root,process.env.COMPATTAB_TEST_SHOTS||path.join("bin","screenshots"));
const read=name=>fs.readFileSync(path.join(folder,name),"utf8");
const manifest=JSON.parse(read("manifest.json"));
const {CONFIG}=require(path.join(folder,"config.js"));
const LOCALES=["en","ko","ja","zh_CN","zh_TW"];
const text=Object.fromEntries(LOCALES.map(locale=>[locale,Object.fromEntries(
  Object.entries(JSON.parse(read("_locales/"+locale+"/messages.json"))).map(([key,value])=>[key,value.message]))]));

const SITE="https://intranet.example";
const SECRET=SITE+"/login?token=demo-secret#part";
const PRIVATE="http://10.20.30.40/app";
// Reserved name. It stands in for the store link and is never requested.
const DOWNLOAD="https://downloads.example/CompatTab-Setup.exe";
const HELLO={message:{type:"hello",version:CONFIG.minimum,protocol:CONFIG.protocol}};
const hello=(version,protocol=CONFIG.protocol)=>({message:{type:"hello",version,protocol}});
// From 1.1.5 the companion asks before it opens another HTTPS site and reports the current one.
const APPROVALS={message:{...hello("1.1.5").message,navigation:1}};
// From 1.2.0 the companion lists the IE modes that have their own registration. Each one is a separate host.
const profile=(number,extra={})=>({message:{...hello("1.2.0").message,navigation:1,profile:number,modes:[7,8,9,10,11],...extra}});
const modeHost=number=>CONFIG.host+(number?".ie"+number:"");
const MODES={reply:profile(0),replies:Object.fromEntries([7,8,9,10,11].map(number=>[modeHost(number),profile(number)]))};
const MISSING={error:"Specified native messaging host not found."};
const SIZES=[[1280,800],[901,640],[800,700],[671,700],[480,800],[360,740],[320,600]];
// The widths on both sides of each breakpoint for the mode controls.
const TOOL_SIZES=[[1600,900],[1481,900],[1480,900],[1279,800],[1081,700],[1080,700],[960,700],[900,700],[601,700],[600,700],...SIZES];
const PARTS=["requested","versions","installation","verified","preview","addressForm","manual","error",
  "open","download","retry","cancel","upgrade","session","actions","buttons","modes","modeError","tools","panel"];
const SCREENS={
  manual:{heading:"heading",body:"intro",status:"readyLabel",show:["addressForm","manual","open"]},
  startup:{heading:"startupTitle",body:"startupInfo",status:"startupTitle",warn:true,retry:"reconnect",show:["retry"]},
  confirm:{heading:"confirmTitle",body:"originHint",approved:"originHintApproved",status:"readyLabel",show:["addressForm","open"]},
  checking:{heading:"checking",body:"checkingInfo",status:"checking",show:[]},
  setup:{heading:"setupTitle",body:"setupInfo",status:"waiting",warn:true,retry:"retry",
    show:["installation","verified","download","retry","upgrade"]},
  update:{heading:"updateTitle",body:"updateInfo",status:"waiting",warn:true,retry:"retry",
    show:["versions","installation","verified","download","retry","upgrade"]},
  denied:{heading:"deniedTitle",body:"deniedInfo",status:"failureTitle",warn:true,retry:"reconnect",show:["retry","upgrade"]},
  failure:{heading:"failureTitle",body:"failureInfo",status:"failureTitle",warn:true,retry:"reconnect",show:["retry"]},
  mismatch:{heading:"mismatchTitle",body:"mismatchInfo",status:"failureTitle",warn:true,retry:"reconnect",show:["retry"]},
  stopped:{heading:"failureTitle",body:"failureOpen",status:"failureTitle",warn:true,retry:"reconnect",show:["retry"]},
  unsupported:{heading:"unsupportedTitle",body:"unsupportedInfo",status:"windows",warn:true,show:[]}
};

let passed=0, base, browser;
const failures=[], notes=[];
async function check(name,run) {
  try { await run(); passed++; console.log("PASS "+name); }
  catch (error) { failures.push(name); console.log("FAIL "+name+"\n     "+String(error.message).trim().replace(/\n/g,"\n     ")); }
}
async function until(run,label,limit=4000) {
  for (const end=Date.now()+limit;;) {
    if (await run()) return;
    if (Date.now()>end) throw new Error("Timed out waiting for "+label);
    await new Promise(done=>setTimeout(done,20));
  }
}

// ---- Fixture ----------------------------------------------------------------------------------
const server=http.createServer((request,response)=>{
  const name=new URL(request.url,"http://127.0.0.1").pathname.slice(1);
  const type={".html":"text/html",".js":"text/javascript",".css":"text/css",".png":"image/png",".svg":"image/svg+xml"}[path.extname(name)];
  if (!/^[a-z0-9]+\.[a-z]+$/.test(name) || !type || !fs.existsSync(path.join(folder,name))) {
    response.statusCode=404;
    return response.end();
  }
  let body=fs.readFileSync(path.join(folder,name));
  if (name==="config.js") body=body.toString("utf8").replace('download:""',"download:"+JSON.stringify(DOWNLOAD));
  response.setHeader("Content-Type",type+(type==="image/png"?"":"; charset=utf-8"));
  response.setHeader("Content-Security-Policy",manifest.content_security_policy.extension_pages);
  response.setHeader("Cache-Control","no-store");
  response.end(body);
});

// Runs in the page before its own scripts.
function stub(options) {
  const event=()=>{
    const listeners=[];
    return {addListener:listener=>listeners.push(listener),emit:(...values)=>listeners.forEach(listener=>listener(...values))};
  };
  const test=window.fake={reply:options.reply,replies:options.replies||{},delay:0,sent:[],hosts:[],ports:[],takes:0,port:null};
  const replyFor=host=>Object.hasOwn(test.replies,host)?test.replies[host]:test.reply;
  let lastError;
  const tabs={onActivated:event(),onDetached:event(),onAttached:event(),getCurrent:async()=>({id:7,windowId:3,active:true})};
  test.tabs=tabs;
  test.drop=(error,port=test.port)=>{
    if (!port.open) return;
    port.open=false;
    lastError=error?{message:error}:undefined;
    port.onDisconnect.emit(port);
    lastError=undefined;
  };
  test.emit=(message,port=test.port)=>{ if (port.open) port.onMessage.emit(message); };
  if (options.accepted) localStorage.setItem("confirmed.v1","1");
  // An ordinary page has a fixed chrome property that can be assigned but not redefined.
  window.chrome={
    i18n:{getMessage:key=>key==="@@ui_locale"?options.uiLocale:options.messages[key]||options.fallback[key]||""},
    tabs,
    runtime:{
      get lastError() {return lastError;},
      getPlatformInfo:async()=>({os:options.os||"win"}),
      sendMessage:async message=>{
        if (message!=="take") throw new Error("Unexpected message");
        return ++test.takes===1 ? options.address||null : null;
      },
      connectNative:host=>{
        if (replyFor(host)?.throws) throw new Error(replyFor(host).throws);
        const port={host,sent:[],open:true,onMessage:event(),onDisconnect:event(),disconnect() {this.open=false;},postMessage(message) {
          if (!this.open) throw new Error("Attempting to use a disconnected port object");
          const copy=JSON.parse(JSON.stringify(message));
          test.sent.push(copy);
          this.sent.push(copy);
          if (message.type==="hello" && replyFor(host)?.message) {
            const answer=replyFor(host).message;
            setTimeout(()=>{ if (port.open) port.onMessage.emit(answer); },test.delay);
          }
        }};
        test.hosts.push(host);
        test.ports.push(port);
        test.port=port;
        if (replyFor(host)?.error) {
          const error=replyFor(host).error;
          setTimeout(()=>test.drop(error,port),test.delay);
        }
        return port;
      }
    }
  };
}

async function visit(options,run) {
  const {locale="en",size=SIZES[0],scale=1,clock=false}=options;
  const context=await browser.newContext({viewport:{width:size[0],height:size[1]},deviceScaleFactor:scale,
    locale:locale.replace("_","-"),serviceWorkers:"block"});
  const errors=[], outside=[];
  try {
    await context.route(url=>url.origin!==base,route=>{ outside.push(route.request().url()); return route.abort(); });
    const page=await context.newPage();
    page.setDefaultTimeout(4000);
    page.on("pageerror",error=>errors.push(error.message));
    page.on("console",message=>{ if (message.type()==="error") errors.push(message.text()); });
    if (clock) await page.clock.install();
    await page.addInitScript(stub,{reply:options.reply,replies:options.replies,address:options.address,accepted:options.accepted,os:options.os,
      uiLocale:options.uiLocale||(locale==="en"?"en_US":locale),messages:text[locale],fallback:text.en});
    await page.goto(base+"/viewer.html"+(options.address || options.expired?"#one-use-ticket":""));
    await run(page,text[locale]);
    assert.deepEqual(errors,[],"page errors");
    assert.deepEqual(outside,[],"requests outside the fixture");
  } catch (error) {
    if (errors.length) error.message+="\nPage errors: "+errors.join(" | ");
    throw error;
  } finally { await context.close(); }
}

// ---- Helpers ----------------------------------------------------------------------------------
const view=page=>page.evaluate(parts=>{
  const find=id=>document.getElementById(id);
  const body=find("description").hidden?find("scope"):find("description");
  return {launcher:!find("launcher").hidden,heading:find("heading").textContent,body:body.textContent,
    status:find("status").textContent,warn:find("status").classList.contains("warn"),retry:find("retry").textContent,
    site:find("site").textContent,shown:parts.filter(id=>!find(id).closest("[hidden]")).sort()};
},PARTS);
async function at(page,strings,name,site="",extra=[]) {
  const screen=SCREENS[name];
  await until(async()=>{ const now=await view(page); return now.launcher && now.heading===strings[screen.heading] &&
    [strings[screen.body],strings[screen.approved]].includes(now.body); },
    "the "+name+" screen");
  const now=await view(page);
  assert.equal(now.status,strings[screen.status],name+" status");
  assert.equal(now.warn,!!screen.warn,name+" warning colour");
  assert.equal(now.site,site,name+" requested site");
  assert.deepEqual(now.shown,[...screen.show,...(site?["requested","cancel"]:[]),...extra].sort(),name+" visible parts");
  if (screen.retry) assert.equal(now.retry,strings[screen.retry],name+" retry label");
}
const sent=page=>page.evaluate(()=>window.fake.sent);
const reply=(page,value)=>page.evaluate(next=>{ window.fake.reply=next; },value);
const emit=(page,message)=>page.evaluate(value=>window.fake.emit(value),message);
async function endSession(page) {
  await page.click("#stop");
  await page.click("#endNow");
}
const STATE={type:"state",page:"ready",mode:"11",back:false,forward:false,window:false,popups:false,supportsPopups:true,shown:false};
// Apps with full screen add these fields. STATE stands for the apps that do not.
const FULLSCREEN={...STATE,shown:true,supportsFullscreen:true,fullscreen:false};
const NOTICES=["loading","ready","timeout","blocked","popup","unverified","unsupported","closed"];
const WARNINGS=["timeout","blocked","popup","unverified","unsupported"];
// The companion counts these keys and drops the connection if an older version sees another one.
const OPEN_KEYS=["bar","confirmed","height","type","url","visible","width"];
const place=page=>page.evaluate(()=>({text:document.getElementById("originText").textContent,
  tip:document.getElementById("origin").title,title:document.title}));
const placed=origin=>({text:origin,tip:origin,title:"CompatTab · "+new URL(origin).host});
const choices=(page,id)=>page.evaluate(name=>[...document.getElementById(name).options].map(option=>[option.value,option.textContent]),id);
async function noAddress(page,address) {
  const found=await page.evaluate(()=>({sent:window.fake.sent,href:location.href,title:document.title,
    stored:JSON.stringify(localStorage)+JSON.stringify(sessionStorage),history:JSON.stringify(history.state),
    markup:document.documentElement.outerHTML}));
  assert.ok(found.sent.every(message=>message.type==="hello" && Object.keys(message).join()==="type,locale"),
    "only the hello message may be sent before consent: "+JSON.stringify(found.sent));
  const host=new URL(address).host;
  for (const key of ["href","title","stored","history"]) assert.ok(!found[key].includes(host),key+" exposes the address");
  assert.ok(!found.href.includes("#"),"the hand-off ticket stays in the tab address");
  assert.ok(!found.markup.includes("demo-secret"),"the page shows address parameters");
}

// Runs in the page. Reports overflow, clipped text and overlapping controls.
function audit() {
  const issues=[], frameWidth=document.documentElement.clientWidth;
  const name=el=>el.id?"#"+el.id:el.tagName.toLowerCase()+(el.dataset.text?"["+el.dataset.text+"]":"");
  const box=el=>el.getBoundingClientRect();
  if (document.documentElement.scrollWidth>frameWidth) issues.push("page scrolls sideways");
  const items=[...document.querySelectorAll("header,header *,main *")].filter(el=>el.checkVisibility() && box(el).width);
  for (const el of items) {
    // The isolated text can extend beyond the clipped address in the session toolbar.
    if (el.id==="originText") continue;
    // Screen readers still get this label while only its icon has room.
    if (el.id==="popupLabel" && box(el).width<=1) continue;
    const own=box(el), frame=box(el.closest("section,header"));
    if (own.left<-1 || own.right>frameWidth+1) issues.push(name(el)+" is outside the window");
    if (own.left<frame.left-1 || own.right>frame.right+1 || own.top<frame.top-1 || own.bottom>frame.bottom+1) issues.push(name(el)+" leaves its container");
    if (el.id!=="origin" && el.tagName!=="INPUT" && getComputedStyle(el).display!=="inline" && el.scrollWidth>el.clientWidth+1) issues.push(name(el)+" clips its content");
  }
  const controls=items.filter(el=>el.matches("button,a,input,select,label,summary,#status,#origin,#panelText"));
  controls.forEach((one,index)=>controls.slice(index+1).forEach(two=>{
    if (one.id==="status" && two.id==="statusAction") return; // The status itself can open a help panel.
    const a=box(one), b=box(two);
    if (Math.min(a.right,b.right)-Math.max(a.left,b.left)>1 && Math.min(a.bottom,b.bottom)-Math.max(a.top,b.top)>1) issues.push(name(one)+" overlaps "+name(two));
  }));
  for (const el of controls.filter(el=>el.matches("button,a"))) if (!(el.getAttribute("aria-label")||el.textContent).trim()) issues.push(name(el)+" has no accessible name");
  for (const el of controls.filter(el=>el.matches("select"))) if (!(el.getAttribute("aria-label")||el.labels[0]?.textContent||"").trim()) issues.push(name(el)+" has no accessible name");
  return issues;
}
async function layouts(page,label,sizes=SIZES) {
  const issues=[];
  for (const [width,height] of sizes) {
    await page.setViewportSize({width,height});
    for (const issue of await page.evaluate(audit)) issues.push(label+" at "+width+"px, "+issue);
  }
  await page.setViewportSize({width:SIZES[0][0],height:SIZES[0][1]});
  return issues;
}
// Every visible string must come from the locale file or this short list.
async function localized(page,strings,extra=[]) {
  const allowed=new Set([...Object.values(strings),"CompatTab","·","!",...extra]);
  const found=await page.evaluate(()=>{
    const walker=document.createTreeWalker(document.body,NodeFilter.SHOW_TEXT), result=[];
    while (walker.nextNode()) {
      const value=walker.currentNode.textContent.trim();
      if (value && walker.currentNode.parentElement.checkVisibility()) result.push(value);
    }
    return result;
  });
  assert.deepEqual(found.filter(value=>!allowed.has(value)),[],"text missing from the locale file");
}
async function capture(page,locale,name) {
  const file=path.join(shots,locale,name+".png");
  fs.mkdirSync(path.dirname(file),{recursive:true});
  await page.screenshot({path:file,animations:"disabled"});
  const data=fs.readFileSync(file);
  assert.deepEqual([data.readUInt32BE(16),data.readUInt32BE(20)],[1280,800],"screenshot size");
  assert.equal(data[25],2,"screenshot must be RGB without transparency");
  const bottom=await page.evaluate(()=>document.getElementById("launcher").getBoundingClientRect().bottom);
  assert.ok(bottom<=800,"the launcher ends at "+Math.round(bottom)+"px and is cut off in the 800px screenshot");
}

// ---- Checks -----------------------------------------------------------------------------------
async function files() {
  const html=read("viewer.html"), script=read("viewer.js"), config=read("config.js");
  const used=new Set([...html.matchAll(/data-(?:text|tip)="([^"]+)"/g)].map(match=>match[1]));
  for (const match of JSON.stringify(manifest).matchAll(/__MSG_(\w+)__/g)) used.add(match[1]);
  for (const screen of Object.values(SCREENS)) for (const key of [screen.heading,screen.body,screen.status,screen.retry]) if (key) used.add(key);
  for (const match of script.matchAll(/"(\w+)"/g)) if (match[1] in text.en) used.add(match[1]);
  await check("locale files have the same keys and cover the page",()=>{
    for (const locale of LOCALES) {
      assert.deepEqual(Object.keys(text[locale]).sort(),Object.keys(text.en).sort(),locale);
      for (const key of used) assert.ok(text[locale][key]?.trim(),locale+" "+key);
      assert.ok(text[locale].extDescription.length<=132 && text[locale].extName.length<=75,locale+" store limits");
      if (locale!=="en") assert.deepEqual(Object.keys(text.en).filter(key=>text[locale][key]===text.en[key]),[],locale+" untranslated");
    }
  });
  await check("config.js has one replaceable download link",()=>assert.equal(config.split('download:""').length,2));
  const unused=Object.keys(text.en).filter(key=>!used.has(key));
  if (unused.length) notes.push("Unused messages in every locale: "+unused.join(", "));
}

async function perLocale(locale) {
  await check(locale+" larger text and high contrast keep actions in reach",()=>visit({locale,address:SITE,...MODES},async(page,strings)=>{
    await at(page,strings,"confirm",SITE,["modes"]);
    await page.emulateMedia({colorScheme:"dark",reducedMotion:"reduce"});
    // Enlarge UI text in this document without changing Chrome's font settings.
    await page.evaluate(()=>document.styleSheets[0].insertRule(
      "html,body,input,button,p,span,bdi,label,select,summary,div,a,header,aside,b {font-size:20px!important}"));
    const sizes=[[1280,800],[901,620],[661,600],[560,600],[375,667],[320,600]];
    assert.deepEqual(await layouts(page,"large consent controls",sizes),[]);
    await page.click("#cancel");
    await page.fill("#url",SITE);
    assert.deepEqual(await layouts(page,"large entry controls",sizes),[]);
    await page.click("#open");
    const shown={...FULLSCREEN,origin:SITE,java:"missing",popups:true};
    await emit(page,{...shown,page:"popup"});
    await page.click("#statusAction");
    assert.deepEqual(await layouts(page,"large site details",sizes),[]);
    await page.emulateMedia({forcedColors:"active"});
    await page.click("#stop");
    assert.deepEqual(await layouts(page,"high contrast end session",sizes),[]);
    await page.keyboard.press("Escape");
    await emit(page,{...shown,window:true,canAttach:true});
    assert.deepEqual(await layouts(page,"high contrast window actions",sizes),[]);
  }));
  await check(locale+" consent screen",()=>visit({locale,address:SITE,reply:HELLO},async(page,strings)=>{
    await at(page,strings,"confirm",SITE);
    await check(locale+" consent screenshot",()=>capture(page,locale,"confirm"));
    assert.ok(await page.isVisible("#controlNotice") && await page.isVisible("#agreement"),"first use and trust guidance");
    assert.equal(await page.getAttribute("#open","aria-describedby"),"site controlNotice");
    assert.equal(await page.innerText("#cancel"),strings.editAddress);
    for(const id of ["site","privacy","agreement","controlNotice"]) {
      const field=page.locator("#"+id);
      assert.ok(await field.isVisible(),id+" must be visible before first consent");
      const rect=await field.boundingBox();
      assert.ok(rect.y+rect.height<=(await page.locator("#open").boundingBox()).y,id+" must precede Open");
    }
    assert.equal(await page.getAttribute("html","lang"),locale.replace("_","-"));
    assert.deepEqual(await page.evaluate(()=>window.fake.hosts),[CONFIG.host]);
    assert.deepEqual(await sent(page),[{type:"hello",locale}]);
    await noAddress(page,SITE);
    await localized(page,strings,[SITE]);
    assert.doesNotMatch(await page.innerText("main"),/IPv?4|192\.168|10\.x/,"a private address example looks like a limit on sites");
    assert.ok(strings.agreement.includes(strings.more),"the first-use notice must name the section it refers to");
    const labels=await page.evaluate(()=>[...document.querySelectorAll("[data-text]:not(#retry)")].map(el=>[el.dataset.text,el.textContent]));
    for (const [key,value] of labels) assert.equal(value,strings[key],key);
    const tips=await page.evaluate(()=>[...document.querySelectorAll("[data-tip]")].map(el=>[el.dataset.tip,el.title,el.dataset.text?el.title:el.getAttribute("aria-label")]));
    for (const [key,title,label] of tips) assert.deepEqual([title,label],[strings[key],strings[key]],key);
    await page.click("summary");
    assert.equal(await page.innerText("#scope"),strings.originHint);
    assert.equal(await page.innerText("#addressInfo"),strings.addressInfo);
    assert.equal(await page.innerText("#limits"),strings.limits);
    assert.equal(await page.innerText("#privateInfo"),strings.privateInfo);
    for (const range of ["10.x.x.x","172.16","192.168.x.x"]) assert.ok(strings.privateInfo.includes(range),range);
    assert.deepEqual(await layouts(page,"consent"),[]);
  }));
  await check(locale+" guidance for apps that ask about other sites",()=>visit({locale,address:SITE,reply:APPROVALS},async(page,strings)=>{
    await until(async()=>(await view(page)).heading===strings.confirmTitle,"consent");
    await page.click("summary");
    assert.equal(await page.innerText("#scope"),strings.originHintApproved);
    assert.equal(await page.innerText("#limits"),strings.limitsApproved);
    await localized(page,strings,[SITE]);
    assert.deepEqual(await layouts(page,"consent with approvals"),[]);
    await check(locale+" details screenshot",()=>page.screenshot({path:path.join(shots,locale,"details.png"),fullPage:true,animations:"disabled"}));
    await page.click("#open");
    await emit(page,{...STATE,origin:SITE});
    assert.equal(await page.getAttribute("#popups","title"),strings.popupHintApproved);
    await emit(page,{...STATE,popups:true,origin:SITE});
    assert.equal(await page.getAttribute("#popups","title"),strings.popupBlockHint);
    await emit(page,{...STATE,page:"unverified",origin:"https://sign-in.example"});
    await check(locale+" stopped screenshot",()=>page.screenshot({path:path.join(shots,locale,"unverified.png"),animations:"disabled"}));
  }));
  await check(locale+" setup screen",()=>visit({locale,address:SITE,reply:MISSING},async(page,strings)=>{
    await until(async()=>await page.isVisible("#download"),"installer link");
    assert.equal(await page.innerText("#cancel"),strings.cancel);
    await at(page,strings,"setup",SITE);
    await check(locale+" setup screenshot",()=>capture(page,locale,"setup"));
    assert.equal(await page.getAttribute("#download","aria-describedby"),"verified");
    assert.equal(await page.innerText("#verified"),strings.publisher);
    await noAddress(page,SITE);
    assert.deepEqual(await page.evaluate(()=>{ const link=document.getElementById("download"); return [link.href,link.target,link.rel]; }),
      [DOWNLOAD,"_blank","noreferrer noopener"]);
    await page.click("summary");
    await localized(page,strings,[SITE]);
    assert.deepEqual(await layouts(page,"setup"),[]);
  }));
  await check(locale+" update screen",()=>visit({locale,address:SITE,reply:hello("1.0.9")},async(page,strings)=>{
    await at(page,strings,"update",SITE);
    assert.deepEqual([await page.textContent("#current"),await page.textContent("#required")],["1.0.9",CONFIG.minimum]);
    await noAddress(page,SITE);
    await localized(page,strings,[SITE,"1.0.9",CONFIG.minimum]);
    assert.deepEqual(await layouts(page,"update"),[]);
  }));
  await check(locale+" session header and notices",()=>visit({locale,address:"https://"+"department-".repeat(5)+"name.intranet-portal.example/",reply:HELLO},async(page,strings)=>{
    await until(async()=>(await view(page)).heading===strings.confirmTitle,"consent");
    assert.deepEqual(await layouts(page,"long site name"),[]);
    await page.click("#open");
    for (const name of NOTICES) {
      await emit(page,{...STATE,shown:true,page:name});
      const now=await view(page);
      assert.equal(now.status,"IE 11 · "+strings[name]);
      assert.equal(now.warn,WARNINGS.includes(name),name+" warning colour");
      assert.ok((await page.locator("header").boundingBox()).height<=48,name+" makes the desktop toolbar exceed 48 CSS pixels");
    }
    for (const name of ["unverified","unsupported"]) {
      await emit(page,{...STATE,page:name});
      assert.equal(await page.innerText("#sessionTitle"),strings[name]);
      assert.deepEqual(await layouts(page,name+" notice"),[]);
      await page.setViewportSize({width:901,height:640});
      assert.ok((await page.locator("#origin").boundingBox()).width>=150,"address lost behind controls on "+name);
      await page.setViewportSize({width:1280,height:800});
    }
    await emit(page,{...STATE,page:"blocked"});
    await page.setViewportSize({width:901,height:640});
    assert.ok((await page.locator("#origin").boundingBox()).width>=150,"address lost behind controls");
    await page.setViewportSize({width:1280,height:800});
    assert.equal(await page.innerText("#sessionTitle"),strings.blocked);
    assert.equal(await page.getAttribute("#popups","title"),strings.popupHint);
    assert.ok((await page.locator("header").boundingBox()).height<=48,"desktop toolbar exceeds 48 CSS pixels");
    assert.deepEqual([await page.textContent("#popups"),await page.textContent("#detail")],[strings.popupOff,strings.navHelp]);
    assert.deepEqual(await layouts(page,"session"),[]);
    await emit(page,{...STATE,page:"blocked",window:true,popups:true});
    assert.equal(await page.getAttribute("#popups","title"),strings.popupBlockHint);
    assert.equal(await page.innerText("#sessionTitle"),strings.windowTitle);
    assert.ok(await page.evaluate(()=>document.querySelector(".desktop").naturalWidth>0),"missing window illustration");
    assert.deepEqual([await page.textContent("#popups"),await page.textContent("#detail")],[strings.popupOn,strings.windowInfo]);
    assert.deepEqual(await layouts(page,"separate window"),[]);
  }));
  await check(locale+" full screen button",()=>visit({locale,address:"https://"+"department-".repeat(5)+"name.intranet-portal.example/",reply:APPROVALS},async(page,strings)=>{
    await until(async()=>(await view(page)).heading===strings.confirmTitle,"consent");
    await page.click("#open");
    for (const [active,key] of [[false,"fullscreen"],[true,"fullscreenExit"],[false,"fullscreen"]]) {
      await emit(page,{...FULLSCREEN,fullscreen:active});
      const button=page.locator("#fullscreen");
      assert.deepEqual([await button.getAttribute("title"),await button.getAttribute("aria-label")],[strings[key],strings[key]]);
      assert.deepEqual([await page.isVisible("#fullscreen .enter"),await page.isVisible("#fullscreen .exit")],[!active,active],"one icon for each state");
      assert.deepEqual(await layouts(page,key),[]);
      for (const [width,height] of SIZES) {
        await page.setViewportSize({width,height});
        const target=await button.boundingBox(), icon=await page.locator("#fullscreen svg").boundingBox();
        assert.ok(target.width>=34 && target.height>=34,"the button is too small at "+width+"px");
        assert.deepEqual([icon.width,icon.height],[18,18],"icon size at "+width+"px");
      }
      await page.setViewportSize({width:1280,height:800});
    }
    for (const name of NOTICES) {
      await emit(page,{...FULLSCREEN,shown:true,page:name});
      assert.deepEqual(await layouts(page,"full screen button with "+name),[]);
      assert.ok((await page.locator("header").boundingBox()).height<=48,name+" makes the desktop toolbar exceed 48 CSS pixels");
      await page.setViewportSize({width:901,height:640});
      assert.ok((await page.locator("#origin").boundingBox()).width>=150,"address lost behind controls on "+name);
      await page.setViewportSize({width:1280,height:800});
    }
    for (const [width,height] of [[1280,800],[901,640],[480,800],[320,600]]) {
      await page.setViewportSize({width,height});
      for (const active of [false,true]) {
        await emit(page,{...FULLSCREEN,fullscreen:active});
        await page.screenshot({path:path.join(shots,locale,"fullscreen-"+width+(active?"-on":"")+".png"),animations:"disabled"});
      }
    }
  }));
  await check(locale+" IE mode on the consent screen",()=>visit({locale,address:SITE,...MODES},async(page,strings)=>{
    await at(page,strings,"confirm",SITE,["modes"]);
    await check(locale+" IE mode screenshot",()=>capture(page,locale,"mode-confirm"));
    const list=page.getByRole("combobox",{name:strings.modeLabel});
    assert.equal(await list.getAttribute("id"),"mode","the visible label belongs to the list");
    assert.equal(await page.evaluate(()=>document.getElementById("mode").labels[0].textContent),strings.modeLabel);
    assert.deepEqual(await choices(page,"mode"),[["0",strings.modeDefault],...[11,10,9,8,7].map(number=>[String(number),"IE "+number])]);
    assert.equal(await page.inputValue("#mode"),"0","Default is selected first");
    assert.ok(!/11/.test(strings.modeDefault+strings.modeHint),"the app decides what Default means");
    await localized(page,strings,[SITE,...[11,10,9,8,7].map(number=>"IE "+number)]);
    assert.deepEqual(await layouts(page,"consent with IE modes",TOOL_SIZES),[]);
    await page.evaluate(host=>{ window.fake.replies[host]={error:"Native host has exited."}; },modeHost(8));
    await page.selectOption("#mode","8");
    await page.click("#open");
    await at(page,strings,"confirm",SITE,["modes","modeError"]);
    assert.equal(await page.innerText("#modeError"),strings.modeFailedOpen);
    assert.deepEqual(await layouts(page,"consent after a mode failed",TOOL_SIZES),[]);
  }));
  await check(locale+" IE mode and Java in the session header",()=>visit({locale,address:"https://"+"department-".repeat(5)+"name.intranet-portal.example/",...MODES},async(page,strings)=>{
    await until(async()=>(await view(page)).heading===strings.confirmTitle,"consent");
    await page.click("#open");
    const tip=await page.evaluate(()=>{ const el=document.getElementById("sessionMode"); return [el.title,el.getAttribute("aria-label")]; });
    assert.deepEqual(tip,[strings.modeLabel,strings.modeLabel]);
    for (const name of [...NOTICES,"popupFailed","popupsUnavailable","smallWindow"]) {
      const change=name==="smallWindow" ? {page:"ready",shown:false} :
        name==="popupFailed" ? {page:"popup",popups:true} :
        name==="popupsUnavailable" ? {page:"popup",supportsPopups:false} : {page:name};
      await emit(page,{...FULLSCREEN,java:"missing",...change});
      assert.equal((await view(page)).status,"IE 11 · "+strings[name],"the header still reports the actual mode");
      for (const [width,limit] of [[1600,48],[1280,48],[1279,48],[1081,48],[1080,84],[901,84]]) {
        await page.setViewportSize({width,height:800});
        assert.ok((await page.locator("header").boundingBox()).height<=limit,name+" makes the toolbar too high at "+width+"px");
        assert.ok((await page.locator("#origin").boundingBox()).width>=150,"address lost behind controls on "+name+" at "+width+"px");
      }
    }
    for (const name of ["ready","unverified"]) {
      await emit(page,{...FULLSCREEN,shown:true,page:name,java:"unknown"});
      assert.deepEqual(await layouts(page,"mode controls with "+name,TOOL_SIZES),[]);
      assert.deepEqual([await page.getAttribute("#java","title"),await page.getAttribute("#java","aria-label")],[strings.javaUnknown,strings.javaUnknown]);
    }
    await emit(page,{...FULLSCREEN,shown:true,java:"missing"});
    assert.deepEqual([await page.getAttribute("#java","title"),await page.innerText("#java")],[strings.javaMissing,"Java"]);
    assert.ok(strings.javaMissing.includes("Java") && strings.javaUnknown.includes("Java"),"the accessible name includes the visible label");
    const allowed=[await page.textContent("#originText"),"IE 11 · "+strings.ready,"Java",...[11,10,9,8,7].map(number=>"IE "+number)];
    const panel=async(name,buttons)=>{
      assert.equal(await page.innerText("#panelText"),strings[name]);
      assert.deepEqual(await page.locator("#panel button:visible").allInnerTexts(),buttons.map(key=>strings[key]||key),name+" buttons");
      await localized(page,strings,[...allowed,strings.modeReopenIn.replace("{mode}","IE 8")]);
      assert.deepEqual(await layouts(page,name,TOOL_SIZES),[]);
      for (const [width,height] of [[1280,800],[1024,700],[480,800]]) {
        await page.setViewportSize({width,height});
        await page.screenshot({path:path.join(shots,locale,name+"-"+width+".png"),animations:"disabled"});
      }
      await page.setViewportSize({width:1280,height:800});
    };
    await page.click("#sessionMode");
    await panel("modeLabel",["modeDefault",...[11,10,9,8,7].map(number=>"IE "+number),"cancel"]);
    await page.click("#dismiss");
    await page.click("#java");
    await panel("javaMissingInfo",["dismiss"]);
    for (const part of ["Java 8","32"]) assert.ok(strings.javaMissingInfo.includes(part),part);
    await emit(page,{...FULLSCREEN,shown:true,java:"unknown"});
    await panel("javaUnknownInfo",["dismiss"]);
    await page.click("#dismiss");
    await page.selectOption("#sessionMode","8");
    await panel("modeConfirm",["cancel",strings.modeReopenIn.replace("{mode}","IE 8")]);
    await page.evaluate(host=>{ window.fake.replies[host]={error:"Native host has exited."}; },modeHost(8));
    await page.click("#reopen");
    await until(async()=>await page.innerText("#panelText")===strings.modeFailed,"the failure note");
    await panel("modeFailed",["dismiss"]);
  }));
  if (locale==="en") return;
  await check(locale+" paragraphs fill their lines",()=>visit({locale,address:SITE,reply:MISSING},async(page,strings)=>{
    await at(page,strings,"setup",SITE);
    const short=[];
    for (const reply of [MISSING,HELLO]) {
      await page.evaluate(next=>{ window.fake.reply=next; },reply);
      await page.click("#retry");
      await at(page,strings,reply===HELLO?"confirm":"setup",SITE);
      short.push(...await page.evaluate(()=>["#heading","#description","#privacy","#agreement","aside span:last-child"].flatMap(selector=>{
        const el=document.querySelector(selector);
        if (!el.checkVisibility()) return [];
        const range=document.createRange(), full=el.getBoundingClientRect().width, lines=[];
        range.selectNodeContents(el);
        for (const line of range.getClientRects()) lines.push(line.width);
        return lines.slice(0,-1).filter(width=>width<full*.7).map(width=>selector+" breaks at "+Math.round(width/full*100)+"% of the line");
      })));
    }
    assert.deepEqual([...new Set(short)],[]);
  }));
  if (locale==="ko") return;
  await check(locale+" text avoids the Korean font",()=>visit({locale,address:SITE,reply:HELLO},async(page,strings)=>{
    await at(page,strings,"confirm",SITE);
    const session=await page.context().newCDPSession(page);
    await session.send("DOM.enable");
    await session.send("CSS.enable");
    const {root:documentNode}=await session.send("DOM.getDocument");
    const {nodeIds}=await session.send("DOM.querySelectorAll",{nodeId:documentNode.nodeId,selector:"#heading,#description,#privacy,#open"});
    const fonts=new Set();
    for (const nodeId of nodeIds) for (const font of (await session.send("CSS.getPlatformFontsForNode",{nodeId})).fonts) fonts.add(font.familyName);
    assert.ok(![...fonts].some(name=>/malgun|맑은/i.test(name)),"fonts in use: "+[...fonts].join(", "));
  }));
}

async function consent() {
  await check("the address leaves only after consent",()=>visit({address:SECRET,reply:HELLO},async(page,strings)=>{
    await at(page,strings,"confirm",SITE);
    await noAddress(page,SECRET);
    assert.equal(await page.evaluate(()=>window.fake.takes),1);
    await page.click("#open");
    const [first,open,...rest]=await sent(page);
    assert.deepEqual([first.type,rest],["hello",[]]);
    const bar=await page.evaluate(()=>Math.ceil(document.querySelector("header").getBoundingClientRect().height));
    assert.deepEqual(open,{type:"open",visible:true,width:1280,height:800,bar,url:SECRET,confirmed:true});
    const left=await page.evaluate(()=>({url:document.getElementById("url").value,markup:document.body.innerHTML,title:document.title,
      origin:document.getElementById("origin").textContent,stored:JSON.stringify(localStorage)}));
    assert.deepEqual([left.url,left.title,left.origin,left.stored],["","CompatTab · intranet.example",SITE,'{"confirmed.v1":"1"}']);
    assert.ok(!left.markup.includes("demo-secret"));
  }));
  await check("cancel forgets the requested site",()=>visit({address:SECRET,reply:HELLO},async(page,strings)=>{
    await at(page,strings,"confirm",SITE);
    await page.click("#cancel");
    await at(page,strings,"manual");
    assert.equal(await page.evaluate(()=>document.activeElement.id),"url");
    assert.equal(await page.inputValue("#url"),"");
    await noAddress(page,SECRET);
  }));
  await check("a private IPv4 address needs one confirmation",()=>visit({address:PRIVATE,reply:HELLO},async(page,strings)=>{
    await at(page,strings,"confirm","http://10.20.30.40");
    await noAddress(page,PRIVATE);
  }));
  await check("a confirmed user opens private IPv4 directly",()=>visit({address:PRIVATE,reply:HELLO,accepted:true},async page=>{
    await until(async()=>(await sent(page)).length===2,"the open message");
    const open=(await sent(page))[1];
    assert.deepEqual([open.type,open.url,open.confirmed],["open",PRIVATE,false]);
  }));
  await check("a confirmed user still approves other sites",()=>visit({address:SITE,reply:HELLO,accepted:true},async(page,strings)=>{
    await at(page,strings,"confirm",SITE);
    assert.equal(await page.isVisible("#agreement"),false);
    assert.equal(await page.isVisible("#privacy"),true);
    assert.equal(await page.isVisible("#controlNotice"),true);
    await noAddress(page,SITE);
  }));
  for (const [name,answer] of [["setup",MISSING],["update",hello("1.0.9")],["mismatch",hello(CONFIG.minimum,2)]]) {
    await check("a confirmed private address is held back on "+name,()=>visit({address:PRIVATE,reply:answer,accepted:true},async(page,strings)=>{
      await at(page,strings,name,"http://10.20.30.40");
      await noAddress(page,PRIVATE);
    }));
  }
  await check("manual entry rejects bad addresses",()=>visit({reply:HELLO},async(page,strings)=>{
    await at(page,strings,"manual");
    assert.equal(await page.evaluate(()=>window.fake.takes),0);
    for (const value of ["javascript:alert(1)","file:///C:/example","ftp://intranet.example","https://user:secret@intranet.example","https://intranet.example:0","http://10.1","https://intranet .example"]) {
      await page.fill("#url",value);
      assert.equal(await page.isVisible("#error"),false,"typing clears the error");
      await page.press("#url","Enter");
      assert.equal(await page.isVisible("#error"),true,value);
      assert.equal(await page.textContent("#error"),strings.invalid);
      assert.equal(await page.evaluate(()=>document.activeElement.id),"url");
    }
    assert.deepEqual(await page.evaluate(audit),[]);
    assert.deepEqual((await sent(page)).map(message=>message.type),["hello"]);
    await page.fill("#url","intranet.example/start");
    await page.press("#url","Enter");
    const open=(await sent(page))[1];
    assert.deepEqual([open.url,open.confirmed],["http://intranet.example/start",true]);
  }));
  await check("an oversized paste never opens a truncated address",()=>visit({reply:HELLO,locale:"ko"},async(page,strings)=>{
    await at(page,strings,"manual");
    const limit=(SITE+"/").padEnd(4096,"a");
    for (const value of [limit+"?continue=next",limit+" ".repeat(5000)+"suffix",SITE+"/"+"가".repeat(460)]) {
      await page.fill("#url","");
      await page.keyboard.insertText(value);
      await page.press("#url","Enter");
      assert.deepEqual((await sent(page)).map(m=>m.type),["hello"],"the entire address must fit");
      assert.equal(await page.isVisible("#error"),true);
      assert.equal(await page.textContent("#error"),strings.addressTooLong);
      assert.equal(await page.getAttribute("#url","aria-invalid"),"true");
      assert.equal(await page.evaluate(()=>document.activeElement.id),"url");
    }
    await page.fill("#url",limit);
    assert.equal(await page.isVisible("#error"),false);
    await page.press("#url","Enter");
    assert.equal((await sent(page))[1].url,limit);
  }));
  await check("the address error is linked to its field",()=>visit({reply:HELLO},async(page,strings)=>{
    await at(page,strings,"manual");
    assert.equal(await page.getAttribute("#url","aria-describedby"),null);
    await page.fill("#url","ftp://intranet.example");
    await page.press("#url","Enter");
    const field=await page.evaluate(()=>{ const el=document.getElementById("url"); return {describedby:el.getAttribute("aria-describedby"),invalid:el.getAttribute("aria-invalid")}; });
    assert.deepEqual(field,{describedby:"error",invalid:"true"});
    await page.fill("#url","https://intranet.example");
    assert.equal(await page.getAttribute("#url","aria-describedby"),null);
  }));
}

async function approvals() {
  const opened=async page=>(await sent(page)).filter(message=>message.type==="open").at(-1);
  const keys=message=>Object.keys(message).sort();
  for (const [label,answer] of [["1.1.0",HELLO],["1.1.4",hello("1.1.4")],["1.1.5 without the feature",hello("1.1.5")],
    ...[0,2,true,"1",null,[1]].map(navigation=>["navigation "+JSON.stringify(navigation),{message:{...hello("1.1.5").message,navigation}}])]) {
    await check("the open message stays unchanged for "+label,()=>visit({address:SECRET,reply:answer},async(page,strings)=>{
      await at(page,strings,"confirm",SITE);
      assert.equal(await page.textContent("#limits"),strings.limits);
      await page.click("#open");
      const open=await opened(page);
      assert.deepEqual(keys(open),OPEN_KEYS);
      assert.deepEqual([open.url,open.confirmed],[SECRET,true]);
      for (const name of NOTICES) {
        await emit(page,{...STATE,page:name});
        assert.deepEqual(await place(page),placed(SITE),"an older app stays on the requested site");
      }
      assert.equal(await page.getAttribute("#popups","title"),strings.popupHint);
    }));
  }
  await check("a newer app gets one extra field in the open message only",()=>visit({address:SECRET,reply:APPROVALS},async page=>{
    await page.click("#open");
    const open=await opened(page);
    assert.deepEqual(keys(open),[...OPEN_KEYS,"navigation"].sort());
    assert.deepEqual([open.url,open.confirmed,open.navigation],[SECRET,true,1]);
    await emit(page,{...STATE,back:true,forward:true});
    for (const id of ["back","forward","reload","popups","detach"]) await page.click("#"+id);
    await page.setViewportSize({width:900,height:700});
    await until(async()=>(await sent(page)).at(-1).width===900,"the resize message");
    assert.ok((await sent(page)).filter(message=>message.type!=="open").every(message=>!("navigation" in message)));
  }));
  await check("a confirmed private address also negotiates",()=>visit({address:PRIVATE,reply:APPROVALS,accepted:true},async page=>{
    await until(()=>opened(page),"the open message");
    const open=await opened(page);
    assert.deepEqual([open.url,open.confirmed,open.navigation],[PRIVATE,false,1]);
  }));
  await check("an outdated app cannot negotiate",()=>visit({address:SITE,reply:{message:{...hello("1.0.9").message,navigation:1}}},async(page,strings)=>{
    await at(page,strings,"update",SITE);
    assert.equal(await page.textContent("#limits"),strings.limits);
    await noAddress(page,SITE);
  }));
  await check("each connection negotiates again",()=>visit({reply:APPROVALS},async(page,strings)=>{
    for (const [negotiated,next] of [[true,hello("1.1.4")],[false,APPROVALS],[true,HELLO],[false,HELLO]]) {
      await at(page,strings,"manual");
      assert.equal(await page.textContent("#limits"),strings[negotiated?"limitsApproved":"limits"]);
      await page.fill("#url",SITE);
      await page.press("#url","Enter");
      assert.deepEqual(keys(await opened(page)),negotiated?[...OPEN_KEYS,"navigation"].sort():OPEN_KEYS);
      await emit(page,STATE);
      assert.equal(await page.getAttribute("#popups","title"),strings[negotiated?"popupHintApproved":"popupHint"]);
      await reply(page,next);
      await endSession(page);
    }
  }));
  await check("moving a tab to an older app withdraws the feature",()=>visit({address:SITE,reply:APPROVALS},async(page,strings)=>{
    await until(async()=>await page.textContent("#scope")===strings.originHintApproved,"the new guidance");
    await reply(page,hello("1.1.4"));
    await page.evaluate(()=>window.fake.tabs.onAttached.emit(7,{newWindowId:5}));
    await at(page,strings,"confirm",SITE);
    await page.click("#open");
    assert.deepEqual(keys(await opened(page)),OPEN_KEYS);
  }));
  await check("the header and title follow the main window",()=>visit({address:SECRET,reply:APPROVALS},async(page,strings)=>{
    await page.click("#open");
    assert.deepEqual(await place(page),placed(SITE));
    for (const origin of ["https://sign-in.example","https://sign-in.example:8443","http://10.20.30.40:8080","http://[fd00::1]:8080",
      "https://xn--bcher-kva.example","https://old_name.example",SITE]) {
      await emit(page,{...STATE,origin});
      assert.deepEqual(await place(page),placed(origin));
      // An app may leave the field out, or send null before it has anything to report.
      for (const message of [STATE,{...STATE,origin:null},{...STATE,page:"blocked"}]) {
        await emit(page,message);
        assert.deepEqual(await place(page),placed(origin));
      }
    }
    await emit(page,{...STATE,origin:"https://sign-in.example"});
    assert.equal(await page.evaluate(()=>JSON.stringify(localStorage)+JSON.stringify(sessionStorage)+location.href.includes("example")),
      '{"confirmed.v1":"1"}{}false',"the current site must not be stored");
    await endSession(page);
    await at(page,strings,"manual");
    assert.deepEqual(await place(page),{text:"",tip:"",title:"CompatTab"});
    await page.fill("#url",SITE);
    await page.press("#url","Enter");
    assert.deepEqual(await place(page),placed(SITE),"a new session starts from its own address");
  }));
  await check("anything but a canonical origin is ignored",()=>visit({address:SITE,reply:APPROVALS},async page=>{
    await page.click("#open");
    const current="https://sign-in.example";
    await emit(page,{...STATE,origin:current});
    for (const origin of ["https://evil.example/","https://evil.example/path","https://evil.example?token=demo-secret","https://evil.example#demo-secret",
      "https://user:demo-secret@evil.example","https://user@evil.example","https://@evil.example","HTTPS://evil.example","https://EVIL.example",
      "https://evil.example:443","http://evil.example:80","https://evil.example:","https:evil.example","https:\\\\evil.example"," https://evil.example",
      "https://evil.example\n","https://bücher-evil.example","http://10.1","http://[fd00:0:0:0:0:0:0:1]","//evil.example","evil.example","ftp://evil.example",
      "file://evil.example","javascript:alert(1)","data:text/html,evil","chrome-extension://evil","about:blank","null","",
      "https://"+"evil.".repeat(900)+"example",0,1,true,{},["https://evil.example"],{href:"https://evil.example"}]) {
      await emit(page,{...STATE,origin,shown:true});
      assert.deepEqual(await place(page),placed(current),JSON.stringify(origin).slice(0,80));
      const markup=await page.evaluate(()=>document.documentElement.outerHTML);
      assert.ok(!markup.includes("evil") && !markup.includes("demo-secret"),"the page repeats a rejected value");
    }
    assert.equal((await view(page)).status,"IE 11 · Open","the rest of the message still applies");
  }));
}

async function idleLauncher() {
  const activate=(page,id)=>page.evaluate(tabId=>window.fake.tabs.onActivated.emit({tabId,windowId:3}),id);
  const ports=page=>page.evaluate(()=>window.fake.ports.map(item=>item.open));
  const setup=run=>visit({...MODES,clock:true},async(page,strings)=>{
    await at(page,strings,"manual","",["modes"]);
    await run(page,strings);
  });
  await check("an inactive blank tab releases the app and rechecks without opening anything",()=>setup(async(page,strings)=>{
    await activate(page,8);
    await page.clock.fastForward(31000);
    assert.deepEqual(await ports(page),[false]);
    await activate(page,7);
    await at(page,strings,"manual","",["modes"]);
    assert.deepEqual(await ports(page),[false,true]);
    assert.deepEqual((await sent(page)).map(m=>m.type),["hello","hello"]);
    assert.equal(await page.evaluate(()=>localStorage.length),0);
    await page.fill("#url",SITE);
    await page.click("#open");
    assert.equal((await sent(page)).at(-1).url,SITE+"/");
  }));
  await check("a quick tab switch cancels the blank tab timer",()=>setup(async page=>{
    await activate(page,8);
    await page.clock.fastForward(12000);
    await activate(page,7);
    await page.clock.fastForward(60000);
    assert.deepEqual(await ports(page),[true]);
  }));
  await check("an app removed during idle time shows setup on return",()=>setup(async(page,strings)=>{
    await activate(page,8);
    await page.clock.fastForward(31000);
    await reply(page,MISSING);
    await activate(page,7);
    await at(page,strings,"setup");
    assert.deepEqual((await sent(page)).map(m=>m.type),["hello","hello"]);
  }));
  for (const kind of ["draft","chosen mode","confirmation","live page","separate window"]) {
    const address=kind==="confirmation"?SECRET:null;
    await check("background inactivity preserves "+kind,()=>visit({...MODES,address,clock:true},async(page,strings)=>{
      await at(page,strings,address?"confirm":"manual",address?SITE:"",["modes"]);
      if (kind==="chosen mode") await page.selectOption("#mode","8");
      if (kind==="draft") await page.fill("#url",SECRET);
      if (kind==="live page" || kind==="separate window") {
        await page.fill("#url",SITE);
        await page.click("#open");
        const detached=kind==="separate window";
        await emit(page,{...FULLSCREEN,window:detached,canAttach:detached});
      }
      await activate(page,8);
      await page.clock.fastForward(65000);
      await activate(page,7);
      assert.deepEqual(await ports(page),[true]);
      if (kind==="draft") assert.equal(await page.inputValue("#url"),SECRET);
      if (kind==="chosen mode") assert.equal(await page.inputValue("#mode"),"8");
      if (address) await at(page,strings,"confirm",SITE,["modes"]);
      assert.equal((await sent(page)).filter(m=>m.type==="open").length,
        kind==="live page"||kind==="separate window"?1:0);
    }));
  }
}

async function connection() {
  await check("the heading has no focus ring when the page opens",()=>visit({address:SITE,reply:HELLO},async(page,strings)=>{
    await at(page,strings,"confirm",SITE);
    const heading=await page.evaluate(()=>{ const el=document.getElementById("heading"); return {focused:document.activeElement===el,outline:getComputedStyle(el).outlineStyle}; });
    assert.deepEqual(heading,{focused:true,outline:"none"});
    await page.keyboard.press("Tab");
    assert.equal(await page.evaluate(()=>getComputedStyle(document.activeElement).outlineStyle),"solid","keyboard focus stays visible on controls");
  }));
  // These are the messages in Chromium's own binary.
  for (const [error,name] of [
    [MISSING.error,"setup"],
    ["Access to the specified native messaging host is forbidden.","denied"],
    ["Access to the native messaging host was disabled by the system administrator.","denied"],
    ["Failed to start native messaging host.","failure"],
    ["Native host has exited.","failure"],
    ["Error when communicating with the native messaging host.","failure"]
  ]) await check("Chrome error opens "+name+": "+error,()=>visit({address:SITE,reply:{error}},async(page,strings)=>{
    await at(page,strings,name,SITE);
    await noAddress(page,SITE);
    assert.deepEqual(await layouts(page,name),[]);
  }));
  for (const [label,answer,name] of [
    ["the minimum version",hello(CONFIG.minimum),"confirm"],["a newer version",hello("2.0.0"),"confirm"],
    ["an older patch",hello("1.0.65535"),"update"],["an older major version",hello("0.9.0"),"update"],
    ["another protocol",hello(CONFIG.minimum,2),"mismatch"],["a malformed version",hello("1.1"),"mismatch"],
    ["an out-of-range version",hello("1.1.70000"),"mismatch"],["a host error",{message:{type:"error",reason:"host"}},"mismatch"],
    ["an early state message",{message:STATE},"mismatch"]
  ]) await check("version check handles "+label,()=>visit({address:SITE,reply:answer},async(page,strings)=>{
    await at(page,strings,name,SITE);
    await noAddress(page,SITE);
    assert.equal(await page.evaluate(()=>window.fake.port.open),name==="confirm","connection stays open only when compatible");
  }));
  await check("retry moves from setup to update to consent",()=>visit({address:SITE,reply:MISSING},async(page,strings)=>{
    await at(page,strings,"setup",SITE);
    await page.click("#retry");
    await at(page,strings,"setup",SITE);
    await reply(page,hello("1.0.9"));
    await page.click("#retry");
    await at(page,strings,"update",SITE);
    await reply(page,HELLO);
    await page.click("#retry");
    await at(page,strings,"confirm",SITE);
    assert.equal(await page.evaluate(()=>window.fake.hosts.length),4);
    await noAddress(page,SITE);
  }));
  await check("returning to the tab after setup rechecks once",()=>visit({address:SITE,reply:MISSING},async(page,strings)=>{
    await at(page,strings,"setup",SITE);
    await reply(page,HELLO);
    await page.evaluate(()=>{ document.dispatchEvent(new Event("visibilitychange")); window.dispatchEvent(new Event("focus")); });
    await at(page,strings,"confirm",SITE);
    assert.equal(await page.evaluate(()=>window.fake.hosts.length),2);
  }));
  await check("cancel during setup keeps the install steps",()=>visit({address:SITE,reply:MISSING},async(page,strings)=>{
    await at(page,strings,"setup",SITE);
    await page.click("#cancel");
    await at(page,strings,"setup");
    await reply(page,HELLO);
    await page.click("#retry");
    await at(page,strings,"manual");
  }));
  await check("clicking Download from another window works the first time",()=>visit({address:SITE,reply:MISSING},async(page,strings)=>{
    await at(page,strings,"setup",SITE);
    const box=await page.locator("#download").boundingBox();
    // Chrome focuses an inactive window before it delivers the click that activated it.
    await page.evaluate(()=>{
      window.clicks=0;
      window.fake.delay=250;
      document.getElementById("download").addEventListener("click",event=>{ event.preventDefault(); window.clicks++; });
      window.dispatchEvent(new Event("focus"));
    });
    await page.mouse.click(box.x+box.width/2,box.y+box.height/2);
    assert.equal(await page.evaluate(()=>window.clicks),1,"the recheck on focus hid the button and the click was lost");
  }));
  await check("no answer within 8 seconds shows a failure",()=>visit({address:SITE,reply:null,clock:true},async(page,strings)=>{
    await at(page,strings,"checking",SITE);
    await page.clock.fastForward(6000);
    await at(page,strings,"checking",SITE);
    await page.clock.fastForward(2100);
    await at(page,strings,"failure",SITE);
    await noAddress(page,SITE);
  }));
  await check("a viewer that never opens stops after 15 seconds",()=>visit({address:SITE,reply:HELLO,clock:true},async(page,strings)=>{
    await page.clock.runFor(10);
    await at(page,strings,"confirm",SITE);
    await page.click("#open");
    await page.clock.fastForward(15100);
    await at(page,strings,"stopped");
    assert.equal(await page.evaluate(()=>window.fake.port.open),false);
  }));
  await check("other systems never contact a host",()=>visit({address:SITE,reply:HELLO,os:"mac"},async(page,strings)=>{
    await at(page,strings,"unsupported",SITE);
    assert.deepEqual(await page.evaluate(()=>window.fake.hosts),[]);
    assert.deepEqual(await layouts(page,"unsupported"),[]);
  }));
}

async function session() {
  await check("moving a confirmation tab rebinds the host before sending the address",()=>visit({address:SECRET,reply:HELLO},async(page,strings)=>{
    await at(page,strings,"confirm",SITE);
    await page.evaluate(()=>{
      const {tabs,port}=window.fake;
      tabs.onAttached.emit(9,{newWindowId:5});
      if (window.fake.port!==port) throw new Error("another tab reconnected this viewer");
      tabs.onAttached.emit(7,{newWindowId:5});
      if (port.open) throw new Error("old window is still connected");
      port.onDisconnect.emit(port);
    });
    await at(page,strings,"confirm",SITE);
    await noAddress(page,SECRET);
    assert.equal((await sent(page)).length,2);
    await page.click("#open");
    await emit(page,STATE);
    await page.evaluate(()=>window.fake.tabs.onActivated.emit({tabId:10,windowId:3}));
    assert.equal((await sent(page)).at(-1).visible,true);
    await page.evaluate(()=>window.fake.tabs.onActivated.emit({tabId:8,windowId:5}));
    assert.equal((await sent(page)).at(-1).visible,false);
    await page.evaluate(()=>window.fake.tabs.onAttached.emit(7,{newWindowId:6}));
    // The header observer may send its size at any time, also just after this command.
    assert.deepEqual((await sent(page)).filter(m=>m.type!=="layout").at(-1),{type:"detach"});
    assert.equal((await sent(page)).filter(m=>m.type==="open").length,1);
  }));
  await check("restoring a cached tab never replays the site or reuses the old port",()=>visit({address:SECRET,reply:HELLO},async(page,strings)=>{
    await at(page,strings,"confirm",SITE);
    await page.click("#open");
    await emit(page,{...STATE,shown:true});
    await page.evaluate(()=>{
      window.dispatchEvent(new PageTransitionEvent("pagehide",{persisted:true}));
      if (window.fake.port.open) throw new Error("old connection is still open");
      window.dispatchEvent(new PageTransitionEvent("pageshow",{persisted:true}));
    });
    await at(page,strings,"manual");
    assert.equal(await page.title(),"CompatTab");
    assert.deepEqual((await sent(page)).map(m=>m.type),["hello","open","hello"]);
  }));
  await check("a delayed reply cannot open a moved private tab without fresh consent",()=>visit({address:PRIVATE,accepted:true,reply:null},async(page,strings)=>{
    await at(page,strings,"checking","http://10.20.30.40");
    await reply(page,HELLO);
    await page.evaluate(()=>{
      const {tabs,port,reply}=window.fake;
      tabs.onAttached.emit(7,{newWindowId:4});
      port.onMessage.emit(reply.message);
    });
    await at(page,strings,"confirm","http://10.20.30.40");
    await noAddress(page,PRIVATE);
  }));
  for (const first of ["detach","activate"]) await check(first+" before attachment invalidates the old private shortcut",()=>{
    return visit({address:PRIVATE,accepted:true,reply:null},async(page,strings)=>{
      await at(page,strings,"checking",new URL(PRIVATE).origin);
      await reply(page,HELLO);
      await page.evaluate(order=>{
        const {tabs,port,reply}=window.fake;
        tabs.onDetached.emit(8,{oldWindowId:3});
        if (!port.open) throw new Error("a different tab interrupted the connection");
        if (order==="detach") tabs.onDetached.emit(7,{oldWindowId:3});
        else tabs.onActivated.emit({tabId:7,windowId:5});
        port.onMessage.emit(reply.message);
        tabs.onAttached.emit(7,{newWindowId:5});
      },first);
      await at(page,strings,"confirm",new URL(PRIVATE).origin);
      await noAddress(page,PRIVATE);
      assert.deepEqual((await sent(page)).map(m=>m.type),["hello","hello"]);
    });
  });
  await check("opening and detaching preserve useful messages and keyboard focus",()=>visit({address:SITE,reply:HELLO},async(page,strings)=>{
    await at(page,strings,"confirm",SITE);
    await page.click("#open");
    await emit(page,{...STATE,page:"loading"});
    assert.equal(await page.evaluate(()=>document.activeElement.tagName),"HEADER");
    assert.equal(await page.innerText("#detail"),"");
    await page.focus("#detach");
    await page.keyboard.press("Enter");
    await emit(page,{...STATE,window:true});
    assert.equal(await page.evaluate(()=>document.activeElement.id),"focus");
  }));
  await check("session controls send one command each",()=>visit({address:SITE,reply:HELLO,scale:1.5},async(page,strings)=>{
    await at(page,strings,"confirm",SITE);
    await page.click("#open");
    assert.deepEqual((await view(page)).shown,["actions","buttons","session"]);
    for (const id of ["#back","#forward","#popups"]) assert.equal(await page.isDisabled(id),true,id);
    await emit(page,{...STATE,back:true,forward:true});
    const commands=async()=>(await sent(page)).filter(message=>!["hello","open","layout"].includes(message.type));
    for (const id of ["back","forward","reload","detach"]) await page.click("#"+id);
    await page.click("#popups");
    await emit(page,{...STATE,popups:true,window:true});
    assert.equal(await page.getAttribute("#popups","aria-pressed"),"true");
    assert.deepEqual([await page.isVisible("#detach"),await page.isVisible("#focus")],[false,true]);
    await page.click("#popups");
    await page.click("#focus");
    assert.deepEqual(await commands(),["back","forward","reload","detach","allowPopups","denyPopups","focus"].map(type=>({type})));
    const layout=async()=>(await sent(page)).filter(message=>message.type==="layout").at(-1);
    await page.setViewportSize({width:480,height:700});
    await until(async()=>(await layout())?.width===720,"the resize message");
    const bar=()=>page.evaluate(()=>Math.ceil(document.querySelector("header").getBoundingClientRect().height*devicePixelRatio));
    await until(async()=>(await layout()).bar===await bar(),"the header height message");
    assert.deepEqual(await layout(),{type:"layout",visible:true,width:720,height:1050,bar:await bar()});
    await page.evaluate(()=>window.fake.tabs.onActivated.emit({tabId:8,windowId:3}));
    assert.equal((await layout()).visible,false);
    await page.evaluate(()=>window.fake.tabs.onActivated.emit({tabId:7,windowId:3}));
    assert.equal((await layout()).visible,true);
    await emit(page,{...STATE,shown:true});
    assert.equal(await page.isVisible("main"),false,"page content is hidden behind the viewer");
    await emit(page,{...STATE,shown:true,window:true});
    assert.equal(await page.isVisible("main"),true);
  }));
  await check("a hidden viewer offers a window instead of an ineffective full screen command",()=>visit({address:SITE,reply:APPROVALS},async(page,strings)=>{
    await page.click("#open");
    await emit(page,FULLSCREEN);
    await page.focus("#fullscreen");
    await emit(page,{...FULLSCREEN,shown:false});
    assert.equal((await view(page)).status,"IE 11 · "+strings.smallWindow);
    assert.equal(await page.innerText("#sessionTitle"),strings.hiddenTitle);
    assert.equal(await page.isDisabled("#fullscreen"),true);
    assert.equal(await page.evaluate(()=>document.activeElement.id),"detach");
    await emit(page,FULLSCREEN);
    assert.equal(await page.isEnabled("#fullscreen"),true);
    assert.equal((await view(page)).status,"IE 11 · "+strings.ready);
    assert.ok(!(await sent(page)).some(m=>m.type==="fullscreen"));
  }));
  await check("full screen is offered only in the tab and only by apps that support it",()=>visit({address:SITE,reply:APPROVALS},async(page,strings)=>{
    const shown=()=>page.isVisible("#fullscreen");
    await until(async()=>(await view(page)).heading===strings.confirmTitle,"consent");
    assert.equal(await shown(),false,"before a session");
    await page.click("#open");
    assert.equal(await shown(),false,"before the app reports its features");
    await emit(page,FULLSCREEN);
    assert.equal(await shown(),true);
    for (const value of [undefined,null,false,0,1,"true",{}]) {
      await emit(page,{...FULLSCREEN,supportsFullscreen:value});
      assert.equal(await shown(),false,"supportsFullscreen "+JSON.stringify(value));
    }
    await emit(page,{...STATE,fullscreen:true});
    assert.equal(await shown(),false,"an app that leaves the feature out");
    await emit(page,{...FULLSCREEN,window:true});
    assert.deepEqual([await shown(),await page.isVisible("#focus")],[false,true],"separate window");
    await emit(page,{...FULLSCREEN,fullscreen:true});
    assert.equal(await shown(),true);
    await endSession(page);
    await until(async()=>(await view(page)).heading===strings.heading,"the start screen");
    assert.equal(await shown(),false,"after the session");
    await page.fill("#url",SITE);
    await page.press("#url","Enter");
    assert.equal(await shown(),false,"a new session waits for its own app");
    await emit(page,FULLSCREEN);
    assert.equal(await page.getAttribute("#fullscreen","title"),strings.fullscreen,"the previous state must not carry over");
  }));
  await check("the full screen button sends one command and waits for the app",()=>visit({address:SITE,reply:APPROVALS},async(page,strings)=>{
    await page.click("#open");
    await emit(page,FULLSCREEN);
    const commands=async()=>(await sent(page)).filter(message=>!["hello","open","layout"].includes(message.type));
    await page.click("#fullscreen");
    assert.deepEqual(await commands(),[{type:"fullscreen"}]);
    assert.equal(await page.getAttribute("#fullscreen","title"),strings.fullscreen,"the label follows the app");
    assert.equal(await page.evaluate(()=>document.fullscreenElement),null,"Chrome itself must not enter full screen");
    await emit(page,{...FULLSCREEN,fullscreen:true});
    assert.equal(await page.getAttribute("#fullscreen","title"),strings.fullscreenExit);
      await page.evaluate(()=>{
        Object.defineProperty(document,"hidden",{configurable:true,value:true});
        document.dispatchEvent(new Event("visibilitychange"));
      });
      const visible=async()=>(await sent(page)).filter(m=>m.type==="layout" || m.type==="open").at(-1).visible;
      assert.equal(await visible(),true,"covering Chrome is not a tab switch");
      await page.evaluate(()=>window.fake.tabs.onActivated.emit({tabId:8,windowId:3}));
      assert.equal(await visible(),false,"a different tab hides the viewer");
      await page.evaluate(()=>{
        window.fake.tabs.onActivated.emit({tabId:7,windowId:3});
        delete document.hidden;
      });
      assert.equal(await visible(),true);
    await page.focus("#fullscreen");
    await page.keyboard.press("Enter");
    assert.deepEqual(await commands(),[{type:"fullscreen"},{type:"fullscreen"}]);
    // The app can also leave full screen by itself.
    await emit(page,FULLSCREEN);
    assert.equal(await page.getAttribute("#fullscreen","title"),strings.fullscreen);
    assert.equal(await page.evaluate(()=>document.activeElement.id),"fullscreen","a state change keeps keyboard focus");
    await emit(page,{...FULLSCREEN,window:true});
    assert.equal(await page.evaluate(()=>document.activeElement.id),"focus","keyboard focus moves to a visible control");
  }));
  await check("F11 and Esc stay with Chrome",()=>visit({address:SITE,reply:APPROVALS},async page=>{
    await page.click("#open");
    for (const fullscreen of [false,true]) {
      await emit(page,{...FULLSCREEN,fullscreen});
      const before=(await sent(page)).length;
      const untouched=await page.evaluate(()=>["F11","Escape"].flatMap(key=>["header","#fullscreen","body"].flatMap(target=>["keydown","keyup"].map(type=>
        document.querySelector(target).dispatchEvent(new KeyboardEvent(type,{key,code:key,bubbles:true,cancelable:true}))))));
      assert.ok(untouched.every(Boolean),"the page cancels a browser shortcut");
      assert.deepEqual((await sent(page)).slice(before),[],"a browser shortcut sends a command");
    }
  }));
  for (const [label,finish] of [["End session",endSession],["closing the viewer",page=>emit(page,{type:"close"})]]) {
    await check(label+" returns to a clean start",()=>visit({address:SITE,reply:HELLO},async(page,strings)=>{
      await at(page,strings,"confirm",SITE);
      await page.click("#open");
      await emit(page,STATE);
      await finish(page);
      await at(page,strings,"manual");
      // Showing the confirmation row can resize an attached viewer. It must
      // never forward the address again or send a second user command.
      const messages=await sent(page);
      assert.deepEqual(messages.filter(m=>m.type!=="layout").map(m=>m.type),["hello","open","hello"]);
      for (const update of messages.filter(m=>m.type==="layout")) {
        assert.equal(label,"End session");
        assert.deepEqual(Object.keys(update).sort(),["bar","height","type","visible","width"]);
        assert.ok(update.bar>messages[1].bar);
      }
      assert.equal(await page.title(),"CompatTab");
    }));
  }
  for (const [label,stop] of [["a lost connection",page=>page.evaluate(()=>window.fake.drop("Native host has exited."))],
    ["a host error",page=>emit(page,{type:"error",reason:"host"})]]) {
    await check(label+" during a session offers retry",()=>visit({address:SITE,reply:HELLO},async(page,strings)=>{
      await at(page,strings,"confirm",SITE);
      await page.click("#open");
      await emit(page,STATE);
      await stop(page);
      await at(page,strings,"stopped");
      await page.click("#retry");
      await at(page,strings,"manual");
    }));
  }
}

async function modes() {
  const EXTRA=[...OPEN_KEYS,"navigation"].sort();
  const keys=message=>Object.keys(message).sort();
  const ports=page=>page.evaluate(()=>window.fake.ports.map(({host,open,sent})=>({host,open,sent})));
  const failing=(page,number,value)=>page.evaluate(([host,next])=>{ window.fake.replies[host]=next; },[modeHost(number),value]);
  // Top-level state in the page script. Nothing else can show that an address has left its memory.
  const memory=page=>page.evaluate(()=>[pending,opened,trial]);
  const panel=page=>page.evaluate(()=>document.getElementById("panel").hidden?"":document.getElementById("panelText").textContent);
  const focused=page=>page.evaluate(()=>document.activeElement.id||document.activeElement.tagName);
  const hidden=async(page,secret)=>{
    const found=await page.evaluate(()=>[document.documentElement.outerHTML,location.href,document.title,JSON.stringify(history.state),
      JSON.stringify(localStorage),JSON.stringify(sessionStorage),...[...document.querySelectorAll("input,select")].map(el=>el.value)].join("\n"));
    assert.ok(!found.includes(secret),"the page shows or stores the address");
  };
  const MODE_STATE={...FULLSCREEN,shown:true,java:"registered"};
  const session=async(page,strings,origin=SITE)=>{
    await at(page,strings,"confirm",origin,["modes"]);
    await page.click("#open");
    await emit(page,{...MODE_STATE,origin});
  };

  for (const [label,answer] of [["1.1.0",HELLO],["1.1.6",APPROVALS],["no profile",profile(undefined)],
    ...[undefined,null,"11",{},[],11,[6,12,"8",8.5,null,-8]].map(list=>["modes "+JSON.stringify(list),profile(0,{modes:list})])]) {
    await check("mode controls stay hidden for "+label,()=>visit({address:SECRET,reply:answer},async(page,strings)=>{
      await at(page,strings,"confirm",SITE);
      await page.click("#open");
      await emit(page,{...STATE,origin:SITE});
      assert.deepEqual((await view(page)).shown,["actions","buttons","session"]);
      assert.deepEqual(await page.evaluate(()=>window.fake.hosts),[CONFIG.host]);
      assert.deepEqual(await memory(page),[null,null,null],"an address without a further use is not kept");
      const open=(await sent(page))[1];
      assert.deepEqual([keys(open),open.url],[answer===HELLO?OPEN_KEYS:EXTRA,SECRET]);
    }));
  }
  await check("only known modes from the app are offered",()=>visit({address:SITE,reply:profile(0,{modes:[8,12,"9",6,11,8,10.5]})},async(page,strings)=>{
    await at(page,strings,"confirm",SITE,["modes"]);
    assert.deepEqual((await choices(page,"mode")).map(([value])=>value),["0","11","8"]);
    // A changed page cannot reach a host that the app has not listed.
    await page.evaluate(()=>{ const list=document.getElementById("mode"); list.add(new Option("IE 9","9")); list.value="9"; });
    await page.click("#open");
    assert.deepEqual(await page.evaluate(()=>window.fake.hosts),[CONFIG.host]);
  }));
  for (const number of [8,null,"0",-1]) await check("the first app must report the default profile, "+JSON.stringify(number),()=>visit({address:SITE,reply:profile(number)},async(page,strings)=>{
    await at(page,strings,"mismatch",SITE);
    await noAddress(page,SITE);
  }));

  await check("Default opens in the first connection",()=>visit({address:SECRET,...MODES},async(page,strings)=>{
    await session(page,strings);
    const [only,...rest]=await ports(page);
    assert.deepEqual([only.host,only.open,rest],[CONFIG.host,true,[]]);
    assert.deepEqual([keys(only.sent[1]),only.sent[1].url,await page.inputValue("#sessionMode")],[EXTRA,SECRET,"0"]);
    await hidden(page,"demo-secret");
  }));
  for (const number of [11,10,9,8,7]) await check("IE "+number+" opens only after its own app has answered",()=>visit({address:SECRET,...MODES},async(page,strings)=>{
    await at(page,strings,"confirm",SITE,["modes"]);
    await page.selectOption("#mode",String(number));
    assert.deepEqual(await page.evaluate(()=>window.fake.hosts),[CONFIG.host],"choosing a mode starts nothing");
    await failing(page,number,null);
    await page.click("#open");
    await at(page,strings,"checking",SITE);
    await noAddress(page,SECRET);
    await emit(page,profile(number).message);
    await until(async()=>(await sent(page)).some(message=>message.type==="open"),"the open message");
    const [first,second,...rest]=await ports(page);
    assert.deepEqual([first.host,first.open,first.sent],[CONFIG.host,false,[{type:"hello",locale:"en"}]]);
    assert.deepEqual([second.host,second.open,rest],[modeHost(number),true,[]]);
    assert.deepEqual(second.sent.map(message=>message.type).filter(type=>type!=="layout"),["hello","open"]);
    assert.deepEqual([keys(second.sent[1]),second.sent[1].url,second.sent[1].confirmed,second.sent[1].navigation],[EXTRA,SECRET,true,1]);
    await emit(page,{...MODE_STATE,mode:5});
    assert.equal(await page.inputValue("#sessionMode"),String(number));
    assert.equal((await view(page)).status,"IE 5 · Open","the page can use another document mode");
    await hidden(page,"demo-secret");
    assert.equal(await page.evaluate(()=>JSON.stringify(localStorage)+JSON.stringify(sessionStorage)),'{"confirmed.v1":"1"}{}',"the mode is not stored");
    await endSession(page);
    await at(page,strings,"manual","",["modes"]);
    assert.deepEqual([await page.inputValue("#mode"),(await ports(page)).at(-1).host],["0",CONFIG.host],"the next session starts from Default");
    assert.deepEqual(await memory(page),[null,null,null]);
  }));

  // None of these may receive an address or end what is open now.
  const refusals=[["another profile",profile(9)],["the default profile",profile(0)],["no profile",{message:{...APPROVALS.message,version:"1.2.0"}}],
    ["a list without the mode",profile(8,{modes:[11,9]})],["no list",profile(8,{modes:undefined})],["an old version",{message:{...profile(8).message,version:"1.0.9"}}],
    ["another protocol",{message:{...profile(8).message,protocol:2}}],["a host error",{message:{type:"error",reason:"host"}}],["a state message",{message:STATE}],
    ["a missing registration",MISSING],["a Chrome policy",{error:"Access to the specified native messaging host is forbidden."}],
    ["a crash",{error:"Native host has exited."}],["an exception",{throws:"Invalid native messaging host name"}]];
  for (const [label,answer] of refusals) await check("a mode app that answers with "+label+" gets no address",()=>visit({address:SECRET,...MODES},async(page,strings)=>{
    await at(page,strings,"confirm",SITE,["modes"]);
    await failing(page,8,answer);
    await page.selectOption("#mode","8");
    await page.click("#open");
    await at(page,strings,"confirm",SITE,["modes","modeError"]);
    await noAddress(page,SECRET);
    assert.deepEqual((await ports(page)).map(port=>port.open),answer.throws?[true]:[true,false]);
    assert.equal(await page.inputValue("#mode"),"0","Default is selected again");
    await page.click("#open");
    await emit(page,{...MODE_STATE,origin:SITE});
    // The same failure during a session keeps the page that is open.
    await page.selectOption("#sessionMode","8");
    await page.click("#reopen");
    await until(async()=>await panel(page)===strings.modeFailed,"the failure note");
    const before=await ports(page);
    assert.deepEqual([before[0].open,before[0].sent.filter(message=>message.type==="open").length],[true,1]);
    assert.ok(before.slice(1).every(port=>!port.open && port.sent.every(message=>message.type==="hello")),"a refused app got more than hello");
    assert.equal(await page.inputValue("#sessionMode"),"0","the list shows the mode in use");
    await page.evaluate(message=>window.fake.emit(message,window.fake.ports[0]),{...MODE_STATE,page:"popup",origin:SITE});
    assert.equal((await view(page)).status,"IE 11 · "+strings.popup);
    await page.click("#reload");
    assert.deepEqual((await ports(page))[0].sent.at(-1),{type:"reload"},"the session still takes commands");
    await page.click("#dismiss");
    assert.deepEqual([await panel(page),await focused(page)],["","sessionMode"]);
    await hidden(page,"demo-secret");
  }));
  await check("a silent mode app is dropped after 8 seconds",()=>visit({address:SECRET,...MODES,clock:true},async(page,strings)=>{
    await page.clock.runFor(10);
    await failing(page,8,null);
    await page.selectOption("#mode","8");
    await page.click("#open");
    await page.clock.fastForward(7900);
    await at(page,strings,"checking",SITE);
    await page.clock.fastForward(200);
    await at(page,strings,"confirm",SITE,["modes","modeError"]);
    await noAddress(page,SECRET);
    await page.click("#open");
    await page.evaluate(message=>window.fake.emit(message,window.fake.ports[0]),{...MODE_STATE,origin:SITE});
    assert.equal((await view(page)).status,"IE 11 · "+strings.ready);
    await page.selectOption("#sessionMode","8");
    await page.click("#reopen");
    await page.clock.fastForward(8100);
    assert.equal(await panel(page),strings.modeFailed);
    assert.deepEqual((await ports(page)).map(port=>port.open),[true,false,false]);
  }));
  await check("a typed address survives a mode that cannot start",()=>visit(MODES,async(page,strings)=>{
    await at(page,strings,"manual","",["modes"]);
    await failing(page,7,MISSING);
    await page.fill("#url",SECRET);
    await page.selectOption("#mode","7");
    await page.click("#open");
    await at(page,strings,"manual","",["modes","modeError"]);
    assert.equal(await page.inputValue("#url"),SECRET);
    assert.ok((await sent(page)).every(message=>message.type==="hello"));
    await page.selectOption("#mode","9");
    assert.equal(await page.isVisible("#modeError"),false,"a new choice clears the note");
    await page.press("#url","Enter");
    await until(async()=>(await sent(page)).some(message=>message.type==="open"),"the open message");
    assert.equal((await ports(page)).at(-1).host,modeHost(9));
    assert.equal(await page.inputValue("#url"),"");
  }));
  await check("Cancel while a mode starts returns to the form",()=>visit({address:SECRET,...MODES},async(page,strings)=>{
    await at(page,strings,"confirm",SITE,["modes"]);
    await failing(page,8,null);
    await page.selectOption("#mode","8");
    await page.click("#open");
    await at(page,strings,"checking",SITE);
    await page.click("#cancel");
    await at(page,strings,"manual","",["modes"]);
    await page.evaluate(message=>window.fake.ports[1].onMessage.emit(message),profile(8).message);
    await at(page,strings,"manual","",["modes"]);
    assert.deepEqual([await memory(page),(await ports(page)).map(port=>port.open)],[[null,null,null],[true,false]]);
    await noAddress(page,SECRET);
  }));
  await check("holding Enter on Cancel cannot resubmit the restored address",()=>visit(MODES,async(page,strings)=>{
    await at(page,strings,"manual","",["modes"]);
    await failing(page,8,null);
    await page.fill("#url",SECRET);
    await page.selectOption("#mode","8");
    await page.click("#open");
    await page.focus("#cancel");
    await page.keyboard.down("Enter");
    assert.equal(await page.evaluate(()=>document.activeElement.id),"url");
    await page.keyboard.down("Enter");
    await page.keyboard.up("Enter");
    await page.evaluate(message=>window.fake.ports[1].onMessage.emit(message),profile(8).message);
    await at(page,strings,"manual","",["modes"]);
    assert.equal(await page.inputValue("#url"),SECRET);
    assert.deepEqual((await ports(page)).map(p=>p.open),[true,false]);
    assert.deepEqual((await sent(page)).map(m=>m.type),["hello","hello"]);
  }));
  await check("moving the tab while a mode starts needs fresh consent",()=>visit({address:SECRET,...MODES},async(page,strings)=>{
    await at(page,strings,"confirm",SITE,["modes"]);
    await failing(page,8,null);
    await page.selectOption("#mode","8");
    await page.click("#open");
    await page.evaluate(message=>{
      window.fake.tabs.onAttached.emit(7,{newWindowId:5});
      window.fake.ports[1].onMessage.emit(message);
    },profile(8).message);
    await at(page,strings,"confirm",SITE,["modes"]);
    assert.equal(await page.inputValue("#mode"),"8","the choice stays with the tab");
    assert.deepEqual((await ports(page)).map(port=>port.open),[false,false,true]);
    await noAddress(page,SECRET);
  }));

  const PRIVATE_SECRET=PRIVATE+"?token=demo-secret#part", PRIVATE_ORIGIN=new URL(PRIVATE).origin;
  await check("a private address that opened at once can change its mode",()=>visit({address:PRIVATE_SECRET,accepted:true,...MODES},async(page,strings)=>{
    await until(async()=>(await sent(page)).length>=2,"the open message");
    await emit(page,{...MODE_STATE,back:true,origin:PRIVATE_ORIGIN});
    assert.deepEqual([(await ports(page)).length,await page.inputValue("#sessionMode")],[1,"0"]);
    const bar=async()=>(await sent(page)).filter(message=>message.bar).at(-1).bar;
    const compact=await bar();
    const commands=async()=>(await sent(page)).filter(message=>message.type!=="layout").length;
    const count=await commands();
    // The keyboard changes a closed list directly. The question must not move the focus.
    await page.focus("#sessionMode");
    await page.keyboard.press("ArrowDown");
    await page.keyboard.press("ArrowDown");
    assert.deepEqual([await page.inputValue("#sessionMode"),await focused(page),await panel(page)],["10","sessionMode",strings.modeConfirm]);
    await until(async()=>await bar()>compact,"room for the question above the native viewer");
    await page.keyboard.press("Tab");
    assert.equal(await focused(page),"dismiss","Cancel is the first answer after the list");
    await page.keyboard.press("Enter");
    assert.deepEqual([await panel(page),await page.inputValue("#sessionMode"),await focused(page)],["","0","sessionMode"]);
    await until(async()=>await bar()===compact,"the compact header");
    await page.selectOption("#sessionMode","8");
    await page.selectOption("#sessionMode","0");
    assert.equal(await panel(page),"","the current mode needs no question");
    assert.deepEqual([await commands(),(await ports(page)).length],[count,1],"nothing starts before the answer");

    await emit(page,{...MODE_STATE,origin:"https://sign-in.example"});
    await failing(page,8,null);
    await page.selectOption("#sessionMode","8");
    await page.click("#reopen");
    assert.deepEqual([await panel(page),await focused(page),await page.isDisabled("#sessionMode")],[strings.checking,"dismiss",true]);
    assert.deepEqual((await ports(page)).map(port=>port.open),[true,true],"the current page stays until the new app answers");
    await hidden(page,"demo-secret");
    await emit(page,profile(8).message);
    await until(async()=>(await ports(page))[1].sent.length>1,"the new session");
    const [first,second]=await ports(page);
    assert.deepEqual([first.open,first.sent.filter(message=>message.type==="open").length],[false,1]);
    assert.deepEqual([second.host,second.sent[0],keys(second.sent[1]),second.sent[1].url,second.sent[1].confirmed],
      [modeHost(8),{type:"hello",locale:"en"},EXTRA,PRIVATE_SECRET,false]);
    assert.equal(second.sent[1].bar,await page.evaluate(()=>Math.ceil(document.querySelector("header").getBoundingClientRect().height)));
    assert.deepEqual([await place(page),await panel(page),await focused(page)],[placed(PRIVATE_ORIGIN),"","HEADER"]);
    // A late message from the previous app changes nothing.
    await page.evaluate(message=>window.fake.ports[0].onMessage.emit(message),{type:"close"});
    await emit(page,{...MODE_STATE,mode:8,origin:PRIVATE_ORIGIN});
    assert.deepEqual([(await view(page)).status,await page.inputValue("#sessionMode"),await page.isEnabled("#sessionMode")],["IE 8 · Open","8",true]);
    await page.selectOption("#sessionMode","0");
    await page.click("#reopen");
    await until(async()=>(await ports(page))[2]?.sent.length>1,"the default session");
    const third=(await ports(page))[2];
    assert.deepEqual([third.host,third.sent[1].url,(await ports(page)).map(port=>port.open)],[CONFIG.host,PRIVATE_SECRET,[false,false,true]]);
    await hidden(page,"demo-secret");
  }));
  // The list opens in a separate Chrome window. The native viewer can cover it, and headless Chromium does not show that.
  await check("the mode list never opens under the native viewer",()=>visit({address:SECRET,...MODES},async(page,strings)=>{
    await session(page,strings);
    const pressed=()=>page.evaluate(()=>[...document.querySelectorAll("#choices [aria-pressed=true]")].map(el=>el.textContent));
    const prevented=(type,options)=>page.evaluate(([name,values])=>{
      const event=name==="mousedown"?new MouseEvent(name,{bubbles:true,cancelable:true,...values}):new KeyboardEvent(name,{bubbles:true,cancelable:true,...values});
      return !document.getElementById("sessionMode").dispatchEvent(event);
    },[type,options]);
    const opens=[["mousedown",{button:0}],["keydown",{key:"Enter"}],["keydown",{key:" "}],["keydown",{key:"F4"}],
      ["keydown",{key:"ArrowDown",altKey:true}],["keydown",{key:"ArrowUp",altKey:true}]];
    const height=()=>page.evaluate(()=>document.querySelector("header").getBoundingClientRect().height);
    const compact=await height();
    for (const [type,options] of opens) {
      assert.equal(await prevented(type,options),true,JSON.stringify(options));
      assert.deepEqual([await panel(page),await pressed(),await page.evaluate(()=>document.activeElement.textContent)],
        [strings.modeLabel,[strings.modeDefault],strings.modeDefault]);
      assert.ok(await height()>compact,"the choices need room above the viewer");
      assert.equal(await prevented(type,options),true);
      assert.deepEqual([await panel(page),await focused(page),await height()],["","sessionMode",compact],"the same action closes the choices");
    }
    for (const [type,options] of [["mousedown",{button:2}],["keydown",{key:"ArrowDown"}],["keydown",{key:"Tab"}],["keydown",{key:"Escape"}],["keydown",{key:"F11"}]]) {
      assert.equal(await prevented(type,options),false,JSON.stringify(options));
    }
    await page.click("#sessionMode");
    await page.click("#choices button:first-child");
    assert.deepEqual([await panel(page),await focused(page)],["","sessionMode"],"the current mode needs no question");
    await page.keyboard.press("Enter");
    await page.click("#choices button:nth-child(5)");
    assert.deepEqual([await panel(page),await page.inputValue("#sessionMode"),await focused(page)],[strings.modeConfirm,"8","dismiss"]);
    assert.equal((await ports(page)).length,1,"a choice alone starts nothing");
    await page.keyboard.press("Tab");
    assert.equal(await focused(page),"reopen");
    await page.keyboard.press("Enter");
    await until(async()=>(await ports(page))[1]?.sent.length>1,"the new session");
    assert.equal((await ports(page))[1].host,modeHost(8));
    await emit(page,{...MODE_STATE,mode:8,origin:SITE});
    await page.click("#sessionMode");
    assert.deepEqual(await pressed(),["IE 8"]);
    await endSession(page);
    await at(page,strings,"manual","",["modes"]);
    await page.fill("#url",SITE);
    await page.press("#url","Enter");
    await emit(page,{...MODE_STATE,window:true,origin:SITE});
    for (const [type,options] of opens) assert.equal(await prevented(type,options),false,"Chrome's own list works beside a separate window");
    assert.equal(await panel(page),"");
  }));
  await check("each mode app negotiates approvals by itself",()=>visit({address:SITE,...MODES},async(page,strings)=>{
    await session(page,strings);
    await failing(page,8,profile(8,{navigation:undefined}));
    await page.selectOption("#sessionMode","8");
    await page.click("#reopen");
    await until(async()=>(await ports(page))[1]?.sent.length>1,"the new session");
    assert.deepEqual(keys((await ports(page))[1].sent[1]),OPEN_KEYS);
    await emit(page,MODE_STATE);
    assert.equal(await page.getAttribute("#popups","title"),strings.popupHint);
  }));
  await check("a separate window can change its mode",()=>visit({address:SITE,...MODES},async(page,strings)=>{
    await session(page,strings);
    await emit(page,{...MODE_STATE,window:true,shown:true,origin:SITE});
    await page.selectOption("#sessionMode","11");
    await page.click("#reopen");
    await until(async()=>(await ports(page))[1]?.sent.length>1,"the new session");
    assert.deepEqual([await page.isVisible("#detach"),await page.isVisible("#focus"),await page.innerText("#sessionTitle")],[true,false,strings.loading]);
  }));
  for (const [label,finish,name] of [
    ["End session",endSession,"manual"],
    ["the viewer closing",page=>page.evaluate(()=>window.fake.emit({type:"close"},window.fake.ports[0])),"manual"],
    ["a lost connection",page=>page.evaluate(()=>window.fake.drop("Native host has exited.",window.fake.ports[0])),"stopped"],
    ["restoring a cached tab",page=>page.evaluate(()=>{
      window.dispatchEvent(new PageTransitionEvent("pagehide",{persisted:true}));
      if (opened || trial || pending || window.fake.ports.some(port=>port.open)) throw new Error("the hidden page keeps a session");
      window.dispatchEvent(new PageTransitionEvent("pageshow",{persisted:true}));
    }),"manual"]
  ]) for (const started of [false,true]) await check(label+(started?" while a mode starts":" with an unanswered question")+" forgets the address",()=>visit({address:SECRET,...MODES},async(page,strings)=>{
    await session(page,strings);
    await failing(page,8,null);
    await page.selectOption("#sessionMode","8");
    if (started) await page.click("#reopen");
    await finish(page);
    await at(page,strings,name,"",name==="manual"?["modes"]:[]);
    assert.deepEqual(await memory(page),[null,null,null]);
    if (started) await page.evaluate(message=>window.fake.ports[1].onMessage.emit(message),profile(8).message);
    const all=await ports(page);
    assert.equal(all.flatMap(port=>port.sent).filter(message=>message.type==="open").length,1,"the address was sent again");
    assert.deepEqual(all.filter(port=>port.open).map(port=>port.host),name==="manual"?[CONFIG.host]:[]);
    assert.equal(await page.inputValue("#mode"),"0");
    await hidden(page,"demo-secret");
  }));
  await check("a delayed mode reply between moving and attaching leaves the old document open",()=>visit({address:SITE,...MODES},async(page,strings)=>{
    await session(page,strings);
    await failing(page,8,null);
    await page.selectOption("#sessionMode","8");
    await page.click("#reopen");
    await page.evaluate(message=>{
      const {tabs,ports}=window.fake;
      tabs.onDetached.emit(7,{oldWindowId:3});
      tabs.onActivated.emit({tabId:7,windowId:5});
      ports[1].onMessage.emit(message);
      tabs.onAttached.emit(7,{newWindowId:5});
    },profile(8).message);
    const [main,next]=await ports(page);
    assert.ok(main.open && !next.open);
    assert.deepEqual(main.sent.map(m=>m.type).filter(k=>k!=="layout"),["hello","open","detach"]);
    assert.deepEqual(next.sent.map(m=>m.type),["hello"]);
    assert.equal(await page.isVisible("#panel"),false);
  }));
  await check("cancelling or moving the tab while a mode starts keeps the session",()=>visit({address:SITE,...MODES},async(page,strings)=>{
    await session(page,strings);
    await failing(page,8,null);
    for (const stop of [()=>page.click("#dismiss"),()=>page.evaluate(()=>window.fake.tabs.onAttached.emit(7,{newWindowId:6}))]) {
      await page.selectOption("#sessionMode","8");
      await page.click("#reopen");
      await stop();
      await page.evaluate(message=>window.fake.ports.at(-1).onMessage.emit(message),profile(8).message);
      assert.deepEqual([await panel(page),await page.inputValue("#sessionMode"),await page.isEnabled("#sessionMode")],["","0",true]);
    }
    const all=await ports(page);
    assert.deepEqual(all.map(port=>port.open),[true,false,false]);
    assert.deepEqual(all[0].sent.filter(message=>message.type!=="layout").map(message=>message.type),["hello","open","detach"]);
  }));

  await check("the Java note appears only when the app could not find a plug-in",()=>visit({address:SITE,...MODES},async(page,strings)=>{
    await session(page,strings);
    const count=(await sent(page)).filter(message=>message.type!=="layout").length;
    for (const java of ["registered",undefined,null,"",true,"active","Missing",{},["missing"]]) {
      await emit(page,{...MODE_STATE,java});
      assert.equal(await page.isVisible("#java"),false,JSON.stringify(java));
    }
    await emit(page,{...MODE_STATE,java:"missing"});
    assert.deepEqual([await page.isVisible("#java"),await page.getAttribute("#java","aria-expanded"),await panel(page)],[true,"false",""]);
    await page.focus("#java");
    await page.keyboard.press("Enter");
    assert.deepEqual([await page.getAttribute("#java","aria-expanded"),await panel(page),await focused(page)],["true",strings.javaMissingInfo,"java"]);
    assert.equal(await page.getAttribute("#java","aria-controls"),"panel");
    assert.equal(await page.locator("header a").count(),0,"the note offers no download");
    // The alert must not be written again for each message.
    await page.evaluate(()=>{ window.writes=0; new MutationObserver(list=>{ window.writes+=list.length; }).observe(document.getElementById("panelText"),{childList:true,characterData:true,subtree:true}); });
    for (const name of NOTICES) await emit(page,{...MODE_STATE,page:name,java:"missing"});
    assert.equal(await page.evaluate(()=>window.writes),0);
    await page.keyboard.press("Enter");
    assert.deepEqual([await page.getAttribute("#java","aria-expanded"),await panel(page)],["false",""]);
    await page.click("#java");
    await emit(page,{...MODE_STATE,java:"registered"});
    assert.deepEqual([await page.isVisible("#java"),await panel(page)],[false,""]);
    await emit(page,{...MODE_STATE,java:"unknown"});
    await page.selectOption("#sessionMode","8");
    await page.click("#java");
    assert.deepEqual([await panel(page),await page.inputValue("#sessionMode")],[strings.javaUnknownInfo,"0"],"one message at a time");
    await page.click("#dismiss");
    assert.equal(await focused(page),"java");
    assert.equal((await sent(page)).filter(message=>message.type!=="layout").length,count,"the note sends nothing to the app");
    await endSession(page);
    await at(page,strings,"manual","",["modes"]);
  }));
  await check("Java needs no list of modes",()=>visit({address:SITE,reply:APPROVALS},async(page,strings)=>{
    await at(page,strings,"confirm",SITE);
    await page.click("#open");
    await emit(page,{...FULLSCREEN,java:"missing"});
    assert.deepEqual([await page.isVisible("#java"),await page.isVisible("#sessionMode")],[true,false]);
    assert.deepEqual(await layouts(page,"Java alone",TOOL_SIZES),[]);
  }));
}

async function recovery() {
  for (const lookup of ["sendMessage","getCurrent","getPlatformInfo"]) {
    await check("Chrome "+lookup+" timeout is recoverable without replaying a ticket",()=>visit({
      address:PRIVATE,reply:HELLO,accepted:true,clock:true
    },async(page,strings)=>{
      await page.addInitScript(method=>document.addEventListener("readystatechange",()=>{
        const api=method==="getCurrent"?chrome.tabs:chrome.runtime, original=api[method];
        api[method]=(...args)=>{
          api[method]=original;
          const answer=original(...args);
          return new Promise(resolve=>{window.fake.release=()=>resolve(answer);});
        };
      },{once:true}),lookup);
      await page.goto(base+"/viewer.html?test#one-use-ticket");
      await until(()=>page.evaluate(()=>!!window.fake.release),"a suspended Chrome request");
      await page.clock.fastForward(8100);
      const requested=lookup==="sendMessage"?"":new URL(PRIVATE).origin;
      await at(page,strings,"startup",requested);
      await noAddress(page,PRIVATE);
      assert.equal((await sent(page)).length,0);
      await page.click("#retry");
      if (requested) await at(page,strings,"confirm",requested);
      else {
        await page.waitForSelector("#url");
        assert.equal(await page.innerText("#description"),strings.handoffFailed);
      }
      await page.evaluate(()=>window.fake.release());
      await noAddress(page,PRIVATE);
      assert.equal(await page.evaluate(()=>window.fake.takes),1);
      assert.equal((await sent(page)).length,1);
      if (!requested) await page.fill("#url",SITE);
      await page.click("#open");
      assert.equal((await sent(page)).find(m=>m.type==="open").visible,true);
      await page.evaluate(()=>{for (const tabId of [8,7]) window.fake.tabs.onActivated.emit({tabId,windowId:3});});
      assert.deepEqual((await sent(page)).filter(m=>m.type==="layout").slice(-2).map(m=>m.visible),[false,true]);
    }));
  }
  await check("a missing current tab can be looked up again before any host connects",()=>visit({
    address:SECRET,reply:HELLO
  },async(page,strings)=>{
    await page.addInitScript(()=>document.addEventListener("readystatechange",()=>{
      const {tabs}=chrome, original=tabs.getCurrent;
      tabs.getCurrent=async()=>{tabs.getCurrent=original;return undefined;};
    },{once:true}));
    await page.goto(base+"/viewer.html?missing#one-use-ticket");
    await at(page,strings,"startup",SITE);
    assert.deepEqual(await sent(page),[]);
    await page.click("#retry");
    await at(page,strings,"confirm",SITE);
    await noAddress(page,SECRET);
    assert.equal(await page.evaluate(()=>window.fake.takes),1);
  }));
  for (const input of ["mouse","Space"]) {
    const press=async(page,id)=>{
      if (input==="mouse") {
        await page.hover("#"+id);
        await page.mouse.down();
      } else {
        await page.focus("#"+id);
        await page.keyboard.down(input);
      }
    };
    const release=page=>input==="mouse" ? page.mouse.up() : page.keyboard.up(input);
    await check(input+" Cancel pressed before a private shortcut handshake prevents auto-open",()=>visit({
      address:PRIVATE,accepted:true,reply:null
    },async(page,strings)=>{
      await page.waitForSelector("#cancel");
      await press(page,"cancel");
      await emit(page,HELLO.message);
      await noAddress(page,PRIVATE);
      await release(page);
      await noAddress(page,PRIVATE);
      assert.equal(await page.isVisible("#open"),true);
    }));
    await check(input+" Cancel pressed before a mode reply keeps the live document",()=>visit({
      address:SECRET,...MODES
    },async(page,strings)=>{
      await page.click("#open");
      await emit(page,FULLSCREEN);
      await page.evaluate(host=>{window.fake.replies[host]=null;},modeHost(8));
      await page.selectOption("#sessionMode","8");
      await page.click("#reopen");
      await press(page,"dismiss");
      await emit(page,profile(8).message);
      await release(page);
      assert.deepEqual(await page.evaluate(()=>window.fake.ports.map(p=>p.open)),[true,false]);
      assert.equal((await sent(page)).filter(m=>m.type==="open").length,1);
      assert.equal(await page.isVisible("main"),false);
    }));
  }
  await check("a stalled loading state offers help without reopening and recovers on a late reply",()=>visit({
    address:SITE,...MODES,clock:true
  },async(page,strings)=>{
    await page.click("#open");
    await emit(page,{...STATE,page:"loading"});
    await page.clock.fastForward(21000);
    await emit(page,{...STATE,page:"loading"});
    await page.clock.fastForward(4100);
    assert.equal(await page.innerText("#detail"),strings.slowHelp);
    await page.click("#statusAction");
    assert.equal(await page.innerText("#siteHelp"),strings.slowHelp);
    await emit(page,FULLSCREEN);
    assert.equal(await page.isVisible("#statusAction"),false);
    assert.equal(await page.isVisible("#siteHelp"),false);
    assert.equal(await page.isVisible("main"),false);
    await emit(page,{...STATE,page:"timeout"});
    assert.equal(await page.innerText("#detail"),strings.timeoutHelp);
    assert.equal(await page.isVisible("#detachHere"),false);
    assert.equal((await sent(page)).filter(m=>m.type==="open").length,1);
  }));
  await check("setup displays the next step and never claims a download or install succeeded",()=>visit({
    address:SECRET,reply:MISSING
  },async(page,strings)=>{
    await at(page,strings,"setup",SITE);
    await page.evaluate(()=>document.getElementById("download").addEventListener("click",event=>event.preventDefault()));
    await page.click("#download");
    assert.equal(await page.innerText("#description"),strings.installNext);
    assert.equal(await page.isVisible("#retry.primary"),true);
    assert.equal(await page.isVisible("#verified"),true);
    await page.click("#retry");
    await page.waitForSelector("#retry.primary");
    assert.equal(await page.innerText("#description"),strings.installNext);
    await noAddress(page,SECRET);
    await reply(page,HELLO);
    await page.click("#retry");
    await at(page,strings,"confirm",SITE);
    await noAddress(page,SECRET);
  }));
  await check("an update keeps its save and close reminder after requesting the installer",()=>visit({
    address:SECRET,reply:hello("1.0.9")
  },async(page,strings)=>{
    await at(page,strings,"update",SITE);
    await page.evaluate(()=>document.getElementById("download").addEventListener("click",event=>event.preventDefault()));
    await page.click("#download");
    assert.equal(await page.innerText("#description"),strings.updateInfo);
    assert.equal(await page.isVisible("#retry.primary"),true);
    assert.equal(await page.isVisible("#verified"),true);
    await noAddress(page,SECRET);
  }));
  await check("manual entry previews the actual origin only and removes it on edit and close",()=>visit(MODES,async(page,strings)=>{
    await at(page,strings,"manual","",["modes"]);
    for (const [value,origin] of [["office:8080/signin?token=demo-secret","http://office:8080"],
      ["https://예시.한국/path#demo-secret","https://xn--vv4b11d.xn--3e0b707e"],["https//office",""],
      ["http://me:demo-secret@office/",""],[SECRET,""]]) {
      await page.fill("#url",value);
      assert.equal(await page.textContent("#typedOrigin"),origin);
      assert.equal(await page.isVisible("#typed"),!!origin);
      await noAddress(page,SECRET);
    }
    await page.fill("#url","office:8080");
    await page.click("#open");
    assert.equal(await page.textContent("#typedOrigin"),"");
    assert.equal(await page.inputValue("#url"),"");
  }));
}

async function flow() {
  await check("a cancelled manual mode check keeps the draft without remembering consent",()=>visit({...MODES},async(page,strings)=>{
    await at(page,strings,"manual","",["modes"]);
    await page.fill("#url",SECRET);
    await page.evaluate(host=>{ window.fake.replies[host]=null; },modeHost(8));
    await page.selectOption("#mode","8");
    await page.click("#open");
    await at(page,strings,"checking","",["cancel"]);
    await page.click("#cancel");
    await page.evaluate(reply=>window.fake.ports[1].onMessage.emit(reply),profile(8).message);
    await at(page,strings,"manual","",["modes"]);
    assert.equal(await page.inputValue("#url"),SECRET);
    assert.equal(await page.evaluate(()=>localStorage.getItem("confirmed.v1")),null);
    assert.equal(await page.isVisible("#agreement"),true);
    await noAddress(page,SECRET);
  }));
  await check("mode negotiation and a failed open cannot remember first use",()=>visit({address:SECRET,...MODES,clock:true},async(page,strings)=>{
    await at(page,strings,"confirm",SITE,["modes"]);
    await page.evaluate(host=>{ window.fake.replies[host]=null; },modeHost(9));
    await page.selectOption("#mode","9");
    await page.click("#open");
    await page.clock.fastForward(8100);
    await at(page,strings,"confirm",SITE,["modes","modeError"]);
    assert.equal(await page.evaluate(()=>localStorage.getItem("confirmed.v1")),null);
    await page.evaluate(()=>{window.fake.ports[0].postMessage=()=>{throw new Error("port closed");};});
    await page.click("#open");
    await at(page,strings,"stopped");
    assert.equal(await page.evaluate(()=>localStorage.getItem("confirmed.v1")),null);
    await noAddress(page,SECRET);
  }));
  for (const data of [{expired:true},{address:"https://user:demo-secret@intranet.example"}]) {
    await check((data.expired?"expired":"rejected")+" handoff explains manual entry without sharing the address",()=>visit({...data,reply:HELLO},async(page,strings)=>{
      await until(async()=>await page.isVisible("#url"),"manual entry");
      assert.equal(await page.innerText("#description"),strings.handoffFailed);
      assert.equal(await page.inputValue("#url"),"");
      await noAddress(page,SECRET);
      await page.fill("#url",SITE);
      await at(page,strings,"manual");
    }));
  }
  await check("a retired hello cannot open a private site or cancel the retry timeout",()=>visit({address:PRIVATE,accepted:true,reply:null,clock:true},async(page,strings)=>{
    const site=new URL(PRIVATE).origin;
    await at(page,strings,"checking",site);
    await page.clock.fastForward(8100);
    await at(page,strings,"failure",site);
    await page.click("#retry");
    await page.evaluate(msg=>{
      const [old]=window.fake.ports;
      old.onMessage.emit(msg);
      old.onDisconnect.emit(old);
    },HELLO.message);
    await at(page,strings,"checking",site);
    await page.clock.fastForward(8100);
    await at(page,strings,"failure",site);
    await page.click("#retry");
    await emit(page,HELLO.message);
    await at(page,strings,"confirm",site);
    await noAddress(page,PRIVATE);
  }));

  await check("keyboard Cancel wins over a scheduled setup recheck",()=>visit({address:SITE,reply:MISSING,clock:true},async(page,strings)=>{
    await at(page,strings,"setup",SITE);
    await reply(page,null);
    await page.focus("#cancel");
    await page.evaluate(()=>window.dispatchEvent(new Event("focus")));
    await page.keyboard.down("Space");
    await page.clock.fastForward(500);
    await page.keyboard.up("Space");
    assert.equal(await page.evaluate(()=>window.fake.hosts.length),1);
    await at(page,strings,"setup");
  }));

  await check("activation after a move wins over an older tab snapshot",()=>visit({address:SECRET,reply:HELLO},async(page,strings)=>{
    await at(page,strings,"confirm",SITE);
    await page.evaluate(()=>{
      const {tabs}=window.fake;
      tabs.getCurrent=()=>new Promise(resolve=>{ window.fake.finishMove=resolve; });
      tabs.onAttached.emit(7,{newWindowId:5});
      tabs.onActivated.emit({tabId:7,windowId:5});
      window.fake.finishMove({id:7,windowId:5,active:false});
    });
    await at(page,strings,"confirm",SITE);
    await noAddress(page,SECRET);
    await page.click("#open");
    assert.equal((await sent(page)).find(m=>m.type==="open").visible,true);
  }));

  await check("a late restore cannot replace a newer session",()=>visit({reply:HELLO},async(page,strings)=>{
    await at(page,strings,"manual");
    await page.evaluate(()=>{
      const {tabs}=window.fake, current=tabs.getCurrent;
      const restore=()=>{ for (const type of ["pagehide","pageshow"]) window.dispatchEvent(new PageTransitionEvent(type,{persisted:true})); };
      tabs.getCurrent=()=>new Promise(resolve=>{ window.fake.finishRestore=resolve; });
      restore();
      tabs.getCurrent=current;
      restore();
    });
    await until(async()=>(await sent(page)).length===2,"the new hello");
    await at(page,strings,"manual");
    await page.fill("#url",SITE);
    await page.press("#url","Enter");
    await emit(page,STATE);
    await page.evaluate(()=>window.fake.finishRestore({id:7,windowId:3,active:true}));
    assert.deepEqual(await page.evaluate(()=>window.fake.ports.map(p=>p.open)),[false,true]);
  }));

  await check("a new IE mode shows Loading until its own first state",()=>visit({address:SITE,...MODES},async(page,strings)=>{
    await at(page,strings,"confirm",SITE,["modes"]);
    await page.click("#open");
    await emit(page,{...STATE,shown:true});
    assert.equal(await page.isVisible("main"),false);
    await page.selectOption("#sessionMode","8");
    await page.click("#reopen");
    await until(async()=>(await sent(page)).filter(m=>m.type==="open").length===2,"the second open");
    assert.equal(await page.isVisible("#sessionTitle"),true);
    assert.equal(await page.innerText("#sessionTitle"),strings.loading);
    await emit(page,{...STATE,mode:8,shown:true});
    assert.equal(await page.isVisible("main"),false);
  }));
}

async function features() {
  const rootURL="chrome-extension://aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa/";
  const current="https://camera.example:8443";
  const live={...FULLSCREEN,shown:true,origin:current,mode:11};
  const detached={...live,window:true,canAttach:true};
  // The header's ResizeObserver may send layout between any two user actions.
  const traffic=async page=>(await sent(page)).filter(message=>message.type!=="layout");
  const address=page=>page.locator("#panel #siteDetails #siteAddress").evaluate(el=>
    el.matches("input,textarea") ? el.value : el.textContent.trim());
  const writes=page=>page.evaluate(()=>window.fake.writes);
  const feedback=(page,value)=>until(async()=>await page.isVisible("#siteFeedback") &&
    await page.innerText("#siteFeedback")===value,"site feedback "+value);

  const viewer=({chosen,...options},run)=>visit({address:SECRET,...options},async(page,strings)=>{
    // Per-visit fakes only. Save the arguments and never call through to a browser API.
    await page.evaluate(root=>{
      const test=window.fake;
      test.writes=[];
      test.created=[];
      test.denyCopy=false;
      Object.defineProperty(navigator,"clipboard",{value:{
        async writeText(value) {
          test.writes.push(value);
          if (test.denyCopy) throw new DOMException("Test clipboard denied","NotAllowedError");
        }
      }});
      document.execCommand=()=>false;
      window.open=()=>{ throw new Error("Unexpected window.open"); };
      chrome.runtime.getURL=path=>new URL(path,root).href;
      chrome.tabs.create=async options=>{
        test.created.push(structuredClone(options));
        return {id:8,windowId:3,active:true,url:options.url};
      };
    },rootURL);
    await at(page,strings,"confirm",SITE,options.reply.message.modes?["modes"]:[]);
    if (chosen) await page.selectOption("#mode",String(chosen));
    await page.click("#open");
    await until(async()=>(await sent(page)).some(m=>m.type==="open"),"the viewer's open message");
    await run(page,strings);
  });
  const escape=async(page,trigger)=>{
    assert.equal(await page.isVisible("#panel"),true,"panel opened");
    await page.keyboard.press("Escape");
    assert.equal(await page.isVisible("#panel"),false,"Escape closes the panel");
    assert.equal(await page.evaluate(()=>document.activeElement.id),trigger,"focus after Escape");
  };

  await check("site and window actions keep the existing permissions and protocol",()=>{
    assert.deepEqual([...manifest.permissions].sort(),["activeTab","nativeMessaging"]);
    for (const key of ["optional_permissions","host_permissions","optional_host_permissions"])
      assert.deepEqual(manifest[key]??[],[],key);
    assert.equal(CONFIG.protocol,1);
  });

  await check("toolbar launches overlap only across different source tabs",async()=>{
    const requests=[];
    let click,message,serial=0;
    const worker=vm.createContext({
      URL,crypto:{randomUUID:()=>String(++serial)},setTimeout(){},
      importScripts:name=>vm.runInContext(read(name),worker),
      chrome:{
        action:{onClicked:{addListener:fn=>{click=fn;}}},
        runtime:{id:"test",getURL:name=>rootURL+name,onMessage:{addListener:fn=>{message=fn;}}},
        tabs:{create:({url})=>new Promise((resolve,reject)=>requests.push({url,resolve,reject}))}
      }
    });
    vm.runInContext(read("worker.js"),worker);
    const take=url=>{
      let reply;
      message("take",{id:"test",tab:{id:9},frameId:0,url},value=>{reply=value;});
      return reply;
    };
    const a={id:7,url:PRIVATE}, b={id:8,url:PRIVATE};
    const first=click(a), repeat=click({...a}), other=click(b);
    assert.equal(requests.length,2,"both source tabs launch immediately, even with the same address");
    assert.notEqual(requests[0].url,requests[1].url);
    requests[0].reject(new Error("Cannot create tab"));
    await Promise.all([first,repeat]);
    assert.equal(take(requests[0].url),null,"failed creation retires its ticket");
    const retry=click(a), stillPending=click(b);
    assert.equal(requests.length,3,"only the failed tab can retry");
    requests[1].resolve();
    requests[2].resolve();
    await Promise.all([other,retry,stillPending]);
    for (const {url} of requests.slice(1)) {
      assert.equal(take(url),PRIVATE);
      assert.equal(take(url),null);
    }
    for (const [url,suffix] of [["chrome://newtab/",""],["http://bad_name/","#invalid"]]) {
      const count=requests.length;
      const launch=click({id:a.id,url}), duplicate=click({id:a.id,url});
      assert.equal(requests.length,count+1);
      assert.equal(requests[count].url,rootURL+"viewer.html"+suffix);
      requests[count].reject(new Error("Cannot create tab"));
      await Promise.all([launch,duplicate]);
    }
  });

  await check("only repeated clicks in a reload gesture are skipped",()=>viewer({reply:HELLO},async page=>{
    await emit(page,{...STATE,back:true,forward:true});
    const before=await traffic(page);
    const counts=await page.evaluate(()=>[1,2,3,1,1].map(detail=>{
      document.getElementById("reload").dispatchEvent(new MouseEvent("click",{bubbles:true,detail}));
      return window.fake.sent.filter(m=>m.type==="reload").length;
    }));
    assert.deepEqual(counts,[1,1,1,2,3],"separate clicks take effect immediately");
    await page.press("#reload","Enter");
    await page.press("#reload","Space");
    await page.dblclick("#back");
    await page.dblclick("#forward");
    assert.deepEqual((await traffic(page)).slice(before.length).map(m=>m.type),
      ["reload","reload","reload","reload","reload","back","back","forward","forward"]);
  }));

  for (const locale of LOCALES) await check(locale+" provides contextual help without changing pop-up consent",()=>viewer({locale,...MODES},async(page,strings)=>{
    const before=await traffic(page);
    for (const [name,popups,button,key,caption=name,supportsPopups=true] of [
      ["blocked",false,null,"navHelp"],["unverified",false,null,"navHelp"],["unsupported",false,null,"navHelp"],
      ["popup",false,"popups","popupHelp"],["popup",false,null,"popupsUnavailableHelp","popupsUnavailable",false],
      ["popup",true,"popups","popupLimitHelp","popupFailed"],["timeout",true,"reload","timeoutHelp"],["ready",true,null,null]]) {
      await emit(page,{...live,page:name,popups,supportsPopups});
      assert.equal((await view(page)).status,"IE 11 · "+strings[caption]);
      assert.equal(await page.isVisible("#statusAction"),!!key);
      assert.equal(await page.isEnabled("#popups"),supportsPopups);
      for (const id of ["popups","reload"]) assert.equal(await page.getAttribute("#"+id,"aria-describedby"),id===button?"siteHelp":null);
      assert.equal(await page.getAttribute("#status","title")||"",strings[key]||"");
      if (key) {
        await page.click("#statusAction");
        assert.equal(await page.innerText("#siteHelp"),strings[key]);
        await escape(page,"statusAction");
      }
    }
    await page.selectOption("#sessionMode","8");
    assert.equal(await page.innerText("#panelText"),strings.modeConfirmPopups);
    assert.deepEqual(await layouts(page,"pop-up mode change",[[1280,800],[480,800],[320,600]]),[]);
    await emit(page,{...live,popups:false});
    assert.equal(await page.innerText("#panelText"),strings.modeConfirm);
    await page.keyboard.press("Escape");
    assert.deepEqual(await traffic(page),before);
  }));

  for (const locale of LOCALES) await check(locale+" hidden viewer actions match the reason and avoid navigation",()=>viewer({locale,...MODES},async(page,strings)=>{
    const before=await traffic(page);
    for (const name of ["blocked","unverified","unsupported"]) {
      await emit(page,{...live,page:name,shown:false});
      assert.equal(await page.innerText("#detail"),strings.navHelp);
      assert.equal(await page.isVisible("#navHere"),true);
      assert.equal(await page.isVisible("#detachHere"),false);
      await page.press("#navHere","Enter");
      assert.deepEqual(await traffic(page),before);
    }
    assert.deepEqual(await page.evaluate(()=>window.fake.created),Array(3).fill({url:rootURL+"viewer.html"}));
    await emit(page,{...live,page:"popup"});
    assert.equal(await page.innerText("#popups"),strings.popupAllow);
    assert.equal(await page.getAttribute("#popups","aria-pressed"),"false");
    await emit(page,{...live,shown:false});
    assert.equal(await page.innerText("#detail"),strings.hiddenInfo);
    assert.equal(await page.isVisible("#navHere"),false);
    await page.press("#detachHere","Enter");
    assert.deepEqual((await traffic(page)).slice(before.length),[{type:"detach"}]);
    await emit(page,detached);
    assert.equal(await page.evaluate(()=>document.activeElement.id),"focus");
    assert.equal(await page.isVisible("#detachHere"),false);
  }));

  await check("an address recovery error ends with its session",()=>viewer({locale:"ko",...MODES},async(page,strings)=>{
    await emit(page,{...live,page:"blocked",shown:false});
    await page.evaluate(()=>{chrome.tabs.create=async()=>{throw new Error("Test tab unavailable");};});
    await page.press("#navHere","Enter");
    await until(async()=>await page.innerText("#navFeedback")===strings.newTabFailed,"new tab failure");
    await emit(page,{type:"close"});
    await page.waitForSelector("#url");
    await page.fill("#url",SITE);
    await page.click("#open");
    await emit(page,{...live,page:"blocked",shown:false});
    assert.equal(await page.textContent("#navFeedback"),"");
    assert.equal(await page.isVisible("#navHere"),true);
  }));

  for (const locale of LOCALES) await check(locale+" different address lengths keep the site and the session controls available",()=>viewer({locale,...MODES},async page=>{
    const origin="https://portal.warehouse-12.central-ops.business-tools.example:8443";
    const before=await traffic(page);
    await page.setViewportSize({width:1024,height:600});
    await emit(page,{...live,origin:SITE});
    const height=async()=>Math.ceil((await page.locator("header").boundingBox()).height);
    assert.ok(await height()<=48,"short address must leave space for the site");
    await emit(page,{...live,origin});
    for(const width of [800,1024,1080]) {
      await page.setViewportSize({width,height:600});
      assert.ok(await height()<=84,"at most two rows");
      assert.ok(await page.locator("#origin").evaluate(b=>b.scrollWidth<=b.clientWidth+1),"address should fit at "+width);
    }
    await page.setViewportSize({width:1280,height:720});
    assert.ok(await height()<=48,"wide windows keep one row");
    await page.setViewportSize({width:360,height:600});
    await page.press("#origin","Enter");
    assert.equal(await address(page),origin,"the complete site stays accessible");
    await escape(page,"origin");
    assert.deepEqual(await traffic(page),before);
  }));

  for (const locale of LOCALES) await check(locale+" ending the session is explicit, keyboard accessible and reversible",()=>viewer({locale,...MODES},async(page,strings)=>{
    await emit(page,{...live,popups:true});
    const before=await traffic(page);
    await page.click("#stop");
    assert.equal(await page.getAttribute("#stop","aria-expanded"),"true");
    assert.equal(await page.innerText("#panelText"),strings.stopConfirm);
    assert.equal(await page.innerText("#dismiss"),strings.keepViewing);
    assert.equal(await page.innerText("#endNow"),strings.stop);
    assert.equal(await page.evaluate(()=>document.activeElement.id),"dismiss");
    assert.deepEqual(await layouts(page,"end session",[[1280,800],[680,560],[480,800],[320,600]]),[]);
    await escape(page,"stop");
    await page.keyboard.press("Enter");
    await page.keyboard.press("Enter");
    assert.equal(await page.isVisible("#endNow"),false);
    assert.equal(await page.getAttribute("#popups","aria-pressed"),"true");
    await page.click("#stop");
    await page.click("#origin");
    assert.equal(await page.isVisible("#endNow"),false);
    assert.equal(await page.isVisible("#siteDetails"),true);
    await page.click("#stop");
    await page.evaluate(()=>window.fake.tabs.onActivated.emit({tabId:8,windowId:3}));
    assert.equal(await page.isVisible("#panel"),false);
    await page.evaluate(()=>window.fake.tabs.onActivated.emit({tabId:7,windowId:3}));
    assert.deepEqual(await traffic(page),before);
    assert.equal(await page.evaluate(()=>window.fake.ports[0].open),true);
    await page.click("#stop");
    await page.keyboard.press("Tab");
    assert.equal(await page.evaluate(()=>document.activeElement.id),"endNow");
    await page.keyboard.press("Enter");
    await at(page,strings,"manual","",["modes"]);
    assert.equal(await page.evaluate(()=>window.fake.ports[0].open),false);
  }));
  for (const locale of LOCALES) await check(locale+" site details share the header panel",()=>viewer({locale,...MODES},async(page,strings)=>{
    const origin="https://"+"department-".repeat(5)+"name.intranet.example:8443";
    await emit(page,{...live,origin});
    assert.equal(await page.isVisible("button#origin #originText"),true);
    assert.equal(await page.textContent("#originText"),origin);
    assert.deepEqual(await page.locator("header button:visible").evaluateAll(list=>list.map(el=>el.id).sort()),
      ["back","detach","forward","fullscreen","origin","popups","reload","stop"],"no extra permanent buttons");
    assert.equal(await page.isVisible("#panel"),false);
    await page.press("#origin","Enter");
    assert.equal(await page.isVisible("header #panel #siteDetails"),true);
    assert.equal(await page.isVisible("#siteAddress"),true);
    assert.equal(await address(page),origin);
    assert.equal(await page.innerText("#chosenMode"),strings.modeDefault);
    assert.equal(await page.innerText("#actualMode"),"IE 11");
    for (const id of ["copySite","newTab"]) assert.equal(await page.isVisible("#panel #"+id),true,id);
    await localized(page,strings,[origin,"IE 11 · "+strings.ready,...[11,10,9,8,7].map(n=>"IE "+n)]);
    assert.deepEqual(await layouts(page,"site details",[[1280,800],[480,800],[320,600]]),[]);
    await page.focus("#newTab");
    await escape(page,"origin");
    assert.deepEqual(await writes(page),[]);
    assert.deepEqual(await page.evaluate(()=>window.fake.created),[]);
  }));

  await check("copy uses the reported main origin and keeps the selected and actual modes distinct",()=>viewer({...MODES,chosen:8},async(page,strings)=>{
    await emit(page,{...live,mode:7});
    const before=await traffic(page);
    await page.click("#origin");
    assert.equal(await address(page),current);
    for (const [id,value] of [["chosenMode","IE 8"],["actualMode","IE 7"]]) {
      assert.equal(await page.isVisible("#"+id),true,id);
      assert.equal(await page.textContent("#"+id),value,id);
    }
    assert.deepEqual(await writes(page),[]);
    await page.click("#copySite");
    await feedback(page,strings.copied);
    assert.deepEqual(await writes(page),[current],"only the current origin, including its non-default port");

    const next="https://[fd00::1]:9443";
    await emit(page,{...live,origin:next,mode:9});
    if (!await page.isVisible("#siteDetails")) await page.click("#origin");
    assert.equal(await address(page),next);
    assert.equal(await page.innerText("#actualMode"),"IE 9");
    await page.evaluate(()=>{ window.fake.denyCopy=true; });
    await page.click("#copySite");
    await feedback(page,strings.copyHint);
    assert.deepEqual(await writes(page),[current,next]);
    assert.equal(await address(page),next);
    assert.deepEqual(await traffic(page),before);
  }));

  await check("an initial address stays unconfirmed until the app reports the page as ready",()=>viewer({reply:APPROVALS},async(page,strings)=>{
    await page.click("#origin");
    for (const name of ["loading","timeout","blocked","unverified","unsupported","popup"]) {
      await emit(page,{...live,origin:SITE,page:name});
      assert.equal(await page.innerText("#siteLabel"),strings.requested);
      assert.equal(await page.isVisible("#copySite"),false,name);
    }
    await emit(page,{...live,origin:SITE});
    assert.equal(await page.innerText("#siteLabel"),strings.currentSite);
    assert.equal(await page.isVisible("#copySite"),true);
    assert.deepEqual(await writes(page),[]);
  }));
  for (const [name,answer] of [["old app",HELLO],["app awaiting a valid origin",APPROVALS]]) {
    await check(name+" cannot copy the requested address as the current site",()=>viewer({reply:answer},async page=>{
      await emit(page,{...STATE,shown:true,mode:0});
      await page.click("#origin");
      assert.equal(await page.isVisible("#panel #siteDetails"),true);
      assert.equal(await page.isVisible("#copySite"),false);
      assert.equal(await page.isVisible("#newTab"),true);
      for (const id of ["chosenMode","actualMode"]) {
        if (await page.isVisible("#"+id)) assert.doesNotMatch(await page.innerText("#"+id),/IE\s*\d/);
      }
      // A valid-looking field alone cannot enable copying on a connection without navigation.
      await emit(page,{...STATE,shown:true,origin:answer===HELLO ? current : SECRET});
      if (!await page.isVisible("#siteDetails")) await page.click("#origin");
      assert.equal(await page.isVisible("#copySite"),false);
      assert.ok(!(await page.content()).includes("demo-secret"));
      if (answer===APPROVALS) {
        await emit(page,{...STATE,shown:true,origin:current,mode:11});
        if (!await page.isVisible("#siteDetails")) await page.click("#origin");
        assert.equal(await page.isVisible("#copySite"),true,"navigation support does not require IE profiles");
        assert.equal(await address(page),current);
      }
      assert.deepEqual(await writes(page),[]);
    }));
  }

  await check("new address opens a blank extension tab without handing off the current site",()=>viewer({...MODES},async page=>{
    await emit(page,live);
    const before=await traffic(page);
    await page.click("#origin");
    await page.click("#newTab");
    await until(()=>page.evaluate(()=>window.fake.created.length>0),"a blank viewer tab");
    const requests=await page.evaluate(()=>window.fake.created);
    assert.equal(requests.length,1);
    assert.equal(requests[0].url,rootURL+"viewer.html","no query, fragment or hand-off ticket");
    assert.doesNotMatch(JSON.stringify(requests),/intranet|camera|demo-secret/);
    assert.deepEqual(await page.evaluate(()=>[window.fake.port.open,window.fake.takes,location.href,
      JSON.stringify(localStorage),JSON.stringify(sessionStorage)]),[true,1,base+"/viewer.html",'{"confirmed.v1":"1"}',"{}"]);
    assert.equal(await page.textContent("#originText"),current);
    assert.deepEqual(await traffic(page),before,"the first session stays open");
    assert.deepEqual(await writes(page),[]);
  }));

  await check("New tab keeps focus, ignores overlapping requests and recovers after failure",()=>viewer({...MODES},async(page,strings)=>{
    await emit(page,live);
    const before=await traffic(page);
    await page.evaluate(()=>{
      chrome.tabs.create=options=>new Promise((resolve,reject)=>{
        window.fake.created.push(options);
        window.fake.finishTab=ok=>ok ? resolve({id:8}) : reject(new Error("Cannot create tab"));
      });
    });
    await page.click("#origin");
    await page.focus("#newTab");
    await page.keyboard.press("Enter");
    assert.equal(await page.evaluate(()=>document.activeElement.id),"newTab");
    await page.keyboard.press("Space");
    await page.dispatchEvent("#newTab","click");
    assert.equal(await page.evaluate(()=>window.fake.created.length),1);
    await page.evaluate(()=>window.fake.finishTab(false));
    await feedback(page,strings.newTabFailed);
    assert.equal(await page.evaluate(()=>document.activeElement.id),"newTab");
    await page.keyboard.press("Enter");
    assert.equal(await page.evaluate(()=>window.fake.created.length),2);
    await escape(page,"origin");
    await page.click("#origin");
    await page.dispatchEvent("#newTab","click");
    assert.equal(await page.evaluate(()=>window.fake.created.length),2,"reopening the panel keeps the pending request");
    await page.evaluate(()=>window.fake.finishTab(true));
    assert.equal(await page.isVisible("#siteDetails"),true,"a late reply leaves the reopened panel alone");
    await page.click("#newTab");
    assert.equal(await page.evaluate(()=>window.fake.created.length),3);
    await page.evaluate(()=>window.fake.finishTab(true));
    assert.equal(await page.isVisible("#panel"),false);
    assert.deepEqual(await traffic(page),before);
  }));

  await check("Escape returns from Java, mode choices and mode confirmation without reopening",()=>viewer({...MODES},async page=>{
    await emit(page,{...live,java:"missing"});
    const before=await traffic(page);
    await page.click("#java");
    await page.focus("#dismiss");
    await escape(page,"java");
    await page.click("#sessionMode");
    assert.equal(await page.isVisible("#choices"),true);
    await escape(page,"sessionMode");
    await page.selectOption("#sessionMode","8");
    await page.focus("#reopen");
    await escape(page,"sessionMode");
    assert.equal(await page.inputValue("#sessionMode"),"0");
    assert.deepEqual(await traffic(page),before);
  }));

  await check("return to tab needs a separate window and explicit support on this state",()=>viewer({...MODES},async page=>{
    const before=await traffic(page);
    await emit(page,{...live,shown:false,canAttach:true});
    assert.equal(await page.isVisible("#session"),true);
    assert.equal(await page.isVisible("#attach"),false,"a hidden overlay is not a separate window");
    await emit(page,detached);
    assert.equal(await page.isVisible("#session button#attach"),true);
    for (const canAttach of [undefined,false,null,1,"true",{},[]]) {
      await emit(page,{...detached,canAttach});
      assert.equal(await page.isVisible("#attach"),false,"canAttach "+JSON.stringify(canAttach));
      assert.equal(await page.isVisible("#focus"),true);
    }
    assert.deepEqual(await traffic(page),before);
  }));

  await check("return to tab sends one attach and waits for the app to restore the overlay",()=>viewer({...MODES},async page=>{
    await emit(page,detached);
    const before=await traffic(page);
    await page.click("#session #attach");
    assert.equal(await page.isVisible("#focus"),true);
    await emit(page,live);
    assert.equal(await page.getAttribute("body","data-overlay"),"true");
    assert.equal(await page.isVisible("#detach"),true);
    assert.equal(await page.isVisible("#attach"),false);
    assert.deepEqual(await traffic(page),[...before,{type:"attach"}]);
    assert.equal(await page.evaluate(()=>window.fake.port.open),true);
  }));

  await check("attachFailed explains the refusal and keeps Show window usable",()=>viewer({locale:"ko",...MODES},async(page,strings)=>{
    await emit(page,detached);
    const before=await traffic(page);
    assert.equal(await page.isVisible("#attachError"),false);
    await page.focus("#focus");
    await page.keyboard.press("Tab");
    assert.equal(await page.evaluate(()=>document.activeElement.id),"attach");
    await page.keyboard.press("Enter");
    assert.deepEqual(await traffic(page),[...before,{type:"attach"}]);
    await emit(page,{type:"attachFailed"});
    assert.equal(await page.isVisible("#attachError"),true);
    assert.equal(await page.innerText("#attachError"),strings.attachFailed);
    assert.equal(await page.evaluate(()=>document.activeElement.id),"attach","retry keeps focus");
    await page.click("#attach");
    await page.focus("#origin");
    await emit(page,{type:"attachFailed"});
    assert.equal(await page.evaluate(()=>document.activeElement.id),"origin","a delayed refusal cannot steal focus");
    await page.click("#focus");
    assert.deepEqual(await traffic(page),[...before,{type:"attach"},{type:"attach"},{type:"focus"}]);
    assert.equal(await page.evaluate(()=>window.fake.port.open),true);
  }));

  await check("a timed-out return cannot unlock a later attempt, hide its success or affect a new session",()=>viewer({
    locale:"ko",...MODES,clock:true
  },async(page,strings)=>{
    await emit(page,detached);
    const retry=async()=>{
      await page.click("#attach");
      assert.equal(await page.getAttribute("#attach","aria-busy"),"true");
      assert.equal(await page.innerText("#attach"),strings.attaching);
      await page.clock.fastForward(8100);
      assert.equal(await page.isVisible("#attachError"),true);
      assert.equal(await page.innerText("#attachError"),strings.attachDelayed);
      assert.equal(await page.innerText("#attach"),strings.attach);
      assert.equal(await page.getAttribute("#attach","aria-busy"),null);
      assert.equal(await page.isEnabled("#attach"),true);
      await page.click("#attach");
      assert.equal(await page.isDisabled("#attach"),true);
      await emit(page,{type:"attachFailed"});
      assert.equal(await page.isDisabled("#attach"),true,"a stale refusal cannot unlock the current request");
      assert.equal(await page.isVisible("#attachError"),false);
      await page.dispatchEvent("#attach","click");
    };
    await retry();
    await emit(page,{type:"attachFailed"});
    assert.equal(await page.innerText("#attachError"),strings.attachFailed);
    assert.equal(await page.isEnabled("#attach"),true);
    await retry();
    await emit(page,live);
    assert.equal(await page.isVisible("#attachError"),false);
    assert.equal(await page.isVisible("#detach"),true);
    assert.equal((await traffic(page)).filter(m=>m.type==="attach").length,4);
    await emit(page,detached);
    await page.click("#attach");
    await page.clock.fastForward(8100);
    await emit(page,{type:"close"});
    await page.waitForSelector("#url");
    await page.fill("#url",SITE);
    await page.click("#open");
    await emit(page,detached);
    await page.click("#attach");
    await emit(page,{type:"attachFailed"});
    assert.equal(await page.isVisible("#attachError"),true,"timeouts belong to the old connection");
  }));

  await check("moving this viewer invalidates even a delayed canAttach from its previous window",()=>viewer({...MODES},async page=>{
    await emit(page,detached);
    await page.evaluate(()=>window.fake.tabs.onAttached.emit(9,{newWindowId:5}));
    assert.equal(await page.isVisible("#attach"),true,"moving another tab has no effect");
    await page.evaluate(()=>{
      const {tabs}=window.fake;
      tabs.getCurrent=async()=>({id:7,windowId:5,active:true});
      tabs.onAttached.emit(7,{newWindowId:5});
    });
    assert.equal(await page.isVisible("#attach"),false);
    await emit(page,detached);
    assert.equal(await page.isVisible("#attach"),false,"the old parent no longer owns this tab");
    assert.equal(await page.isVisible("#focus"),true);
    assert.equal((await sent(page)).filter(m=>m.type==="attach").length,0);
  }));
}

async function focus() {
  const live={...FULLSCREEN,shown:true,mode:11,origin:"https://login.example"};
  const focused=page=>page.evaluate(()=>document.activeElement.id);
  const tab=async(page,id)=>{
    await page.keyboard.press("Tab");
    assert.equal(await focused(page),id,"Tab reaches "+id);
  };
  const session=(state,run)=>visit({address:SITE,...MODES},async(page,strings)=>{
    await page.evaluate(()=>{
      Object.defineProperty(navigator,"clipboard",{value:{async writeText(value) {
        if (window.fake.denyCopy) throw new Error("Copy denied");
        window.fake.copied=value;
      }}});
      document.execCommand=()=>false;
    });
    await page.click("#open");
    await emit(page,{...live,...state});
    await run(page,strings);
  });

  await check("holding Enter on a mode choice cannot confirm Reopen",()=>session({},async page=>{
    await page.click("#sessionMode");
    for (let i=0;i<4;i++) await page.keyboard.press("Tab");
    assert.equal(await page.evaluate(()=>document.activeElement.textContent),"IE 8");
    await page.keyboard.down("Enter");
    assert.equal(await focused(page),"dismiss");
    await page.keyboard.down("Enter"); // Auto-repeat on the newly focused button, before keyup.
    await page.keyboard.up("Enter");
    assert.deepEqual(await page.evaluate(()=>window.fake.hosts),[CONFIG.host]);
    assert.equal(await focused(page),"dismiss");
    await tab(page,"reopen");
    await page.keyboard.press("Enter");
    await until(async()=>(await sent(page)).filter(m=>m.type==="open").length===2,"a fresh Enter to reopen");
    assert.deepEqual(await page.evaluate(()=>window.fake.hosts),[CONFIG.host,modeHost(8)]);
  }));

  for (const query of ["tab","platform"]) await check("moving before the "+query+" lookup finishes needs a new confirmation",()=>visit({
    address:PRIVATE,reply:HELLO,accepted:true
  },async(page,strings)=>{
    await page.addInitScript(query=>document.addEventListener("readystatechange",()=>{
      const {tabs,runtime}=window.chrome;
      const pause=value=>new Promise(resolve=>{ window.fake.continueLaunch=()=>resolve(value); });
      if (query==="platform") runtime.getPlatformInfo=()=>pause({os:"win"});
      else tabs.getCurrent=()=>pause({id:7,windowId:3,active:true});
    },{once:true}),query);
    await page.goto(base+"/viewer.html?moving#one-use-ticket");
    await page.waitForFunction(()=>!!window.fake.continueLaunch);
    await page.evaluate(()=>{
      const {tabs}=window.fake;
      tabs.getCurrent=async()=>({id:7,windowId:5,active:true});
      tabs.onDetached.emit(7,{oldWindowId:3});
      tabs.onActivated.emit({tabId:7,windowId:5});
      tabs.onAttached.emit(7,{newWindowId:5});
      window.fake.continueLaunch();
    });
    await at(page,strings,"confirm",new URL(PRIVATE).origin);
    await noAddress(page,PRIVATE);
    await page.click("#open");
    assert.equal((await sent(page)).filter(m=>m.type==="open").length,1);
  }));
  await check("activation during the first handoff lookup wins over its inactive snapshot",()=>visit({address:SECRET,reply:HELLO},async(page,strings)=>{
    // Use a fresh document. The stub is installed before the deferred viewer script starts.
    await page.addInitScript(()=>document.addEventListener("readystatechange",()=>{
      const {tabs}=window.fake, current=tabs.getCurrent;
      tabs.getCurrent=()=>new Promise(resolve=>{
        tabs.getCurrent=current;
        window.fake.finishSnapshot=()=>resolve({id:7,windowId:3,active:false});
      });
    },{once:true}));
    await page.goto(base+"/viewer.html?fresh#one-use-ticket");
    await page.waitForFunction(()=>!!window.fake.finishSnapshot);
    await page.evaluate(()=>{
      window.fake.tabs.onActivated.emit({tabId:7,windowId:3});
      window.fake.finishSnapshot();
    });
    await at(page,strings,"confirm",SITE);
    await noAddress(page,SECRET);
    await page.click("#open");
    assert.equal((await sent(page)).find(m=>m.type==="open").visible,true);
  }));

  const detached={...live,window:true,canAttach:true};
  await check("a delayed return to the tab keeps the user's focus on Copy",()=>session(detached,async page=>{
    await page.click("#attach");
    await page.click("#origin");
    await tab(page,"sessionMode");
    await tab(page,"copySite");
    await emit(page,live);
    assert.equal(await focused(page),"copySite");
    await page.keyboard.press("Enter");
    assert.equal(await page.evaluate(()=>window.fake.copied),live.origin);
    assert.deepEqual((await sent(page)).filter(m=>m.type!=="layout").map(m=>m.type),["hello","open","attach"]);
    await tab(page,"newTab");
    await tab(page,"dismiss");
    await page.keyboard.press("Escape");
    assert.equal(await focused(page),"origin");

    await page.click("#detach");
    await emit(page,detached);
    await page.click("#attach");
    await emit(page,live);
    assert.equal(await focused(page),"detach","restore focus when the user stayed on Attach");
  }));

  await check("same-site loading completion keeps the manual copy selection",()=>session({page:"loading",mode:0},async(page,strings)=>{
    const selection=()=>page.evaluate(()=>getSelection().toString());
    await page.evaluate(()=>{ window.fake.denyCopy=true; });
    await page.click("#origin");
    await page.click("#copySite");
    await until(async()=>await page.textContent("#siteFeedback")===strings.copyHint,"manual copy hint");
    assert.equal(await selection(),live.origin);
    await emit(page,{...live,mode:8});
    assert.equal(await page.textContent("#actualMode"),"IE 8");
    assert.equal(await selection(),live.origin);
    await emit(page,{...live,origin:SITE});
    assert.equal(await page.textContent("#siteAddress"),SITE);
    assert.equal(await page.textContent("#siteFeedback"),"");
  }));
}

async function rendering() {
  const live={...FULLSCREEN,shown:true,mode:11,origin:"https://login.example:8443",back:true,java:"missing"};
  const monitor=(name,run)=>check(name,()=>visit({
    address:SITE,...MODES,size:[920,700]
  },async page=>{
    await page.addInitScript(()=>{
      const match=window.matchMedia.bind(window);
      window.matchMedia=query=>{
        const list=match(query);
        if (/^\(resolution:/.test(query)) window.scaleQuery=list;
        return list;
      };
    });
    await page.goto(base+"/viewer.html?monitor#one-use-ticket");
    await page.click("#open");
    await emit(page,live);
    const nextFrame=()=>page.evaluate(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>r()))));
    await run(page,nextFrame);
    assert.deepEqual((await sent(page)).filter(m=>m.type!=="layout").map(m=>m.type),["hello","open"]);
  }));
  await monitor("duplicate browser notifications skip measurement but a real panel still moves the viewer",async(page,nextFrame)=>{
    await nextFrame();
    const result=await page.evaluate(()=>{
      const node=document.querySelector("header"),get=node.getBoundingClientRect;
      const start=window.fake.sent.length;
      let reads=0;
      node.getBoundingClientRect=()=>{reads++;return get.call(node);};
      try {
        for (let i=0;i<100;i++) {
          window.dispatchEvent(new Event("resize"));
          window.dispatchEvent(new Event("focus"));
          document.dispatchEvent(new Event("visibilitychange"));
        }
        return {reads,messages:window.fake.sent.length-start};
      } finally { delete node.getBoundingClientRect; }
    });
    assert.deepEqual(result,{reads:0,messages:0});
    await page.click("#origin");
    await nextFrame();
    const bar=await page.evaluate(()=>Math.ceil(document.querySelector("header").getBoundingClientRect().height*devicePixelRatio));
    assert.equal((await sent(page)).at(-1).bar,bar);
  });
  await monitor("monitor scale changes keep the same document and correct physical viewport",async(page,nextFrame)=>{
    const session=await page.context().newCDPSession(page);
    const layouts=async()=>(await sent(page)).filter(m=>m.type==="layout");
    for (const factor of [1.25,1.5,2,1]) {
      await nextFrame();
      const before=(await layouts()).length;
      await page.evaluate(()=>{ window.oldQuery=window.scaleQuery; });
      await session.send("Emulation.setDeviceMetricsOverride",{width:920,height:700,deviceScaleFactor:factor,mobile:false});
      // Chromium emulation may omit the monitor's media-query event.
      if (factor===2) await emit(page,{...live,shown:false});
      else await page.evaluate(()=>{
        if (window.oldQuery===window.scaleQuery) window.oldQuery.dispatchEvent(new Event("change"));
      });
      await nextFrame();
      const expected=await page.evaluate(()=>Math.ceil(document.querySelector("header").getBoundingClientRect().height*devicePixelRatio));
      const latest=await layouts();
      assert.deepEqual(latest.at(-1),{type:"layout",visible:true,width:920*factor,height:700*factor,bar:expected});
      assert.equal(latest.length,before+1,"one layout per scale change");
      assert.equal(await page.evaluate(()=>window.scaleQuery.matches),true,"the watcher follows the current monitor");
      await emit(page,live);
    }
  });
  await monitor("a hidden viewer reports a DPR-only change before any browser event",async(page,nextFrame)=>{
    await nextFrame();
    const result=await page.evaluate(msg=>{
      const {sent,emit}=window.fake, start=sent.length;
      const oldQuery=window.scaleQuery, hidden={...msg,shown:false};
      // Change only the JS value. The viewport and native media queries stay
      // fixed, and no ResizeObserver callback can run within this task.
      Object.defineProperty(window,"devicePixelRatio",{configurable:true,value:2});
      emit({...msg});
      emit({...msg});
      const before=sent.length-start;
      emit(hidden);
      const immediate=sent.slice(start), rearmed=oldQuery!==window.scaleQuery;
      const bar=Math.ceil(document.querySelector("header").getBoundingClientRect().height*2);
      emit({...hidden});
      emit({...hidden});
      const repeated=sent.length-start;
      oldQuery.dispatchEvent(new Event("change"));
      window.dispatchEvent(new Event("resize"));
      return {start,before,immediate,bar,repeated,rearmed};
    },live);
    assert.equal(result.before,0,"unchanged visible states sent a command");
    assert.deepEqual(result.immediate,[{type:"layout",visible:true,width:1840,height:1400,bar:result.bar}],
      "the hidden state alone must report the physical viewport");
    assert.equal(result.repeated,1,"repeated hidden states sent another command");
    assert.equal(result.rearmed,true,"the fallback must replace the old scale watcher");
    await nextFrame();
    assert.deepEqual((await sent(page)).slice(result.start),result.immediate,"late events sent another command");
  });
  await check("repeated states leave the DOM alone and history only updates its buttons",()=>visit({address:SITE,...MODES},async(page,strings)=>{
    await page.click("#open");
    await emit(page,live);
    await page.click("#origin");
    const result=await page.evaluate(msg=>{
      const el=id=>document.getElementById(id), selection=getSelection();
      selection.selectAllChildren(el("siteAddress"));
      const observer=new MutationObserver(()=>{});
      observer.observe(document,{subtree:true,attributes:true,childList:true,characterData:true});
      const changed=()=>[...new Set(observer.takeRecords().map(({target})=>target.id||target.nodeName))].sort();
      // One task isolates synchronous reads from later ResizeObserver notifications.
      const header=document.querySelector("header"), rect=header.getBoundingClientRect;
      let reads=0;
      header.getBoundingClientRect=()=>{ reads++; return rect.call(header); };
      try {
        const before=window.fake.sent.length;
        for (let i=0;i<4;i++) window.fake.emit({...msg});
        const repeated=changed(), states=[];
        for (const back of [false,true]) {
          window.fake.emit({...msg,back,forward:!back});
          states.push([!el("back").disabled,!el("forward").disabled,selection.toString()]);
        }
        const history=changed(), sent=window.fake.sent.length-before;
        window.fake.emit({...msg,page:"timeout"});
        return {repeated,history,states,sent,reads};
      } finally {
        observer.disconnect();
        delete header.getBoundingClientRect;
      }
    },live);
    assert.deepEqual(result.repeated,[],"identical messages rewrote the page");
    assert.deepEqual(result.states,[[false,true,live.origin],[true,false,live.origin]]);
    assert.deepEqual(result.history,["back","forward"],"unrelated DOM changes during history updates");
    assert.equal(result.sent,0,"unchanged geometry sent a command");
    assert.equal(await page.textContent("#siteHelp"),strings.timeoutHelp,"the open panel follows a real status change");
    assert.equal(result.reads,0,"state messages synchronously measured the header");
  }));

  for (const locale of LOCALES) await check(locale+" panel switches report the final header height",()=>visit({
    locale,address:SITE,...MODES,scale:1.5,size:[800,700]
  },async page=>{
    await page.click("#open");
    await emit(page,{...live,page:"timeout"});
    const bar=()=>page.evaluate(()=>Math.ceil(document.querySelector("header").getBoundingClientRect().height*devicePixelRatio));
    const reported=height=>until(async()=>(await sent(page)).filter(m=>m.type==="layout").at(-1)?.bar===height,
      "the last layout to report "+height+" physical pixels");
    const compact=await bar();
    // Switch twice before the browser can deliver a resize. No window resize or further state message.
    await page.evaluate(()=>{
      document.getElementById("java").click();
      document.getElementById("origin").click();
    });
    assert.equal(await page.isVisible("#siteDetails"),true);
    const expanded=await bar();
    assert.ok(expanded>compact,"the site panel must increase the header height");
    await reported(expanded);
    await page.click("#dismiss");
    assert.equal(await bar(),compact);
    await reported(compact);
  }));
}

// Optional wider matrix for translation, accessibility and CSS changes. Run
// separately so normal development checks don't have to resize thousands of times.
async function layoutMatrix() {
  const sizes=[320,360,375,440,480,560,640,660,661,720,800,900,901,960,1024,1080,1081,1150,1280,1600].map(w=>[w,760]);
  const themes=[
    {name:"dark",dark:true},
    {name:"forced colors",forced:true},
    {name:"20px text",font:20},
    {name:"dark forced colors and 24px text",dark:true,forced:true,font:24}
  ];
  for (const theme of themes) for (const locale of LOCALES) {
    await check(locale+" / "+theme.name+" / "+sizes.length+" widths",()=>visit({locale,address:SITE,...MODES,clock:true},async(page,strings)=>{
      await page.emulateMedia({colorScheme:theme.dark?"dark":"light",forcedColors:theme.forced?"active":"none",reducedMotion:"reduce"});
      await at(page,strings,"confirm",SITE,["modes"]);
      if (theme.font) {
        const size=await page.evaluate(px=>{
          const css=document.styleSheets[0];
          css.insertRule("html,body,input,button,p,span,bdi,label,select,summary,div,a,header,aside,b {font-size:"+px+"px!important}",css.cssRules.length);
          return getComputedStyle(document.getElementById("open")).fontSize;
        },theme.font);
        assert.equal(size,theme.font+"px");
      }
      const issues=[];
      const inspect=async name=>issues.push(...await layouts(page,name,sizes));
      await inspect("confirm");
      await page.click("#cancel");
      await page.fill("#url","intranet.example:8080/team");
      await inspect("resolved address");
      await page.fill("#url","https://orders.example/team");
      await inspect("manual");
      await page.click("#open");
      const shown={...FULLSCREEN,origin:"https://orders.example:8443",java:"missing",popups:true};
      await emit(page,{...shown,page:"popup"});
      await inspect("popup");
      await page.click("#statusAction");
      await inspect("details");
      await page.click("#stop");
      await inspect("end");
      await page.click("#dismiss");
      await page.click("#sessionMode");
      await inspect("modes");
      await page.keyboard.press("Escape");
      await page.click("#java");
      await inspect("java");
      await page.click("#dismiss");
      await emit(page,{...shown,page:"blocked",shown:false});
      await inspect("blocked navigation");
      await emit(page,{...shown,window:true,canAttach:true});
      await page.click("#attach");
      await inspect("return pending");
      await page.clock.fastForward(8100);
      assert.equal(await page.innerText("#attachError"),strings.attachDelayed);
      await inspect("return delayed");
      await emit(page,{type:"attachFailed"});
      await page.click("#attach");
      await emit(page,{type:"attachFailed"});
      await inspect("separate window");
      assert.deepEqual(issues.slice(0,20),[],issues.length+" layout issues");
    }));
  }
}

async function main() {
  server.listen(0,"127.0.0.1");
  await once(server,"listening");
  base="http://127.0.0.1:"+server.address().port;
  browser=await chromium.launch({executablePath:process.env.COMPATTAB_TEST_CHROME||undefined,headless:true,
    args:["--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1"]});
  if (process.argv.includes("--study")) return require("./study.cjs")({
    visit,emit,shots,folder,locales:LOCALES,site:SITE,modes:MODES,missing:MISSING,shown:FULLSCREEN,browser
  });
  else if (process.argv.includes("--layouts")) await layoutMatrix();
  else {
    await files();
    for (const locale of LOCALES) await perLocale(locale);
    await consent();
    await approvals();
    await idleLauncher();
    await connection();
    await session();
    await modes();
    await recovery();
    await flow();
    await focus();
    await rendering();
    await features();
  }
  for (const note of notes) console.log("NOTE "+note);
  console.log("\n"+passed+" passed, "+failures.length+" failed. Screenshots are in "+path.relative(root,shots)+".");
  for (const name of failures) console.log("  FAIL "+name);
  if (failures.length) process.exitCode=1;
}
main().catch(error=>{ console.error(error); process.exitCode=1; }).finally(async()=>{
  await browser?.close();
  server.close();
  server.closeAllConnections();
});
