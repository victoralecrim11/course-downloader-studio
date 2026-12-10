const {test}=require("node:test");
const assert=require("node:assert/strict");
const {sessionStatus,summarizeOutcomes}=require("./session-status.js");
const origin="https://example.test",tab={id:17};
const session={active:true,tabId:17,pageOrigin:origin,origins:[origin,"https://player.example.test"]};
test("restores authorization only for current active tab and origin",()=>{
 assert.equal(sessionStatus(session,tab,origin,[],[]).activeHere,true);
 assert.equal(sessionStatus(session,{id:18},origin,[],[]).activeHere,false);
 assert.equal(sessionStatus(session,tab,"https://other.example.test",[],[]).activeHere,false);
 assert.equal(sessionStatus({...session,active:false},tab,origin,[],[]).activeHere,false);
});
test("separates browser grants from current session scope",()=>{
 const s=sessionStatus(session,tab,origin,[{origin,granted:true},{origin:"https://media.example.test",granted:false},{origin:"https://other.example.test",granted:true}],[]);
 assert.deepEqual(s.pending,["https://media.example.test"]);assert.deepEqual(s.outside,["https://other.example.test"]);assert.equal(s.count,0);
});
test("counts only available diagnostic rows for current session",()=>{
 const rows=[{count:2},{count:5},{count:-1}];
 assert.equal(sessionStatus(session,tab,origin,[],rows).count,7);
 assert.equal(sessionStatus(session,{id:18},origin,[],rows).count,0);
});

test("outcome counters do not conflate legacy observations or storage failures with saved items",()=>{
 assert.deepEqual(summarizeOutcomes([{outcome:"Registrada",count:3},{outcome:"Duplicada",count:2},{outcome:"Falha ao salvar",count:1},{outcome:"Observada",count:4}]),{total:10,saved:3,ignored:2,failed:1,legacy:4});
});
