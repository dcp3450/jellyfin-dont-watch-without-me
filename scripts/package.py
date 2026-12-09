import argparse
import hashlib
import json
import os
import xml.etree.ElementTree as ET
from datetime import datetime, timezone
from pathlib import Path
from shutil import copyfile
from urllib.request import urlopen
from zipfile import ZIP_DEFLATED, ZipFile

root = Path(__file__).resolve().parent.parent
project = ET.parse(root / "src/Jellyfin.Plugin.WatchTogether.csproj")
parser = argparse.ArgumentParser()
parser.add_argument("--backfill", metavar="TAG", help="Rebuild the catalog manifest for a published tag")
args = parser.parse_args()
version = args.backfill.removeprefix("v") if args.backfill else project.findtext(".//Version")
target = project.findtext(".//TargetFramework")
tag = f"v{version}"
if os.environ.get("GITHUB_REF_TYPE") == "tag" and os.environ["GITHUB_REF_NAME"] != tag:
    raise SystemExit(f"Tag must match the project version ({tag})")

changelog = (root / "CHANGELOG.md").read_text(encoding="utf-8")
notes = dict(section.split("\n", 1) for section in changelog.split("\n## ")[1:])
if not notes.get(version, "").strip():
    raise SystemExit(f"Add release notes under '## {version}' in CHANGELOG.md")

dist = root / "dist"
dist.mkdir(exist_ok=True)
release_url = "https://github.com/dcp3450/jellyfin-dont-watch-without-me/releases/download"
guid = "a670ba03-1c7c-4f64-9466-cfa7c891e61b"


def published_package(release_version):
    url = f"{release_url}/v{release_version}/manifest.json"
    with urlopen(url, timeout=30) as response:
        packages = json.load(response)
    for package in packages:
        if package["guid"] == guid:
            return package
    raise SystemExit(f"Missing plugin in {url}")


def published_version(package, release_version):
    for entry in package["versions"]:
        if entry["version"] == release_version:
            return {**entry, "changelog": notes[release_version].strip()}
    raise SystemExit(f"Missing version {release_version} in its published manifest")


versions = []
if args.backfill:
    package = published_package(version)
    versions.append(published_version(package, version))
    image_url = package.get("imageUrl")
else:
    thumbnail = root / "assets/plugin-thumbnail.png"
    copyfile(thumbnail, dist / thumbnail.name)
    image_url = f"{release_url}/{tag}/{thumbnail.name}"
    dll = root / f"src/bin/Release/{target}/Jellyfin.Plugin.WatchTogether.dll"
    archive = dist / f"watch-together-{version}.zip"
    with ZipFile(archive, "w", compression=ZIP_DEFLATED) as output:
        output.write(dll, dll.name)
        for license_name in ("LICENSE", "MATERIAL-ICONS-LICENSE.txt"):
            output.write(root / license_name, license_name)
    versions.append({
        "version": version,
        "changelog": notes[version].strip(),
        "targetAbi": "12.4.0.0",
        "sourceUrl": f"{release_url}/{tag}/{archive.name}",
        "checksum": hashlib.md5(archive.read_bytes(), usedforsecurity=False).hexdigest(),
        "timestamp": datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
    })

if args.backfill or os.environ.get("GITHUB_REF_TYPE") == "tag":
    older_versions = list(notes)[list(notes).index(version) + 1:]
    versions.extend(published_version(published_package(older_version), older_version) for older_version in older_versions)

manifest = [{
    "guid": guid,
    "name": "Don't Watch Without Me",
    "overview": "Shared requests to watch Jellyfin titles together",
    "description": "Mark movies, shows, and episodes you want to watch together.",
    "owner": "dcp3450",
    "category": "General",
    "versions": versions,
}]
if image_url:
    manifest[0]["imageUrl"] = image_url
(dist / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
