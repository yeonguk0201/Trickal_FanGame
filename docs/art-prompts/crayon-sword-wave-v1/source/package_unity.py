"""Pack build_wave.py frames into the two game sheets and review contact sheets (Boss-Pattern-1, 2026-12-05).

Fails on a missing, empty or clipped frame. Output: game/Assets/Resources/CombatEffects/crayon-sword-wave-blue.png and
crayon-sword-wave-gold.png (6 x 2 cells of 448 x 480; frames 0-3 open the crescent, 4-11 loop), and
output/crayon-sword-wave-v1/contact-sheet-<palette>.png.
"""
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[4]
SOURCE = ROOT / 'output' / 'crayon-sword-wave-v1' / 'frames'
TARGET = ROOT / 'game' / 'Assets' / 'Resources' / 'CombatEffects'
REVIEW = ROOT / 'output' / 'crayon-sword-wave-v1'
PALETTES = ('blue', 'gold')
COLUMNS, ROWS, FRAMES = 6, 2, 12
CELL = (448, 480)

for palette in PALETTES:
    sheet = Image.new('RGBA', (CELL[0] * COLUMNS, CELL[1] * ROWS), (0, 0, 0, 0))
    review = Image.new('RGBA', sheet.size, (70, 64, 60, 255))
    for index in range(FRAMES):
        frame = Image.open(SOURCE / palette / f'{index:02d}.png').convert('RGBA')
        if frame.size != CELL:
            raise SystemExit(f'{palette} frame {index} has size {frame.size}, expected {CELL}')
        box = frame.getchannel('A').point(lambda value: 255 if value > 8 else 0).getbbox()
        if box is None:
            raise SystemExit(f'{palette} frame {index} is empty')
        if box[0] <= 0 or box[1] <= 0 or box[2] >= CELL[0] or box[3] >= CELL[1]:
            raise SystemExit(f'{palette} frame {index} touches its cell border: {box}')
        origin = (index % COLUMNS * CELL[0], index // COLUMNS * CELL[1])
        sheet.paste(frame, origin)
        review.alpha_composite(frame, origin)
    TARGET.mkdir(parents=True, exist_ok=True)
    sheet.save(TARGET / f'crayon-sword-wave-{palette}.png', optimize=True)
    review.convert('RGB').save(REVIEW / f'contact-sheet-{palette}.png')
# build_trail_burst.py: the motion smear (one image) and the wall burst (4 x 2 sheet of 256 x 256) per palette.
EXTRAS = ROOT / 'output' / 'crayon-sword-wave-v1' / 'extras'
for palette in PALETTES:
    trail = Image.open(EXTRAS / f'trail-{palette}.png').convert('RGBA')
    if trail.size != (384, 352) or trail.getchannel('A').getbbox() is None:
        raise SystemExit(f'trail-{palette}.png is empty or has the wrong size')
    trail.save(TARGET / f'crayon-sword-wave-trail-{palette}.png', optimize=True)
    burst = Image.new('RGBA', (256 * 4, 256 * 2), (0, 0, 0, 0))
    for index in range(8):
        frame = Image.open(EXTRAS / 'burst' / palette / f'{index:02d}.png').convert('RGBA')
        box = frame.getchannel('A').point(lambda value: 255 if value > 8 else 0).getbbox()
        if frame.size != (256, 256) or box is None:
            raise SystemExit(f'burst {palette} {index} is empty or has the wrong size')
        if box[0] <= 0 or box[1] <= 0 or box[2] >= 256 or box[3] >= 256:
            raise SystemExit(f'burst {palette} {index} touches its cell border: {box}')
        burst.paste(frame, (index % 4 * 256, index // 4 * 256))
    burst.save(TARGET / f'crayon-sword-wave-burst-{palette}.png', optimize=True)
print(f'CRAYON_SWORD_WAVE_PACKAGE_OK {PALETTES} {CELL[0] * COLUMNS}x{CELL[1] * ROWS}')
