# SPDX-License-Identifier: GPL-3.0-only
"""Send synthetic TSF requests to the official server on an isolated runner."""
import argparse
import json
import os
from pathlib import Path
import re
import runpy

import yaml


def require(condition, message):
    if not condition:
        raise RuntimeError(message)


def check_style(build, response):
    appearance = yaml.safe_load((build / 'weasel.yaml').read_bytes())
    schema = yaml.safe_load((build / 'cn_stellae.schema.yaml').read_bytes())
    settings = appearance['style']
    theme = settings['color_scheme']
    require(theme == settings['color_scheme_dark'] == 'reference_gray', 'Unexpected light/dark theme')
    require(settings['horizontal'] is False and schema['menu']['page_size'] == 6,
            'Expected six vertical candidates')
    palette = appearance['preset_color_schemes'][theme]
    style = next((line[6:] for line in response.splitlines() if line.startswith('style=')), '')
    require(settings['font_face'] in style, 'Server did not send the configured candidate font')
    # Weasel 0.18 serializes ABGR as signed 32-bit values in its text archive.
    colors = {int(token) & 0xffffffff for token in style.split() if re.fullmatch(r'-?\d+', token)}
    for name in ('back_color', 'candidate_text_color', 'hilited_candidate_text_color'):
        require(int(palette[name]) & 0xffffffff in colors, 'Missing server theme color ' + name)
    return dict(theme=theme, font=settings['font_face'], vertical=True,
                pageSize=6, serverPaletteMatched=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--server-pid', type=int, required=True)
    parser.add_argument('--output', required=True, type=Path)
    args = parser.parse_args()
    require(os.getenv('GITHUB_ACTIONS') == 'true' and
            os.getenv('RUNNER_ENVIRONMENT') == 'github-hosted', 'Requires a fresh hosted runner')
    build = Path(os.environ['APPDATA']) / 'Rime' / 'build'
    client_api = runpy.run_path(str(Path(__file__).resolve().parents[1] / 'appearance' / 'Probe-LiveFont.py'))
    with client_api['ProbeClient'](args.server_pid, official=True) as client:
        session, initial = client.request(
            client_api['START'], body='action=session\nsession.client_app=stellae-check.exe\n'
                                      'session.client_type=tsf\n.\n')
        require(session != 0, 'Stock server did not create a session')
        try:
            require('status.schema_id=cn_stellae\n' in initial and 'status.ascii_mode=0\n' in initial,
                    'Fresh session did not start in Stellae Chinese mode')
            report = check_style(build, initial)
            client.request(client_api['FOCUS_IN'], session=session)
            commits = {}
            for text, expected in [('nihao', '你好'), ('zhongguo', '中国'),
                                   ('hangye', '行业'), ('xinye', '兴业'), ('in', '∈')]:
                for key in text:
                    handled, reply = client.request(client_api['KEY'], ord(key), session)
                    require(handled == 1, 'Key not handled in ' + text)
                require('ctx.cand=' in reply and 'ctx.preedit=' in reply, 'Missing candidate page')
                handled, result = client.request(client_api['KEY'], ord(' '), session)
                require(handled == 1 and 'commit=' + expected + '\n' in result,
                        'Unexpected commit for ' + text)
                commits[text] = expected
            report.update(schema='cn_stellae', manuallySelectedSchema=False,
                          commits=commits, physicalKeyboardTested=False)
            args.output.write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n',
                                   encoding='utf-8')
        finally:
            client.request(client_api['END'], session=session)


if __name__ == '__main__':
    main()
