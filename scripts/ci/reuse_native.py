# SPDX-License-Identifier: GPL-3.0-only
"""Read the native payload and its corresponding engine source from a published release."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
from zipfile import ZipFile

READER = 'data/lua/ui/stellae_bracket_lookup.dll'
ENGINE_SOURCE = 'engine-n01-x64-source.zip'
PROGRAMS = ('StellaeServer.exe', 'StellaeDeployer.exe', 'StellaeSetup.exe', 'stellae.dll',
            'stellaex64.dll', 'rime.dll', 'StellaeSettings.exe', READER)


def read(path):
    return json.loads(path.read_bytes().decode('utf-8-sig'))


def prepare(tag, revision, destination, assets=None):
    if not re.fullmatch(r'v\d{4}\.\d{2}\.\d{2}\.\d+', tag) or not re.fullmatch('[0-9a-f]{40}', revision):
        raise ValueError('Specify a dated release and its repository commit')
    destination.mkdir(parents=True)
    version = tag[1:]
    installer = f'stellae-{version}-installer.exe'
    mini = f'stellae-{version}-mini-installer.exe'
    source = f'stellae-{version}-source.zip'
    if assets is None:
        assets = destination / 'downloads'
        subprocess.run(['gh', 'release', 'download', tag, '--repo', os.environ['GITHUB_REPOSITORY'],
                        '--dir', str(assets), '--pattern', 'SHA256SUMS.txt',
                        '--pattern', source, '--pattern', 'package-manifest.json',
                        '--pattern', installer, '--pattern', mini], check=True)
    if (assets / mini).is_file():
        installer = mini
    names = [installer, source, 'package-manifest.json']
    sums = {name: sha for sha, name in (line.split(None, 1) for line in
            (assets / 'SHA256SUMS.txt').read_text(encoding='ascii').splitlines() if line)}
    for name in names:
        with (assets / name).open('rb') as stream:
            if hashlib.file_digest(stream, 'sha256').hexdigest() != sums[name]:
                raise ValueError('Release asset differs: ' + name)
    package = read(assets / 'package-manifest.json')
    if package['sourceRef'] != revision or package['bundleVersion'] != version:
        raise ValueError('The release manifest does not match the selected tag')
    files = {item['installed_path']: item for item in package['files']}
    subprocess.run(['7z.exe', 'e', str(assets / installer), '-r', '-y', '-bso0', '-o' + str(destination),
                    'server-overlay-verification.json', *(Path(name).name for name in PROGRAMS)], check=True)
    for name in PROGRAMS:
        path = destination / Path(name).name
        if hashlib.sha256(path.read_bytes()).hexdigest() != files[name]['sha256']:
            raise ValueError('Release image differs: ' + name)
    proof = read(destination / 'server-overlay-verification.json')
    build = proof.get('nativeBase', {}).get('buildRef', revision)
    rows = proof['rebuiltImages'] + proof['rebuiltRuntimeEngines']
    if (not proof['passed'] or proof['sourceRef'] != revision
            or {row['installed_path'] for row in rows} != set(PROGRAMS[:-2])
            or any(row['source_ref'] != build or row['sha256'] != files[row['installed_path']]['sha256']
                   for row in rows)):
        raise ValueError('The native image records differ from the published payload')
    with ZipFile(assets / source) as archive:
        engine = archive.read(ENGINE_SOURCE)
    if hashlib.sha256(engine).hexdigest() != proof['rebuiltRuntimeEngines'][0]['corresponding_source_sha256']:
        raise ValueError('Missing corresponding source for the released engine')
    (destination / ENGINE_SOURCE).write_bytes(engine)
    base = dict(tag=tag, releaseRef=revision, buildRef=build)
    (destination / 'native-base.json').write_text(json.dumps(base), encoding='utf-8')
    print(f'Reusing {len(PROGRAMS)} released binaries from {tag}, built at {build}.')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('tag')
    parser.add_argument('revision')
    parser.add_argument('destination', type=Path)
    parser.add_argument('--assets', type=Path, help='Local copy of the published assets')
    prepare(**vars(parser.parse_args()))
