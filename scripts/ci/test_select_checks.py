# SPDX-License-Identifier: GPL-3.0-only
import json
import unittest
from unittest.mock import patch

from select_checks import BUNDLE, FULL, PROFILES, changed, previous_installer, select


class RoutingTests(unittest.TestCase):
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
        self.assertEqual(select(["native/tests/installer/Test-BundleInstaller.ps1"]), BUNDLE)

    def test_fixture_scripts_do_not_need_an_installer(self):
        for case in ("BundleData", "BundleNotices", "BundleSourceLayout", "AppearanceConfig", "DlcNamespace"):
            self.assertEqual(select([f"native/tests/installer/Test-{case}.ps1"]), {"fixtures"})
        self.assertEqual(select(["schemes/scripts/upgrade/DlcNamespace.ps1"]), FULL)

    def test_mixed_push_builds_once(self):
        paths = ["schemes/config/pc/default.yaml", "installer/bundle-inputs.json", "native/tests/package/test_x.py"]
        self.assertEqual(select(paths), FULL)
        self.assertEqual(select(["native/weasel/stellae-61052.patch"]), FULL)
        self.assertEqual(select(["unknown"]), FULL)

    def test_manual_and_release(self):
        self.assertEqual(select(["README.md"], event="workflow_dispatch"), FULL)
        self.assertEqual(select(["README.md"], branch="release/stellae-next"), FULL)

    @patch("select_checks.git")
    def test_native_metadata(self, git):
        git.side_effect = ["native/source-manifest.json\0native/tests/mode-icon/test.cpp\0",
                           '{"tests":[1],"date":"old"}', '{"tests":[2],"date":"new"}']
        self.assertEqual(select(changed("base")), {"frontend-images"})
        git.side_effect = ["native/source-manifest.json\0", '{"sources":[1]}', '{"sources":[2]}']
        self.assertEqual(select(changed("base")), FULL)

    @patch("select_checks.git", return_value="installer/old.ps1\0schemes/tests/new.ps1\0")
    def test_rename_cannot_hide_deleted_product_input(self, git):
        self.assertEqual(select(changed("base")), FULL)
        self.assertIn("--no-renames", git.call_args.args)

    @patch("select_checks.subprocess.check_output")
    @patch("select_checks.changed")
    def test_installer_reuse(self, diff, request):
        run = {"id": 7, "head_sha": "same"}
        def try_reuse(expired=False):
            request.side_effect = [json.dumps({"workflow_runs": [run]}),
                                   json.dumps({"artifacts": [{"workflow_run": {"id": 7}, "expired": expired}]})]
            return previous_installer("owner/repo", "ci/settings-test")
        diff.return_value = {"native/tests/installer/Test-InputPreferences.ps1", "release-manifest.json"}
        self.assertEqual(try_reuse(), run)
        self.assertIsNone(try_reuse(expired=True))
        diff.return_value = {".github/workflows/bundle.yml", "scripts/ci/select_checks.py"}
        self.assertEqual(try_reuse(), run)
        diff.return_value = {"native/tests/appearance/Add-PaintTrace.ps1"}
        self.assertIsNone(try_reuse())
        diff.return_value = {"installer/bundle-inputs.json"}
        self.assertIsNone(try_reuse())
        diff.return_value = {"schemes/config/pc/cn_stellae.schema.yaml"}
        self.assertIsNone(try_reuse())


if __name__ == "__main__":
    unittest.main()
