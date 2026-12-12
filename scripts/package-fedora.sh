#!/usr/bin/env bash
# Generate a native Fedora RPM from the exact, previously approved Linux tarball.
set -euo pipefail
[[ $# == 4 ]] || { echo "usage: $0 release.tar.gz version commit output" >&2; exit 2; }
tarball=$(realpath "$1"); version=$2; commit=$3; out=$(realpath -m "$4")
[[ $version =~ ^[0-9]+\.[0-9]+\.[0-9]+$ && $commit =~ ^[a-f0-9]{40}$ ]]
repo=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir -p "$work/source" "$work/rpm" "$out"
tar -xzf "$tarball" -C "$work/source"
src="$work/source/CourseDownloaderStudio-linux-x64-preview"
test -x "$src/CourseDownloaderStudio.Avalonia"
test -s "$src/THIRD-PARTY-NOTICES.zip"
grep -Fx "Version: $version" "$src/BUILD-INFO.txt"
grep -Fx "Commit: $commit" "$src/BUILD-INFO.txt"
stage="$work/payload"
install -d "$stage/opt/course-downloader-studio" "$stage/usr/bin" "$stage/usr/share/applications" "$stage/usr/share/icons/hicolor/scalable/apps"
cp -a "$src/." "$stage/opt/course-downloader-studio/"
install -m644 "$repo/packaging/linux/course-downloader-studio.desktop" "$stage/usr/share/applications/"
install -m644 "$repo/packaging/linux/course-downloader-studio.svg" "$stage/usr/share/icons/hicolor/scalable/apps/"
printf '%s\n' '#!/bin/sh' 'exec /opt/course-downloader-studio/CourseDownloaderStudio.Avalonia "$@"' > "$stage/usr/bin/course-downloader-studio"
chmod 755 "$stage/usr/bin/course-downloader-studio"
ln -s course-downloader-studio "$stage/usr/bin/video-downloader-studio"
cat > "$work/studio.spec" <<'SPEC'
%global debug_package %{nil}
%global _build_id_links none
%global __os_install_post %{nil}
Name: video-downloader-studio
Provides: course-downloader-studio = %{studio_version}-%{release}
Obsoletes: course-downloader-studio <= %{studio_version}-%{release}
Suggests: yt-dlp
Version: %{studio_version}
Release: 1
Summary: Video Downloader Studio
License: MIT
URL: https://github.com/victoralecrim11/video-downloader-studio
BuildArch: x86_64
AutoReqProv: no
Requires: /usr/bin/ffmpeg, /usr/bin/secret-tool
Requires: glibc, libgcc, libstdc++, libicu, openssl-libs, krb5-libs
Requires: libX11, libXext, libXrandr, libXi, libXcursor, libICE, libSM
Requires: fontconfig, dejavu-sans-fonts, libglvnd-glx, libz.so.1()(64bit)

%description
Desktop studio for authorized media and local video libraries.

%install
mkdir -p "%{buildroot}"
cp -a "%{studio_payload}/." "%{buildroot}/"

%files
/opt/course-downloader-studio
/usr/bin/course-downloader-studio
/usr/bin/video-downloader-studio
/usr/share/applications/course-downloader-studio.desktop
/usr/share/icons/hicolor/scalable/apps/course-downloader-studio.svg
SPEC
rpmbuild -bb --define "_topdir $work/rpm" --define "studio_version $version" --define "studio_payload $stage" "$work/studio.spec"
pkg="$work/rpm/RPMS/x86_64/video-downloader-studio-$version-1.x86_64.rpm"
test "$(rpm -qp --qf '%{NAME} %{VERSION}-%{RELEASE} %{ARCH}' "$pkg")" = "video-downloader-studio $version-1 x86_64"
install -m644 "$pkg" "$out/"
