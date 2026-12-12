#!/usr/bin/env bash
# Run as a normal user; the fingerprint must be verified independently by the maintainer.
set -euo pipefail
[[ $# == 1 && "$1" =~ ^[A-Fa-f0-9]{40}$ ]] || { echo "Usage: bash $0 VERIFIED_KEY_FINGERPRINT" >&2; exit 2; }
[[ $(id -u) != 0 && $(uname -m) == x86_64 ]] || { echo "Run as a regular x86_64 user." >&2; exit 2; }
fingerprint=${1^^}
base=https://victoralecrim11.github.io/video-downloader-studio
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
curl --fail --location --proto '=https' --proto-redir '=https' --retry 2 "$base/studio.asc" -o "$work/studio.asc"
export GNUPGHOME="$work/gnupg"; mkdir -m700 "$GNUPGHOME"
mapfile -t keys < <(gpg --batch --with-colons --show-keys "$work/studio.asc" | awk -F: '$1=="pub"{nextfpr=1} $1=="fpr"&&nextfpr{print $10;nextfpr=0}')
[[ ${#keys[@]} == 1 && "${keys[0]}" == "$fingerprint" ]] || { echo "Signing key fingerprint mismatch." >&2; exit 1; }
gpg --batch --yes --dearmor -o "$work/studio.gpg" "$work/studio.asc"
if [[ -f /etc/arch-release ]]; then
  sudo pacman-key --add "$work/studio.asc"
  sudo pacman-key --lsign-key "$fingerprint"
  if ! grep -Eq '^\[video-downloader-studio\][[:space:]]*$' /etc/pacman.conf; then
    printf '\n[video-downloader-studio]\nSigLevel = Required TrustedOnly\nServer = %s/arch/$arch\n' "$base" | sudo tee -a /etc/pacman.conf >/dev/null
  else
    echo "Existing repo stanza retained; verify its URL and SigLevel."
  fi
  echo "Close Studio, then run: sudo pacman -Syu course-downloader-studio"
elif [[ -f /etc/debian_version ]]; then
  sudo install -d -m755 /etc/apt/keyrings
  sudo install -m644 "$work/studio.gpg" /etc/apt/keyrings/video-downloader-studio.gpg
  printf 'Types: deb\nURIs: %s/apt\nSuites: ./\nArchitectures: amd64\nSigned-By: /etc/apt/keyrings/video-downloader-studio.gpg\n' "$base" | sudo tee /etc/apt/sources.list.d/video-downloader-studio.sources >/dev/null
  echo "Close Studio, then run: sudo apt update && sudo apt install course-downloader-studio"
elif [[ -f /etc/fedora-release ]]; then
  sudo install -d -m755 /etc/pki/rpm-gpg
  sudo install -m644 "$work/studio.asc" /etc/pki/rpm-gpg/RPM-GPG-KEY-video-downloader-studio
  printf '[video-downloader-studio]\nname=Video Downloader Studio\nbaseurl=%s/fedora/$basearch\nenabled=1\ngpgcheck=1\nrepo_gpgcheck=1\ngpgkey=file:///etc/pki/rpm-gpg/RPM-GPG-KEY-video-downloader-studio\n' "$base" | sudo tee /etc/yum.repos.d/video-downloader-studio.repo >/dev/null
  echo "Close Studio, then run: sudo dnf install course-downloader-studio"
else
  echo "Unsupported distribution; no repository configured." >&2; exit 1
fi
