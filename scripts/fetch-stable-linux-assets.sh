#!/usr/bin/env bash
# Download only official latest stable assets, pinned by GitHub's SHA-256 digests.
set -euo pipefail
[[ $# == 2 ]] || exit 2
repo=$1; out=$2
mkdir -p "$out/assets"
gh api "repos/$repo/releases/latest" > "$out/release.json"
tag=$(jq -er 'select(.draft==false and .prerelease==false) | .tag_name' "$out/release.json")
[[ "$tag" =~ ^v[0-9]+\.[0-9]+\.[0-9]+$ ]]
commit=$(gh api "repos/$repo/git/ref/tags/$tag" --jq '.object | select(.type=="commit") | .sha')
[[ "$commit" =~ ^[a-f0-9]{40}$ ]]
for name in CourseDownloaderStudio-linux-x64.pkg.tar.zst CourseDownloaderStudio-linux-amd64.deb CourseDownloaderStudio-linux-x64.tar.gz; do
  digest=$(jq -er --arg n "$name" '.assets[] | select(.name==$n and .state=="uploaded") | .digest' "$out/release.json")
  [[ "$digest" =~ ^sha256:[a-fA-F0-9]{64}$ ]]
  gh release download "$tag" --repo "$repo" --pattern "$name" --dir "$out/assets"
  printf '%s  %s\n' "${digest#sha256:}" "$out/assets/$name" | sha256sum -c -
done
printf '%s\n' "${tag#v}" > "$out/version"
printf '%s\n' "$commit" > "$out/commit"
