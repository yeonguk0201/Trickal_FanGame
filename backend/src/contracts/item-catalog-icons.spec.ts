import { existsSync } from 'node:fs';
import { join } from 'node:path';
import { ITEM_CATALOG } from './item-catalog';

// The site shows web/public/items/<itemId>.webp for every item (web/src/lib/site-config.ts itemIcon). Inactive
// placeholders never drop, so only active items need one. A new item without one shows an empty tile, so adding
// an item to the catalog must add its icon: run `python tools/artwork/export_web_item_icons.py` from the
// repository root.
const ICON_DIR = join(__dirname, '../../../web/public/items');

// Keep in step with tools/artwork/export_web_item_icons.py.
const ICON_SOURCES: Record<string, string> = {
  'spell-afterimage': 'single-spell-afterimage',
  'spell-catch-that-one': 'single-spell-catch-that-one',
  'spell-final-sprint': 'single-spell-final-sprint',
};

describe('Item catalog web icons', () => {
  it('has a web icon for every active catalog item', () => {
    const missing = ITEM_CATALOG.filter((item) => item.isActive)
      .map((item) => item.id)
      .filter((id) => !existsSync(join(ICON_DIR, `${id}.webp`)));

    expect(missing).toEqual([]);
  });

  it('only remaps IDs that are in the catalog', () => {
    const ids = new Set(ITEM_CATALOG.map((item) => item.id));
    const listed = [
      ...Object.keys(ICON_SOURCES),
      ...Object.values(ICON_SOURCES),
    ];

    expect(listed.filter((id) => !ids.has(id))).toEqual([]);
  });
});
