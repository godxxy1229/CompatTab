"use strict";
// Exercise the actual generated HTML with the browser offline.
const {chromium}=require('playwright'),path=require("node:path"),{pathToFileURL}=require("node:url"),fs=require("node:fs"),assert=require("node:assert/strict");
(async()=>{
const root=path.resolve(__dirname,".."),version=require("../extension/manifest.json").version;
const url=pathToFileURL(process.argv[2]||path.join(root,"dist","CompatTab-Preview-"+version,"CompatTab-Preview.html")).href;
const images=path.resolve(root,process.env.COMPATTAB_TEST_SHOTS||path.join("bin","screenshots"),"preview");
fs.mkdirSync(images,{recursive:true});
const browser=await chromium.launch({headless:true,executablePath:process.env.COMPATTAB_TEST_CHROME});
try {
 const p=await browser.newPage({viewport:{width:1340,height:855},locale:"ko-KR"});
 const events=[],issues=[],downloads=[];
 p.on("download",d=>{downloads.push(d.suggestedFilename());d.cancel().catch(()=>{});});
 p.on("console",m=>{if(m.type()==="error")issues.push(m.text().slice(0,210))});p.on("pageerror",e=>issues.push(e.message));
 p.on("request",r=>{if(!r.url().startsWith("data:"))events.push(r.url())});
 await p.route(/^https?:/,r=>r.abort());
 await p.goto(url);
 const f=p.frameLocator("#preview");
 const button=n=>p.locator("nav button").nth(n);
 const shot=async name=>await p.screenshot({path:path.join(images,name+".png"),animations:"disabled"});
 const stage=async(sel,scenario)=>{try{await f.locator(sel).waitFor({timeout:3500});}catch(e){console.error("scenario",scenario,issues.slice(0,3));await shot("failed");throw e;}};
 const feedback={
   en:{copy:"Copy simulated",clipboard:/clipboard is unchanged/,install:/Nothing was downloaded or installed/},
   ja:{copy:"コピーのデモ",clipboard:/クリップボードは変更されていません/,install:/ダウンロードもインストールも行っていません/},
   zh_CN:{copy:"模拟复制",clipboard:/剪贴板内容未更改/,install:/未下载或安装/},
   zh_TW:{copy:"模擬複製",clipboard:/剪貼簿內容未變更/,install:/未下載或安裝/},
   ko:{copy:"복사 예시",clipboard:/클립보드는 바뀌지 않았습니다/,install:/다운로드하거나 앱을 설치하지 않았습니다/}
 };
 const label=p.locator('#label[role="status"]');
 const checkNotice=async text=>{
   await label.filter({hasText:text}).waitFor({timeout:3500});
   if(typeof text==="string")assert.equal(await label.textContent(),text);
   assert(await label.evaluate(el=>{
     const r=el.getBoundingClientRect();
     return r.left>=0&&r.top>=0&&r.right<=innerWidth&&r.bottom<=innerHeight&&el.scrollWidth<=el.clientWidth;
   }),"preview notice clipped: "+text);
 };
 const checkCopy=async lang=>{
   await f.locator("#copySite").click();
   await stage("#siteFeedback:not(:empty)","copy "+lang);
   assert.equal(await f.locator("#siteFeedback").innerText(),feedback[lang].copy);
   await checkNotice(feedback[lang].clipboard);
 };
 await stage("#open","open");
 const initialHint=await label.textContent();
 assert.equal(await p.textContent("#version"),version);
 assert.equal(await p.locator("#lang").inputValue(),"ko");
 await shot("preview-start");
 await f.locator("#open").click();
 await stage("#sample","sample");
 assert.equal(await p.locator("nav button[aria-pressed=true]").innerText(),"사이트 열기");
 await f.frameLocator("#sample").locator("html[data-ready]").waitFor({timeout:3500});
 await f.locator("#origin").click();
 await stage("#copySite","site");
 await shot("preview-site");
 await checkCopy("ko");
 await f.locator("#newTab").click();
 await stage("#url","manual");
 await checkNotice(initialHint);
 assert.equal(await f.locator("#url").inputValue(),"https://orders.example");
 assert.equal(await f.locator("#url").getAttribute("readonly"),"");
 assert.match(await f.locator("#description").innerText(),/예시 주소/);
 await p.setViewportSize({width:375,height:667});
 await shot("preview-manual");
 for(const lang of ["en","ja","zh_CN","zh_TW","ko"]) {
   await p.locator("#lang").focus();
   await p.selectOption("#lang",lang);
   await stage('html[lang="'+lang.replace("_","-")+'"] #url',"manual "+lang);
   await p.waitForFunction(()=>document.activeElement.id==="lang",undefined,{timeout:2000});
   assert.equal(await f.locator("#url").inputValue(),"https://orders.example");
   await f.locator("#open").evaluate(el=>{
     const r=el.getBoundingClientRect();
     if(r.left<0||r.right>innerWidth||r.bottom>innerHeight)throw new Error("manual button clipped "+r.bottom+"/"+innerHeight);
   });
 }
 await p.setViewportSize({width:1340,height:855});
 await button(2).click();await stage("#siteDetails","details");
 await f.locator("#dismiss").click();
 await f.locator("#fullscreen").click();
 await stage("#exitDemo","exit fullscreen");
 await p.mouse.click(590,420);
 await p.keyboard.press("Escape");
 await stage("#fullscreen:focus","escape to original viewer");
 await f.locator("#fullscreen").click();
 await stage("#exitDemo","exit fullscreen again");
 await f.locator("#exitDemo").click();
 await stage("#detach","detach");
 await f.locator("#detach").click();await stage("#attach","attach");
 await shot("preview-return");
 await f.locator("#focus").click();
 await checkNotice(/실제 앱에서는 별도 창/);
 await f.locator("#attach").click();await stage("#detach","returned");
 await checkNotice(initialHint);
 await f.locator("#stop").click();
 await stage("#dismiss:focus","keep viewing");
 await shot("preview-end");
 await p.keyboard.press("Escape");await stage("#stop:focus","cancel end");
 await stage("#sample","still open");
 await f.locator("#stop").click();await f.locator("#endNow").click();
 await stage("#url","ended");await f.locator("#open").click();await stage("#sample","reopened");
 await button(4).click();await stage("#download","download");
 for(const lang of Object.keys(feedback)){
   await p.selectOption("#lang",lang);
   await stage('html[lang="'+lang.replace("_","-")+'"] #download',lang);
   await p.setViewportSize({width:375,height:730});
   assert(await p.locator("#head").isVisible(),"mobile preview title "+lang);
   const tip=await label.textContent();
   await f.locator("#download").click();
   await stage("#open","after setup "+lang);
   // Wait for the parent to process the destination screen before checking the confirmation.
   await p.locator('nav button:first-child[aria-pressed="true"]').waitFor({timeout:3500});
   await checkNotice(feedback[lang].install);
   await f.locator("#open").click();await stage("#sample","open after setup "+lang);
   await checkNotice(tip);
   await button(2).click();
   await stage("#siteDetails",lang);
   assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),"preview shell width");
   if(lang==="ko")await shot("preview-mobile");
   await checkCopy(lang);
   await f.locator("#dismiss").click();
   await checkNotice(tip);
   await p.setViewportSize({width:1340,height:855});
   await button(4).click();
   await stage("#download","download "+lang);
 }
 assert.equal(events.filter(u=>u!==url).length,0,JSON.stringify(events).slice(0,220));
 assert.deepEqual(issues.slice(0,4),[]);
 assert.deepEqual(downloads,[]);
 assert.equal(p.context().pages().length,1);
 console.log("PASS local preview: opening, site details, copy mock, demo form, locale and focus, fullscreen/Escape, detach/return, safe ending, setup, 5 locales, no outside requests");
}finally{await browser.close();}
})().catch(e=>{console.log(String(e).slice(0,700));process.exitCode=1;});
