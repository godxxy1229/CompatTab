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
const {once}=require("node:events");

const root=path.join(__dirname,"..");
const folder=path.join(root,"extension");
const shots=path.resolve(root,process.env.COMPATTAB_TEST_SHOTS||path.join("bin","screenshots"));
const read=name=>fs.readFileSync(path.join(folder,name),"utf8");
const manifest=JSON.parse(read("manifest.json"));
const {CONFIG}=require("../extension/config.js");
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
const MISSING={error:"Specified native messaging host not found."};
const SIZES=[[1280,800],[901,640],[800,700],[671,700],[480,800],[360,740],[320,600]];
const PARTS=["requested","versions","installation","verified","preview","addressForm","manual","error",
  "open","download","retry","cancel","upgrade","session","actions","buttons"];
const SCREENS={
  manual:{heading:"heading",body:"intro",status:"readyLabel",show:["addressForm","manual","open"]},
  confirm:{heading:"confirmTitle",body:"originHint",status:"readyLabel",show:["addressForm","open"]},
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
  const test=window.fake={reply:options.reply,delay:0,sent:[],hosts:[],takes:0,port:null};
  let lastError;
  const tabs={onActivated:event(),onAttached:event(),getCurrent:async()=>({id:7,windowId:3,active:true})};
  test.tabs=tabs;
  test.drop=error=>{
    const port=test.port;
    if (!port.open) return;
    port.open=false;
    lastError=error?{message:error}:undefined;
    port.onDisconnect.emit(port);
    lastError=undefined;
  };
  test.emit=message=>{ if (test.port.open) test.port.onMessage.emit(message); };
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
        const port={open:true,onMessage:event(),onDisconnect:event(),disconnect() {this.open=false;},postMessage(message) {
          if (!this.open) throw new Error("Attempting to use a disconnected port object");
          test.sent.push(JSON.parse(JSON.stringify(message)));
          if (message.type==="hello" && test.reply?.message) {
            const answer=test.reply.message;
            setTimeout(()=>{ if (port.open) port.onMessage.emit(answer); },test.delay);
          }
        }};
        test.hosts.push(host);
        test.port=port;
        if (test.reply?.error) {
          const error=test.reply.error;
          setTimeout(()=>{ if (test.port===port) test.drop(error); },test.delay);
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
    await page.addInitScript(stub,{reply:options.reply,address:options.address,accepted:options.accepted,os:options.os,
      uiLocale:options.uiLocale||(locale==="en"?"en_US":locale),messages:text[locale],fallback:text.en});
    await page.goto(base+"/viewer.html"+(options.address?"#one-use-ticket":""));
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
async function at(page,strings,name,site="") {
  const screen=SCREENS[name];
  await until(async()=>{ const now=await view(page); return now.launcher && now.heading===strings[screen.heading] && now.body===strings[screen.body]; },
    "the "+name+" screen");
  const now=await view(page);
  assert.equal(now.status,strings[screen.status],name+" status");
  assert.equal(now.warn,!!screen.warn,name+" warning colour");
  assert.equal(now.site,site,name+" requested site");
  assert.deepEqual(now.shown,[...screen.show,...(site?["requested","cancel"]:[])].sort(),name+" visible parts");
  if (screen.retry) assert.equal(now.retry,strings[screen.retry],name+" retry label");
}
const sent=page=>page.evaluate(()=>window.fake.sent);
const reply=(page,value)=>page.evaluate(next=>{ window.fake.reply=next; },value);
const emit=(page,message)=>page.evaluate(value=>window.fake.emit(value),message);
const STATE={type:"state",page:"ready",mode:"11",back:false,forward:false,window:false,popups:false,supportsPopups:true,shown:false};
// Apps with full screen add these fields. STATE stands for the apps that do not.
const FULLSCREEN={...STATE,supportsFullscreen:true,fullscreen:false};
const NOTICES=["loading","ready","timeout","blocked","popup","unverified","unsupported","closed"];
const WARNINGS=["timeout","blocked","popup","unverified","unsupported"];
// The companion counts these keys and drops the connection if an older version sees another one.
const OPEN_KEYS=["bar","confirmed","height","type","url","visible","width"];
const place=page=>page.evaluate(()=>({text:document.getElementById("originText").textContent,
  tip:document.getElementById("origin").title,title:document.title}));
const placed=origin=>({text:origin,tip:origin,title:"CompatTab · "+new URL(origin).host});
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
    const own=box(el), frame=box(el.closest("section,header"));
    if (own.left<-1 || own.right>frameWidth+1) issues.push(name(el)+" is outside the window");
    if (own.left<frame.left-1 || own.right>frame.right+1 || own.top<frame.top-1 || own.bottom>frame.bottom+1) issues.push(name(el)+" leaves its container");
    if (el.id!=="origin" && el.tagName!=="INPUT" && getComputedStyle(el).display!=="inline" && el.scrollWidth>el.clientWidth+1) issues.push(name(el)+" clips its content");
  }
  const controls=items.filter(el=>el.matches("button,a,input,summary,#status,#origin"));
  controls.forEach((one,index)=>controls.slice(index+1).forEach(two=>{
    const a=box(one), b=box(two);
    if (Math.min(a.right,b.right)-Math.max(a.left,b.left)>1 && Math.min(a.bottom,b.bottom)-Math.max(a.top,b.top)>1) issues.push(name(one)+" overlaps "+name(two));
  }));
  for (const el of controls.filter(el=>el.matches("button,a"))) if (!(el.getAttribute("aria-label")||el.textContent).trim()) issues.push(name(el)+" has no accessible name");
  return issues;
}
async function layouts(page,label) {
  const issues=[];
  for (const [width,height] of SIZES) {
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
  await check(locale+" consent screen",()=>visit({locale,address:SITE,reply:HELLO},async(page,strings)=>{
    await at(page,strings,"confirm",SITE);
    await check(locale+" consent screenshot",()=>capture(page,locale,"confirm"));
    assert.ok(await page.evaluate(()=>document.querySelector(".desktop").naturalWidth>0),"missing illustration");
    assert.equal(await page.getAttribute("#open","aria-describedby"),"site controlNotice");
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
      await emit(page,{...STATE,page:name});
      const now=await view(page);
      assert.equal(now.status,"IE 11 · "+strings[name]);
      assert.equal(now.warn,WARNINGS.includes(name),name+" warning colour");
      assert.ok((await page.locator("header").boundingBox()).height<=48,name+" makes the desktop toolbar exceed 48 CSS pixels");
    }
    for (const name of ["unverified","unsupported"]) {
      await emit(page,{...STATE,page:name});
      assert.deepEqual(await layouts(page,name+" notice"),[]);
      await page.setViewportSize({width:901,height:640});
      assert.ok((await page.locator("#origin").boundingBox()).width>=150,"address lost behind controls on "+name);
      await page.setViewportSize({width:1280,height:800});
    }
    await emit(page,{...STATE,page:"blocked"});
    await page.setViewportSize({width:901,height:640});
    assert.ok((await page.locator("#origin").boundingBox()).width>=150,"address lost behind controls");
    await page.setViewportSize({width:1280,height:800});
    assert.equal(await page.innerText("#sessionTitle"),strings.hiddenTitle);
    assert.equal(await page.getAttribute("#popups","title"),strings.popupHint);
    assert.ok((await page.locator("header").boundingBox()).height<=48,"desktop toolbar exceeds 48 CSS pixels");
    assert.deepEqual([await page.textContent("#popups"),await page.textContent("#detail")],[strings.popupOff,strings.hiddenInfo]);
    assert.deepEqual(await layouts(page,"session"),[]);
    await emit(page,{...STATE,page:"blocked",window:true,popups:true});
    assert.equal(await page.getAttribute("#popups","title"),strings.popupBlockHint);
    assert.equal(await page.innerText("#sessionTitle"),strings.windowTitle);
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
      await page.click("#stop");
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
    await page.click("#stop");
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
      await emit(page,{...STATE,origin});
      assert.deepEqual(await place(page),placed(current),JSON.stringify(origin).slice(0,80));
      const markup=await page.evaluate(()=>document.documentElement.outerHTML);
      assert.ok(!markup.includes("evil") && !markup.includes("demo-secret"),"the page repeats a rejected value");
    }
    assert.equal((await view(page)).status,"IE 11 · Open","the rest of the message still applies");
  }));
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
    await page.click("#stop");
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
  for (const [label,finish] of [["End session",page=>page.click("#stop")],["closing the viewer",page=>emit(page,{type:"close"})]]) {
    await check(label+" returns to a clean start",()=>visit({address:SITE,reply:HELLO},async(page,strings)=>{
      await at(page,strings,"confirm",SITE);
      await page.click("#open");
      await emit(page,STATE);
      await finish(page);
      await at(page,strings,"manual");
      assert.deepEqual((await sent(page)).map(message=>message.type),["hello","open","hello"]);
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

async function main() {
  server.listen(0,"127.0.0.1");
  await once(server,"listening");
  base="http://127.0.0.1:"+server.address().port;
  browser=await chromium.launch({executablePath:process.env.COMPATTAB_TEST_CHROME||undefined,headless:true,
    args:["--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1"]});
  await files();
  for (const locale of LOCALES) await perLocale(locale);
  await consent();
  await approvals();
  await connection();
  await session();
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
