"use strict";
const fs=require("node:fs"),path=require("node:path"),crypto=require("node:crypto"),assert=require("node:assert/strict");
const manifest=require("../extension/manifest.json");
const {CONFIG}=require("../extension/config.js");
const version="1.3.0"; // Companion version. Browser-only changes can ship independently.
const key=Buffer.from(manifest.key,"base64");
const id=crypto.createHash("sha256").update(key).digest("hex").slice(0,32).replace(/./g,x=>String.fromCharCode(97+parseInt(x,16)));
const storeId="bhekndcladimmpioiinnpjlcofeoeiio";
const url="https://github.com/godxxy1229/CompatTab/releases/download/v"+version+"/CompatTab-Setup.exe";
const locales=["en","ko","ja","zh_CN","zh_TW"];
const files=["manifest.json","worker.js","config.js","target.js","viewer.js","viewer.html","viewer.css","desktop.svg",
  ...[16,32,48,128].map(n=>"icon"+n+".png"),...locales.map(l=>"_locales/"+l+"/messages.json")];
function main() {
  process.chdir(path.join(__dirname,".."));
  assert.equal(crypto.createPublicKey({key,type:"spki",format:"der"}).asymmetricKeyType,"rsa");
  if (storeId || process.argv.includes("--production")) assert.equal(id,storeId,"Verify CWS public key and ID first");
  assert.match(version,/^\d{1,5}\.\d{1,5}\.\d{1,5}$/);
  assert.match(manifest.version,/^\d{1,5}\.\d{1,5}\.\d{1,5}$/);
  assert.equal(CONFIG.host,"org.compattab.viewer");
  assert.equal(CONFIG.protocol,1);
  assert.equal(require("../extension/config.js").compatibility({type:"hello",version,protocol:CONFIG.protocol}),"ready");
  assert.equal(manifest.default_locale,"en");
  assert.deepEqual(manifest.permissions,["activeTab","nativeMessaging"]);
  assert.equal(manifest.host_permissions,undefined);
  assert.equal(manifest.optional_permissions,undefined);
  assert.equal(manifest.optional_host_permissions,undefined);
  assert.equal(CONFIG.download,"","Source builds must not offer unreleased installers");
  for (const locale of locales) {
    const messages=require("../extension/_locales/"+locale+"/messages.json");
    assert.deepEqual(Object.keys(messages).sort(),Object.keys(require("../extension/_locales/en/messages.json")).sort());
    assert.ok(messages.extName.message.length<=75&&messages.extDescription.message.length<=132);
    assert.ok(Object.values(messages).every(x=>x.message.trim().length));
  }
  // Local previews use the original key and offline configuration. Do not
  // refresh the store staging area or previously signed build metadata.
  if (process.argv.includes("--preview-files")) {
    console.log(files.join("\n"));
    return;
  }
  fs.mkdirSync("bin",{recursive:true});
  const info='using System.Reflection;\n[assembly: AssemblyVersion("'+version+'.0")]\n'+
    '[assembly: AssemblyFileVersion("'+version+'.0")]\n[assembly: AssemblyProduct("CompatTab")]\n'+
    'namespace CompatTab { internal static class ReleaseInfo {\n'+
    ' public const string Version = "'+version+'";\n public const string Host = "'+CONFIG.host+'";\n'+
    ' public const int Protocol = '+CONFIG.protocol+';\n public const string Origin = "chrome-extension://'+id+'/";\n} }\n'+
    fs.readFileSync("tools/ModeProfiles.cs","utf8");
  if (!process.argv.includes("--stage")) fs.writeFileSync("bin/ReleaseInfo.cs",info);
  // A Windows icon with PNG images at the same four sizes as the browser icon.
  const pngs=[16,32,48,128].map(size=>[size,fs.readFileSync("extension/icon"+size+".png")]);
  const header=Buffer.alloc(6+16*pngs.length);
  header[2]=1;header[4]=pngs.length;
  let offset=header.length;
  pngs.forEach(([size,data],i)=>{
    const p=6+i*16;header[p]=header[p+1]=size;header[p+4]=1;header[p+6]=32;
    header.writeUInt32LE(data.length,p+8);header.writeUInt32LE(offset,p+12);offset+=data.length;
  });
  fs.writeFileSync("bin/CompatTab.ico",Buffer.concat([header,...pngs.map(x=>x[1])]));
  for(const f of files) {
    let data=fs.readFileSync("extension/"+f);
    if(f==="manifest.json") {
      const {key,...upload}=manifest;
      data=JSON.stringify(upload,null,2)+"\n";
    } else if(f==="config.js") {
      data=data.toString().replace('download:""','download:"'+url+'"');
      assert.ok(data.includes(url));
    }
    const dest="bin/store/"+f;
    fs.mkdirSync(path.dirname(dest),{recursive:true});
    fs.writeFileSync(dest,data);
  }
  fs.writeFileSync("bin/files.txt",files.join("\n"));
  console.log("CompatTab",manifest.version,"Windows",version,id,id===storeId?"store":"development");
}
if(require.main===module) main();
module.exports={id,storeId,url,files,version};
