import hashlib
import json
import os
import xml.etree.ElementTree as ET
from datetime import datetime, timezone
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

root = Path(__file__).resolve().parent.parent
project = ET.parse(root / "src/Jellyfin.Plugin.WatchTogether.csproj")
version = project.findtext(".//Version")
target = project.findtext(".//TargetFramework")
tag = f"v{version}"
if os.environ.get("GITHUB_REF_TYPE") == "tag" and os.environ["GITHUB_REF_NAME"] != tag:
    raise SystemExit(f"Tag must match the project version ({tag})")

dist = root / "dist"
dist.mkdir(exist_ok=True)
dll = root / f"src/bin/Release/{target}/Jellyfin.Plugin.WatchTogether.dll"
archive = dist / f"watch-together-{version}.zip"
with ZipFile(archive, "w", compression=ZIP_DEFLATED) as output:
    output.write(dll, dll.name)
    license_file = root / "MATERIAL-ICONS-LICENSE.txt"
    output.write(license_file, license_file.name)

release_url = "https://github.com/dcp3450/jellyfin-dont-watch-without-me/releases/download"
manifest = [{
    "guid": "a670ba03-1c7c-4f64-9466-cfa7c891e61b",
    "name": "Don't Watch Without Me",
    "overview": "Shared requests to watch Jellyfin titles together",
    "description": "Mark movies, shows, and episodes you want to watch together.",
    "owner": "dcp3450",
    "category": "General",
    "versions": [{
        "version": version,
        "changelog": "Add shared watch requests with optional viewer selection.",
        "targetAbi": "12.4.0.0",
        "sourceUrl": f"{release_url}/{tag}/{archive.name}",
        "checksum": hashlib.md5(archive.read_bytes(), usedforsecurity=False).hexdigest(),
        "timestamp": datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
    }],
}]
(dist / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
