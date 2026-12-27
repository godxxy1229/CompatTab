"use strict";
const {spawn}=require("node:child_process");
const {once}=require("node:events");
const http=require("node:http");
const assert=require("node:assert/strict");
const path=require("node:path");
const requests=[];
const posts=[];
function server(side){
  return http.createServer((req,res)=>{
    const url=new URL(req.url,"http://127.0.0.1");
    requests.push(side+url.pathname);
    if(req.method==="POST")posts.push(side+url.pathname);
    req.resume();
    res.setHeader("Cache-Control","no-store");
    res.setHeader("Content-Type","text/html; charset=utf-8");
    if(url.pathname==="/redirect"){
      res.writeHead(302,{Location:address(second)+"redirected"});res.end();return;
    }
    const body=url.pathname==="/" ? '<input id="draft"><iframe src="/frame"></iframe><a id="popup" href="/popup" target="_blank">Open</a>'+
      '<a id="allowed" href="/accepted" target="_blank">Allowed</a><a id="blank" href="about:blank" target="_blank">Blank</a>'
      : url.pathname==="/accepted" ? '<script src="/unsupported.js"></script><script>document.title="Next script ran";</script>' : "Page";
    if(url.pathname==="/unsupported.js") {
      res.setHeader("Content-Type","application/javascript");
      res.end("var invalid = ;");
      return;
    }
    res.end('<!doctype html><meta http-equiv="X-UA-Compatible" content="IE=edge"><title>Test</title>'+body);
  });
}
const first=server("first"),second=server("second");
const address=s=>"http://127.0.0.1:"+s.address().port+"/";
async function run(){
  for(const s of [first,second]){s.listen(0,"127.0.0.1");await once(s,"listening");}
  const visible=process.argv.includes("--fullscreen");
  const stress=visible&&process.argv.includes("--stress");
  const proc=spawn(path.join(__dirname,"../bin/engine-test/CompatTab.exe"),[address(first),address(second),...(visible?["fullscreen"]:[])],
    {windowsHide:!visible,timeout:stress?180000:35000,stdio:["ignore","pipe","inherit"],
      env:{...process.env,COMPATTAB_ENGINE_STRESS:stress?"1":"0"}});
  const chunks=[];
  proc.stdout.on("data",c=>chunks.push(c));
  const [code]=await once(proc,"close");
  const out=Buffer.concat(chunks);
  let offset=0;
  console.log("Observed fixture requests",requests.join(", "));
  assert.equal(code,0);
  const states=[];
  const refusals=[];
  while(offset<out.length){
    const length=out.readUInt32LE(offset);offset+=4;
    const msg=JSON.parse(out.toString("utf8",offset,offset+length));offset+=length;
    if(msg.type==="state")states.push(msg);
    if(msg.type==="attachFailed")refusals.push(states.length);
  }
  assert(!requests.includes("second/unapproved"));
  assert(!requests.includes("first/popup"));
  assert(requests.includes("first/accepted"));
  assert(requests.includes("first/unsupported.js"));
  assert(requests.includes("first/deferred"));
  assert.deepEqual(posts,["first/submit"]);
  console.log("PASS a single local POST without replay, no unapproved POST or pop-up request");
  assert(states.some(s=>s.page==="blocked"));
  assert(states.every(s=>s.origin===new URL(address(first)).origin));
  assert(states.some(s=>s.page==="ready"));
  assert(states.every(s=>s.supportsFullscreen===true && typeof s.fullscreen==="boolean"));
  assert.equal(states.some(s=>s.fullscreen),visible);
  if(visible) {
    // Four preflight refusals, four resizes (including minimized and off-screen) and a tab move.
    assert.equal(refusals.length,9);
    assert(refusals[0]>0 && states.slice(refusals[0]-1,refusals.at(-1)).every(s=>s.window && s.shown),
      "a refused return must not publish a temporary attached or hidden state");
    console.log("PASS interrupted returns publish no intermediate window state");
    assert(states.some(s=>s.window&&s.canAttach===true));
    assert(states.every(s=>s.window||!s.canAttach));
    assert(states.some((s,i)=>i>0&&!s.window&&s.shown&&states[i-1].window),"viewer returns to tab");
    if (stress) {
      const count=states.filter((s,i)=>i>0&&!s.window&&s.shown&&states[i-1].window).length;
      assert.ok(count>=100,"a successful return must also be visible to the extension");
      console.log("PASS 100 returns reported over the native connection");
    }
    assert.equal(states.at(-1).window,true);
    assert.equal(states.at(-1).canAttach,false,"no return offered after the main page closes");
    const notice=states.findIndex((s,i)=>s.page==="popup"&&!s.popups&&states[i-1]?.page==="blocked");
    assert.ok(notice>0&&states[notice+1].page==="blocked"&&states[notice+1].popups,
      "changing pop-up permission restores the real page status");
    console.log("PASS pop-up notice restores the previous status");
  }
  if(requests.includes("second/redirected"))assert(states.some(s=>s.page==="unverified"));
  console.log("PASS origin-only updates and frame boundaries, redirect requested:",requests.includes("second/redirected"));
}
run().catch(e=>{console.error(e);process.exitCode=1;}).finally(()=>{
  for (const s of [first,second]) {s.close();s.closeAllConnections();}
});
