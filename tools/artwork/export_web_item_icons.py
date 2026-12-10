"""Export web item icons (web/public/items/<itemId>.webp) from the Unity item artwork.

The active items of the Backend item catalog are the items the site can show. For each one the icon comes from
game/Assets/Resources/UserArtwork/<itemId>.png, fitted into 128x128 with its aspect kept (square art -> 128x128,
portrait cards -> 96x128), transparent background, WebP.

Usage (from the repository root):
  python tools/artwork/export_web_item_icons.py           # export only missing icons
  python tools/artwork/export_web_item_icons.py --all     # re-export every icon that has Unity artwork
  python tools/artwork/export_web_item_icons.py --check   # list missing icons, exit 1 if any (writes nothing)

The Backend test src/contracts/item-catalog-icons.spec.ts runs the same check on every `pnpm test`.
"""
from pathlib import Path
import argparse
import re
import sys

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
CATALOG = ROOT / 'backend/src/contracts/item-catalog.ts'
ARTWORK = ROOT / 'game/Assets/Resources/UserArtwork'
OUT = ROOT / 'web/public/items'
SIZE = 128

# Catalog IDs drawn with another item's artwork. Keep in step with ICON_SOURCES in item-catalog-icons.spec.ts.
ICON_SOURCES = {
    # Retired multi-use spells share the art of their single-use twins.
    'spell-afterimage': 'single-spell-afterimage',
    'spell-catch-that-one': 'single-spell-catch-that-one',
    'spell-final-sprint': 'single-spell-final-sprint',
}


def active_catalog_ids():
    # Each item is a top-level object literal; inactive placeholders (isActive: false) never drop and need no icon.
    text = CATALOG.read_text(encoding='utf-8')
    ids = []
    for block in re.split(r'^  \{$', text, flags=re.MULTILINE)[1:]:
        match = re.search(r"^    id: '([a-z0-9-]+)',$", block, re.MULTILINE)
        if match and not re.search(r'^    isActive: false,$', block, re.MULTILINE):
            ids.append(match[1])
    if not ids:
        sys.exit(f'No item IDs found in {CATALOG}')
    return ids


def export(item_id):
    source = ARTWORK / (ICON_SOURCES.get(item_id, item_id) + '.png')
    if not source.exists():
        return False
    image = Image.open(source).convert('RGBA')
    image.thumbnail((SIZE, SIZE), Image.LANCZOS)
    image.save(OUT / f'{item_id}.webp', 'WEBP', quality=88, method=6)
    return True


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument('--all', action='store_true', help='re-export every icon that has Unity artwork')
    mode.add_argument('--check', action='store_true', help='only report missing icons')
    args = parser.parse_args()

    wanted = active_catalog_ids()
    missing = [item_id for item_id in wanted if not (OUT / f'{item_id}.webp').exists()]

    if args.check:
        for item_id in missing:
            print(f'missing web icon: {item_id}')
        print(f'{len(wanted) - len(missing)}/{len(wanted)} active catalog items have a web icon.')
        sys.exit(1 if missing else 0)

    targets = wanted if args.all else missing
    exported, no_art = [], []
    for item_id in targets:
        (exported if export(item_id) else no_art).append(item_id)
    for item_id in exported:
        print(f'exported {item_id}.webp')
    for item_id in no_art:
        print(f'no Unity artwork for {item_id} (add it, or map it in ICON_SOURCES)')
    print(f'{len(exported)} exported, {len(no_art)} without artwork.')
    sys.exit(1 if no_art else 0)


if __name__ == '__main__':
    main()
