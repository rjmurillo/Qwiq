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
        self._archive = Path(directory.name) / "sample.nupkg"
        self._archive.write_bytes(b"reviewed")
        self._policy = {("sample", "1.0.0"): {"sha256": hashlib.sha256(b"reviewed").hexdigest()}}
        self._projects = {("sample", "1.0.0"): {"src/Example.csproj"}}
        self._change = dict(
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
        self.assertTrue(check_archive(self._archive, "sample", "1.0.0", self._policy))
        self._archive.write_bytes(b"modified")
        with self.assertRaisesRegex(ValueError, "Archive changed"):
            check_archive(self._archive, "sample", "1.0.0", self._policy)

    def test_other_version_needs_its_own_allowed_license(self):
        for expression in ("MIT", "GPL-3.0", "MIT AND GPL-3.0"):
            with self.subTest(license=expression):
                with ZipFile(self._archive, "w") as package:
                    package.writestr(
                        "sample.nuspec",
                        f'<package><metadata><license type="expression">{expression}</license></metadata></package>',
                    )
                if expression == "MIT":
                    self.assertFalse(check_archive(self._archive, "sample", "2.0.0", self._policy))
                else:
                    with self.assertRaisesRegex(ValueError, "License review required"):
                        check_archive(self._archive, "sample", "2.0.0", self._policy)

    def test_rejects_unsafe_or_ambiguous_metadata(self):
        license_element = '<license type="expression">MIT</license>'
        valid = f"<package><metadata>{license_element}</metadata></package>"
        for case, data in {
            "document type": "<!DOCTYPE package>" + valid,
            "two licenses": valid.replace(license_element, license_element * 2),
            "malformed": valid[:-1],
            "oversized": valid + " " * (1024 * 1024),
        }.items():
            with self.subTest(case=case):
                with ZipFile(self._archive, "w") as package:
                    package.writestr("sample.nuspec", data)
                with self.assertRaises(ValueError):
                    check_archive(self._archive, "sample", "2.0.0", self._policy)

    def test_mixed_versions_and_removals(self):
        update = dict(self._change, version="1.0.1")
        verify_changes(
            [self._change, dict(update, license="MIT"), dict(update, change_type="removed")],
            self._projects,
            {},
        )
        with self.assertRaisesRegex(ValueError, "Unreviewed"):
            verify_changes([self._change, update], self._projects, {})

    def test_central_versions_are_project_specific(self):
        central = dict(self._change, version=">= 0")
        verify_changes([central], self._projects, {})
        for invalid in (dict(central, manifest="other.csproj"), dict(central, version=">= 1.0.0")):
            with self.assertRaisesRegex(ValueError, "Unreviewed"):
                verify_changes([invalid], self._projects, {})

    def test_standard_version_needs_matching_evidence_when_github_has_no_license(self):
        standard = {("sample", "2.0.0"): {"test/Example.csproj"}}
        change = dict(self._change, version="2.0.0", license=None, manifest="test/Example.csproj")
        verify_changes([change, dict(change, version=">= 0")], self._projects, standard)
        for invalid in (dict(change, manifest="other.csproj"), dict(change, license="GPL-3.0")):
            with self.assertRaisesRegex(ValueError, "Unreviewed"):
                verify_changes([invalid], self._projects, standard)

    def test_missing_inputs_fail_closed(self):
        with self.assertRaises(ValueError):
            verify_restore(self._archive.parent, self._policy)
        with self.assertRaises(ValueError):
            verify_changes(None, self._projects, {})
