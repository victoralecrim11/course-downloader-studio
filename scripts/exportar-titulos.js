// Execute apenas em páginas autorizadas; coleta somente texto visível.
// Não captura tráfego, cookies, tokens, iframes ou links protegidos.
// Selecione os elementos de título das aulas pelo seletor CSS da página.
(() => {
  const selector = prompt("Seletor CSS dos títulos das aulas (ex.: .lesson-title):");
  if (!selector) return;
  let nodes;
  try { nodes = [...document.querySelectorAll(selector)]; } catch { alert("Seletor inválido."); return; }
  const titles = nodes.filter(el => el.getClientRects().length > 0 && getComputedStyle(el).visibility === "visible")
    .map(el => el.innerText?.trim()).filter(Boolean);
  if (!titles.length) { alert("Nenhum título visível encontrado."); return; }
  const course = prompt("Nome do curso:");
  if (!course) return;
  const input = prompt("Cole os links M3U8 de download autorizado, na mesma ordem, separados por espaço ou quebra de linha:");
  if (!input) return;
  const links = input.trim().split(/\s+/);
  if (links.length !== titles.length || links.some(link => {
    try { const u = new URL(link); return !["http:", "https:"].includes(u.protocol) || !u.pathname.toLowerCase().endsWith(".m3u8"); } catch { return true; }
  })) { alert("Quantidade de links diferente dos títulos ou URL inválida."); return; }
  const data = {curso: course, modulo: null, aulas: titles.map((titulo, i) => ({ordem: i + 1, titulo, url: links[i]}))};
  const blob = new Blob([JSON.stringify(data, null, 2)], {type: "application/json"});
  const url = URL.createObjectURL(blob);
  const a = document.createElement("a");
  a.href = url; a.download = "curso.json"; a.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
})();