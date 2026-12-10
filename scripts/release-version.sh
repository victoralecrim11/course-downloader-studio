#!/usr/bin/env bash
# One numeric version shared by the Windows and Linux projects.
set -euo pipefail
repo="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"
version=""
for project in "$repo/src/CourseDownloader.Desktop/CourseDownloader.Desktop.csproj" "$repo/src/CourseDownloader.Avalonia/CourseDownloader.Avalonia.csproj"; do
  value="$(sed -nE 's/^[[:space:]]*<Version>([0-9]+\.[0-9]+\.[0-9]+)<\/Version>[[:space:]]*$/\1/p' "$project")"
  [[ "$value" =~ ^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$ ]] || { echo "Invalid numeric version: $project" >&2; exit 1; }
  [[ -z "$version" || "$version" == "$value" ]] || { echo "Windows/Linux versions differ" >&2; exit 1; }
  version="$value"
done
printf '%s\n' "$version"
