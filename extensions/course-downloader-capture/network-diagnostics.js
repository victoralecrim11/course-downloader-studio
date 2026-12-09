// Bounded, origin-only summaries of requests already visible to webRequest.
// Do not attribute background/worker requests without a tab to the monitored page.
function summarizeObservedRequest(previous, details, session, destination, outcome) {
  if (!session?.active || details.tabId < 0 || details.tabId !== session.tabId) return previous;
  if (!session.origins.includes(destination)) return previous;
  const initiator = details.initiator || null;
  if (initiator && !session.origins.includes(initiator)) return previous;
  const frameId = Number.isInteger(details.frameId) ? details.frameId : null;
  const cached=details.fromCache===true;
  const key=JSON.stringify([frameId,initiator,destination,outcome,cached]);
  const rows=Array.isArray(previous)?previous.slice():[];
  const index=rows.findIndex(r=>r.key===key);
  const row={key,frameId,initiator,destination,outcome,cached,count:1};
  if(index>=0){row.count=rows[index].count+1;rows.splice(index,1);}
  rows.unshift(row);
  return rows.slice(0,40);
}
if(typeof module!=="undefined")module.exports={summarizeObservedRequest};
