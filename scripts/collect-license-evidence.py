#!/usr/bin/env python3
"""Collect local NuGet license evidence for the exact restored publish graph.

This inventory is evidence for review, not a legal approval. Never infer a
license from a package name or download notices from unverified locations.
"""
import argparse
import json
import re
import shutil
import zipfile
import tempfile
import xml.etree.ElementTree as ET
from pathlib import Path

def safe_component(value):
    if not re.fullmatch(r"[A-Za-z0-9_.+-]+", value) or value in (".", ".."):
        raise ValueError(f"Invalid component: {value}")
    return value

def collect(assets, destination):
    data = json.loads(assets.read_text(encoding="utf-8-sig"))
    roots = [Path(p) for p in data["packageFolders"]]
    packages = {name.lower(): entry["path"] for name, entry in data["libraries"].items()
                if entry.get("type") == "package"}
    for framework in data.get("project", {}).get("frameworks", {}).values():
        for dep in framework.get("downloadDependencies", []):
            name = dep["name"].lower()
            # Runtime packs are restored with exact versions, represented by
            # an inclusive range containing the same version at both ends.
            version = dep["version"].strip()
            match = re.fullmatch(r"\[([^,\]\s]+)(?:,\s*([^,\]\s]+))?\]", version)
            if match and (match[2] is None or match[1] == match[2]):
                version = match[1]
            safe_component(name)
            safe_component(version)
            packages.setdefault(f"{name}/{version}".lower(), f"{name}/{version}".lower())
    destination.mkdir(parents=True, exist_ok=False)
    inventory = []
    for identity, rel in sorted(packages.items()):
        name, version = identity.split("/")
        safe_component(name)
        safe_component(version)
        if rel.lower() != f"{name}/{version}":
            raise ValueError(f"Unexpected package path: {rel}")
        folder = next((p / rel for p in roots if (p / rel).is_dir()), None)
        record = {"package": name, "version": version, "license": None,
                  "license_type": None, "license_url": None, "files": [],
                  "review_required": True}
        if folder is None:
            record["issue"] = "Restored package directory not found"
            inventory.append(record)
            continue
        out = destination / name / version
        out.mkdir(parents=True)
        nuspecs = sorted(folder.glob("*.nuspec"))
        declared = None
        if nuspecs:
            metadata = ET.parse(nuspecs[0]).getroot().find(".//{*}metadata")
            if metadata is not None:
                license_node = metadata.find("{*}license")
                if license_node is not None:
                    record["license"] = license_node.text
                    record["license_type"] = license_node.get("type")
                    if license_node.get("type") == "file":
                        declared = license_node.text
                record["license_url"] = metadata.findtext("{*}licenseUrl")
            shutil.copyfile(nuspecs[0], out / "package.nuspec")
        for candidate in sorted(folder.rglob("*")):
            if not candidate.is_file() or candidate.is_symlink():
                continue
            relative = candidate.relative_to(folder)
            # Include only bounded text notice files, not binaries or archives.
            explicit = declared and relative.as_posix().lower() == declared.replace("\\", "/").lower()
            named = re.match(r"(?i)^(license|licence|copying|copyright|notice|third.?party.?notice|third.?party.?license)", candidate.name)
            if not (explicit or named) or candidate.suffix.lower() not in ("", ".txt", ".md", ".html", ".htm", ".rst", ".rtf"):
                continue
            if candidate.stat().st_size > 8 * 1024 * 1024:
                continue
            target = out / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(candidate, target)
            record["files"].append(relative.as_posix())
        if not record["files"]:
            record["issue"] = "No local notice text collected; inspect upstream version"
        inventory.append(record)
    (destination / "inventory.json").write_text(json.dumps(inventory, indent=2) + "\n", encoding="utf-8")
    print(f"Collected {len(inventory)} package records; {sum('issue' in x for x in inventory)} need additional notice evidence. Review required for all.")

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("assets", type=Path)
    parser.add_argument("destination", type=Path)
    parser.add_argument("--bundle", action="store_true",
                        help="Create a ZIP including project and upstream notices")
    args = parser.parse_args()
    if not args.bundle:
        collect(args.assets, args.destination)
    else:
        repo = Path(__file__).resolve().parent.parent
        if args.destination.exists():
            raise FileExistsError(args.destination)
        with tempfile.TemporaryDirectory(prefix="studio-licenses-") as tmp:
            root = Path(tmp)
            collect(args.assets, root / "nuget")
            shutil.copyfile(repo / "LICENSE", root / "LICENSE")
            shutil.copyfile(repo / "docs" / "THIRD-PARTY.md", root / "THIRD-PARTY.md")
            shutil.copytree(repo / "docs" / "licenses", root / "upstream-licenses")
            with zipfile.ZipFile(args.destination, "x", compression=zipfile.ZIP_DEFLATED) as archive:
                for path in sorted(root.rglob("*")):
                    if path.is_file():
                        archive.write(path, path.relative_to(root).as_posix())
        print("Packaged dependency notices:", args.destination)
