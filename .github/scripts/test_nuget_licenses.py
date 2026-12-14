import hashlib
import tempfile
import unittest
from pathlib import Path
from zipfile import ZipFile

from nuget_licenses import POLICY, check_archive, read_policy, verify_changes, verify_restore


class LicensePolicyTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.archive = Path(directory.name) / "sample.nupkg"
        self.archive.write_bytes(b"reviewed")
        self.policy = {("sample", "1.0.0"): {"sha256": hashlib.sha256(b"reviewed").hexdigest()}}
        self.projects = {("sample", "1.0.0"): {"src/Example.csproj"}}
        self.change = dict(
            change_type="added",
            ecosystem="nuget",
            name="Sample",
            version="1.0.0",
            license="NOASSERTION",
            manifest="src/Example.csproj",
        )

    def test_approved_scope(self):
        policy = read_policy(POLICY)
        exceptions = [row for row in policy.values() if row["terms"] not in {"MIT", "Apache-2.0"}]
        self.assertEqual(len(exceptions), 33)
        self.assertEqual(len(policy), 46)
        self.assertNotIn(("microsoft.extensions.dependencyinjection.abstractions", "1.1.0"), policy)

    def test_exact_version_and_hash(self):
        self.assertTrue(check_archive(self.archive, "sample", "1.0.0", self.policy))
        self.archive.write_bytes(b"modified")
        with self.assertRaisesRegex(ValueError, "Archive changed"):
            check_archive(self.archive, "sample", "1.0.0", self.policy)

    def test_other_version_needs_its_own_allowed_license(self):
        for expression in ("MIT", "GPL-3.0", "MIT AND GPL-3.0"):
            with self.subTest(license=expression):
                with ZipFile(self.archive, "w") as package:
                    package.writestr(
                        "sample.nuspec",
                        f'<package><metadata><license type="expression">{expression}</license></metadata></package>',
                    )
                if expression == "MIT":
                    self.assertFalse(check_archive(self.archive, "sample", "2.0.0", self.policy))
                else:
                    with self.assertRaisesRegex(ValueError, "License review required"):
                        check_archive(self.archive, "sample", "2.0.0", self.policy)

    def test_mixed_versions_and_removals(self):
        update = dict(self.change, version="1.0.1")
        verify_changes(
            [self.change, dict(update, license="MIT"), dict(update, change_type="removed")], self.projects
        )
        with self.assertRaisesRegex(ValueError, "Unreviewed"):
            verify_changes([self.change, update], self.projects)

    def test_central_versions_are_project_specific(self):
        central = dict(self.change, version=">= 0")
        verify_changes([central], self.projects)
        for invalid in (dict(central, manifest="other.csproj"), dict(central, version=">= 1.0.0")):
            with self.assertRaisesRegex(ValueError, "Unreviewed"):
                verify_changes([invalid], self.projects)

    def test_missing_inputs_fail_closed(self):
        with self.assertRaises(ValueError):
            verify_restore(self.archive.parent, self.policy)
        with self.assertRaises(ValueError):
            verify_changes(None, self.projects)
