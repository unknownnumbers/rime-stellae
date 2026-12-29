# SPDX-License-Identifier: GPL-3.0-only
"""Select the checks and packaging inputs needed by a push or release."""
import json
import os
import re
from pathlib import Path
import subprocess
from urllib.parse import urlencode

GENERATED = {"release-manifest.json", "licenses/file-licenses.json"}
GENERATED |= {"schemes/" + path for path in GENERATED}
INSTALLED = {"settings-center", "input-preferences", "appearance-runtime", "public-upgrade"}
BUNDLE = {"frontend-images", "runtime-engines", "bundle"}
PROFILES = {"stellae-scheme", "official-scheme"}
NATIVE = BUNDLE | {"compatibility-client", "frontend-tests", "deployment", "bundled-scheme"}
LIFECYCLE = BUNDLE | {"installer-lifecycle", "fixtures", "learning", "bundled-scheme"}
FULL = NATIVE | LIFECYCLE | INSTALLED | {"official-scheme", "base-data", "vocabulary", "upgrade-history"}
# Versions supported by Test-PublicUpgrade.ps1, in release order.
PREDECESSORS = (
    "2026.11.24.1", "2026.11.27.3", "2026.12.02.1", "2026.12.08.2", "2026.12.10.1",
    "2026.12.13.1", "2026.12.20.1", "2026.12.21.1", "2026.12.24.1", "2026.12.26.2",
)
FIXTURES = {"BundleData", "BundleNotices", "BundleSourceLayout", "AppearanceConfig", "DlcNamespace"}
FIXTURE_TESTS = {f"native/tests/installer/Test-{case}.ps1" for case in FIXTURES}


def checks_for(path):
    if path in GENERATED or path.endswith(".md"):
        return set()
    if path.startswith(".github/workflows/"):
        return set()
    if path == "scripts/ci/reuse_native.py":
        return BUNDLE | {"bundled-scheme"}
    if path == "scripts/ci/Test-StellaeScheme.ps1":
        return {"stellae-scheme"}
    if path == "scripts/ci/Test-InstallerFixtures.ps1" or path in FIXTURE_TESTS:
        return {"fixtures"}
    if path.startswith("scripts/ci/installer-input/"):
        return {"settings-center"}  # Exercise the shared download on a fresh runner.
    if path.startswith("scripts/ci/"):
        return set()
    if path.startswith("schemes/scripts/upgrade/"):
        return BUNDLE | {"public-upgrade", "learning" if "LearningStore" in path else "fixtures"}
    if path.startswith("schemes/"):
        if path.startswith(("schemes/tests/schemes/Test-DlcProfile.", "schemes/tests/schemes/DlcSpelling.",
                            "schemes/tests/schemes/Test-DlcSpelling.")):
            return set()  # The quick job exercises the shared spelling helper.
        if path.startswith(("schemes/config/official-weasel/", "schemes/tests/schemes/Test-Official")):
            return {"official-scheme"}
        if path.startswith("schemes/tests/data/"):
            return {"data"}
        if path.startswith(("schemes/dlc/", "schemes/scripts/data/dlc_", "schemes/scripts/build_dlc.",
                            "schemes/scripts/data/build_dlc_", "schemes/scripts/data/poetry_cleaner.",
                            "schemes/scripts/data/rebuild_poetry_", "schemes/scripts/data/rebuild_terminology_")):
            return {"vocabulary"}
        if path.startswith(("schemes/sources/", "schemes/scripts/data/")):
            return PROFILES | {"base-data"}
        if path.startswith("schemes/native/"):
            return NATIVE
        return PROFILES
    if path.startswith("native/tests/"):
        if path.startswith("native/tests/package/"):
            return {"package"}
        if path.startswith(("native/tests/installer/Test-Official", "native/tests/installer/Probe-Official")):
            return {"official-scheme"}
        if path == "native/tests/installer/Test-ConfigDeployment.ps1":
            return {"runtime-engines", "deployment"}
        if path.startswith(("native/tests/installer/Test-SettingsCenter.", "native/tests/installer/Settings")):
            return {"settings-center"}
        if path == "native/tests/installer/Test-InputPreferences.ps1":
            return {"input-preferences"}
        if path.startswith(("native/tests/appearance/", "native/tests/settings/")):
            return {"appearance-runtime"}
        if path.startswith("native/tests/installer/Test-PublicUpgrade"):
            return {"public-upgrade"}
        if path == "native/tests/installer/Test-LearningStore.ps1":
            return BUNDLE | {"learning"}
        if path.startswith("native/tests/installer/"):
            return LIFECYCLE
        if path.startswith("native/tests/key-pairing/"):
            return {"frontend-images", "runtime-engines", "compatibility-client"}
        return {"frontend-images", "frontend-tests"}
    if path.startswith("scripts/settings/"):
        checks = BUNDLE | {"settings-center"}
        if path.endswith(("/InputPage.cs", "/Platform.cs")):
            checks.add("input-preferences")
        if path.endswith(("/ToolsPages.cs", "/ScriptFonts.cs")):
            checks.add("appearance-runtime")
        return checks
    if path.startswith(("scripts/fonts/kai/", "scripts/fonts/build_font_pack.")):
        return BUNDLE | {"fixtures"}
    if path in {"scripts/fonts/extra-fonts.tsv", "scripts/fonts/collection-members.tsv",
                "scripts/fonts/CandidateFontNative.cs"}:
        return BUNDLE | {"settings-center", "fixtures"}
    if path.startswith("installer/script-fonts/"):
        return BUNDLE | {"settings-center", "appearance-runtime", "fixtures"}
    if path.startswith(("scripts/fonts/", "installer/default-fonts/", "installer/AppearanceConfig.",
                        "installer/default.yaml")):
        return BUNDLE | {"appearance-runtime", "fixtures"}
    if path.startswith(("installer/migrations/", "installer/BundleData.")):
        return BUNDLE | {"public-upgrade", "fixtures", "learning"}
    if path == "installer/bundle-inputs.json":
        return NATIVE
    if path.startswith("installer/"):
        return LIFECYCLE | {"public-upgrade", "input-preferences"}
    if path.startswith(("native/", "scripts/native/")):
        if path.startswith(("native/engine/", "native/brackets/", "scripts/native/Build-Engine.",
                            "scripts/native/Build-BracketLookup.")):
            return BUNDLE | {"deployment", "bundled-scheme", "compatibility-client"}
        return NATIVE | {"appearance-runtime", "input-preferences"}
    if path.startswith("scripts/package/"):
        return BUNDLE | {"fixtures"}
    return {"package"}  # Other source and license changes still check package boundaries.


def normalize(checks):
    if "bundle" in checks:
        if "stellae-scheme" in checks:
            checks.remove("stellae-scheme")
            checks.add("bundled-scheme")  # Use the newly built N01 once.
        checks.discard("package")  # Already checked by the installer build.
    if checks & {"base-data", "vocabulary"}:
        checks.discard("data")
    return checks


def select(paths):
    checks = set()
    for path in paths:
        checks.update(checks_for(path))
    return normalize(checks)


def upgrades(jobs):
    versions = PREDECESSORS if "upgrade-history" in jobs else PREDECESSORS[-1:]
    rows = [{"configuration": "Personal", "previous": version} for version in versions]
    if "upgrade-history" in jobs:
        rows.append({"configuration": "ProductCopy", "previous": PREDECESSORS[0]})
    return rows


def git(*args):
    return subprocess.check_output(["git", *args], text=True, encoding="utf-8")


def native_inputs(ref):
    inputs = json.loads(git("show", ref + ":native/source-manifest.json"))
    inputs.pop("tests", None)
    inputs.pop("date", None)
    return inputs


def bundle_inputs(ref):
    inputs = json.loads(git("show", ref + ":installer/bundle-inputs.json"))
    inputs.pop("bundleVersion", None)
    inputs.get("schemes", {}).pop("version", None)
    return inputs


def changed(base, head="HEAD"):
    # Treat a rename as a deletion and an addition, including across product/test paths.
    files = set(git("diff", "--no-renames", "--name-only", "-z", base, head).split("\0")) - {""}
    if "native/source-manifest.json" in files and native_inputs(base) == native_inputs(head):
        files.remove("native/source-manifest.json")
    return files


def compare(base, head="HEAD"):
    paths = changed(base, head)
    if "native/source-manifest.json" in paths:
        # Changes to engine-only records must not trigger frontend tests.
        components = native_changes(native_inputs(base), native_inputs(head))
        if components == {"engine"}:
            paths.remove("native/source-manifest.json")
            paths.add("native/engine/")
    if "installer/install.nsi" in paths:
        # Font payload entries only. Changes to installer logic still select lifecycle tests.
        patch = git("diff", "-U0", base, head, "--", "installer/install.nsi")
        lines = [s[1:].strip() for s in patch.splitlines()
                 if s.startswith(("+", "-")) and not s.startswith(("+++ ", "--- "))]
        if lines and all(re.fullmatch(
                r'(?:File /r "script-fonts\\\*"|(?:SetOutPath|RMDir) "\$(?:R1|INSTDIR)\\script-fonts"'
                r'|Delete "\$(?:R1|INSTDIR)\\script-fonts\\[\w.-]+")', s) for s in lines):
            paths.remove("installer/install.nsi")
            paths.add("installer/script-fonts/")
    if "installer/bundle-inputs.json" in paths:
        old, new = bundle_inputs(base), bundle_inputs(head)
        keys = {k for k in old.keys() | new.keys() if old.get(k) != new.get(k)}
        if not keys:
            # A version bump requests fresh distributables without widening the test plan.
            paths.remove("installer/bundle-inputs.json")
            return normalize(select(paths) | BUNDLE)
        if keys <= {"nativeEngines", "previousRuntimeBuild"}:
            paths.remove("installer/bundle-inputs.json")
            paths.add("native/engine/")
    return select(paths)


def installer_input(path):
    # The traced server is part of the reusable input alongside the real installer.
    if path.startswith(("native/tests/appearance/Add-PaintTrace.", "native/tests/appearance/PaintTrace.")):
        return True
    if path in GENERATED or path.startswith(".github/workflows/") or path.endswith(".md"):
        return False
    return not path.startswith(("native/tests/", "schemes/tests/", "scripts/ci/"))


def previous_installer(repo, branch, standard=False, trace=False, lifecycle=False):
    """Use a verified test artifact from this branch, independent of downstream test results."""
    def api(endpoint):
        return json.loads(subprocess.check_output(["gh", "api", f"repos/{repo}/actions/{endpoint}"]))

    params = urlencode(dict(branch=branch, event="push", per_page=30))
    runs = api("workflows/bundle.yml/runs?" + params)["workflow_runs"]
    # The workflow only uploads these inputs after validating the packaged binaries.
    # A test-only fix can consume the same installer while unrelated tests are running.
    def available_runs(name):
        artifacts = api(f"artifacts?name={name}&per_page=50")["artifacts"]
        return {item["workflow_run"]["id"] for item in artifacts if not item["expired"]}

    available = available_runs("appearance-test-input")
    if standard:
        available &= available_runs("standard-test-input")
    if trace:
        available &= available_runs("appearance-test-server")
    if lifecycle:
        available &= available_runs("lifecycle-test-input")
    for run in runs:
        if run["id"] not in available or run.get("conclusion") == "cancelled":
            continue
        ref = run["head_sha"]
        if any(installer_input(path) for path in changed(ref)):
            return None
        return run
    return None


def previous_build(env, jobs=None, parts=None):
    """Resume a release after correcting the packaging inventory, without recompiling."""
    ref, branch = env.get("BEFORE"), env["GITHUB_REF_NAME"]
    if (not branch.startswith("release/stellae-") or not ref or ref == "0" * 40
            or env["GITHUB_EVENT_NAME"] != "push" or ref != git("rev-parse", "HEAD^").strip()):
        return None
    paths = changed(ref)
    if not paths <= {"installer/bundle-inputs.json", "release-manifest.json", ".github/workflows/bundle.yml",
                     "scripts/ci/select_checks.py", "scripts/ci/test_select_checks.py", "scripts/verify_release.py"}:
        return None

    def inputs(revision):
        spec = json.loads(git("show", revision + ":installer/bundle-inputs.json"))
        spec["nativeFrontend"].pop("sourceFiles")
        # Compare the actual compile and compatibility jobs as well as the source tree.
        recipe = git("show", revision + ":.github/workflows/bundle.yml")
        return spec, recipe[recipe.index("\n  runtime-engines:"):recipe.index("\n  official-scheme:")]

    if inputs(ref) != inputs("HEAD"):
        return None
    repo = env["GITHUB_REPOSITORY"]

    def api(path):
        return json.loads(subprocess.check_output(["gh", "api", f"repos/{repo}/actions/{path}"]))

    query = urlencode(dict(head_sha=ref, branch=branch, event="push", status="completed"))
    for run in api("workflows/bundle.yml/runs?" + query)["workflow_runs"]:
        results = api(f"runs/{run['id']}/jobs?per_page=100")["jobs"]
        passed = {job["name"] for job in results if job["conclusion"] == "success"}
        required = {"Select checks and test scripts"}
        wanted = set()
        if not jobs or "frontend-images" in jobs:
            required.update("Build frontend and application compatibility clients (" + arch + ")"
                            for arch in ("x86", "x64"))
            wanted.update({"frontend-images-x86", "frontend-images-x64"})
        if not jobs or "runtime-engines" in jobs:
            required.add("runtime-engines (x64, x64, engine-n01)")
            wanted.add("bundle-runtime-x64")
        if not jobs or "compatibility-client" in jobs:
            required.add("compatibility-client")
        if not jobs or "appearance-runtime" in jobs:
            wanted.add("appearance-test-server")
        if not parts or "vocabulary" not in parts:
            required.add("vocabulary / modules")
            wanted.add("stellae-vocabulary-" + inputs(ref)[0]["bundleVersion"])
        if required <= passed:
            artifacts = api(f"runs/{run['id']}/artifacts")["artifacts"]
            names = {item["name"] for item in artifacts if not item["expired"]}
            if wanted <= names:
                return run
    return None


def latest_tag(repo):
    return subprocess.check_output(["gh", "api", f"repos/{repo}/releases/latest",
                                    "--jq", ".tag_name"], text=True).strip()


COMPONENTS = {"frontend", "engine", "lookup", "settings", "vocabulary", "fonts"}
NATIVE_COMPONENTS = COMPONENTS - {"vocabulary", "fonts"}


def native_changes(old, new):
    """Avoid coupling a Weasel patch to N01 through their shared inventory."""
    result = set()
    for key in old.keys() | new.keys():
        left, right = old.get(key), new.get(key)
        if left == right:
            continue
        if key in {"patches", "assets", "variants", "sources"}:
            if key in {"patches", "assets"}:
                left, right = ({row["id"]: row for row in items} for items in (left, right))
            for name in left.keys() | right.keys():
                if left.get(name) == right.get(name):
                    continue
                if name in {"stellae61052", "weasel", "stellae-61052", "boost", "deps-x64", "deps-x86"}:
                    result.add("frontend")
                elif name in {"engine-n01", "coreN01", "luaN01", "librime119", "librimeLua119",
                              "luaThirdparty119", "octagram119", "predict", "boost-1.92", "deps-1.19-x64"}:
                    result.add("engine")
                else:
                    result.update({"frontend", "engine"})
        elif key == "enginePlugins":
            result.add("engine")
        elif key not in {"tests", "date"}:
            result.update({"frontend", "engine"})
    return result


def changed_components(paths, revision):
    result = set()
    for p in paths:
        if p.endswith(".md") and not p.startswith("scripts/fonts/kai/"):
            continue
        if p == "native/source-manifest.json":
            result.update(native_changes(native_inputs(revision), native_inputs("HEAD")))
        elif p == "installer/bundle-inputs.json":
            old, new = bundle_inputs(revision), bundle_inputs("HEAD")
            for key in old.keys() | new.keys():
                if old.get(key) == new.get(key):
                    continue
                if key in {"nativeEngines", "previousRuntimeBuild"}:
                    result.add("engine")
                elif key in {"frontendVersion", "nativeFrontend", "frontendInstaller", "frontendSources"}:
                    result.add("frontend")
                elif key == "offlineSettings":
                    result.add("settings")
                elif key not in {"schemes", "indexedMath", "sevenZipSources"}:
                    result.update(NATIVE_COMPONENTS)
        elif p.startswith(("native/tests/", "scripts/native/Test-")):
            continue
        elif p.startswith(("native/engine/", "scripts/native/Build-Engine.")):
            result.add("engine")
        elif p.startswith(("native/brackets/", "scripts/native/Build-BracketLookup.")):
            result.add("lookup")
        elif p.startswith(("native/weasel/", "native/frontend-", "scripts/native/Build-Frontend",
                           "scripts/native/Build-Weasel.", "scripts/native/Build-ServerNotification.")):
            result.add("frontend")
        elif p.startswith(("native/", "scripts/native/", "schemes/native/")):
            result.update({"frontend", "engine"})
        elif p.startswith("scripts/settings/") or p == "scripts/fonts/CandidateFontNative.cs":
            result.add("settings")
        elif p == "assets/icon/star-core.ico":
            result.update({"frontend", "settings"})
        elif p in {"scripts/fonts/extra-fonts.tsv", "scripts/fonts/collection-members.tsv"}:
            result.update({"fonts", "settings"})
        elif p.startswith(("scripts/fonts/kai/", "scripts/fonts/build_font_pack.", "installer/script-fonts/")):
            result.add("fonts")
        elif p.startswith(("schemes/dlc/", "schemes/scripts/build_dlc.", "schemes/scripts/data/")):
            result.add("vocabulary")
    if "engine" in result:
        result.add("lookup")  # The reader links against the selected engine's API.
    return result


def release_parts(jobs, base, repo):
    if "bundle" not in jobs or base == "full":
        return "", "", set()
    tag = base[10:] if base.startswith("refs/tags/") else latest_tag(repo)
    if not re.fullmatch(r"v\d{4}\.\d{2}\.\d{2}\.\d+", tag):
        return "", "", set()
    revision = git("rev-parse", "refs/tags/" + tag + "^{commit}").strip()
    if git("merge-base", revision, "HEAD").strip() != revision:
        return "", "", set()
    parts = COMPONENTS - changed_components(changed(revision), revision)
    if jobs & {"frontend-tests", "appearance-runtime"}:
        # The instrumented server is never distributed with a release.
        parts.discard("frontend")
    if "vocabulary" in jobs:
        parts.discard("vocabulary")
    if tuple(map(int, tag[1:].split("."))) < (2026, 12, 29, 1):
        parts -= {"vocabulary", "fonts"}  # Older releases lack the separate offline packs.
    return tag, revision, parts


def retry_checks(env, base):
    """Test-only pushes can follow a failed release build without replacing its binaries."""
    if base == "full" or env.get("GITHUB_EVENT_NAME") != "push":
        return set()
    previous = env.get("BEFORE")
    if not previous or previous == "0" * 40:
        return set()
    paths = changed(previous)
    if not paths or any(installer_input(p) for p in paths):
        return set()
    tests = select(paths)
    if tests <= INSTALLED:
        return tests
    if paths - GENERATED == {"native/tests/installer/Test-BundleInstaller.ps1"}:
        return {"installer-lifecycle"}
    return set()


def plan(env):
    branch = env["GITHUB_REF_NAME"]
    if env.get("CHECK_SCOPE") == "full" or branch.startswith("release/stellae-major-"):
        return FULL.copy(), "full"
    if env["GITHUB_EVENT_NAME"] == "push" and branch.startswith("ci/"):
        base = env.get("BEFORE")
        if not base or base == "0" * 40:
            base = git("merge-base", "origin/main", "HEAD").strip()
    else:
        # A release must cover all commits since publication, even on a later push.
        repo = env["GITHUB_REPOSITORY"]
        tag = latest_tag(repo)
        base = "refs/tags/" + tag
        subprocess.run(["git", "merge-base", "--is-ancestor", base, "HEAD"], check=True)
    return compare(base), base


def main():
    env = os.environ
    branch = env["GITHUB_REF_NAME"]
    jobs, base = plan(env)
    reuse = None
    retry = retry_checks(env, base)
    if retry or (jobs & INSTALLED and "bundle" not in jobs):
        targets = retry or jobs
        try:
            reuse = previous_installer(env["GITHUB_REPOSITORY"], branch, "settings-center" in targets,
                                       "appearance-runtime" in targets, "installer-lifecycle" in targets)
        except subprocess.CalledProcessError:
            print("Installer unavailable. Building the required inputs.")
        if reuse and retry:
            jobs = retry
            base = reuse["head_sha"]
        elif not reuse:
            jobs = normalize(jobs | BUNDLE)

    tag, revision, parts = release_parts(jobs, base, env["GITHUB_REPOSITORY"])
    if "frontend" in parts:
        jobs.discard("frontend-images")
    if "engine" in parts:
        jobs.discard("runtime-engines")
    built = None
    if base != "full" and "bundle" in jobs and jobs & {"frontend-images", "runtime-engines"}:
        built = previous_build(env, jobs, parts)
        if built:
            jobs -= {"frontend-images", "runtime-engines", "compatibility-client", "frontend-tests"}
    native = sorted(parts & NATIVE_COMPONENTS)
    packs = sorted(parts - NATIVE_COMPONENTS)
    output = {
        "native": json.dumps(native),
        "packs": json.dumps(packs),
        "trace": str("appearance-runtime" in jobs).lower(),
        "built-run": built["id"] if built else "",
        "built-ref": built["head_sha"] if built else env["GITHUB_SHA"],
        "native-tag": tag,
        "native-ref": revision,
        "jobs": json.dumps(sorted(jobs)),
        "installed": str(bool(jobs & (INSTALLED | {"installer-lifecycle"}))).lower(),
        "upgrades": json.dumps(upgrades(jobs)),
        "run": reuse["id"] if reuse else "",
        "revision": reuse["head_sha"] if reuse else env["GITHUB_SHA"],
    }
    with open(env["GITHUB_OUTPUT"], "a") as dest:
        for key, value in output.items():
            print(f"{key}={value}", file=dest)
    summary = ("Full suite" if base == "full" else f"Changes since `{base}`") + ".\n\n"
    summary += "Script checks and exact spelling tests.\n\n"
    summary += "Additional jobs: " + (", ".join(sorted(jobs)) or "none") + "."
    if parts:
        summary += f"\n\nReuse from {tag}: " + ", ".join(sorted(parts)) + "."
    if "bundle" in jobs and not built:
        summary += "\n\nNew inputs: " + (", ".join(sorted(COMPONENTS - parts)) or "none") + "."
    if reuse:
        summary += f"\n\nInstaller from [run {reuse['id']}]({reuse['html_url']})."
    if built:
        summary += f"\n\nVerified build inputs from [run {built['id']}]({built['html_url']})."
    print(summary)
    with open(env["GITHUB_STEP_SUMMARY"], "a") as dest:
        print(summary, file=dest)


if __name__ == "__main__":
    main()
