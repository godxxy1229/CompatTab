"use strict";
// Functional native-messaging test for a locally built app and a loopback-only site.
// No extension registration or browser profile is needed. Without a Chrome owner the
// app uses a separate window. Run this test on an isolated Windows test desktop.
const {spawn}=require("node:child_process");
const path=require("node:path"), http=require("node:http");
const {once}=require("node:events");
const assert=require("node:assert/strict");
const {id,version}=require("../tools/release.cjs");
const exe=path.resolve(__dirname,"../bin/CompatTab.exe");
const portOrigin="chrome-extension://"+id+"/";
const layout={type:"layout",visible:true,width:900,height:600,bar:48};
const frame=message=>{
  const body=Buffer.from(JSON.stringify(message)), header=Buffer.alloc(4);
  header.writeUInt32LE(body.length);
  return Buffer.concat([header,body]);
};
async function test(origin,scenario,locale,requests) {
  const app=spawn(exe,[portOrigin,"--parent-window=0"],{windowsHide:true,stdio:["pipe","pipe","pipe"]});
  const end=once(app,"close");
  let incoming=Buffer.alloc(0),problem,stderr="",result,exit;
  const states=[],first=requests.length;
  app.stdout.on("data",part=>{
    incoming=Buffer.concat([incoming,part]);
    try {
      while(incoming.length>=4){
        const size=incoming.readUInt32LE();
        assert.ok(size>0 && size<=1024*1024);
        if(incoming.length<4+size)break;
        const message=JSON.parse(incoming.subarray(4,4+size).toString());
        incoming=incoming.subarray(4+size);
        if(message.type==="error")throw Error("Companion reported "+message.reason);
        states.push(message);
      }
    }catch(err){problem=err;}
  });
  app.stdin.on("error",err=>{problem=err;});
  app.stderr.on("data",text=>{stderr+=text;});
  end.then(args=>{exit=args;},err=>{problem=err;});
  const wait=async(test,label,ms=10000)=>{
    const deadline=Date.now()+ms;
    while(!test()){
      if(problem)throw problem;
      if(exit)throw new Error("Early process exit "+exit[0]);
      if(Date.now()>deadline)throw Error("No "+label+" in "+ms+" ms");
      await new Promise(resolve=>setTimeout(resolve,12));
    }
  };
  try{
    app.stdin.write(frame({type:"hello",locale}));
    await wait(()=>states[0],"handshake");
    assert.equal(states[0].type,"hello");
    assert.equal(states[0].version,version);
    assert.equal(states[0].protocol,1);
    assert.equal(states[0].navigation,1);
    assert.equal(requests.length,first);
    if(scenario!=="probe"){
      const open={...layout,type:"open",url:origin+(scenario==="pending"?"/wait":"/page"),confirmed:true,navigation:1};
      app.stdin.write(frame(open));
      if(scenario==="pending")await wait(()=>requests.length>first,"incomplete local document");
      if(scenario==="normal"){
        await wait(()=>states.some(x=>x.type==="state" && x.page==="ready" && x.shown),"ready window");
        const ready=states.find(x=>x.type==="state"&&x.page==="ready"&&x.shown);
        assert.deepEqual([ready.origin,ready.window,ready.canAttach],[origin,true,false]);
        assert.ok(ready.mode>=7 && ready.mode<=11);
        app.stdin.write(frame({type:"reload"}));
        await wait(()=>requests.length>=first+2 && states.filter(x=>x.page==="ready").length>=2,"local reload");
        result=" (IE "+ready.mode+")";
      }
      const count=scenario==="burst"?1000:scenario==="normal"?64:0;
      if(count) app.stdin.write(Buffer.concat(Array.from({length:count},(_,i)=>frame({...layout,width:800+(i%80)}))));
    }
    const start=performance.now();
    app.stdin.end();
    await wait(()=>exit,"graceful shutdown",8500);
    if(problem)throw problem;
    assert.deepEqual(exit,[0,null]);
    assert.equal(stderr,"");
    assert.equal(incoming.length,0);
    if(scenario==="probe")assert.equal(requests.length,first);
    if(scenario==="normal")assert.equal(states.filter(m=>m.type==="close").length,1);
    if(scenario==="burst")assert.ok(requests.length-first<=1);
    console.log("PASS",scenario,locale,result||"",Math.round(performance.now()-start)+" ms after EOF");
  } finally {
    app.stdin.end();
    if(!exit) {
      await Promise.race([end,new Promise(resolve=>setTimeout(resolve,6000))]);
      if(!exit) app.kill(); // Only the process this fixture launched.
    }
    await end;
  }
}
async function main() {
  const requests=[], other=[];
  const server=http.createServer((req,res)=>{
    res.writeHead(200,{"Content-Type":"text/html;charset=utf-8","X-UA-Compatible":"IE=11","Cache-Control":"no-store","Connection":"close"});
    if(req.url==="/favicon.ico"){res.end();return;}
    if(!["/page","/wait"].includes(req.url)){other.push(req.url);res.end();return;}
    requests.push(req.url);
    res.write("<!doctype html><html><title>Local fixture</title><body>Ready");
    if(req.url!=="/wait")res.end("</body></html>");
  });
  server.listen(0,"127.0.0.1");
  await once(server,"listening");
  try{
    const origin="http://127.0.0.1:"+server.address().port;
    for(const [scenario,lang] of [["probe","ko"],["normal","ko"],["burst","en"],["pending","ja"],["normal","zh_CN"],["burst","zh_TW"]])
      await test(origin,scenario,lang,requests);
    assert.deepEqual(other,[]);
  }finally{server.close();server.closeAllConnections();}
}
main().catch(error=>{console.error(error);process.exitCode=1;});
