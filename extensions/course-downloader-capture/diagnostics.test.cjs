const {test}=require("node:test");
const assert=require("node:assert/strict");
const vm=require("node:vm");
const fs=require("node:fs");
const path=require("node:path");
test("diagnostics discovers media and frame origins without exposing URLs or credentials",()=>{
 const node=(tagName,src)=>({tagName,currentSrc:"",getAttribute:k=>k==="src"?src:null});
 const document={baseURI:"https://example.test/lesson",querySelectorAll:()=>[
   node("IFRAME","https://player.example.test/embed?private=hidden"),
   node("VIDEO","blob:https://example.test/opaque"),
   node("SOURCE","/public.m3u8?token=hidden")
 ]};
 const performance={getEntriesByType:()=>[
   {name:"https://media.example.test/example.m3u8?token=hidden"},
   {name:"https://media.example.test/variant.m3u8"},
   {name:"https://unrelated.example.test/script.js"},
   {name:"https://username:password@invalid.example.test/private.m3u8"}
 ]};
 const ctx=vm.createContext({document,performance,URL,Map,Set});
 vm.runInContext(fs.readFileSync(path.join(__dirname,"diagnostics.js"),"utf8"),ctx);
 const result=JSON.parse(JSON.stringify(vm.runInContext("inspectMediaOrigins()",ctx)));
 assert.equal(result.playlists,3);assert.equal(result.frames,1);assert.equal(result.blobs,1);
 assert.deepEqual(result.origins.map(x=>x.origin),["https://player.example.test","https://example.test","https://media.example.test"]);
 assert.ok(!JSON.stringify(result).includes("hidden"));
 assert.ok(!JSON.stringify(result).includes("username"));
 assert.ok(!JSON.stringify(result).includes(".m3u8?"));
});
