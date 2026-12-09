// Runs in the isolated scripting world. Return origins and counters, never full resource URLs.
function inspectMediaOrigins() {
  const origins = new Map();
  let playlists = 0, blobs = 0, frames = 0;
  function inspect(raw, kind) {
    if (!raw) return;
    if (raw.startsWith("blob:")) { blobs++; return; }
    let url;
    try { url = new URL(raw, document.baseURI); } catch { return; }
    if (!["https:", "http:"].includes(url.protocol) || url.username || url.password) return;
    const hls = url.pathname.toLowerCase().endsWith(".m3u8");
    if (hls) playlists++;
    if (!hls && kind === "resource") return;
    const existing = origins.get(url.origin) || new Set();
    existing.add(hls ? "M3U8" : kind);
    origins.set(url.origin, existing);
  }
  for (const node of document.querySelectorAll("iframe[src], video, video source[src], audio, audio source[src]")) {
    const kind = node.tagName === "IFRAME" ? "iframe" : "mídia";
    if (kind === "iframe") frames++;
    inspect(node.currentSrc || node.getAttribute("src"), kind);
  }
  for (const entry of performance.getEntriesByType("resource")) inspect(entry.name, "resource");
  return { origins: [...origins].slice(0,40).map(([origin,kinds])=>({origin,kinds:[...kinds]})), playlists, blobs, frames };
}
