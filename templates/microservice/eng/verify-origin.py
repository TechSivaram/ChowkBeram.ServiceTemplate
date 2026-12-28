"""Check the NuGet download origin and pinned version after a cold restore."""
import json
import os
import xml.etree.ElementTree as ET
from pathlib import Path

source = "https://nuget.pkg.github.com/TechSivaram/index.json"
cache = Path(os.environ["NUGET_PACKAGES"])
packages = ET.parse("Directory.Packages.props")
version = packages.findtext(".//CommonVersion")
for ref in packages.iter("PackageVersion"):
    name = ref.get("Include")
    if not name.startswith("ChowkBeram.Common."):
        continue
    path = cache / name.lower() / version / ".nupkg.metadata"
    if not path.is_file():
        raise SystemExit(f"Missing {name} {version} from the clean package cache")
    origin = json.loads(path.read_text(encoding="utf-8-sig")).get("source", "")
    if origin.casefold() != source.casefold():
        raise SystemExit(f"Unexpected package source for {name} {version}")
    print(f"Verified {name} {version} from {source}")

# NuGet verifies lock hashes during locked restore. Also compare every resolved
# package to the clean cache, including dependencies pulled from nuget.org.
expected = {ref.get("Include") for ref in packages.iter("PackageVersion")
            if ref.get("Include").startswith("ChowkBeram.Common.")}
seen = set()
projects = [*Path("src").glob("*/*.csproj"), *Path("tests").glob("*/*.csproj")]
if len(projects) != 5 or len(expected) != 5:
    raise SystemExit("Expected five projects and five Common packages")
for project in projects:
    lock = json.loads(project.with_name("packages.lock.json").read_text(encoding="utf-8-sig"))
    graph = lock["dependencies"]["net10.0"]
    if not graph:
        raise SystemExit(f"Empty lock for {project}")
    for name, entry in graph.items():
        if entry["type"] == "Project":
            continue
        resolved = entry["resolved"]
        metadata = cache / name.lower() / resolved.lower() / ".nupkg.metadata"
        info = json.loads(metadata.read_text(encoding="utf-8-sig"))
        private = name.lower().startswith("chowkberam.")
        feed = source if private else "https://api.nuget.org/v3/index.json"
        if info["source"].casefold() != feed.casefold() or not entry.get("contentHash") or entry["contentHash"] != info["contentHash"]:
            raise SystemExit(f"Source or hash mismatch: {name} {resolved}")
        if name in expected:
            if resolved != version:
                raise SystemExit(f"Unexpected version: {name} {resolved}")
            seen.add(name)
if seen != expected:
    raise SystemExit(f"Missing Common locks: {expected - seen}")
