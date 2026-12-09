#!/usr/bin/env bash
set -euo pipefail
[[ $# == 3 ]] || { echo "Uso: $0 chrome|chromium|edge ID_EXTENSAO /caminho/absoluto/CourseDownloaderStudio.Avalonia"; exit 2; }
browser="$1"; id="$2"; exe="$3"
[[ "$id" =~ ^[a-p]{32}$ && "$exe" == /* && -x "$exe" && -f "$exe" ]] || { echo "ID ou executável inválido." >&2; exit 2; }
case "$browser" in
 chrome) dir="$HOME/.config/google-chrome/NativeMessagingHosts";;
 chromium) dir="$HOME/.config/chromium/NativeMessagingHosts";;
 edge) dir="$HOME/.config/microsoft-edge/NativeMessagingHosts";;
 *) exit 2;;
esac
command -v jq >/dev/null || { echo "Instale jq pelo gerenciador de pacotes." >&2; exit 2; }
umask 077
mkdir -p -- "$dir"
manifest="$dir/com.coursestudio.capture.json"
tmp="$(mktemp "$dir/.capture.XXXXXX")"; trap 'rm -f -- "$tmp"' EXIT
jq -n --arg path "$exe" --arg origin "chrome-extension://$id/" '{name:"com.coursestudio.capture",description:"Course Downloader Studio",path:$path,type:"stdio",allowed_origins:[$origin]}' > "$tmp"
mv -f -- "$tmp" "$manifest"
echo "Host registrado em $manifest. Permissões do navegador continuam aplicáveis."
