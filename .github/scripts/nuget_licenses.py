"""Limit dependency-review-action's name-only NuGet exclusions to reviewed artifacts."""

import csv
import hashlib
import json
import re
import shutil
import subprocess
import sys
from collections import defaultdict
from pathlib import Path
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
    if read_expression(path) not in STANDARD:
        raise ValueError(f"License review required for {name} {version}")
    return False


def read_expression(path):
    # Use the runner's existing .NET XML reader with DTD processing disabled.
    with ZipFile(path) as archive:
        (manifest,) = [p for p in archive.infolist() if p.filename.lower().endswith(".nuspec")]
        if manifest.file_size > 1024 * 1024:
            raise ValueError("Oversized NuGet manifest")
        data = archive.read(manifest)
    reader = Path(__file__).with_name("Read-NuGetLicense.ps1")
    pwsh = shutil.which("pwsh")
    if not pwsh:
        raise RuntimeError("PowerShell is required for NuGet license verification")
    result = subprocess.run(
        [pwsh, "-NoProfile", "-NonInteractive", "-File", reader],
        input=data,
        capture_output=True,
        timeout=15,
        check=False,
    )
    if result.returncode:
        raise ValueError("Invalid NuGet manifest")
    return result.stdout.decode().strip()


def restored_archives(root, names):
    for path in (root / "artifacts/obj").glob("*/project.assets.json"):
        assets = json.loads(path.read_text(encoding="utf-8-sig"))
        project = Path(assets["project"]["restore"]["projectPath"]).relative_to(root).as_posix()
        for package, metadata in assets["libraries"].items():
            name, version = package.lower().split("/")
            if metadata["type"] != "package" or name not in names:
                continue
            relative = Path(metadata["path"]) / f"{name}.{version}.nupkg"
            yield project, name, version, find_archive(assets["packageFolders"], relative)


def find_archive(folders, relative):
    for folder in folders:
        path = Path(folder) / relative
        if path.is_file():
            return path
    raise ValueError(f"Missing archive for {relative}")


def verify_restore(root, policy):
    names = {name for name, _ in policy}
    checked = {}
    projects = defaultdict(set)
    standard = defaultdict(set)
    for project, name, version, archive in restored_archives(root, names):
        if archive not in checked:
            checked[archive] = check_archive(archive, name, version, policy)
        evidence = projects if checked[archive] else standard
        evidence[(name, version)].add(project)
    if not checked:
        raise ValueError("No reviewed packages found in the restored solution")
    return projects, standard


def matches_project(evidence, name, version, manifest):
    # Centrally managed references can appear as >= 0. Resolve them only against
    # the specific restored project that GitHub identified.
    return any(
        name == n and version in (v, ">= 0") and manifest in paths for (n, v), paths in evidence.items()
    )


def has_evidence(change, projects, standard):
    name, version, manifest = change["name"].lower(), change["version"], change["manifest"]
    if (name, version) in projects or change["license"] in STANDARD:
        return True
    if version == ">= 0" and matches_project(projects, name, version, manifest):
        return True
    return change["license"] is None and matches_project(standard, name, version, manifest)


def verify_changes(changes, projects, standard):
    if not isinstance(changes, list):
        raise ValueError("Expected dependency-review-action's dependency-changes array")
    active = {name for name, _ in projects}
    for change in changes:
        if change["change_type"] == "removed" or change["ecosystem"].lower() != "nuget":
            continue
        if change["name"].lower() in active and not has_evidence(change, projects, standard):
            raise ValueError(
                f"Unreviewed dependency {change['name']} {change['version']} in {change['manifest']}"
            )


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
