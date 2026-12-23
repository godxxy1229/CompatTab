"use strict";
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const crypto = require("node:crypto");
const parse = require("../extension/target.js");
const manifest = require("../extension/manifest.json");
for(const s of ["file:/example","javascript:","http://example:/","chrome:","data:"]) assert.equal(parse(s,true),null);
for (const s of ["https://intranet/login","https://example.org:8443/site?a=3#page","http://localhost/","http://[::1]:80/","http://172.32.1.2","http://192.169.0.1","https://예시.한국/"]) {
  assert.equal(parse(s)?.local,false,s);
}
for (const s of ["http://10.1.2.3","https://192.168.1.1:8123/x","http://172.16.0.1","http://172.31.255.254"]) {
  assert.equal(parse(s)?.local,true,s);
}
assert.equal(parse("office:8080/index",true).href,"http://office:8080/index");
assert.equal(parse("office:8080/login?next=https://office/home",true).href,"http://office:8080/login?next=https://office/home");
assert.equal(parse("office/login?next=https://office/home"),null);
assert.equal(parse("ftp://office/login?next=https://office/home",true),null);
assert.equal(parse("https://intranet:443/",true).origin,"https://intranet");
for(const s of [null,"","chrome://flags","file:///example","about:blank","javascript:alert(1)","https://@abc","http://a:b@intranet","http://10.1","http://010.1.2.3","http://0x0A000001","http://foo\\bar","http://intranet:0","http://%61.com/","http://foo/a b","http://foo/"+"a".repeat(4096)]){
  assert.equal(parse(s),null,s);
  assert.equal(parse(s,true),null,s);
}
const id = crypto.createHash("sha256").update(Buffer.from(manifest.key,"base64")).digest("hex").slice(0,32)
  .replace(/./g, x=>String.fromCharCode(97+parseInt(x,16)));
const {CONFIG,compatibility}=require("../extension/config.js");
assert.equal(id,require("../tools/release.cjs").id);
assert.ok(fs.readFileSync(path.join(__dirname,"../bin/ReleaseInfo.cs"),"utf8").includes("chrome-extension://"+id+"/"));
const answer=(version,protocol=1)=>compatibility({type:"hello",version,protocol});
assert.equal(answer(CONFIG.minimum),"ready");
assert.equal(answer("1.10.0"),"ready");
assert.equal(answer("1.0.99"),"update");
assert.equal(answer("2.0.0",2),"mismatch");
for(const v of ["0.0","1.2.3.4","01.0.0","99999.2.0","x",null]) assert.equal(answer(v),"mismatch");
assert.deepEqual(manifest.permissions.sort(),["activeTab","nativeMessaging"]);
assert.equal(manifest.host_permissions,undefined);
console.log("PASS extension URL parser, permission list and ID",id);
