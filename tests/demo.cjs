// A manual tester may open this site locally. No interfaces outside the PC are bound.
"use strict";
const fs=require("node:fs"),path=require("node:path"),http=require("node:http");
const dir=path.join(__dirname,"../docs/demo");
const server=http.createServer((req,res)=>{
  const name=req.url==="/" ? "index.html" : req.url.slice(1);
  if (req.method!=="GET" || !["index.html","second.html"].includes(name)) {
    res.writeHead(404);return res.end();
  }
  res.writeHead(200,{"Content-Type":"text/html; charset=utf-8","Cache-Control":"no-store","Referrer-Policy":"no-referrer"});
  res.end(fs.readFileSync(path.join(dir,name)));
});
server.listen(0,"127.0.0.1",()=>console.log("Open http://127.0.0.1:"+server.address().port+"/ in Chrome. Ctrl+C stops the server."));
