"use strict";
const {spawn}=require("node:child_process");
const fs=require("node:fs"), path=require("node:path"), http=require("node:http");
const {once}=require("node:events");
const assert=require("node:assert/strict");
const folder=path.resolve(process.argv[2]);
assert.equal(path.dirname(folder),path.resolve(__dirname,"../bin"));
assert.match(path.basename(folder),/^modes-[0-9a-f]{32}$/);
const server=http.createServer((req,res)=>{
  const id=req.url.slice(1);
  if (!["standard","meta8","header9","again"].includes(id)) {res.writeHead(404);res.end();return;}
  res.setHeader("Content-Type","text/html; charset=utf-8");
  res.setHeader("Cache-Control","no-store");
  if(id==="header9") res.setHeader("X-UA-Compatible","IE=9");
  const meta=id==="meta8"?'<meta http-equiv="X-UA-Compatible" content="IE=8">':"";
  res.end('<!doctype html><html><head>'+meta+'<title>no-script</title></head><body id="'+id+'">'+
    '<script>var ax="unavailable";try{var d=new ActiveXObject("Msxml2.DOMDocument.6.0");'+
    'if(d.loadXML("<test/>"))ax="ok";}catch(e){}document.title=document.documentMode+" "+ax;</script>Done</body></html>');
});
const exe=n=>path.join(folder,n?"CompatTabIE"+n+".exe":"CompatTab.exe");
async function check(n) {
  const child=spawn(exe(n),["http://127.0.0.1:"+server.address().port+"/standard",String(n)],
    {windowsHide:true,timeout:30000,stdio:["ignore","pipe","pipe"]});
  const chunks=[],lines=[];
  child.stdout.on("data",c=>chunks.push(c));
  child.stderr.on("data",c=>lines.push(c));
  const [code]=await once(child,"close");
  const history=Buffer.concat(lines).toString().trim();
  console.log(history);
  assert.equal(code,0);
  const data=Buffer.concat(chunks), reports=[];
  for(let i=0;i<data.length;){
    const count=data.readUInt32LE(i); i+=4;
    const msg=JSON.parse(data.toString("utf8",i,i+count));i+=count;
    if(msg.type==="state" && msg.page==="ready"){
      assert.equal(msg.java,null);
      reports.push(msg.mode);
    }
  }
  const expected=n||11;
  const rows=history.split(/\r?\n/).map(s=>s.split(" "));
  assert.equal(rows.length,4);
  assert.deepEqual(rows.map(row=>+row[2]),[expected,8,9,expected]);
  assert.deepEqual(rows.map(row=>row[3]),["ok","ok","ok","ok"],"MSXML blocked or unavailable. Leave security policy unchanged.");
  assert.equal(reports.at(-1),expected);
  assert.ok(reports.includes(expected));
}
async function run(){
  const modes=[7,8,9,10,11];
  for(const n of modes) {
    fs.copyFileSync(exe(0),exe(n),fs.constants.COPYFILE_EXCL);
    fs.writeFileSync(path.join(folder,"org.compattab.viewer.ie"+n+".json"),"{}",{flag:"wx"});
  }
  server.listen(0,"127.0.0.1"); await once(server,"listening");
  const results=await Promise.allSettled([0,...modes].map(check));
  for(const r of results) if(r.status==="rejected") throw r.reason;
  console.log("PASS six isolated concurrent viewer processes, selected and actual modes, standalone handoff");
}
run().catch(e=>{console.error(e);process.exitCode=1;}).finally(()=>{server.close();server.closeAllConnections();});
