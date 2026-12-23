// Check the extension page in headless Chromium with a stubbed chrome.* API and a fake companion app.
// The extension is not installed. No Chrome profile, native host or remote site is used, and nothing
// here proves that IE or ActiveX renders. tests/chrome.cjs covers the real host.
//
//   $env:COMPATTAB_TEST_CHROME = "<chrome.exe>"; $env:NODE_PATH = "<node_modules>"; node .\tests\ui.cjs
"use strict";
const {chromium}=require("playwright");
const assert=require("node:assert/strict");
const fs=require("node:fs");
const http=require("node:http");
const path=require("node:path");
const {once}=require("node:events");

const root=path.join(__dirname,"..");
const folder=path.join(root,"extension");
const shots=path.join(root,"bin","screenshots");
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
    const labels=await page.evaluate(()=>[...document.querySelectorAll("[data-text]:not(#retry)")].map(el=>[el.dataset.text,el.textContent]));
    for (const [key,value] of labels) assert.equal(value,strings[key],key);
    const tips=await page.evaluate(()=>[...document.querySelectorAll("[data-tip]")].map(el=>[el.dataset.tip,el.title,el.dataset.text?el.title:el.getAttribute("aria-label")]));
    for (const [key,title,label] of tips) assert.deepEqual([title,label],[strings[key],strings[key]],key);
    await page.click("summary");
    assert.equal(await page.innerText("#scope"),strings.originHint);
    assert.equal(await page.innerText("#addressInfo"),strings.addressInfo);
    assert.deepEqual(await layouts(page,"consent"),[]);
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
    for (const name of ["loading","ready","timeout","blocked","popup","closed"]) {
      await emit(page,{...STATE,page:name});
      const now=await view(page);
      assert.equal(now.status,"IE 11 · "+strings[name]);
      assert.equal(now.warn,["timeout","blocked","popup"].includes(name),name+" warning colour");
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
    assert.deepEqual((await sent(page)).at(-1),{type:"detach"});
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
