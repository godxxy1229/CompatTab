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
// A missing colon must not turn a pasted HTTPS address into HTTP on the host "https".
for (const s of ["https//intranet:8443/home"," HTTP//office/ "]) assert.equal(parse(s,true),null,s);
assert.equal(parse("http://https//office",true).href,"http://https//office");
assert.equal(parse("office:8080//reports?next=https//office/",true).href,"http://office:8080//reports?next=https//office/");
assert.equal(parse("office/login?next=https://office/home"),null);
assert.equal(parse("ftp://office/login?next=https://office/home",true),null);
assert.equal(parse("https://intranet:443/",true).origin,"https://intranet");
// Manual input and the serialized address passed to the viewer must name the same site.
for (const [input,href] of [
  [" 사내망:8080/결재 ", "http://xn--220bt7omtf:8080/%EA%B2%B0%EC%9E%AC"],
  ["https://예시.한국:443/a%20b?next=https%3A%2F%2Foffice%2Fhome#1",
    "https://xn--vv4b11d.xn--3e0b707e/a%20b?next=https%3A%2F%2Foffice%2Fhome#1"],
  ["예시.한국".normalize("NFD"), "http://xn--vv4b11d.xn--3e0b707e/"],
  ["예시.xn--3e0b707e", "http://xn--vv4b11d.xn--3e0b707e/"],
  ["例え.テスト:8443", "http://xn--r8jz45g.xn--zckzah:8443/"],
  ["https://例子.测试", "https://xn--fsqu00a.xn--0zwm56d/"],
  ["https://例子.測試", "https://xn--fsqu00a.xn--g6w251d/"]
]) {
  const target = {href,origin:new URL(href).origin,local:false};
  assert.deepEqual(parse(input,true),target,input);
  assert.deepEqual(parse(href),target,href);
}
assert.equal(parse("사내망:8080/결재"),null);
const limit = "http://office/"+"가".repeat(453)+"/test";
assert.equal(parse(limit,true).href.length,4096);
for (const value of [limit+"1", "http://office/".padEnd(4096,"a")+" "]) {
  const problem={};
  assert.equal(parse(value,true,problem),null);
  assert.equal(problem.tooLong,true);
}
assert.equal(parse("office/📄",true).href,"http://office/%F0%9F%93%84");
for (const s of [limit+"1", "office/\ud83d", "office/\udcc4", "https://%EC%98%88%EC%8B%9C.한국/",
  "https://한국.xn--abc/", "https://예시.한국/a b", "https://예시.한국/"+"가".repeat(452)]) {
  assert.equal(parse(s,true),null,s);
}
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
