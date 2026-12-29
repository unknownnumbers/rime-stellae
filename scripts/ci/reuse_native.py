# SPDX-License-Identifier: GPL-3.0-only
"""Extract just the requested components from a published Stellae release."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
from zipfile import ZipFile

READER = 'data/lua/ui/stellae_bracket_lookup.dll'
ENGINE_SOURCE = 'engine-n01-x64-source.zip'
PROGRAMS = {
    'frontend': ('StellaeServer.exe', 'StellaeDeployer.exe', 'StellaeSetup.exe', 'stellae.dll', 'stellaex64.dll'),
    'engine': ('rime.dll',),
    'settings': ('StellaeSettings.exe',),
    'lookup': (READER,),
}
PACKS = {
    'fonts': ('fonts',),
    'vocabulary': ('math', 'physics', 'computer', 'poetry_mini', 'poetry_standard'),
}


def read(path):
    return json.loads(path.read_bytes().decode('utf-8-sig'))


def digest(path):
    with path.open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()


def prepare(tag, revision, destination, assets=None, parts=None, version=None):
    if not re.fullmatch(r'v\d{4}\.\d{2}\.\d{2}\.\d+', tag) or not re.fullmatch('[0-9a-f]{40}', revision):
        raise ValueError('Specify a dated release and its repository commit')
    requested = set(parts if parts is not None else PROGRAMS)
    if not requested or requested - PROGRAMS.keys() - PACKS.keys():
        raise ValueError('Unknown or empty component selection')
    native = requested & PROGRAMS.keys()
    destination.mkdir(parents=True, exist_ok=True)
    old = tag[1:]
    version = version or old
    if not re.fullmatch(r'\d{4}\.\d{2}\.\d{2}\.\d+', version):
        raise ValueError('Invalid package version')
    mini = f'stellae-{old}-mini-installer.exe'
    legacy = f'stellae-{old}-installer.exe'
    source = f'stellae-{old}-source.zip'
    archives = {f'stellae-dlc-{item}-{old}.zip': f'stellae-dlc-{item}-{version}.zip'
                for group in requested & PACKS.keys() for item in PACKS[group]}
    names = ['package-manifest.json', *archives]
    if 'engine' in native:
        names.append(source)
    if assets is None:
        assets = destination / 'downloads'
        patterns = [*names, 'SHA256SUMS.txt'] + ([mini, legacy] if native else [])
        subprocess.run(['gh', 'release', 'download', tag, '--repo', os.environ['GITHUB_REPOSITORY'],
                        '--dir', str(assets), *(arg for item in patterns for arg in ('--pattern', item))],
                       check=True)
    if native:
        installer = mini if (assets / mini).is_file() else legacy
        names.append(installer)
    sums = {name.strip(): sha for sha, name in (line.split(None, 1) for line in
            (assets / 'SHA256SUMS.txt').read_text(encoding='ascii').splitlines() if line)}
    for name in names:
        if digest(assets / name) != sums[name]:
            raise ValueError('Release asset differs: ' + name)
    package = read(assets / 'package-manifest.json')
    if package['sourceRef'] != revision or package['bundleVersion'] != old:
        raise ValueError('The release manifest does not match the selected tag')
    for name, new in archives.items():
        with (assets / name).open('rb') as src, (destination / new).open('wb') as dst:
            shutil.copyfileobj(src, dst, 1024 * 1024)
        print(f'{name} -> {new}')
    if not native:
        return

    files = {item['installed_path']: item for item in package['files']}
    images = [name for group in sorted(native) for name in PROGRAMS[group]]
    subprocess.run(['7z.exe', 'e', str(assets / installer), '-r', '-y', '-bso0', '-o' + str(destination),
                    'server-overlay-verification.json', *(Path(name).name for name in images)], check=True)
    proof = read(destination / 'server-overlay-verification.json')
    if not proof['passed'] or proof['sourceRef'] != revision:
        raise ValueError('The released native image record does not match the selected tag')
    rows = {r['installed_path']: r for r in proof['rebuiltImages'] + proof['rebuiltRuntimeEngines']}
    # Before component-level reuse, the whole payload shared a single build revision.
    default = (proof.get('nativeBase') or {}).get('buildRef', revision)
    refs = {k: proof.get('nativeBuildRefs', {}).get(k, default) for k in sorted(native)}
    for group, ref in refs.items():
        if not re.fullmatch('[0-9a-f]{40}', ref):
            raise ValueError('Invalid build revision: ' + group)
        for name in PROGRAMS[group]:
            sha = files[name]['sha256']
            if digest(destination / Path(name).name) != sha:
                raise ValueError('Release image differs: ' + name)
            if group in ('frontend', 'engine') and (rows[name]['source_ref'] != ref or rows[name]['sha256'] != sha):
                raise ValueError('The image build record differs: ' + name)
    if 'engine' in native:
        with ZipFile(assets / source) as archive:
            engine = archive.read(ENGINE_SOURCE)
        if hashlib.sha256(engine).hexdigest() != rows['rime.dll']['corresponding_source_sha256']:
            raise ValueError('Missing corresponding source for the released engine')
        (destination / ENGINE_SOURCE).write_bytes(engine)
    base = dict(tag=tag, releaseRef=revision, components=refs)
    if len(set(refs.values())) == 1 and native == PROGRAMS.keys():
        base['buildRef'] = next(iter(refs.values()))
    (destination / 'native-base.json').write_text(json.dumps(base), encoding='utf-8')
    print(f'Reusing {", ".join(refs)} from {tag}.')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('tag')
    parser.add_argument('revision')
    parser.add_argument('destination', type=Path)
    parser.add_argument('--assets', type=Path, help='Local copy of the published assets')
    parser.add_argument('--parts', nargs='+', choices=[*PROGRAMS, *PACKS])
    parser.add_argument('--version')
    prepare(**vars(parser.parse_args()))
