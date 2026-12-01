"""Write the rooms of an editor JSON export (전체 JSON 저장) to game/RoomLayouts/*.room.txt. UTF-8 throughout.

Usage: python tools/room-layout-editor/apply_json.py <room-layouts.json> [--dry-run]

The text is the same as the editor's 방 내보내기 (serialize in editor.html). Only rooms whose text changes are
written; rooms missing from the JSON are left alone (delete those by hand). Then run Unity Validate/Import Room Layouts.
"""
from pathlib import Path
import json
import sys

ROOT = Path(__file__).resolve().parents[2]
FOLDER = ROOT / 'game/RoomLayouts'
# Same order as ROLE_NAMES in editor.html; 'fly' (Layout-Fly) stands alone.
ROLE_ORDER = ['melee', 'rear', 'lane', 'fly']
SPIKE_DIGITS = '0123456789ab'


def wave_text(wave):
    if wave.get('auto'):
        return 'auto'
    parts = []
    for entry in wave['entries']:
        text = '|'.join(entry['roles'])
        if entry.get('count', 1) > 1:
            text += f"*{entry['count']}"
        if entry.get('variant'):
            text += f"!{entry['variant']}"
        if entry.get('points'):
            text += '@' + '/'.join(str(point) for point in entry['points'])
        parts.append(text)
    return ', '.join(parts)


def serialize(room):
    lines = [f"id: {room['id']}", f"profile: {room['profile']}", f"weight: {room['weight']}",
             f"difficulty: {room['difficulty']}"]
    if room.get('floors'):
        lines.append(f"floors: {room['floors']}")
    lines.append(f"note: {room.get('note', '')}")
    # Layout-Empty: a room without enemies has only "waves: none" (no spawns, roles, exclude or wave lines).
    empty = room.get('noEnemies') is True
    if empty:
        lines.append('waves: none')
    # Authored-Spawns: rooms exported before the flag existed keep the old SpawnPoint fill.
    elif room.get('autoSpawns', True):
        lines.append('spawns: auto')
    roles = {} if empty else room.get('roles') or {}
    if roles:
        lines.append('roles: ' + ', '.join(
            f"{number}=" + '+'.join(role for role in ROLE_ORDER if role in roles[number])
            for number in sorted(roles, key=int)))
    if room.get('exclude') and not empty:
        lines.append('exclude: ' + ', '.join(room['exclude']))
    # Clear-Chest: a combat room that gives no clear chest.
    if room.get('noClearChest') is True and not empty:
        lines.append('clearChest: none')
    for index, wave in enumerate([] if empty else room.get('waves') or []):
        lines.append(f"wave{index + 1}: {wave_text(wave)}")
    lines.append('grid:')
    lines.extend(room['grid'])
    spikes = room.get('spikes') or {}
    if any(spikes.values()):
        lines.append('spikes:')
        for r, row in enumerate(room['grid']):
            lines.append(''.join(SPIKE_DIGITS[spikes.get(f'{r},{c}', 0)] if symbol in 'ab' else '.'
                                 for c, symbol in enumerate(row)))
    return '\n'.join(lines) + '\n'


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return 2
    data = json.loads(Path(sys.argv[1]).read_text(encoding='utf-8'))
    rooms = data['rooms'] if isinstance(data, dict) else data
    dry = '--dry-run' in sys.argv
    written, same = [], 0
    ids = set()
    for room in rooms:
        ids.add(room['id'])
        path = FOLDER / f"{room['id']}.room.txt"
        text = serialize(room)
        old = path.read_text(encoding='utf-8-sig').replace('\r\n', '\n') if path.exists() else None
        if old == text:
            same += 1
            continue
        written.append(room['id'] + ('' if old is not None else ' (new)'))
        if not dry:
            path.write_text(text, encoding='utf-8', newline='\n')
    absent = sorted(path.name for path in FOLDER.glob('*.room.txt') if path.name[:-len('.room.txt')] not in ids)
    print(f"{'Would write' if dry else 'Wrote'} {len(written)} rooms, {same} unchanged.")
    for room_id in written:
        print('  ' + room_id)
    if absent:
        print('Not in the JSON (left as is): ' + ', '.join(absent))
    return 0


if __name__ == '__main__':
    sys.exit(main())
