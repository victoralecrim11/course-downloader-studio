#!/usr/bin/env python3
"""Fingerprint exact restored dependency evidence and distribution policy.
A fingerprint is not an approval; the maintainer must review the evidence.
"""
import argparse
import hashlib
import pathlib
import re

ROOT = pathlib.Path(__file__).resolve().parent.parent
POLICY = (
    "LICENSE", "Directory.Build.props", "docs/THIRD-PARTY.md", "docs/licenses",
    "scripts/release-license-fingerprint.py", ".github/workflows/prepare-release.yml",
    "scripts/collect-license-evidence.py", "scripts/publish-linux.sh",
    "scripts/publish-single-file.ps1", "scripts/publish-portable.ps1",
    "scripts/package-linux.sh", "scripts/package-fedora.sh", "scripts/build-linux-repositories.sh", "scripts/fetch-stable-linux-assets.sh", "packaging/linux",
    ".github/workflows/course-studio-ci.yml",
    ".github/workflows/course-studio-linux.yml",
    "src/CourseDownloader.Desktop/CourseDownloader.Desktop.csproj",
    "src/CourseDownloader.Avalonia/CourseDownloader.Avalonia.csproj",
    "src/CourseDownloader.Core/CourseDownloader.Core.csproj",
)

def fingerprint(windows, linux):
    digest = hashlib.sha256()
    def add(name, content):
        digest.update(name.encode("utf-8") + b"\0")
        digest.update(hashlib.sha256(content).digest())
    for platform, directory in (("windows", windows), ("linux", linux)):
        if not (directory / "inventory.json").is_file():
            raise ValueError(f"Missing {platform} inventory")
        for file in sorted(directory.rglob("*")):
            if file.is_file():
                add(platform + "/" + file.relative_to(directory).as_posix(), file.read_bytes())
    for name in POLICY:
        root = ROOT / name
        if not root.exists():
            raise ValueError(f"Missing policy input: {name}")
        for file in sorted(root.rglob("*")) if root.is_dir() else [root]:
            if not file.is_file():
                continue
            content = file.read_bytes()
            if file.suffix in (".csproj", ".props"):
                content = re.sub(rb"<(Version|AppVersion)>[0-9]+\.[0-9]+\.[0-9]+</\1>", lambda m: b"<"+m[1]+b">CI</"+m[1]+b">", content)
            add("policy/" + file.relative_to(ROOT).as_posix(), content)
    return digest.hexdigest()

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("windows", type=pathlib.Path)
    parser.add_argument("linux", type=pathlib.Path)
    args = parser.parse_args()
    print(fingerprint(args.windows, args.linux))
