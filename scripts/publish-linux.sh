#!/usr/bin/env bash
set -euo pipefail
repo="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$repo"
[[ "$(uname -s)" == Linux && "$(uname -m)" == x86_64 ]] || { echo "Execute em Linux x86_64." >&2; exit 1; }
out="${1:-$repo/artifacts}"
mkdir -p -- "$out"
out="$(cd -- "$out" && pwd)"
stage="$(mktemp -d)"
temp=""
cleanup() { rm -rf -- "$stage"; if [[ -n "$temp" ]]; then rm -f -- "$temp"; fi; }
trap cleanup EXIT
package=CourseDownloaderStudio-linux-x64-preview
version="$(bash scripts/release-version.sh)"
commit="$(git rev-parse HEAD)"
dotnet publish src/CourseDownloader.Avalonia/CourseDownloader.Avalonia.csproj -c Release -r linux-x64 --self-contained true -p:PublishTrimmed=false -o "$stage/$package"
python3 scripts/collect-license-evidence.py src/CourseDownloader.Avalonia/obj/project.assets.json "$stage/$package/THIRD-PARTY-NOTICES.zip" --bundle
install -m 644 LICENSE "$stage/$package/LICENSE"
install -m 644 docs/LINUX.md "$stage/$package/LINUX.md"
install -m 755 scripts/register-native-host-linux.sh "$stage/$package/register-native-host-linux.sh"
install -m 644 docs/THIRD-PARTY.md "$stage/$package/THIRD-PARTY.md"
install -m 644 docs/UPDATES.md "$stage/$package/UPDATES.md"
printf 'Version: %s\nCommit: %s\n' "$version" "$commit" > "$stage/$package/BUILD-INFO.txt"
test -x "$stage/$package/CourseDownloaderStudio.Avalonia"
if [[ "${VERIFY_LINUX_UI:-0}" == 1 ]]; then
    xvfb-run -a "$stage/$package/CourseDownloaderStudio.Avalonia" --verify-ui
fi
temp="$(mktemp -- "$out/.$package.XXXXXX")"
tar -C "$stage" -czf "$temp" "$package"
chmod 644 "$temp"
mv -f -- "$temp" "$out/$package.tar.gz"
temp=""
echo "Pacote: $out/$package.tar.gz"
