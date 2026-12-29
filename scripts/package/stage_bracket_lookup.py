"""Install the Stellae-only candidate reader in the versioned shared payload."""
# SPDX-License-Identifier: GPL-3.0-only
import argparse
from hashlib import sha256
import json
from pathlib import Path
import shutil

from apply_frontend_overlays import image_machine
from prepare_bundle import write_json


def stage_lookup(stage, image, revision):
    name = 'lua/ui/stellae_bracket_lookup.dll'
    shared = stage / 'shared-payload'
    inventory_path = shared / 'shared-manifest.json'
    origin_path = stage / 'bundle-provenance.json'
    inventory = json.loads(inventory_path.read_bytes())
    origins = json.loads(origin_path.read_bytes())
    if origins['schemeArchive']['source_ref'] != revision or image_machine(image) != 0x8664:
        raise ValueError('The reader requires the matching x64 Stellae build.')
    target = shared / 'data' / name
    if target.exists() or any(row['path'] == name for row in inventory['files']):
        raise ValueError('The shared profile already contains a bracket reader.')
    shutil.copyfile(image, target)
    digest = sha256(target.read_bytes()).hexdigest()
    inventory['files'].append({'path': name, 'bytes': target.stat().st_size, 'sha256': digest})
    inventory['files'].sort(key=lambda row: row['path'])
    origins['files'].append({'installed_path': 'data/' + name, 'sha256': digest,
                             'source': 'bracketLookup',
                             'source_ref': origins.get('nativeBuildRefs', {}).get('lookup', revision),
                             'corresponding_source': 'native/brackets/BracketLookup.cpp'})
    write_json(inventory_path, inventory)
    write_json(origin_path, origins)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--stage', type=Path, required=True)
    parser.add_argument('--image', type=Path, required=True)
    parser.add_argument('--source-ref', required=True)
    args = parser.parse_args()
    stage_lookup(args.stage, args.image, args.source_ref)
