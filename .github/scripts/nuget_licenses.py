"""Limit dependency-review-action's name-only NuGet exclusions to reviewed artifacts."""

import csv
import hashlib
import json
import re
import sys
from collections import defaultdict
from pathlib import Path
from xml.etree import ElementTree
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[2]
POLICY = ROOT / ".github/nuget-licenses.csv"
STANDARD = {"MIT", "Apache-2.0", "BSD-3-Clause", "0BSD"}


def read_policy(path):
    policy = {}
    with path.open(encoding="utf-8") as stream:
        for row in csv.DictReader(stream):
            name, version = row["package"], row["version"]
            key = (name.lower(), version)
            if (
                not re.fullmatch(r"[A-Za-z0-9_.-]+", name)
                or not re.fullmatch(r"[0-9]+(?:\.[0-9]+){2,3}", version)
                or not re.fullmatch(r"[a-f0-9]{64}", row["sha256"])
                or key in policy
            ):
                raise ValueError(f"Invalid or duplicate policy entry for {name} {version}")
            policy[key] = row
    return policy


def check_archive(path, name, version, policy):
    entry = policy.get((name, version))
    if entry:
        with path.open("rb") as archive:
            if hashlib.file_digest(archive, "sha256").hexdigest() != entry["sha256"]:
                raise ValueError(f"Archive changed for {name} {version}")
        return True

    # Different versions can coexist, e.g. TestPlatform.ObjectModel 18.0.1 is MIT.
    with ZipFile(path) as archive:
        (manifest,) = [p for p in archive.namelist() if p.lower().endswith(".nuspec")]
        license_node = ElementTree.fromstring(archive.read(manifest)).find(".//{*}license")
    if license_node is None or license_node.get("type") != "expression" or license_node.text not in STANDARD:
        raise ValueError(f"License review required for {name} {version}")
    return False


def verify_restore(root, policy):
    names = {name for name, _ in policy}
    checked = {}
    projects = defaultdict(set)
    standard = defaultdict(set)
    for path in (root / "artifacts/obj").glob("*/project.assets.json"):
        assets = json.loads(path.read_text(encoding="utf-8-sig"))
        project = Path(assets["project"]["restore"]["projectPath"]).relative_to(root).as_posix()
        for package, metadata in assets["libraries"].items():
            name, version = package.lower().split("/")
            if metadata["type"] != "package" or name not in names:
                continue
            relative = Path(metadata["path"]) / f"{name}.{version}.nupkg"
            candidates = (Path(folder) / relative for folder in assets["packageFolders"])
            archive = next((file for file in candidates if file.is_file()), None)
            if archive is None:
                raise ValueError(f"Missing archive for {package}")
            if archive not in checked:
                checked[archive] = check_archive(archive, name, version, policy)
            evidence = projects if checked[archive] else standard
            evidence[(name, version)].add(project)
    if not checked:
        raise ValueError("No reviewed packages found in the restored solution")
    return projects, standard


def verify_changes(changes, projects, standard):
    if not isinstance(changes, list):
        raise ValueError("Expected dependency-review-action's dependency-changes array")
    active = {name for name, _ in projects}
    for change in changes:
        if change["change_type"] == "removed" or change["ecosystem"].lower() != "nuget":
            continue
        name = change["name"].lower()
        if name not in active or change["license"] in STANDARD:
            continue
        version = change["version"]
        manifest = change["manifest"]
        if (name, version) in projects:
            continue
        # GitHub reports centrally managed PackageReference entries as >= 0.
        # Resolve only against the same restored project, never a different manifest.
        if version == ">= 0" and any(n == name and manifest in paths for (n, _), paths in projects.items()):
            continue
        # A second version may have its own standard license even when GitHub
        # has no license data. Only trust that evidence for the project restored.
        if change["license"] is None and any(
            name == n and version in (v, ">= 0") and manifest in paths for (n, v), paths in standard.items()
        ):
            continue
        raise ValueError(f"Unreviewed dependency {name} {version} in {manifest}")


if __name__ == "__main__":
    policy = read_policy(POLICY)
    projects, standard = verify_restore(ROOT, policy)
    if sys.argv[1] == "--packages":
        packages = {policy[key]["package"] for key in projects}
        # Existing SOAP exception from PR #158 is separate from issue #273.
        packages.add("Microsoft.TeamFoundationServer.ExtendedClient")
        print("packages=" + ",".join("pkg:nuget/" + name for name in sorted(packages)))
    else:
        verify_changes(json.loads(Path(sys.argv[1]).read_text(encoding="utf-8-sig")), projects, standard)
        print(f"Verified {len(projects)} exact package versions against the restored solution.")
