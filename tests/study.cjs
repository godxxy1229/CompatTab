"use strict";
// Compare two local extension/ directories through exactly the same offline fixture.
// Counts and geometry only. No real tabs, devices, sites or external requests.
const fs=require("node:fs");
const path=require("node:path");
const assert=require("node:assert/strict");

const sizes=[[320,550],[360,600],[400,580],[480,540],[600,520],[640,480],[728,520],[800,600],
  [850,560],[901,640],[960,540],[1024,600],[1080,720],[1100,660],[1280,720],[1440,900]];
const longSite="https://portal.warehouse-12.central-ops.business-tools.example:8443";

async function rendering(page) {
  const frame=()=>page.evaluate(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>r()))));
  await frame();
  const synthetic=await page.evaluate(()=>{
    const node=document.querySelector("header"), get=node.getBoundingClientRect;
    const counts=window.counts={reads:0,messages:window.fake.sent.length};
    node.getBoundingClientRect=function(){counts.reads++;return get.call(this);};
    for(let i=0;i<100;i++){
      window.dispatchEvent(new Event("resize"));
      window.dispatchEvent(new Event("focus"));
      document.dispatchEvent(new Event("visibilitychange"));
    }
    const batch={events:300,reads:counts.reads,messages:window.fake.sent.length-counts.messages};
    counts.reads=0;
    counts.messages=window.fake.sent.length;
    return batch;
  });
  const sequence=[1200,1100,1024,960,900,850,800,760,660,560,480,400,360,320,500,640,800,1024,1180,1280];
  for (const width of sequence) {
    await page.setViewportSize({width,height:660});
    await frame();
    const result=await page.evaluate(()=>{
      const bar=Math.ceil(Element.prototype.getBoundingClientRect.call(document.querySelector("header")).height*devicePixelRatio);
      const last=window.fake.sent.filter(m=>m.type==="layout").at(-1);
      return {bar,actual:last?.bar,width:last?.width};
    });
    assert.deepEqual(result,{bar:result.bar,actual:result.bar,width},"Incorrect app layout at "+width);
  }
  const resize=await page.evaluate(()=>{
    delete document.querySelector("header").getBoundingClientRect;
    return {reads:window.counts.reads,messages:window.fake.sent.length-window.counts.messages};
  });
  return {synthetic,resize:{events:sequence.length,...resize}};
}

module.exports=async function study({visit,emit,shots,folder,locales,site,modes,missing,shown,browser}) {
  const at=path.join(shots,"study");
  fs.mkdirSync(at,{recursive:true});
  const data=[];
  async function inspect(page,lang,name,selector) {
    for (const [w,h] of sizes) {
      await page.setViewportSize({width:w,height:h});
      const row=await page.evaluate(selector=>{
        const rect=s=>document.querySelector(s)?.getBoundingClientRect();
        const r=rect(selector), box=rect("#origin"), text=rect("#originText");
        const label=document.querySelector("#origin");
        const padding=getComputedStyle(label);
        const usable=box.width-parseFloat(padding.paddingLeft)-parseFloat(padding.paddingRight)-2;
        return {height:Math.ceil(rect("header").height),address:Math.floor(box.width),
          clipped:box.width>0&&text.width>usable+1,bottom:Math.ceil(r?.bottom||0),
          fit:r?.width>0&&r.left>=0&&r.right<=innerWidth&&r.top>=0&&r.bottom<=innerHeight,
          scroll:Math.max(0,document.documentElement.scrollHeight-innerHeight),
          over:document.documentElement.scrollWidth>document.documentElement.clientWidth};
      },selector);
      data.push({lang,name,w,h,...row});
      if (lang==="ko"&&[360,640,800,1024,1280].includes(w) || ["en","ja"].includes(lang)&&[320,1024].includes(w)) {
        const toolbar=["bar","barJava","barLong","popup","mode"].includes(name);
        const size=toolbar?{clip:{x:0,y:0,width:w,height:Math.min(row.height,h)}}:{fullPage:true};
        await page.screenshot({path:path.join(at,lang+"-"+name+"-"+w+".png"),animations:"disabled",...size});
      }
    }
  }
  const perf=[];
  for (const locale of locales) {
    await visit({locale,address:site,...modes},async page=>{
      await page.waitForSelector("#open");
      await page.evaluate(()=>document.fonts.ready);
      await inspect(page,locale,"confirm","#open");
      await page.click("#open");
      await emit(page,{...shown,origin:site});
      await inspect(page,locale,"bar","#detach");
      if (locale==="ko") for (let i=0;i<3;i++) perf.push(await rendering(page));
      await emit(page,{...shown,origin:site,page:"popup"});
      await inspect(page,locale,"popup","#detach");
      await emit(page,{...shown,origin:site,page:"popup",java:"missing"});
      await inspect(page,locale,"barJava","#detach");
      await emit(page,{...shown,origin:longSite});
      assert.equal(await page.textContent("#originText"),longSite);
      await inspect(page,locale,"barLong","#detach");
      await emit(page,{...shown,origin:site});
      await page.selectOption("#sessionMode","8");
      await inspect(page,locale,"mode","#reopen");
      await page.keyboard.press("Escape");
      await emit(page,{...shown,origin:site,shown:false});
      await inspect(page,locale,"hidden","#detail");
      await emit(page,{...shown,origin:site,page:"blocked",shown:false});
      await inspect(page,locale,"blocked","#detail");
      await emit(page,{...shown,origin:site,window:true,canAttach:true});
      await inspect(page,locale,"window","#attach");
    });
    await visit({locale,address:site,reply:missing},async page=>{
      await page.waitForSelector("#download");
      await inspect(page,locale,"setup","#download");
    });
    await visit({locale,...modes},async page=>{
      await page.waitForSelector("#url");
      await inspect(page,locale,"manual","#open");
      await page.fill("#url","intranet.example:8080/team");
      await inspect(page,locale,"typed","#open");
    });
  }
  const result={chromium:browser.version(),source:module.exports.fingerprint(folder,locales),sizes,locales,longSite,data,perf};
  fs.writeFileSync(path.join(at,"results.json"),JSON.stringify(result,null,1));
  for(const name of new Set(data.map(row=>row.name))) {
    const rows=data.filter(row=>row.name===name);
    console.log(name,"in view",rows.filter(r=>r.fit).length+"/"+rows.length,"overflow",rows.filter(r=>r.over).length,
      "clipped sites",rows.filter(r=>r.clipped).length,"1024px",rows.filter(r=>r.w===1024).map(r=>r.height).join("/"));
  }
  console.log("Rendering",JSON.stringify(perf));
};

// Reject stale measurements when the source of either demonstration has changed.
module.exports.fingerprint=function fingerprint(folder,locales) {
  const digest=require("node:crypto").createHash("sha256");
  for (const file of ["manifest.json","viewer.html","viewer.css","viewer.js","config.js","target.js",
      ...locales.map(id=>"_locales/"+id+"/messages.json")]) {
    digest.update(file+"\0").update(fs.readFileSync(path.join(folder,file))).update("\0");
  }
  return digest.digest("hex");
};
