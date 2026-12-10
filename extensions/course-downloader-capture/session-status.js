// UI-only status. Never grants permissions or expands the monitored scope.
function sessionStatus(session,tab,origin,checks,networkRows){
 const activeHere=Boolean(origin&&session?.active&&session.tabId===tab?.id&&session.pageOrigin===origin);
 const scope=new Set(activeHere?session.origins:[]);
 const pending=checks.filter(x=>!x.granted).map(x=>x.origin);
 const outside=checks.filter(x=>x.granted&&!scope.has(x.origin)).map(x=>x.origin);
 const count=activeHere?networkRows.reduce((sum,r)=>sum+(Number.isSafeInteger(r.count)&&r.count>0?r.count:0),0):0;
 return {activeHere,pending,outside,count};
}
if(typeof module!=="undefined")module.exports={sessionStatus};
