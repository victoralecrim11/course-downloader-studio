// Optional frame inventory. Never return document URLs or inspect a frame without consent.
function httpOrigin(raw) {
  try { const u = new URL(raw); return ["http:", "https:"].includes(u.protocol) && !u.username && !u.password ? u.origin : null; }
  catch { return null; }
}
async function inspectFrameInventory(api, tab, approved, inspect) {
  const page = httpOrigin(tab.url);
  if (!page) throw Error("Abra uma página HTTP(S).");
  const allowed = new Set([page, ...approved.map(httpOrigin).filter(Boolean)]);
  const inventoryGranted = await api.permissions.contains({permissions:["webNavigation"]});
  let raw = [], limited = !inventoryGranted;
  if (inventoryGranted) {
    try { raw = await api.webNavigation.getAllFrames({tabId:tab.id}) || []; }
    catch { limited = true; }
  }
  if (!raw.some(f=>f.frameId===0)) raw.unshift({frameId:0,parentFrameId:-1,url:tab.url});
  const frames = [];
  for (const frame of raw.slice(0,60)) {
    const origin = httpOrigin(frame.url);
    const row = {frameId:frame.frameId,parentFrameId:frame.parentFrameId,origin,state:"Origem não HTTP(S)",result:null};
    frames.push(row);
    if (!origin) continue;
    if (!allowed.has(origin)) { row.state="Fora das origens selecionadas"; continue; }
    const granted = frame.frameId===0 || await api.permissions.contains({origins:[origin+"/*"]});
    if (!granted) { row.state="Sem permissão do navegador"; continue; }
    try {
      const results=await api.scripting.executeScript({target:{tabId:tab.id,frameIds:[frame.frameId]},func:inspect});
      const value=results.find(x=>x.frameId===frame.frameId)?.result;
      if (!value) throw Error("No result");
      row.state="Inspecionado";row.result=value;
    } catch { row.state="Inspeção indisponível (frame mudou ou acesso restrito)"; }
  }
  return {frames,limited,truncated:raw.length>60};
}
if (typeof module !== "undefined") module.exports={httpOrigin,inspectFrameInventory};
