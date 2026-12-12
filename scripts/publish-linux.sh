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
project=src/CourseDownloader.Avalonia/CourseDownloader.Avalonia.csproj
flags=(-p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishTrimmed=false -p:DebugType=embedded)
dotnet restore "$project" -r linux-x64 -p:SelfContained=true -p:Configuration=Release "${flags[@]}"
python3 scripts/collect-license-evidence.py src/CourseDownloader.Avalonia/obj/project.assets.json "$stage/THIRD-PARTY-NOTICES.zip" --bundle
dotnet publish "$project" -c Release -r linux-x64 --self-contained true --no-restore "${flags[@]}" "-p:CourseStudioLicenseArchive=$stage/THIRD-PARTY-NOTICES.zip" -o "$stage/$package"
exe="$stage/$package/CourseDownloaderStudio.Avalonia"
test -x "$exe"
[[ "$(find "$stage/$package" -mindepth 1 -maxdepth 1 | wc -l)" == 1 ]] || { echo "Expected exactly one Linux executable before documentation" >&2; ls -la "$stage/$package"; exit 1; }
mkdir "$stage/isolated"
install -m 755 "$exe" "$stage/isolated/video-downloader-studio-linux-x64-single"
[[ "$("$stage/isolated/video-downloader-studio-linux-x64-single" --version)" == "$version" ]] || { echo "Executable version mismatch" >&2; exit 1; }
"$stage/isolated/video-downloader-studio-linux-x64-single" --verify-package
if [[ "${VERIFY_LINUX_UI:-0}" == 1 ]]; then
    xvfb-run -a "$stage/isolated/video-downloader-studio-linux-x64-single" --verify-ui
fi
install -m 644 "$stage/THIRD-PARTY-NOTICES.zip" "$stage/$package/THIRD-PARTY-NOTICES.zip"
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
mv -f -- "$temp" "$out/video-downloader-studio-linux-x64-preview.tar.gz"
temp=""
install -m 755 "$stage/isolated/video-downloader-studio-linux-x64-single" "$out/video-downloader-studio-linux-x64-single"
echo "Pacote: $out/video-downloader-studio-linux-x64-preview.tar.gz"
echo "Executável único: $out/video-downloader-studio-linux-x64-single"
