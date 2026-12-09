const $=id=>document.getElementById(id);
let items=[],session=null,settings={};
function message(t){$("status").textContent=t;}
async function refresh(){
 const data=await chrome.storage.session.get(["items","session","settings"]);
 items=data.items||[];session=data.session||null;settings=data.settings||{};
}
async function saveSettings(){settings={course:$("course").value.trim(),module:$("module").value.trim(),auto:$("auto").checked,moduleSelector:$("moduleSelector").value.trim(),origin:$("origin").value.trim()};await chrome.storage.session.set({settings});}
function render(){
 const root=$("items");root.replaceChildren();
 let module=null;
 items.forEach((x,i)=>{
  if(x.modulo!==module){module=x.modulo;const h=document.createElement("h3");h.textContent=module||"Sem módulo definido";root.append(h);}
  const a=document.createElement("article");
  const c=document.createElement("input");c.type="checkbox";c.checked=x.selected!==false;c.onchange=()=>edit(x.url,"selected",c.checked);a.append(c,document.createTextNode(" "+String(i+1).padStart(3,"0")+" · M3U8"));
  for(const [key,label] of [["titulo","Título"],["modulo","Módulo"]]){const l=document.createElement("label");l.textContent=label;const input=document.createElement("input");input.value=x[key]||"";input.onchange=()=>edit(x.url,key,input.value.trim());l.append(input);a.append(l);}
  for(const [label,delta] of [["↑",-1],["↓",1]]){const b=document.createElement("button");b.textContent=label;b.disabled=i+delta<0||i+delta>=items.length;b.onclick=()=>move(x.url,delta);a.append(b);}
  const b=document.createElement("button");b.textContent="Remover";b.onclick=()=>remove(x.url);a.append(b);root.append(a);
 });
 $("scope").textContent=session?.active ? "Origens permitidas nesta sessão: "+session.origins.join(", ") : "";
 message((session?.active?"Monitoramento ativo":"Monitoramento pausado")+" · "+items.length+" playlists registradas. Revise possíveis variantes do mesmo vídeo.");
}
async function mutate(action,fields={}){const result=await chrome.runtime.sendMessage({action,...fields});if(!result?.ok)throw Error("Não foi possível alterar a lista.");await refresh();}
async function edit(url,key,value){await mutate("edit",{url,key,value});}
async function move(url,delta){await mutate("move",{url,delta});render();}
async function remove(url){await mutate("remove",{url});render();}
async function start(){
 if(!$("authorized").checked)throw Error("Confirme a autorização.");
 const [tab]=await chrome.tabs.query({active:true,currentWindow:true});const page=new URL(tab.url);
 if(!/^https?:$/.test(page.protocol))throw Error("Abra uma página HTTP(S).");
 const origins=[page.origin];for(const raw of $("origin").value.split(/[;,\s]+/).filter(Boolean)){const extra=new URL(raw);if(!/^https?:$/.test(extra.protocol)||extra.username||extra.password)throw Error("Origem inválida.");origins.push(extra.origin);}
 const granted=await chrome.permissions.request({origins:[...new Set(origins)].map(o=>o+"/*")});if(!granted)throw Error("Permissão não concedida.");
 await saveSettings();await mutate("session",{value:{active:true,tabId:tab.id,pageOrigin:page.origin,origins,module:settings.module,auto:settings.auto,moduleSelector:settings.moduleSelector}});await refresh();render();
}
async function stop(){await refresh();if(session)await mutate("session",{value:{...session,active:false}});await refresh();render();}
async function manifest(){await saveSettings();await refresh();const course=settings.course;if(!course)throw Error("Informe o nome do curso.");const aulas=items.filter(x=>x.selected!==false).map((x,i)=>({ordem:i+1,titulo:x.titulo||"Aula "+(i+1),modulo:x.modulo||null,url:x.url,duracao:x.duracao}));if(!aulas.length)throw Error("Selecione pelo menos uma aula.");return {curso:course,modulo:null,aulas};}
function exportFile(text,name,type){const u=URL.createObjectURL(new Blob([text],{type}));const a=document.createElement("a");a.href=u;a.download=name;a.click();setTimeout(()=>URL.revokeObjectURL(u),1000);}
function bind(id,fn){$(id).onclick=()=>Promise.resolve().then(fn).catch(e=>message(e.message));}
bind("start",start);bind("stop",stop);bind("clear",async()=>{if(confirm("Limpar os registros desta sessão?")){await mutate("clear");render();}});
bind("txt",async()=>{const m=await manifest();exportFile(m.aulas.map(a=>a.titulo.replace(/[\r\n|]/g," ")+" | "+a.url).join("\n"),"aulas.txt","text/plain");message("TXT exportado. Módulos individuais só são preservados em JSON.");});
bind("json",async()=>{exportFile(JSON.stringify(await manifest(),null,2),"aulas.json","application/json");message("JSON preparado.");});
bind("send",async()=>{const result=await chrome.runtime.sendNativeMessage("com.coursestudio.capture",{type:"import",manifest:await manifest()});if(!result?.ok)throw Error(result?.error||"Host não aceitou a lista. Exporte JSON.");message("Lista enviada. Abra a aba Extensão do Studio e atualize a caixa de entrada.");});
(async()=>{await refresh();for(const k of ["course","module","origin","moduleSelector"])$(k).value=settings[k]||"";$("auto").checked=settings.auto!==false;render();})();

$("ping").onclick=async()=>{
 const status=$("connection");
 status.textContent="Testando host...";
 try{
  const r=await chrome.runtime.sendNativeMessage("com.coursestudio.capture",{type:"ping"});
  status.textContent=r?.ok&&r.protocol===1?"Studio conectado (protocolo 1).":"Host sem suporte a teste de conexão. Atualize o Studio.";
 }catch(e){status.textContent="Falha de conexão: "+e.message;}
};
chrome.storage.onChanged.addListener((changes,area)=>{
 if(area!=="session"||(!changes.items&&!changes.session))return;
 if(document.activeElement && $("items").contains(document.activeElement))return;
 refresh().then(render).catch(e=>message(e.message));
});
bind("inspect",async()=>{
 if(!$("authorized").checked)throw Error("Confirme a autorização antes de inspecionar.");
 const [tab]=await chrome.tabs.query({active:true,currentWindow:true});
 if(!tab?.url||!/^https?:/.test(tab.url))throw Error("Abra uma página HTTP(S).");
 const page=new URL(tab.url);
 let results, limited=false;
 try { results=await chrome.scripting.executeScript({target:{tabId:tab.id,allFrames:true},func:inspectMediaOrigins}); }
 catch { limited=true; results=await chrome.scripting.executeScript({target:{tabId:tab.id},func:inspectMediaOrigins}); }
 const found=new Map();
 let playlists=0,blobs=0,frames=0;
 for(const {result} of results){
  if(!result)continue;
  playlists+=result.playlists;blobs+=result.blobs;frames+=result.frames;
  for(const item of result.origins){
   const kinds=found.get(item.origin)||new Set();item.kinds.forEach(k=>kinds.add(k));found.set(item.origin,kinds);
  }
 }
 const root=$("diagnostics");root.replaceChildren();
 const summary=document.createElement("small");
 summary.textContent="Inspeção: "+playlists+" referência(s) M3U8, "+frames+" iframe(s), "+blobs+" blob(s). Apenas origens, sem capturar URLs. "+(limited?"Frames externos sem permissão não foram inspecionados. ":"")+"As referências podem ser duplicadas ou antigas.";
 root.append(summary);
 const existing=new Set($("origin").value.split(/[;,\s]+/).filter(Boolean));
 for(const [origin,kinds] of found){
  if(origin===page.origin)continue;
  const box=document.createElement("label"),check=document.createElement("input");check.type="checkbox";
  check.checked=existing.has(origin);
  box.append(check,document.createTextNode(" "+origin+" ("+[...kinds].join(", ")+")"));
  check.onchange=()=>{if(check.checked)existing.add(origin);else existing.delete(origin);$("origin").value=[...existing].join("; ");};
  root.append(box);
 }
 if(![...found.keys()].some(o=>o!==page.origin)){
  const note=document.createElement("small");note.textContent="Nenhuma origem adicional visível. O player pode estar em um frame sem permissão ou a referência não estar disponível.";root.append(note);
 }
 message("Diagnóstico concluído. Selecione somente as origens autorizadas e clique Iniciar nesta aba. Nenhuma permissão foi concedida automaticamente.");
});