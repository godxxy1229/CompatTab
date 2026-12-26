"use strict";
// Build the self-contained, non-installing preview from the same UI as the extension.
// Never included in the store extension or the Windows app.
const fs=require("node:fs"),path=require("node:path"),assert=require("node:assert/strict");
const root=path.join(__dirname,"..");
const {version}=require("../extension/manifest.json");
const read=file=>fs.readFileSync(path.join(root,file),"utf8");
const ext=file=>read("extension/"+file);
const asset=(file,type)=>"data:image/"+type+";base64,"+
  fs.readFileSync(path.join(root,"extension",file),"base64");
const words={
  "ko": {
    "title": "미리 보기",
    "start": "첫 화면",
    "session": "사이트 열기",
    "site": "사이트 정보",
    "detached": "별도 창",
    "setup": "설치 안내",
    "tip": "예시 화면입니다. 실제 접속·설치·복사는 하지 않습니다.",
    "copyDemo": "복사 예시",
    "copied": "복사 예시입니다. 클립보드는 바뀌지 않았습니다.",
    "installed": "설치 예시입니다. 파일을 다운로드하거나 앱을 설치하지 않았습니다.",
    "language": "언어",
    "window": "실제 앱에서는 별도 창이 앞으로 나옵니다.",
    "manual": "미리 보기에서는 예시 주소만 열 수 있습니다."
  },
  "en": {
    "title": "Preview",
    "start": "Start",
    "session": "Viewer",
    "site": "Site details",
    "detached": "Separate window",
    "setup": "Setup",
    "tip": "Demo only. No site visits, installation or clipboard changes.",
    "copyDemo": "Copy simulated",
    "copied": "Copy simulated. Your clipboard is unchanged.",
    "installed": "Setup simulated. Nothing was downloaded or installed.",
    "language": "Language",
    "window": "The installed app would bring the window to the front.",
    "manual": "This preview uses a fixed example address."
  },
  "ja": {
    "title": "プレビュー",
    "start": "開始",
    "session": "サイト表示",
    "site": "サイト情報",
    "detached": "別ウィンドウ",
    "setup": "インストール",
    "tip": "デモ用の画面です。サイトへの接続、インストール、コピーは行いません。",
    "copyDemo": "コピーのデモ",
    "copied": "コピーのデモです。クリップボードは変更されていません。",
    "installed": "インストールのデモです。ダウンロードもインストールも行っていません。",
    "language": "言語",
    "window": "実際のアプリでは別ウィンドウが前面に表示されます。",
    "manual": "プレビューではサンプルのアドレスのみ開けます。"
  },
  "zh_CN": {
    "title": "预览",
    "start": "开始",
    "session": "查看网站",
    "site": "网站信息",
    "detached": "独立窗口",
    "setup": "安装指南",
    "tip": "仅供演示。不会访问网站、安装程序或更改剪贴板。",
    "copyDemo": "模拟复制",
    "copied": "模拟复制，剪贴板内容未更改。",
    "installed": "仅为安装演示。未下载或安装任何程序。",
    "language": "语言",
    "window": "正式应用会将独立窗口移至前台。",
    "manual": "预览中只能打开示例地址。"
  },
  "zh_TW": {
    "title": "預覽",
    "start": "開始",
    "session": "檢視網站",
    "site": "網站資訊",
    "detached": "獨立視窗",
    "setup": "安裝說明",
    "tip": "僅供展示。不會連線至網站、安裝程式或變更剪貼簿。",
    "copyDemo": "模擬複製",
    "copied": "模擬複製，剪貼簿內容未變更。",
    "installed": "這是安裝示範，未下載或安裝任何程式。",
    "language": "語言",
    "window": "實際的應用程式會將獨立視窗移到前景。",
    "manual": "預覽僅可開啟範例網址。"
  }
};

const shellStyle=`
#sample{border:0;position:fixed;left:0;width:100%;background:white;display:block}
#exitDemo{font-size:13px;border-radius:3px;border:none;color:#fff;background:#1c2c3c;position:fixed;left:50%;top:10px;z-index:3;transform:translateX(-50%);padding-inline:14px;min-height:34px}
#exitDemo:hover{background:#29455c}
body.fullPreview header{display:none}
#sample{pointer-events:none}#url:read-only{background:var(--bar);color:var(--copy)}
@media (max-width:540px) and (max-height:650px) {
 body[data-screen=ready] header {padding-top:0}
 body[data-screen=ready] main {padding-block:12px}
 body[data-screen=ready] #description {margin-top:4px}
 body[data-screen=ready] :is(#addressForm,#addressInfo,#agreement,.controls,aside,#privateInfo) {margin-top:8px}
 body[data-screen=ready] :is(#manual,#modes) {margin-bottom:8px}
 body[data-screen=ready] #modes {padding-bottom:8px}
}
`;
const siteStyle=`
body{pointer-events:none;user-select:none}
@media(max-width:1299px){#order{display:none}#list{right:0}}
@media(max-width:955px){#top{padding:0 16px}#list{padding:14px 16px}#head input,#head select{display:none}
colgroup{display:none}table{table-layout:auto}td:nth-child(2),th:nth-child(2),td:nth-child(4),th:nth-child(4){display:none}
#nav a{margin-right:12px}#site{margin-right:18px}}
@media(max-width:745px){#nav,#filters span:not(:first-child),td:nth-child(5),th:nth-child(5),#sum{display:none}
h1{font-size:19px}#new{padding:0 10px}#filters{padding-top:2px;height:36px}td,th{padding-inline:5px}#top{height:46px}#list{top:46px}}
@media(max-width:620px){#head{height:auto}#new,#filters,.item small,td:nth-child(3),th:nth-child(3){display:none}
#list{padding:12px}h1{margin-bottom:10px}td,th{font-size:13px;height:46px;line-height:1.3;white-space:normal;overflow-wrap:anywhere}
.item svg{width:28px;height:28px;margin-right:7px}.item strong{font-size:13px}th{height:26px}th:last-child,td:last-child{width:38%;text-align:right}
#site{font-size:15px}#team{font-size:12px}.state:before{margin-right:4px;width:6px;height:6px}}
`;

// Runs only in the sandboxed demonstration frame. The sample site never receives user input.
function mock(demo) {
  const {locale,strings,scenario,site}=demo;
  const origin="https://orders.example";
  const sample=document.getElementById("sample");
  const exit=document.getElementById("exitDemo");
  const url=document.getElementById("url");
  url.readOnly=true;
  document.getElementById("cancel").addEventListener("click",()=>{url.value=origin;});
  const notice=(event)=>parent.postMessage({preview:true,event,token:demo.token},"*");
  const controls=()=>{const listeners=[];return {addListener:fn=>listeners.push(fn),emit:msg=>listeners.forEach(fn=>fn(msg))};};
  let started=false, installed=scenario!=="setup", initial=true, current;
  let frame=false;
  function paint(){
    const active=document.body.dataset.overlay==="true";
    if(active&&!frame){frame=true;sample.srcdoc=site;}
    const full=active&&current?.state.fullscreen;
    const wasFull=document.body.classList.contains("fullPreview");
    document.body.classList.toggle("fullPreview",!!full);
    const height=full?0:document.querySelector("header").getBoundingClientRect().height;
    sample.hidden=!active;
    sample.style.top=height+"px";
    sample.style.height="calc(100% - "+height+"px)";
    exit.hidden=!full;
    if(full&&!wasFull)exit.focus({preventScroll:true});
    if(wasFull&&!full&&active)document.getElementById("fullscreen").focus({preventScroll:true});
  }
  new ResizeObserver(paint).observe(document.querySelector("header"));
  function render(port){
    if(!port.open||port!==current)return;
    port.onMessage.emit({...port.state});
    paint();
  }
  function leave(){if(current){current.state.fullscreen=false;render(current);}}
  exit.textContent=strings.fullscreenExit+" (Esc)";
  exit.onclick=leave;
  addEventListener("keydown",e=>{if(e.key==="Escape"&&current?.state.fullscreen)leave()});
  let lastScreen="";
  function notifyScreen(){
    const page=document.body.dataset.screen;
    if(!page||page==="checking")return;
    const manual=page==="ready"&&!document.getElementById("manual").hidden;
    if(manual&&!url.value)url.value=origin;
    const screen=manual?"manual":page==="viewing"? (current?.state.window?"detached":document.getElementById("siteDetails").hidden?"session":"site") : page==="setup"?"setup":"start";
    if(screen===lastScreen)return;
    // Deliver the confirmation with the screen reached by Retry, after the transient check.
    const justInstalled=lastScreen==="setup"&&installed;
    lastScreen=screen;
    parent.postMessage({preview:true,event:"screen",screen,justInstalled,token:demo.token},"*");
  }
  new MutationObserver(notifyScreen).observe(document.body,{attributes:true,attributeFilter:["data-screen","data-overlay","hidden"],subtree:true});
  const install=document.getElementById("download");
  install.addEventListener("click",e=>{
    e.preventDefault();
    installed=true;
    document.getElementById("retry").click();
  });
  const init=(n)=>{
    const port={open:true,onDisconnect:controls(),onMessage:controls(),
      state:{type:"state",page:"ready",mode:n||11,origin,back:false,forward:false,popups:false,supportsPopups:true,
        window:false,shown:true,supportsFullscreen:true,fullscreen:false,canAttach:false},
      disconnect(){port.open=false;if(current===port){current=null;setTimeout(paint,0);}},
      postMessage(msg){
        const cmd=msg.type;
        if(cmd==="hello") {
          setTimeout(()=>{
            if(!port.open)return;
            if(!installed) {
              chrome.runtime.lastError={message:"Specified native messaging host not found."};
              port.onDisconnect.emit(port);
              chrome.runtime.lastError=null;
              return;
            }
            port.onMessage.emit({type:"hello",version:demo.version,navigation:1,profile:n,modes:[7,8,9,10,11],protocol:1});
            if(!document.getElementById("manual").hidden)url.value=origin;
            if(initial) {
              initial=false;
              if(["session","site","detached"].includes(scenario)) document.getElementById("open").click();
            }
          },30);return;
        }
        const s=port.state;
        if(cmd==="open")current=port;
        if(port!==current)return;
        if(cmd==="layout")return;
        if(cmd==="focus"){notice("window");return;}
        if(cmd==="detach"||cmd==="attach")s.window=s.canAttach=cmd==="detach";
        if(cmd==="fullscreen")s.fullscreen=!s.fullscreen;
        if(cmd==="allowPopups"||cmd==="denyPopups"){s.page="ready";s.popups=cmd==="allowPopups";}
        if(cmd==="reload"){s.page="ready";sample.srcdoc=site;}
        if(cmd==="open"&&!started&&scenario==="detached")s.window=s.canAttach=true;
        render(port);
        if(cmd==="open"&&!started) {
          started=true;
          if(scenario==="site")document.getElementById("origin").click();
        }
      }
    };
    return port;
  };
  Object.defineProperty(navigator,"clipboard",{value:{writeText:async()=>notice("copied")}});
  // The extension sees a demonstration-only API. This file never connects to a native program.
  window.chrome={
    i18n:{getMessage:key=>key==="@@ui_locale"?locale:strings[key]||""},
    tabs:{
      getCurrent:async()=>{ if(scenario!=="manual")pending=parseTarget(origin);return {id:2,windowId:1,active:true};},
      onActivated:controls(),onDetached:controls(),onAttached:controls(),
      create:async()=>{notice("manual");return {id:4};}
    },
    runtime:{getURL:()=>"#",getPlatformInfo:async()=>({os:"win"}),connectNative:h=>init(Number(/\.ie(\d+)$/.exec(h)?.[1]||0))}
  };
}

function build() {
  const text={};
  for(const language of Object.keys(words)) {
    const entries=JSON.parse(ext("_locales/"+language+"/messages.json"));
    text[language]=Object.fromEntries(Object.entries(entries).map(([key,v])=>[key,v.message]));
  }
  const icon=asset("icon32.png","png");
  const html=ext("viewer.html").replaceAll("icon32.png",icon).replaceAll("desktop.svg",asset("desktop.svg","svg+xml"))
    .replace(/<script defer src="[^"]+"><\/script>/g,"")
    .replace('<link rel="stylesheet" href="viewer.css">',()=>"<style>"+ext("viewer.css")+shellStyle+"</style>")
    .replace("</body>",'<iframe sandbox="allow-scripts" tabindex="-1" title="Example" id="sample" hidden></iframe>'+
      '<button id="exitDemo" hidden>Esc</button></body>');
  const site=read("tests/StoreDemo.html").replace("</style>",()=>siteStyle+"</style>");
  const config=ext("config.js").replace('download:""','download:"#demo"');
  assert.ok(!html.includes("<script") && !html.includes('href="viewer.css"') && html.includes('id="sample"'));
  assert.ok(config.includes('download:"#demo"') && site.includes('if(!words[name])name="en";'));
  const data={text,html,words,site,version,config,mock:mock.toString(),target:ext("target.js"),viewer:ext("viewer.js")};
  const out=read("tools/Preview.html").replaceAll("ICON_DATA",icon)
    .replace("/* PREVIEW_DATA */",()=>JSON.stringify(data).replace(/</g,"\\u003c"));
  assert.equal(out.match(/<\/script>/g).length,1);
  assert.ok(out.includes("connect-src 'none'") && !out.includes("chrome-extension://") && !out.includes("chrome.google"));
  const folder=path.join(root,"dist","CompatTab-Preview-"+version);
  fs.mkdirSync(folder,{recursive:true});
  fs.writeFileSync(path.join(folder,"CompatTab-Preview.html"),out);
  console.log("Built offline preview",version,Buffer.byteLength(out),"bytes");
}
if(require.main===module) build();
