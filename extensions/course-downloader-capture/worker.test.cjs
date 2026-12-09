const {test}=require("node:test");
const assert=require("node:assert/strict");
const vm=require("node:vm");
const fs=require("node:fs");
const path=require("node:path");
test("captures authorized playlists only in the selected tab and preserves metadata",async()=>{
 const state={session:{active:true,tabId:17,pageOrigin:"https://example.test",origins:["https://example.test","https://media.example.test"],auto:true,module:"Default",moduleSelector:"[data-module-title]"},items:[]};
 let listener;
 const chrome={webRequest:{onCompleted:{addListener:f=>listener=f}},tabs:{get:async()=>({url:"https://example.test/lesson",title:"Aula teste"}),onRemoved:{addListener(){}}},runtime:{id:"test",onMessage:{addListener(){}}},storage:{session:{get:async()=>state,set:async x=>Object.assign(state,x)}},scripting:{executeScript:async()=>[{result:{title:"Aula teste",module:"Módulo teste",duration:60}}]}};
 const ctx=vm.createContext({chrome,URL,console,importScripts:()=>{vm.runInContext(fs.readFileSync(path.join(__dirname,"network-diagnostics.js"),"utf8"),ctx);}});
 vm.runInContext(fs.readFileSync(path.join(__dirname,"worker.js"),"utf8"),ctx);
 async function emit(url,tabId=17,statusCode=200,initiator="https://example.test"){listener({url,tabId,statusCode,initiator});await vm.runInContext("chain",ctx);}
 await emit("https://media.example.test/playlist.m3u8");
 await emit("https://example.test/other.m3u8");
 await emit("https://media.example.test/playlist.m3u8");
 await emit("https://unapproved.example.test/playlist.m3u8");
 await emit("https://media.example.test/other.m3u8",18);
 await emit("https://media.example.test/failed.m3u8",17,403);
 await emit("https://media.example.test/unapproved-initiator.m3u8",17,200,"https://unapproved.example.test");
 assert.equal(state.items.length,2);assert.equal(state.items[0].titulo,"Aula teste");assert.equal(state.items[0].modulo,"Módulo teste");
 state.session.active=false;await emit("https://media.example.test/paused.m3u8");assert.equal(state.items.length,2);
});
