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
