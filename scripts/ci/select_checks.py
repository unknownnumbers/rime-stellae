# SPDX-License-Identifier: GPL-3.0-only
"""Choose checks for a test-branch push. Releases and manual builds stay complete."""
import json
import os
from pathlib import Path
import subprocess
from urllib.parse import urlencode

GENERATED = {"release-manifest.json", "licenses/file-licenses.json"}
GENERATED |= {"schemes/" + path for path in GENERATED}
INSTALLED = {"settings-center", "input-preferences", "appearance-runtime", "public-upgrade"}
BUNDLE = {"frontend-images", "runtime-engines", "compatibility-client", "official-scheme", "bundle"}
FULL = BUNDLE | INSTALLED
PROFILES = {"stellae-scheme", "official-scheme"}
FIXTURES = {"BundleData", "BundleNotices", "BundleSourceLayout", "AppearanceConfig", "DlcNamespace"}
FIXTURE_TESTS = {f"native/tests/installer/Test-{case}.ps1" for case in FIXTURES}


def checks_for(path):
    if path in GENERATED or path.endswith(".md"):
        return set()
    if path == ".github/workflows/bundle.yml":
        return PROFILES
    if path == "scripts/ci/Test-StellaeScheme.ps1":
        return {"stellae-scheme"}
    if path == "scripts/ci/Test-InstallerFixtures.ps1" or path in FIXTURE_TESTS:
        return {"fixtures"}
    if path.startswith("scripts/ci/installer-input/"):
        return {"settings-center"}  # Exercise the shared download on a fresh runner.
    if path.startswith("scripts/ci/"):
        return set()
    if path.startswith("schemes/scripts/upgrade/"):
        return FULL
    if path.startswith("schemes/"):
        if path.startswith(("schemes/tests/schemes/Test-DlcProfile.", "schemes/tests/schemes/DlcSpelling.",
                            "schemes/tests/schemes/Test-DlcSpelling.")):
            return set()  # The quick job exercises the shared spelling helper.
        if path.startswith(("schemes/config/official-weasel/", "schemes/tests/schemes/Test-Official")):
            return {"official-scheme"}
        if path.startswith(("schemes/tests/data/", "schemes/dlc/", "schemes/scripts/data/dlc_",
                            "schemes/scripts/build_dlc.", "schemes/scripts/data/poetry_cleaner.")):
            return {"data"}
        if path.startswith(("schemes/sources/", "schemes/scripts/data/")):
            return PROFILES | {"data"}
        if path.startswith(("schemes/config/", "schemes/scripts/", "schemes/tests/")):
            return PROFILES
        return FULL  # Native patches and unclassified inputs need a source build.
    if path.startswith("native/tests/"):
        if path.startswith("native/tests/package/"):
            return {"package"}
        if path == "native/tests/installer/Test-OfficialWeasel.ps1":
            return {"official-scheme"}
        if path == "native/tests/installer/Test-ConfigDeployment.ps1":
            return {"runtime-engines"}
        if path.startswith(("native/tests/installer/Test-SettingsCenter.", "native/tests/installer/Settings")):
            return {"settings-center"}
        if path == "native/tests/installer/Test-InputPreferences.ps1":
            return {"input-preferences"}
        if path.startswith(("native/tests/appearance/Test-LiveFont.", "native/tests/settings/")):
            return {"appearance-runtime"}
        if path.startswith("native/tests/installer/Test-PublicUpgrade"):
            return {"public-upgrade"}
        if path.startswith("native/tests/installer/"):
            return BUNDLE
        if path.startswith("native/tests/key-pairing/"):
            return {"frontend-images", "runtime-engines", "compatibility-client"}
        return {"frontend-images"}
    return FULL


def select(paths, event="push", branch="ci/settings-test"):
    if event != "push" or not branch.startswith("ci/"):
        return FULL.copy()
    checks = set()
    for path in paths:
        checks.update(checks_for(path))
    if "bundle" in checks:
        checks.discard("stellae-scheme")  # Covered by the fresh N01 in bundle.
        checks -= {"package", "fixtures"}
    return checks


def git(*args):
    return subprocess.check_output(["git", *args], text=True, encoding="utf-8")


def native_inputs(ref):
    inputs = json.loads(git("show", ref + ":native/source-manifest.json"))
    inputs.pop("tests", None)
    inputs.pop("date", None)
    return inputs


def changed(base, head="HEAD"):
    # Treat a rename as a deletion and an addition, including across product/test paths.
    files = set(git("diff", "--no-renames", "--name-only", "-z", base, head).split("\0")) - {""}
    if "native/source-manifest.json" in files and native_inputs(base) == native_inputs(head):
        files.remove("native/source-manifest.json")
    return files


def installer_input(path):
    # The traced server is part of the reusable input alongside the real installer.
    if path == "native/tests/appearance/Add-PaintTrace.ps1":
        return True
    if path in GENERATED or path == ".github/workflows/bundle.yml" or path.endswith(".md"):
        return False
    return not path.startswith(("native/tests/", "schemes/tests/", "scripts/ci/"))


def previous_installer(repo, branch):
    """Reuse only a successful push on this branch with unchanged installer inputs."""
    def api(endpoint):
        return json.loads(subprocess.check_output(["gh", "api", f"repos/{repo}/actions/{endpoint}"]))

    params = urlencode(dict(branch=branch, event="push", status="success", per_page=30))
    runs = api("workflows/bundle.yml/runs?" + params)["workflow_runs"]
    artifacts = api("artifacts?name=appearance-test-input&per_page=50")["artifacts"]
    available = {item["workflow_run"]["id"] for item in artifacts if not item["expired"]}
    for run in runs:
        if run["id"] not in available:
            continue
        ref = run["head_sha"]
        if any(installer_input(path) for path in changed(ref)):
            return None
        return run
    return None


def main():
    env = os.environ
    branch, event = env["GITHUB_REF_NAME"], env["GITHUB_EVENT_NAME"]
    before = env.get("BEFORE")
    paths = set()
    if event == "push" and branch.startswith("ci/"):
        try:
            if not before or before == "0" * 40:
                before = git("merge-base", "origin/main", "HEAD").strip()
            paths = changed(before)
            jobs = select(paths, event, branch)
        except subprocess.CalledProcessError:
            print("No comparable base revision. Using the complete build.")
            jobs = FULL.copy()
    else:
        jobs = FULL.copy()

    reuse = None
    if jobs & INSTALLED and "bundle" not in jobs:
        try:
            reuse = previous_installer(env["GITHUB_REPOSITORY"], branch)
        except subprocess.CalledProcessError:
            print("Installer unavailable. Building the required inputs.")
        if not reuse:
            jobs |= BUNDLE
            jobs -= {"stellae-scheme", "package", "fixtures"}

    output = {"jobs": json.dumps(sorted(jobs)), "run": reuse["id"] if reuse else "",
              "revision": reuse["head_sha"] if reuse else env["GITHUB_SHA"]}
    with open(env["GITHUB_OUTPUT"], "a") as dest:
        for key, value in output.items():
            print(f"{key}={value}", file=dest)
    summary = "Always run script checks and exact spelling tests.\n\n"
    summary += "Additional jobs: " + (", ".join(sorted(jobs)) or "none") + "."
    if reuse:
        summary += f"\n\nInstaller from [run {reuse['id']}]({reuse['html_url']})."
    print(summary)
    with open(env["GITHUB_STEP_SUMMARY"], "a") as dest:
        print(summary, file=dest)


if __name__ == "__main__":
    main()
