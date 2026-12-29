# SPDX-License-Identifier: GPL-3.0-only
import hashlib
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

from select_checks import (
    BUNDLE, COMPONENTS, FULL, LIFECYCLE, NATIVE, PROFILES, changed, changed_components,
    compare, native_changes, plan, release_parts, retry_checks,
    previous_build, previous_installer, select, upgrades,
)


class RoutingTests(unittest.TestCase):
    @patch("select_checks.changed")
    @patch("select_checks.git")
    def test_resume_requires_identical_compiler_jobs_and_product_sources(self, git, changed):
        previous = "a" * 40
        env = dict(BEFORE=previous, GITHUB_REF_NAME="release/stellae-1", GITHUB_EVENT_NAME="push")
        git.return_value = previous
        changed.return_value = {"native/weasel/stellae-61052.patch"}
        self.assertIsNone(previous_build(env))
        changed.return_value = {"installer/bundle-inputs.json", ".github/workflows/bundle.yml"}
        inputs = '{"nativeFrontend":{"sourceFiles":{}}}'
        recipe = "\n  runtime-engines:\n  official-scheme:"
        git.side_effect = [previous, inputs, recipe, inputs, recipe.replace("engines:", "engines: changed")]
        self.assertIsNone(previous_build(env))

    def test_dlc_test_change_with_generated_manifests(self):
        self.assertEqual(select([
            "schemes/tests/schemes/Test-DlcProfile.ps1",
            "schemes/release-manifest.json", "release-manifest.json",
        ]), set())

    def test_docs_and_new_tests(self):
        self.assertEqual(select(["docs/BUILD.md", "scripts/ci/test_select_checks.py",
                                 "licenses/file-licenses.json", "schemes/licenses/file-licenses.json"]), set())

    def test_common_input_runs_both_engines(self):
        for path in ("schemes/config/pc/lua/input.lua", "schemes/scripts/rebuild_profiles.py",
                     "schemes/tests/rebuilt-profile/Test-RebuiltProfile.ps1", "schemes/tests/schemes/Test-EnglishDlc.ps1"):
            with self.subTest(path=path):
                self.assertEqual(select([path]), PROFILES)

    def test_official_only(self):
        self.assertEqual(select(["schemes/config/official-weasel/default.yaml"]), {"official-scheme"})
        self.assertEqual(select(["native/tests/installer/Test-OfficialWeasel.ps1"]), {"official-scheme"})

    def test_package_and_data(self):
        self.assertEqual(select(["native/tests/package/test_schema.py", "schemes/tests/data/test_foo.py"]),
                         {"package", "data"})

    def test_frontend_tests(self):
        self.assertEqual(select(["scripts/ci/installer-input/action.yml"]), {"settings-center"})
        self.assertEqual(select(["native/tests/installer/Test-SettingsCenter.ps1"]), {"settings-center"})
        self.assertEqual(select(["native/tests/installer/Test-InputPreferences.ps1"]), {"input-preferences"})
        self.assertEqual(select(["native/tests/appearance/Test-LiveFont.ps1"]), {"appearance-runtime"})
        self.assertEqual(select(["native/tests/installer/Test-PublicUpgrade.ps1"]), {"public-upgrade"})
        self.assertEqual(select(["native/tests/installer/Test-BundleInstaller.ps1"]), LIFECYCLE)

    def test_fixture_scripts_do_not_need_an_installer(self):
        for case in ("BundleData", "BundleNotices", "BundleSourceLayout", "AppearanceConfig", "DlcNamespace"):
            self.assertEqual(select([f"native/tests/installer/Test-{case}.ps1"]), {"fixtures"})
        self.assertEqual(select(["schemes/scripts/upgrade/DlcNamespace.ps1"]),
                         BUNDLE | {"fixtures", "public-upgrade"})

    def test_mixed_push_builds_once(self):
        paths = ["schemes/config/pc/default.yaml", "installer/bundle-inputs.json", "native/tests/package/test_x.py"]
        self.assertEqual(select(paths), NATIVE | {"official-scheme"})
        self.assertEqual(select(["native/weasel/stellae-61052.patch"]),
                         NATIVE | {"input-preferences", "appearance-runtime"})
        self.assertEqual(select(["unknown"]), {"package"})

    @patch("select_checks.bundle_inputs")
    @patch("select_checks.changed")
    @patch("select_checks.git", return_value="a"*40)
    def test_release_components(self, git, paths, spec):
        base = "refs/tags/v2026.12.29.1"
        jobs = BUNDLE | {"bundled-scheme", "official-scheme"}
        paths.return_value = {"schemes/config/pc/cn_stellae.dict.yaml", "installer/bundle-inputs.json"}
        spec.return_value = {"frontendVersion": "pinned"}
        parts = lambda checks: release_parts(checks, base, "owner/repo")[2]
        self.assertEqual(parts(jobs), COMPONENTS)
        self.assertEqual(parts(LIFECYCLE), COMPONENTS)
        self.assertFalse(parts(PROFILES))
        self.assertFalse(release_parts(FULL, "full", "owner/repo")[2])
        spec.side_effect = [{"nativeEngines": {"x64": "a"}}, {"nativeEngines": {"x64": "b"}}]
        self.assertEqual(parts(jobs), COMPONENTS - {"engine", "lookup"})
        for path, rebuild in [
            ("scripts/settings/PackPage.cs", {"settings"}),
            ("scripts/fonts/CandidateFontNative.cs", {"settings"}),
            ("scripts/fonts/kai/region-forms.tsv", {"fonts"}),
            ("scripts/fonts/extra-fonts.tsv", {"fonts", "settings"}),
            ("native/weasel/stellae-61052.patch", {"frontend"}),
            ("native/engine/librime-n01.patch", {"engine", "lookup"}),
            ("native/brackets/BracketLookup.cpp", {"lookup"}),
            ("scripts/native/Build-Engine.ps1", {"engine", "lookup"}),
            ("schemes/dlc/sources/poetry/notes.tsv", {"vocabulary"}),
            ("schemes/scripts/data/dlc_readings.py", {"vocabulary"}),
            ("assets/icon/star-core.ico", {"frontend", "settings"}),
        ]:
            paths.return_value = {path}
            self.assertEqual(parts(jobs), COMPONENTS - rebuild, path)
        paths.return_value = {"scripts/settings/Center.cs"}
        self.assertEqual(parts(BUNDLE | {"settings-center"}), COMPONENTS - {"settings"})
        self.assertNotIn("frontend", parts(BUNDLE | {"appearance-runtime"}))
        git.return_value = "different"
        git.side_effect = ["newer", "not-an-ancestor"]
        self.assertEqual(parts(BUNDLE), set())

    def test_manifest_does_not_cross_invalidate(self):
        old = {"patches": [{"id": "coreN01", "sha256": "old"}, {"id": "stellae61052"}]}
        new = {"patches": [{"id": "coreN01", "sha256": "new"}, {"id": "stellae61052"}]}
        self.assertEqual(native_changes(old, new), {"engine"})
        new["patches"][1]["sha256"] = "updated"
        self.assertEqual(native_changes(old, new), {"engine", "frontend"})
        self.assertEqual(native_changes({"date": 1}, {"tests": [1]}), set())
        self.assertEqual(changed_components({"native/tests/installer/SettingsSurface.cs"}, "old"), set())

    @patch("select_checks.changed")
    def test_retry_after_test_only_change(self, diff):
        env = dict(GITHUB_EVENT_NAME="push", BEFORE="a"*40)
        diff.return_value = {"native/tests/installer/SettingsSurface.cs", "release-manifest.json"}
        self.assertEqual(retry_checks(env, "refs/tags/v2026.12.29.1"), {"settings-center"})
        self.assertFalse(retry_checks(env, "full"))
        diff.return_value.add("scripts/settings/Center.cs")
        self.assertFalse(retry_checks(env, "base"))
        diff.return_value = {"native/tests/installer/Test-BundleInstaller.ps1"}
        self.assertEqual(retry_checks(env, "base"), {"installer-lifecycle"})
        diff.return_value = {"native/tests/appearance/Add-PaintTrace.ps1"}
        self.assertFalse(retry_checks(env, "base"))

    def test_settings_and_migration(self):
        self.assertEqual(select(["scripts/settings/PackPage.cs"]), BUNDLE | {"settings-center"})
        self.assertEqual(select(["scripts/settings/InputPage.cs"]),
                         BUNDLE | {"settings-center", "input-preferences"})
        self.assertEqual(select(["schemes/scripts/upgrade/LearningStore.lua"]),
                         BUNDLE | {"public-upgrade", "learning"})

    def test_offline_font_inputs_do_not_require_a_trace_server(self):
        self.assertEqual(select(["scripts/fonts/kai/build.py"]), BUNDLE | {"fixtures"})
        self.assertEqual(select(["scripts/fonts/collection-members.tsv"]),
                         BUNDLE | {"settings-center", "fixtures"})

    @patch("select_checks.git")
    def test_engine_version_and_its_test_record_are_isolated(self, git):
        git.side_effect = ["installer/bundle-inputs.json\0", '{"nativeEngines":{"x64":"old"}}',
                           '{"nativeEngines":{"x64":"new"}}']
        jobs = compare("base")
        self.assertIn("deployment", jobs)
        self.assertNotIn("appearance-runtime", jobs)
        self.assertNotIn("frontend-tests", jobs)

    def test_dictionary_routes(self):
        self.assertEqual(select(["schemes/config/pc/cn_stellae.dict.yaml",
                                 "schemes/config/official-weasel/cn_stellae.dict.yaml",
                                 "schemes/release-manifest.json", "release-manifest.json"]), PROFILES)
        self.assertEqual(select(["schemes/scripts/data/rebuild_base.py"]), PROFILES | {"base-data"})
        self.assertEqual(select(["schemes/dlc/sources/poetry/mini-selection.txt",
                                 "schemes/tests/data/test_poetry_mini.py"]), {"vocabulary"})

    def test_major_and_manual(self):
        for env in [{"GITHUB_REF_NAME": "release/stellae-major-2027"},
                    {"GITHUB_REF_NAME": "main", "CHECK_SCOPE": "full"}]:
            jobs, base = plan(env)
            self.assertEqual((jobs, base), (FULL, "full"))
            self.assertEqual(len(upgrades(jobs)), 11)
            self.assertTrue({"vocabulary", "base-data", "installer-lifecycle", "compatibility-client",
                             "settings-center", "input-preferences", "appearance-runtime",
                             "public-upgrade", "official-scheme", "bundled-scheme"} <= jobs)
        self.assertEqual(upgrades({"public-upgrade"}),
                         [{"configuration": "Personal", "previous": "2026.12.26.2"}])

    @patch("select_checks.subprocess.run")
    @patch("select_checks.subprocess.check_output", return_value="v1\n")
    @patch("select_checks.changed")
    def test_release_and_manual_auto_use_published_base(self, diff, request, check):
        env = {"GITHUB_REPOSITORY": "owner/project", "GITHUB_REF_NAME": "release/stellae-next",
               "BEFORE": "last-push"}
        for event in ["push", "workflow_dispatch"]:
            env["GITHUB_EVENT_NAME"] = event
            diff.return_value = {".github/workflows/bundle.yml", ".github/workflows/schemes.yml",
                                 "scripts/ci/select_checks.py", "release-manifest.json", "docs/BUILD.md"}
            self.assertEqual(plan(env), (set(), "refs/tags/v1"))
            diff.assert_called_with("refs/tags/v1", "HEAD")
            diff.return_value = {"schemes/config/pc/cn_stellae.dict.yaml"}
            self.assertEqual(plan(env), (PROFILES, "refs/tags/v1"))

    @patch("select_checks.changed", return_value={"README.md"})
    def test_ci_push_uses_previous_tip(self, diff):
        self.assertEqual(plan({"GITHUB_EVENT_NAME": "push", "GITHUB_REF_NAME": "ci/schemes-a",
                               "BEFORE": "old"}), (set(), "old"))

    @patch("select_checks.git")
    def test_version_bump_packages_without_extra_tests(self, git):
        paths = "installer/bundle-inputs.json\0schemes/config/pc/cn_stellae.dict.yaml\0"
        git.side_effect = [paths, '{"bundleVersion":"a","schemes":{"version":"a"}}',
                           '{"bundleVersion":"b","schemes":{"version":"b"}}']
        self.assertEqual(compare("base"), BUNDLE | {"bundled-scheme", "official-scheme"})
        git.side_effect = [paths, '{"frontendVersion":"a"}', '{"frontendVersion":"b"}']
        self.assertEqual(compare("base"), NATIVE | {"official-scheme"})

    @patch("select_checks.git")
    def test_font_payload_and_mixed_installer_changes(self, git):
        fonts = '+  SetOutPath "$INSTDIR\\script-fonts"\n+  File /r "script-fonts\\*"\n' \
                '-  Delete "$R1\\script-fonts\\old.otf"\n-  RMDir "$R1\\script-fonts"'
        git.side_effect = ["installer/install.nsi\0", fonts]
        self.assertEqual(compare("base"), BUNDLE | {"fixtures", "appearance-runtime", "settings-center"})
        git.side_effect = ["installer/install.nsi\0", fonts + '\n+  Call Migrate']
        self.assertIn("installer-lifecycle", compare("base"))

    @patch("select_checks.git")
    def test_native_metadata(self, git):
        git.side_effect = ["native/source-manifest.json\0native/tests/mode-icon/test.cpp\0",
                           '{"tests":[1],"date":"old"}', '{"tests":[2],"date":"new"}']
        self.assertEqual(select(changed("base")), {"frontend-images", "frontend-tests"})
        git.side_effect = ["native/source-manifest.json\0", '{"sources":[1]}', '{"sources":[2]}']
        self.assertEqual(select(changed("base")), NATIVE | {"appearance-runtime", "input-preferences"})

    @patch("select_checks.git", return_value="installer/old.ps1\0schemes/tests/new.ps1\0")
    def test_rename_cannot_hide_deleted_product_input(self, git):
        self.assertEqual(select(changed("base")), LIFECYCLE | {"public-upgrade", "input-preferences", "official-scheme"})
        self.assertIn("--no-renames", git.call_args.args)

    @patch("select_checks.subprocess.check_output")
    @patch("select_checks.changed")
    def test_installer_reuse(self, diff, request):
        run = {"id": 7, "head_sha": "same", "conclusion": "failure"}
        def try_reuse(expired=False):
            request.side_effect = [json.dumps({"workflow_runs": [run]}),
                                   json.dumps({"artifacts": [{"workflow_run": {"id": 7}, "expired": expired}]})]
            return previous_installer("owner/repo", "ci/settings-test")
        diff.return_value = {"native/tests/installer/Test-InputPreferences.ps1", "release-manifest.json"}
        self.assertEqual(try_reuse(), run)
        self.assertNotIn("status=success", request.call_args_list[-2].args[0][-1])
        self.assertIsNone(try_reuse(expired=True))
        run["conclusion"] = "cancelled"
        self.assertIsNone(try_reuse())
        run["conclusion"] = None
        request.side_effect = [json.dumps({"workflow_runs": [run]}),
                               json.dumps({"artifacts": [{"workflow_run": {"id": 7}, "expired": False}]}),
                               json.dumps({"artifacts": []})]
        self.assertIsNone(previous_installer("owner/repo", "ci/settings-test", standard=True))
        diff.return_value = {".github/workflows/bundle.yml", "scripts/ci/select_checks.py"}
        self.assertEqual(try_reuse(), run)
        diff.return_value = {"native/tests/appearance/Add-PaintTrace.ps1"}
        self.assertIsNone(try_reuse())
        diff.return_value = {"installer/bundle-inputs.json"}
        self.assertIsNone(try_reuse())
        diff.return_value = {"schemes/config/pc/cn_stellae.schema.yaml"}
        self.assertIsNone(try_reuse())


class InventoryTests(unittest.TestCase):
    def test_sync_only_derived_entries_and_verify_read_only(self):
        from scripts.verify_release import sync_native_inventory
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)
            for sub in ("native", "installer"):
                (root / sub).mkdir()
            (root / "test.ps1").write_bytes(b"test")
            (root / "frontend.patch").write_bytes(b"patch")
            digest = hashlib.sha256(b"patch").hexdigest()
            native = root / "native/source-manifest.json"
            pinned = root / "installer/bundle-inputs.json"
            native.write_text(json.dumps({
                "patches": [{"id": "stellae61052", "path": "frontend.patch", "sha256": "stale"}],
                "tests": [{"path": "test.ps1", "sha256": "stale"}]}))
            pinned.write_text(json.dumps({"external": "fixed", "nativeFrontend": {
                "sourceFiles": {"drawer.cpp": "stale"}}}))
            (root / "native/frontend-source-files.json").write_text(json.dumps({
                "patchSha256": digest, "files": [{"path": "drawer.cpp", "sha256": "current"}]}))
            with self.assertRaises(SystemExit):
                sync_native_inventory(root)
            self.assertIn("stale", native.read_text())
            self.assertEqual(len(sync_native_inventory(root, write=True)), 3)
            self.assertEqual(sync_native_inventory(root), [])
            self.assertEqual(json.loads(pinned.read_bytes())["external"], "fixed")
            (root / "frontend.patch").write_bytes(b"new patch")
            with self.assertRaisesRegex(SystemExit, "patched frontend"):
                sync_native_inventory(root, write=True)


if __name__ == "__main__":
    unittest.main()
