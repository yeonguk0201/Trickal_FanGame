"""Build the 황금 용사 truck defeat timing editor (picture and sound). UTF-8 throughout.

Reads the current Unity values (CrayonHeroTruckDefeatSetup timing, crash frame times and Sounds; the truck cue
files and volumes in CombatSfxSetup), the picture assets the first truck editor exported
(output/crayon-hero-truck-defeat/assets.json, made by scripts/split-truck-defeat-and-erpin-victory.py) and the
truck sounds in game/Assets/Audio/SFX, and writes tmp/truck-defeat-editor.html. Everything is embedded, so the page
works opened straight from disk. Rebuild after changing the Unity values so the page's defaults match the game.

    python tools/truck-defeat-editor/build.py
"""
from pathlib import Path
import base64
import json
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
TEMPLATE = HERE / 'template.html'
ASSETS = ROOT / 'output/crayon-hero-truck-defeat/assets.json'
TRUCK_SETUP = ROOT / 'game/Assets/Editor/CrayonHeroTruckDefeatSetup.cs'
SFX_SETUP = ROOT / 'game/Assets/Editor/CombatSfxSetup.cs'
SFX_ROOT = ROOT / 'game/Assets/Audio/SFX'
OUT = ROOT / 'tmp/truck-defeat-editor.html'

FLOAT = r'(-?\d+(?:\.\d+)?)f?'


def fail(message):
    sys.exit('truck-defeat-editor: ' + message)


def unity_values():
    src = TRUCK_SETUP.read_text(encoding='utf-8')
    consts = {}
    for line in re.findall(r'public const float ([^;]+);', src):
        for name, value in re.findall(r'(\w+)\s*=\s*' + FLOAT, line):
            consts[name] = float(value)
    need = ['WaitSeconds', 'ApproachSeconds', 'ApproachDistance', 'ImpactTravel', 'ExitSeconds', 'ExitDistance',
            'ExitAcceleration', 'WheelFps', 'ShakePeak', 'ShakeSeconds', 'VictoryAfterImpact']
    missing = [n for n in need if n not in consts]
    if missing:
        fail('CrayonHeroTruckDefeatSetup is missing ' + ', '.join(missing))
    m = re.search(r'ImpactSeconds\s*=\s*\{([^}]*)\}', src)
    if not m:
        fail('CrayonHeroTruckDefeatSetup.ImpactSeconds not found')
    impact = [float(v) for v in re.findall(FLOAT, m.group(1))]
    sounds = [dict(cue=c, anchor=a, offset=float(o), clipStart=float(cs), seconds=float(s), fadeOut=float(f),
                   fadeIn=float(fi or 0))
              for c, a, o, cs, s, f, fi in re.findall(
                  r'new\(CombatSfxCue\.(\w+),\s*CrayonHeroTruckDefeat\.SoundAnchor\.(\w+),\s*' +
                  r',\s*'.join([FLOAT] * 4) + r'(?:,\s*' + FLOAT + r')?\)', src)]
    if not sounds:
        fail('CrayonHeroTruckDefeatSetup.Sounds not found')
    return dict(wait=consts['WaitSeconds'], approach=consts['ApproachSeconds'],
                approachDistance=consts['ApproachDistance'], impactTravel=consts['ImpactTravel'],
                exit=consts['ExitSeconds'], exitDistance=consts['ExitDistance'],
                exitAcceleration=consts['ExitAcceleration'], wheelFps=consts['WheelFps'],
                shakePeak=consts['ShakePeak'], shakeSeconds=consts['ShakeSeconds'],
                victoryAfterImpact=consts['VictoryAfterImpact'], impactSeconds=impact, sounds=sounds)


def sound_table(cues):
    src = SFX_SETUP.read_text(encoding='utf-8')
    table = {c: (f, float(v)) for c, f, v in
             re.findall(r'\(CombatSfxCue\.(\w+),\s*"([^"]+)",\s*' + FLOAT, src)}
    out = []
    for cue in cues:
        if cue not in table:
            fail(f'{cue} is not in CombatSfxSetup.Cues')
        file, volume = table[cue]
        path = SFX_ROOT / file
        if not path.exists():
            fail(f'missing sound {path}')
        mime = 'audio/mpeg' if path.suffix.lower() == '.mp3' else 'audio/wav'
        out.append(dict(cue=cue, file=file, volume=volume,
                        src=f'data:{mime};base64,' + base64.b64encode(path.read_bytes()).decode('ascii')))
    return out


def main():
    if not ASSETS.exists():
        fail(f'{ASSETS.relative_to(ROOT)} is missing; run scripts/split-truck-defeat-and-erpin-victory.py first')
    unity = unity_values()
    sounds = sound_table([s['cue'] for s in unity['sounds']])
    unity['volumes'] = {s['cue']: s['volume'] for s in sounds}
    assets = json.loads(ASSETS.read_text(encoding='utf-8'))
    assets['sounds'] = [{k: s[k] for k in ('cue', 'file', 'src')} for s in sounds]
    html = TEMPLATE.read_text(encoding='utf-8')
    for token in ('__ASSETS__', '__UNITY__'):
        if html.count(token) != 1:
            fail(f'template must hold {token} exactly once')
    html = html.replace('__UNITY__', json.dumps(unity, ensure_ascii=False))
    html = html.replace('__ASSETS__', json.dumps(assets, ensure_ascii=False))
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(html, encoding='utf-8')
    print(f'wrote {OUT.relative_to(ROOT)} ({OUT.stat().st_size // 1024} KB, {len(sounds)} sounds)')


if __name__ == '__main__':
    main()
