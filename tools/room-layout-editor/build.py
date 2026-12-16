"""Build an offline editor from current room text files. UTF-8 throughout."""
from pathlib import Path
import json
import re

ROOT = Path(__file__).resolve().parents[2]
SIZES = {'small': (10,5), 'basic': (13,7), 'wide': (21,7), 'tall': (13,11), 'large': (21,11)}
guide = (ROOT / 'docs/reference/31-room-layout-guide.md').read_text(encoding='utf-8')
# Ell-2: the ㄱ/ㄴ rooms' grid (two Basic floors and the wall bands between them); their masks come from ell_drafts.
ELL_SIZE = (29,16)
masks = {p: re.search(r'`'+p+r'` \([^\n]+\)\s+```text\n(.*?)\n```',guide,re.S).group(1).splitlines() for p in SIZES}
draft = ROOT / 'tmp/room-layout-30-drafts.md'
titles = {}
if draft.exists():
    for section in draft.read_text(encoding='utf-8').split('<a id="')[1:]:
        key = section.split('"',1)[0]
        match = re.search(r'## \d+\. (.*?) —',section)
        if match: titles[key] = match.group(1)
rooms=[]
for path in sorted((ROOT / 'game/RoomLayouts').glob('*.room.txt')):
    head, grid = path.read_text(encoding='utf-8-sig').split('grid:',1)
    fields={}
    for line in head.splitlines():
        if not line.strip() or line.lstrip().startswith('//'): continue
        k,v=line.split(':',1); fields[k.strip()]=v.strip()
    rows=grid.strip('\r\n').splitlines()
    rows=[r.rstrip() for r in rows]
    # Spike-Timing: an optional spikes: block after the grid (delay steps per 주기 가시 cell).
    spikes={}
    if 'spikes:' in [r.strip() for r in rows]:
        cut=[r.strip() for r in rows].index('spikes:')
        timing=[r for r in rows[cut+1:] if r]
        rows=[r for r in rows[:cut] if r]
        for r,line in enumerate(timing):
            for c,d in enumerate(line):
                if d not in '.0': spikes[f'{r},{c}']='0123456789ab'.index(d)
    w,h=SIZES.get(fields['profile'],ELL_SIZE if fields['profile'].startswith('ell-') else None)
    assert len(rows)==h and all(len(r)==w for r in rows),path
    # Layout-Wave: wave1~wave6 as {auto} or {entries:[{roles,count,variant?,points?}]}, the editor's room shape.
    waves=[]
    for n in range(1,7):
        text=fields.get(f'wave{n}')
        if text is None: continue
        assert n==len(waves)+1,(path,f'wave{n} after a gap')
        if text.strip()=='auto': waves.append({'auto':True}); continue
        entries=[]
        for raw in text.split(','):
            # Layout-Wave-2: ids[*n][!variant][@5/6]
            body,_,points=raw.strip().partition('@')
            body,_,variant=body.partition('!')
            part,_,count=body.partition('*')
            entry={'roles':[r.strip() for r in part.split('|')],'count':int(count) if count else 1}
            if variant.strip(): entry['variant']=variant.strip()
            if points.strip(): entry['points']=[int(n) for n in points.split('/')]
            entries.append(entry)
        waves.append({'entries':entries})
    # Layout-Roles: roles: 1=melee, 3=rear+lane / exclude: leaper, charging
    roles={}
    for raw in filter(None,(part.strip() for part in fields.get('roles','').split(','))):
        number,_,names=raw.partition('=')
        roles[str(int(number))]=[name.strip() for name in names.split('+')]
    exclude=[part.strip() for part in fields.get('exclude','').split(',') if part.strip()]
    # Layout-Empty: waves: none is a room without enemies.
    # Clear-Chest: clearChest: none is a combat room without a clear chest.
    rooms.append(dict(autoSpawns='spawns' in fields,noEnemies=fields.get('waves')=='none',noClearChest=fields.get('clearChest')=='none',spikes=spikes,roles=roles,exclude=exclude,id=fields['id'],profile=fields['profile'],title=titles.get(fields['id'],fields['id']),note=fields.get('note',''),weight=int(fields.get('weight',100)),difficulty=int(fields.get('difficulty',1 if any(ch not in '.123456789scgd' for ch in ''.join(rows)) else 0)),floors=fields.get('floors',''),waves=waves,grid=rows,source='현재 프로젝트'))
template=(Path(__file__).parent/'editor.html').read_text(encoding='utf-8')
out=ROOT/'tmp/room-layout-editor.html'
out.parent.mkdir(exist_ok=True)
# Layout-Preview: the game art Unity exported (Trickal Fan Game > Tools > Export Room Editor Preview Art). Rooms are
# JPEG, sprites PNG for their transparency.
def preview_art():
    folder=Path(__file__).parent/'preview-art'
    manifest=folder/'manifest.json'
    if not manifest.exists(): return None
    import base64
    data=json.loads(manifest.read_text(encoding='utf-8'))
    art={}
    for group in ('rooms','symbols','pits','spikes','enemies'):
        art[group]={}
        for key,entry in data.get(group,{}).items():
            path=folder/entry['file']
            if path.suffix=='.jpg':
                src='data:image/jpeg;base64,'+base64.b64encode(path.read_bytes()).decode('ascii')
            else:
                src='data:image/png;base64,'+base64.b64encode(path.read_bytes()).decode('ascii')
            art[group][key]=dict(src=src,min=entry['min'],max=entry['max'])
    hive = ROOT / 'game/Assets/Art/Drafts/FairyKingdom/Obstacles/obstacle-beehive.png'
    art['symbols']['H'] = dict(src='data:image/png;base64,' + base64.b64encode(hive.read_bytes()).decode('ascii'),
                               min=[-0.6, -0.5], max=[0.6, 0.7])
    # Drop-1: 호박 ('u') draws a little inside its cell, like FairyKingdomArtworkView.PumpkinWidthScale.
    pumpkin = ROOT / 'game/Assets/Art/Drafts/FairyKingdom/Obstacles/obstacle-pumpkin.png'
    art['symbols']['u'] = dict(src='data:image/png;base64,' + base64.b64encode(pumpkin.read_bytes()).decode('ascii'),
                               min=[-0.6, -0.6], max=[0.6, 0.6])
    return art
art=json.dumps(preview_art()).replace('<','\\u003c')
from ell_drafts import build as build_ell

ell = build_ell()
edited = Path(__file__).with_name('ell-edited.json')
if edited.exists():
    ell['rooms'] = json.loads(edited.read_text(encoding='utf-8'))['rooms']
    assert all(r['profile'] in ell['labels'] for r in ell['rooms'])
# Ell-2: ㄱ/ㄴ rooms in game/RoomLayouts replace the drafts of the same ID; the drafts left over follow them.
files = [r for r in rooms if r['profile'] in ell['labels']]
rooms = [r for r in rooms if r['profile'] not in ell['labels']]
ell['rooms'] = files + [r for r in ell['rooms'] if r['id'] not in {f['id'] for f in files}]

def write_editor(path, data):
    payload = json.dumps(data, ensure_ascii=False).replace('<', r'\u003c')
    path.write_text(template.replace('__ROOM_DATA__', payload).replace('__PREVIEW_ART__', art), encoding='utf-8')
    print(f"Built {path} ({len(data['rooms'])} rooms)")

write_editor(out, dict(ell, rooms=rooms + ell['rooms'], masks={**masks, **ell['masks']}, combined=True))
write_editor(out.with_name('room-layout-ell-editor.html'), ell)
