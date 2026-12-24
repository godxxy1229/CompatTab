// Create the 15 store screenshots from the current extension files. Run tests/StoreShots.ps1, which builds
// the capture tool and passes its path here. No visible window, Chrome profile, native host or remote site is used.
//
// 01-viewer   The extension page runs in headless Chromium with simulated chrome.* messages. IE draws the sample
//             page at the size that the extension sent to the native viewer. That picture is placed in the area
//             the native window covers, directly below the extension header.
// 02-confirm  The extension's own site confirmation.
// 03-setup    The extension's own setup page, with the download link that the store package contains.
"use strict";
const {chromium}=require(process.env.COMPATTAB_PLAYWRIGHT||"playwright");
const assert=require("node:assert/strict");
const crypto=require("node:crypto");
const fs=require("node:fs");
const http=require("node:http");
const path=require("node:path");
const zlib=require("node:zlib");
const {execFile}=require("node:child_process");
const {once}=require("node:events");
const {promisify}=require("node:util");
const {CONFIG}=require("../extension/config.js");
const release=require("../tools/release.cjs");

const manifest=require("../extension/manifest.json");
const VERSION=manifest.version;
assert.match(VERSION,/^\d+\.\d+\.\d+$/);
const LOCALES=["en","ko","ja","zh_CN","zh_TW"];
const NAMES=["01-viewer","02-confirm","03-setup"];
const SITE="http://intranet.example";
const WIDTH=1280, HEIGHT=800;
// Each view fills 1280x800 pixels. Display scaling keeps the two launcher screens readable at 640x400.
// The setup screen has less text, so it uses a larger scale.
const VIEWS=[[1280,800,1],[1120,700,8/7],[800,500,1.6]].map(([width,height,scale])=>({viewport:{width,height},deviceScaleFactor:scale}));
const root=path.join(__dirname,"..");
const folder=path.join(root,"extension");
const output=path.join(root,"dist","CompatTab-Screens-"+VERSION);
const work=path.resolve(process.argv[2]||"");
const tool=path.join(work,"StoreCapture.exe");
const load=locale=>Object.fromEntries(Object.entries(JSON.parse(fs.readFileSync(path.join(folder,"_locales",locale,"messages.json"),"utf8")))
  .map(([key,value])=>[key,value.message]));
const text=Object.fromEntries(LOCALES.map(locale=>[locale,load(locale)]));
const TYPES={".html":"text/html; charset=utf-8",".js":"text/javascript; charset=utf-8",".css":"text/css; charset=utf-8",".png":"image/png",".svg":"image/svg+xml"};

let base, browser, native=null;
const refused=[];

// ---- Fixtures ---------------------------------------------------------------------------------
const extension=http.createServer((request,response)=>{
  const name=new URL(request.url,"http://127.0.0.1").pathname.slice(1);
  const type=TYPES[path.extname(name)];
  response.setHeader("Cache-Control","no-store");
  if (name==="native-viewer.png" && native) return response.setHeader("Content-Type",type).end(native);
  if (!/^[a-z0-9]+\.[a-z]+$/.test(name) || !type || !fs.existsSync(path.join(folder,name))) return response.writeHead(404).end();
  let body=fs.readFileSync(path.join(folder,name));
  if (name==="config.js") body=body.toString("utf8").replace('download:""',"download:"+JSON.stringify(release.url));
  response.setHeader("Content-Type",type);
  response.setHeader("Content-Security-Policy",manifest.content_security_policy.extension_pages);
  response.end(body);
});
// The capture process sends every request here, so it reaches the sample page and nothing else.
const site=http.createServer((request,response)=>{
  let url;
  try { url=new URL(request.url); } catch {}
  if (url?.origin!==SITE || url.pathname!=="/orders") {
    if (url?.pathname!=="/favicon.ico") refused.push(request.url);
    return response.writeHead(403).end();
  }
  response.writeHead(200,{"Content-Type":TYPES[".html"],"Cache-Control":"no-store"});
  response.end(fs.readFileSync(path.join(__dirname,"StoreDemo.html")));
});
site.on("connect",(request,socket)=>{ refused.push(request.url); socket.end("HTTP/1.1 403 Forbidden\r\n\r\n"); });

// Runs in the page before its own scripts. The same simulation as tests/ui.cjs, reduced to these three screens.
function stub(options) {
  const event=()=>{
    const listeners=[];
    return {addListener:listener=>listeners.push(listener),emit:(...values)=>listeners.forEach(listener=>listener(...values))};
  };
  const test=window.fake={sent:[],port:null};
  let lastError;
  window.chrome={
    i18n:{getMessage:key=>key==="@@ui_locale"?options.locale:options.messages[key]||""},
    tabs:{onActivated:event(),onAttached:event(),getCurrent:async()=>({id:7,windowId:3,active:true})},
    runtime:{
      get lastError() {return lastError;},
      getPlatformInfo:async()=>({os:"win"}),
      sendMessage:async()=>options.address,
      connectNative:()=>{
        const port=test.port={onMessage:event(),onDisconnect:event(),disconnect() {},postMessage(message) {
          test.sent.push(JSON.parse(JSON.stringify(message)));
          if (message.type==="hello" && options.hello) setTimeout(()=>port.onMessage.emit(options.hello),0);
        }};
        if (!options.hello) setTimeout(()=>{
          lastError={message:"Specified native messaging host not found."};
          port.onDisconnect.emit(port);
          lastError=undefined;
        },0);
        return port;
      }
    }
  };
}

async function visit(locale,options,run) {
  const context=await browser.newContext({...options.view,locale:locale.replace("_","-"),serviceWorkers:"block"});
  const errors=[], outside=[];
  try {
    await context.route(url=>url.origin!==base,route=>{ outside.push(route.request().url()); return route.abort(); });
    const page=await context.newPage();
    page.setDefaultTimeout(6000);
    page.on("pageerror",error=>errors.push(error.message));
    page.on("console",message=>{ if (message.type()==="error") errors.push(message.text()); });
    await page.addInitScript(stub,{locale:locale==="en"?"en_US":locale,messages:text[locale],address:SITE+"/orders?lang="+locale,
      hello:options.installed && {type:"hello",version:release.version,protocol:CONFIG.protocol,navigation:1,
        profile:0,modes:[7,8,9,10,11]}});
    await page.goto(base+"/viewer.html#one-use-ticket");
    await run(page,text[locale]);
    assert.deepEqual(errors,[],"page errors");
    assert.deepEqual(outside,[],"requests outside the fixture");
  } finally { await context.close(); }
}

// ---- Pictures ---------------------------------------------------------------------------------
// Decode the 8-bit RGB PNG files that both renderers write. Any other type, including one with transparency, fails.
function decode(data) {
  assert.equal(data.toString("latin1",1,4),"PNG");
  const width=data.readUInt32BE(16), height=data.readUInt32BE(20), parts=[];
  assert.deepEqual([data[24],data[25],data[28]],[8,2,0],"the picture must be 8-bit RGB without transparency");
  for (let at=8;at<data.length;) {
    const size=data.readUInt32BE(at), name=data.toString("latin1",at+4,at+8);
    assert.notEqual(name,"tRNS","the picture must be opaque");
    if (name==="IDAT") parts.push(data.subarray(at+8,at+8+size));
    at+=size+12;
  }
  const raw=zlib.inflateSync(Buffer.concat(parts)), stride=width*3, pixels=Buffer.alloc(stride*height);
  for (let y=0;y<height;y++) {
    const filter=raw[y*(stride+1)];
    for (let x=0;x<stride;x++) {
      const at=y*stride+x, left=x>2?pixels[at-3]:0, up=y?pixels[at-stride]:0, corner=x>2&&y?pixels[at-stride-3]:0;
      const a=Math.abs(up-corner), b=Math.abs(left-corner), c=Math.abs(left+up-2*corner);
      pixels[at]=raw[y*(stride+1)+1+x]+[0,left,up,(left+up)>>1,a<=b&&a<=c?left:b<=c?up:corner][filter];
    }
  }
  return {width,height,pixels};
}
// Share of the picture, from 0 to 1, that is not the most common colour.
function detail({pixels}) {
  const counts=new Map();
  for (let at=0;at<pixels.length;at+=3) { const key=pixels.readUIntBE(at,3); counts.set(key,(counts.get(key)||0)+1); }
  return 1-Math.max(...counts.values())*3/pixels.length;
}
async function save(page,locale,name) {
  await page.evaluate(()=>document.fonts.ready);
  const data=await page.screenshot({animations:"disabled"}), picture=decode(data);
  assert.deepEqual([picture.width,picture.height],[WIDTH,HEIGHT],"screenshot size");
  assert.ok(detail(picture)>.05,"the picture is almost blank");
  fs.mkdirSync(path.join(output,locale),{recursive:true});
  fs.writeFileSync(path.join(output,locale,name+".png"),data);
  return picture;
}
// Text that is cut off, or content that needs scrolling, must not reach the store.
const clipped=page=>page.evaluate(()=>{
  const area=document.documentElement, issues=[];
  if (area.scrollWidth>innerWidth || area.scrollHeight>innerHeight) issues.push("the page scrolls");
  for (const el of document.querySelectorAll("header *,main *")) {
    if (!el.checkVisibility() || el.closest("svg") || !el.clientWidth) continue;
    const box=el.getBoundingClientRect();
    if (box.left<0 || box.right>innerWidth || box.bottom>innerHeight || el.scrollWidth>el.clientWidth+1) issues.push(el.id||el.tagName);
  }
  return issues;
});
const heading=(page,value)=>page.waitForFunction(expected=>document.getElementById("heading").textContent===expected,value);

// ---- Screens ----------------------------------------------------------------------------------
async function viewer(locale) {
  await visit(locale,{view:VIEWS[0],installed:true},async(page,strings)=>{
    await heading(page,strings.confirmTitle);
    await page.click("#open");
    const open=(await page.evaluate(()=>window.fake.sent)).at(-1);
    assert.deepEqual([open.type,open.url,open.width,open.height],["open",SITE+"/orders?lang="+locale,WIDTH,HEIGHT]);
    // host/WindowFinder.cs gives the native viewer the full width and everything below the header.
    const file=path.join(work,locale+".png"), height=open.height-open.bar;
    const {stdout}=await promisify(execFile)(tool,[site.address().port,open.width,height,open.url,file],{windowsHide:true,timeout:40000});
    const report=JSON.parse(stdout);
    assert.deepEqual([report.mode,report.url,report.ready],[11,open.url,locale],"IE result");
    assert.deepEqual([report.width,report.height],[open.width,height],"IE shows a scroll bar");
    assert.ok(report.contentWidth<=open.width && report.contentHeight<=height,"the sample page does not fit, "+stdout);
    native=fs.readFileSync(file);
    fs.unlinkSync(file);
    const drawing=decode(native);
    assert.deepEqual([drawing.width,drawing.height],[open.width,height],"IE picture size");
    assert.ok(detail(drawing)>.2,"IE drew an almost blank page");
    // Fields follow Report in host/Viewer.cs. The mode comes from the page that IE has just drawn.
    await page.evaluate(state=>window.fake.port.onMessage.emit(state),{type:"state",page:"ready",mode:report.mode,back:false,forward:false,
      popups:false,supportsPopups:true,supportsFullscreen:true,fullscreen:false,window:false,shown:true,...(open.navigation?{origin:SITE}:{})});
    assert.equal(await page.innerText("#status"),"IE 11 · "+strings.ready);
    assert.equal(await page.innerText("#origin"),SITE);
    assert.equal(await page.isVisible("main"),false,"the extension hides its own content below the native viewer");
    assert.deepEqual(await clipped(page),[]);
    await page.evaluate(async top=>{
      const image=new Image();
      image.src="/native-viewer.png";
      Object.assign(image.style,{position:"fixed",left:"0",top:top+"px"});
      document.body.append(image);
      await image.decode();
    },open.bar);
    const picture=await save(page,locale,NAMES[0]);
    assert.ok(picture.pixels.subarray(open.bar*WIDTH*3).equals(drawing.pixels),"the IE pixels changed in the screenshot");
    console.log("PASS "+locale+" "+NAMES[0]+"  IE "+report.version+", document mode "+report.mode+", "+open.width+"x"+height+" below a "+open.bar+"px header");
  });
}
async function launcher(locale,index,title,action) {
  const name=NAMES[index], installed=index===1;
  await visit(locale,{view:VIEWS[index],installed},async(page,strings)=>{
    await heading(page,strings[title]);
    assert.equal(await page.innerText("#site"),SITE);
    assert.equal(await page.innerText(action),strings[action.slice(1)]);
    assert.ok(await page.evaluate(()=>document.querySelector(".desktop").naturalWidth>0),"missing illustration");
    if (!installed) assert.equal(await page.getAttribute("#download","href"),release.url);
    assert.deepEqual(await clipped(page),[]);
    assert.deepEqual((await page.evaluate(()=>window.fake.sent)).map(message=>message.type),["hello"],"no address leaves before confirmation");
    await save(page,locale,name);
    console.log("PASS "+locale+" "+name);
  });
}
// All 15 pictures at 640x400, the smaller size that the store accepts.
async function sheet() {
  const context=await browser.newContext({viewport:{width:1992,height:400},deviceScaleFactor:1});
  try {
    const page=await context.newPage();
    await page.setContent('<style>body{margin:18px;background:#8b929b;font:600 15px "Segoe UI"}div{display:grid;grid-template-columns:repeat(3,640px);gap:18px}'+
      'img{display:block;width:640px;height:400px}</style><div>'+LOCALES.flatMap(locale=>NAMES.map(name=>
      '<img src="data:image/png;base64,'+fs.readFileSync(path.join(output,locale,name+".png")).toString("base64")+'">')).join("")+"</div>");
    await page.evaluate(()=>Promise.all([...document.images].map(image=>image.decode())));
    await page.screenshot({path:path.join(output,"contact-sheet.png"),fullPage:true});
  } finally { await context.close(); }
}
const NOTES=[
  "# CompatTab "+VERSION+" store screenshots","",
  "There are 15 opaque RGB PNG files at 1280×800, three for each of "+LOCALES.join(", ")+". ~contact-sheet.png~ shows them together for local review. Do not upload it.","",
  "| File | Contents | Page scale |","| --- | --- | --- |",
  "| ~01-viewer.png~ | Extension header with a sample site below it | 1 |",
  "| ~02-confirm.png~ | Site confirmation and document mode | 8/7 |",
  "| ~03-setup.png~ | Setup page when the Windows app is missing | 1.6 |","",
  "## How the pictures are made","",
  "- Headless Chromium runs the current files in ~extension~ with simulated Chrome and Windows app messages, as in ~tests/ui.cjs~.",
  "- For the viewer, the extension header and the site are drawn separately. The Windows WebBrowser control (IE11 document mode) loads ~tests/StoreDemo.html~ at "+SITE+" through a proxy on this PC. Only the capture process uses that proxy.",
  "- The control is never shown. It paints into a bitmap at the size that the extension sends to the native viewer. The test places that bitmap below the header, where the native window sits, and checks that no pixel changed.",
  "- The site, orders and prices are sample data. The pictures do not test the native window, installation or ActiveX.","",
  "## Run again","","~~~powershell",".\\tests\\StoreShots.ps1","~~~",""
].join("\n").replace(/~/g,"\x60");

async function main() {
  assert.ok(fs.existsSync(tool),"Run tests/StoreShots.ps1, which builds the capture tool first");
  for (const server of [extension,site]) { server.listen(0,"127.0.0.1"); await once(server,"listening"); }
  base="http://127.0.0.1:"+extension.address().port;
  browser=await chromium.launch({executablePath:process.env.COMPATTAB_TEST_CHROME||undefined,headless:true,
    args:["--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1","--force-color-profile=srgb"]});
  for (const locale of LOCALES) {
    await viewer(locale);
    await launcher(locale,1,"confirmTitle","#open");
    await launcher(locale,2,"setupTitle","#download");
  }
  assert.deepEqual(refused,[],"IE asked for something other than the sample page");
  // Read the files back, so that this covers what is on disk.
  const files=LOCALES.flatMap(locale=>NAMES.map(name=>path.join(output,locale,name+".png")));
  const hashes=files.map(file=>{
    const data=fs.readFileSync(file), picture=decode(data);
    assert.deepEqual([picture.width,picture.height],[WIDTH,HEIGHT],file);
    return crypto.createHash("sha256").update(data).digest("hex");
  });
  assert.equal(new Set(hashes).size,LOCALES.length*NAMES.length,"every screenshot must be different");
  await sheet();
  fs.writeFileSync(path.join(output,"README.md"),NOTES);
  console.log("PASS "+files.length+" opaque RGB files at "+WIDTH+"x"+HEIGHT+" in "+path.relative(root,output));
}
main().catch(error=>{ console.error(error); process.exitCode=1; }).finally(async()=>{
  await browser?.close();
  for (const server of [extension,site]) { server.close(); server.closeAllConnections(); }
});
