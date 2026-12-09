importScripts("network-diagnostics.js");
let chain = Promise.resolve();
chrome.webRequest.onCompleted.addListener(details => {
  if (details.tabId < 0) return;
  let url;
  try { url = new URL(details.url); } catch { return; }
  if (!/^https?:$/.test(url.protocol) || !url.pathname.toLowerCase().endsWith(".m3u8") || url.username || url.password) return;
  chain = chain.catch(()=>{}).then(async () => {
    const {session,items=[],networkRows=[]} = await chrome.storage.session.get(["session","items","networkRows"]);
    if (!session?.active || session.tabId !== details.tabId || !session.origins.includes(url.origin)) return;
    if (details.initiator && !session.origins.includes(details.initiator)) return;

    const tab = await chrome.tabs.get(details.tabId).catch(()=>null);
    if (!tab?.url || new URL(tab.url).origin !== session.pageOrigin) return;
    const outcome = details.statusCode >= 400 ? "HTTP " + details.statusCode :
      items.some(x => x.url === details.url) ? "Duplicada" : items.length >= 500 ? "Limite atingido" : "Observada";
    const nextRows = summarizeObservedRequest(networkRows,details,session,url.origin,outcome);
    await chrome.storage.session.set({networkRows:nextRows});
    if (outcome !== "Observada") return;
    let meta = {};
    try {
      const result = await chrome.scripting.executeScript({target:{tabId:details.tabId},args:[session.moduleSelector||"[data-module-title]"],func: (selector) => ({
        title: document.querySelector("h1")?.textContent?.trim() || document.title,
        module: document.querySelector(selector)?.textContent?.trim() || "",
        duration: document.querySelector("video")?.duration
      })});
      meta = result[0]?.result || {};
    } catch {}
    const seconds = Number.isFinite(meta.duration) ? Math.floor(meta.duration) : 0;
    const duration = seconds > 0 ? [Math.floor(seconds/3600),Math.floor(seconds%3600/60),seconds%60].map(v=>String(v).padStart(2,"0")).join(":") : null;
    items.push({ordem:items.length+1,titulo:(meta.title || tab.title || "Aula").slice(0,250),modulo:(session.auto && meta.module ? meta.module : session.module || "").slice(0,150),url:details.url,duracao:duration});
    await chrome.storage.session.set({items});
  }).catch(() => console.warn("Falha ao registrar playlist autorizada."));
},{urls:["https://*/*","http://*/*"]});
chrome.tabs.onRemoved.addListener(async id => {
  const {session}=await chrome.storage.session.get("session");
  if(session?.tabId===id) await chrome.storage.session.set({session:{...session,active:false}});
});
chrome.runtime.onMessage.addListener((msg,sender,reply)=>{
 if(sender.id!==chrome.runtime.id || !msg || !["edit","move","remove","clear","session"].includes(msg.action)) return;
 chain=chain.catch(()=>{}).then(async()=>{
  const {items=[],session}=await chrome.storage.session.get(["items","session"]);
  if(msg.action==="session"){await chrome.storage.session.set(msg.value?.active?{session:msg.value,networkRows:[]}:{session:msg.value});return;}
  if(msg.action==="clear"){await chrome.storage.session.set({items:[],networkRows:[]});return;}
  const index=items.findIndex(x=>x.url===msg.url);if(index<0)return;
  if(msg.action==="edit"&&["titulo","modulo","selected"].includes(msg.key))items[index][msg.key]=msg.value;
  if(msg.action==="remove")items.splice(index,1);
  if(msg.action==="move"&&[1,-1].includes(msg.delta)&&items[index+msg.delta]) [items[index],items[index+msg.delta]]=[items[index+msg.delta],items[index]];
  await chrome.storage.session.set({items});
 }).then(()=>reply({ok:true}),()=>reply({ok:false}));
 return true;
});