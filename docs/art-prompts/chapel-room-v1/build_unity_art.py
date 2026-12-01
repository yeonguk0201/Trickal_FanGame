"""Builds the Unity art for the 교단 (Chapel-1) from the supplied PNGs in the Downloads folder.

Run: python -I docs/art-prompts/chapel-room-v1/build_unity_art.py

- 원본 교단.png (no doors) is the map as drawn. 교단.png (broken arches on all four sides) gives one open-door overlay
  per side. The two pictures match pixel for pixel outside the doors. The map leaves out what differs at each door, and
  a door piece fills it from 원본 교단.png (closed) or 교단.png (open, a dark passage inside the broken arch).
- The front wall strips (drawn over actors) follow the bottom wall's own silhouette (statues, arch, flowers, column
  caps): everything below the floor that a flood fill of the floor cannot reach. The open bottom door has its own front, cut the
  same way from 교단.png, so actors stay visible through the passage.
- 네르.png, 네르 따라하는 스피키.png → the keeper sprites (trimmed to their art) and round dialogue portraits.

ChapelSetup uses the same rects (DoorRects, ForegroundTop, ForegroundDoor) to place the pieces.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sys.stdout.reconfigure(encoding="utf-8")

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
DOWNLOADS = Path.home() / "Downloads"
ROOM_OUTPUT = ROOT / "game" / "Assets" / "Art" / "Chapel"
ARTWORK_OUTPUT = ROOT / "game" / "Assets" / "Resources" / "UserArtwork"
THEME = "chapel"
CLOSED_SOURCE = "원본 교단.png"
OPEN_SOURCE = "교단.png"

# Source rects (x0, y0, x1, y1): each covers its broken arch and the rubble it drops on the floor.
DOORS = {"up": (690, 0, 982, 215), "down": (690, 700, 982, 941), "left": (55, 320, 290, 605),
         "right": (1385, 320, 1617, 605)}
FOREGROUND_TOP = 740
# The center strip matches the down door's columns, so the open door's front replaces it exactly.
FOREGROUND_DOOR = (690, 982)
# The front wall is what the floor's flood fill does not reach below FOREGROUND_TOP. Floor marks stay above
# FLOOR_MIN_LUMINANCE (darkest is about 183); object outlines are darker.
FLOOR_ROWS = (600, 820)
FLOOR_SEED_ROW = 650
FLOOR_SEED_COLUMNS = (300, 1370)
FLOOR_MIN_LUMINANCE = 165
# Columns of the side walls (the floor runs between them) and where the corner towers start below them.
SIDE_WALL_COLUMNS = (216, 1455)
CORNER_TOWER_TOP = 768
# The small post at each floor corner: its ball's center x, top y and radius (left side; the right side mirrors).
CORNER_POST_BALL = (215, 752, 22)
# Wall parts the floor fill cannot tell from the floor: (center x, center y, radius x, radius y). The rounded capital
# of the pillar left of the bottom arch belongs to the pillar (2026-12-01 Play 피드백; the loose stones around the
# arches were removed from 교단.png the same day).
FORCED_WALL = ((738, 790, 25, 21),)
# Nothing below this row is floor, even where a stone's outline has a gap.
FLOOR_LOWEST_ROW = 790
# Outlines are thickened by this many pixels before the floor fill, so small gaps in them do not leak.
OUTLINE_SEAL = 1
# Rows inside the wall body: only what is joined to them is wall, so loose stones on the floor are not.
WALL_BODY_ROWS = (800, 815)
WALL_LINK_THINNING = 3
PASSAGE_COLOR = (34, 30, 46)
# A door piece covers the pixels that differ by more than this (premultiplied, 0-255), grown by REGION_GROW - 1 / 2.
REGION_THRESHOLD = 6
REGION_GROW = 7
PIECE_OVERLAP = 4
# The passage is the transparent hole inside the broken arch: what a closing of this radius fills, so the open
# outside edge of the wall (above the top arch, for one) gets no dark fill.
ARCH_CLOSING_STEPS = 7
ARCH_CLOSING_FILTER = 21

KEEPERS = (
    ("네르.png", "nere", (540, 450, 300)),
    ("네르 따라하는 스피키.png", "speaky-as-nere", (505, 470, 330)),
)
PORTRAIT_SIZE = 320
PORTRAIT_RING = 10
TRIM_PAD = 8


def load(name):
    image = np.array(Image.open(DOWNLOADS / name).convert("RGBA"))
    image[image[..., 3] <= 24] = 0
    return image


def door_region(closed, opened, rect):
    """Where the two pictures differ inside the door rect (grown by a few pixels): the only part that changes."""
    x0, y0, x1, y1 = rect
    a, b = closed[y0:y1, x0:x1].astype(int), opened[y0:y1, x0:x1].astype(int)
    color = np.abs(a[..., :3] * a[..., 3:] - b[..., :3] * b[..., 3:]).sum(axis=2) > REGION_THRESHOLD * 255
    differs = color | (np.abs(a[..., 3] - b[..., 3]) > REGION_THRESHOLD)
    mask = Image.fromarray(differs.astype(np.uint8) * 255, "L").filter(ImageFilter.MaxFilter(REGION_GROW))
    return np.asarray(mask) > 0


def grow(region, pixels):
    size = pixels * 2 + 1
    return np.asarray(Image.fromarray(region.astype(np.uint8) * 255, "L").filter(ImageFilter.MaxFilter(size))) > 0


def cut(image, region):
    out = image.copy()
    out[~region] = 0
    return out


def open_door(opened, rect, region):
    """The 교단.png patch with a dark passage inside the broken arch."""
    x0, y0, x1, y1 = rect
    top = opened[y0:y1, x0:x1].astype(float) / 255
    passage = arch_inside(opened[y0:y1, x0:x1, 3]) * region
    base_rgb = np.array(PASSAGE_COLOR, float) / 255
    alpha = top[..., 3:] + passage[..., None] * (1 - top[..., 3:])
    rgb = (top[..., :3] * top[..., 3:] + base_rgb * passage[..., None] * (1 - top[..., 3:])) / np.maximum(alpha, 1e-6)
    return cut(np.rint(np.concatenate([rgb, alpha], axis=2) * 255).astype(np.uint8), region)


def arch_inside(alpha):
    """1 where a hole lies inside the arch's opaque stones (morphological closing), else 0."""
    pad = ARCH_CLOSING_STEPS * (ARCH_CLOSING_FILTER // 2) + 2
    mask = Image.fromarray(np.pad((alpha > 128).astype(np.uint8) * 255, pad), "L")
    for _ in range(ARCH_CLOSING_STEPS):
        mask = mask.filter(ImageFilter.MaxFilter(ARCH_CLOSING_FILTER))
    for _ in range(ARCH_CLOSING_STEPS):
        mask = mask.filter(ImageFilter.MinFilter(ARCH_CLOSING_FILTER))
    closed = np.asarray(mask, dtype=float)[pad:-pad, pad:-pad] / 255
    # Under the arch only: a pixel with no stone above it in its column is outside the wall's top edge.
    closed *= np.maximum.accumulate(alpha > 128, axis=0)
    return np.asarray(Image.fromarray(np.rint(closed * 255).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(1.0)),
                      dtype=float) / 255


def floor_mask(image):
    """The floor actors stand on, flood-filled from the room's middle through light, smooth pixels.

    Object outlines (statues, the arch, flowers, column caps) are darker than any floor mark, so the fill stops at
    them; the outlines are thickened by one pixel first so a gap in an outline cannot let the floor leak inside.
    """
    top, bottom = FLOOR_ROWS
    region = image[top:bottom]
    luminance = region[..., :3].mean(axis=2)
    blocked = (luminance < FLOOR_MIN_LUMINANCE) | (region[..., 3] < 128)
    blocked[FLOOR_LOWEST_ROW - top:] = True
    thick = np.asarray(Image.fromarray(blocked.astype(np.uint8) * 255, "L").filter(
        ImageFilter.MaxFilter(OUTLINE_SEAL * 2 + 1))) > 0
    passable = ~thick
    filled = np.zeros_like(passable)
    seed_row = FLOOR_SEED_ROW - top
    filled[seed_row, FLOOR_SEED_COLUMNS[0]:FLOOR_SEED_COLUMNS[1]] = True
    filled &= passable
    while True:
        grown = filled.copy()
        grown[1:] |= filled[:-1]
        grown[:-1] |= filled[1:]
        grown[:, 1:] |= filled[:, :-1]
        grown[:, :-1] |= filled[:, 1:]
        grown &= passable
        if (grown == filled).all():
            break
        filled = grown
    # Give back the pixels the thickening took from the floor's edge.
    grown = np.asarray(Image.fromarray(filled.astype(np.uint8) * 255, "L").filter(
        ImageFilter.MaxFilter(OUTLINE_SEAL * 2 + 1))) > 0
    filled = grown & ~blocked
    mask = np.zeros(image.shape[:2], bool)
    mask[top:bottom] = filled
    return mask


def wall_mask(image):
    """What is not floor and is joined to the wall body: loose rubble on the floor stays behind actors."""
    top, bottom = FLOOR_ROWS
    full = ~floor_mask(image)[top:bottom] & (image[top:bottom, :, 3] > 128)
    # Thinned first, so a loose stone that only touches the wall with its outline is cut off from it.
    other = np.asarray(Image.fromarray(full.astype(np.uint8) * 255, "L").filter(
        ImageFilter.MinFilter(WALL_LINK_THINNING * 2 + 1))) > 0
    reached = np.zeros_like(other)
    body_top, body_bottom = WALL_BODY_ROWS
    reached[body_top - top:body_bottom - top] = other[body_top - top:body_bottom - top]
    while True:
        grown = reached.copy()
        grown[1:] |= reached[:-1]
        grown[:-1] |= reached[1:]
        grown[:, 1:] |= reached[:, :-1]
        grown[:, :-1] |= reached[:, 1:]
        grown &= other
        if (grown == reached).all():
            break
        reached = grown
    grown = np.asarray(Image.fromarray(reached.astype(np.uint8) * 255, "L").filter(
        ImageFilter.MaxFilter(WALL_LINK_THINNING * 2 + 3))) > 0
    mask = np.zeros(image.shape[:2], bool)
    mask[top:bottom] = grown & full
    mask[bottom:] = image[bottom:, :, 3] > 0
    return mask


def front(image):
    """The image's front wall only: everything below FOREGROUND_TOP that the floor does not reach, softly edged."""
    cover = wall_mask(image)
    cover[:FOREGROUND_TOP] = False
    # Beside the floor the side walls run on; only the corner towers below them stand in front of actors.
    # Beside the floor the side walls run on; only the corner towers below them stand in front of actors, and the
    # small post at each floor corner is front wall from its ball's top (2026-12-01 Play 피드백).
    left, right = SIDE_WALL_COLUMNS
    width = cover.shape[1]
    columns = np.arange(width)
    starts = np.full(width, FOREGROUND_TOP)
    starts[columns < left] = CORNER_TOWER_TOP
    starts[columns >= right] = CORNER_TOWER_TOP
    center, top, radius = CORNER_POST_BALL
    for ball_x in (center, width - 1 - center):
        inside = np.abs(columns - ball_x) <= radius
        ball_top = top + radius - np.sqrt(np.clip(radius ** 2 - (columns - ball_x) ** 2, 0, None))
        starts = np.where(inside, np.ceil(ball_top), starts)
    rows = np.arange(cover.shape[0])[:, None]
    cover &= rows >= starts[None, :]
    # A post's ball is front wall whatever the floor fill decided around it.
    cover |= (rows >= starts[None, :]) & (rows < CORNER_TOWER_TOP) &              (np.abs(columns - center) <= radius)[None, :] & (image[..., 3] > 128)
    cover |= (rows >= starts[None, :]) & (rows < CORNER_TOWER_TOP) &              (np.abs(columns - (width - 1 - center)) <= radius)[None, :] & (image[..., 3] > 128)
    for ellipse_x, ellipse_y, radius_x, radius_y in FORCED_WALL:
        cover |= (((columns[None, :] - ellipse_x) / radius_x) ** 2 + ((rows - ellipse_y) / radius_y) ** 2 <= 1) &                  (image[..., 3] > 128)
    soft = np.asarray(Image.fromarray(cover.astype(np.uint8) * 255, "L").filter(ImageFilter.GaussianBlur(0.6)),
                      dtype=float) / 255
    out = image.copy()
    out[..., 3] = np.rint(out[..., 3] * np.maximum(soft, cover * 0.0)).astype(np.uint8)
    return out


def save(array, name):
    Image.fromarray(array, "RGBA").save(ROOM_OUTPUT / name, optimize=True)


def build_room():
    ROOM_OUTPUT.mkdir(parents=True, exist_ok=True)
    closed, opened = load(CLOSED_SOURCE), load(OPEN_SOURCE)
    if closed.shape != opened.shape:
        raise ValueError(f"{CLOSED_SOURCE} and {OPEN_SOURCE} must share one canvas")
    # The map leaves out what differs at each door; a door piece then fills it closed or open.
    walled = closed.copy()
    for name, rect in DOORS.items():
        x0, y0, x1, y1 = rect
        region = door_region(closed, opened, rect)
        walled[y0:y1, x0:x1][region] = 0
        # The pieces reach PIECE_OVERLAP pixels past the cut-out, over identical map pixels, so the sprites' filtered
        # edges never leave a see-through seam.
        piece = grow(region, PIECE_OVERLAP)
        save(cut(closed[y0:y1, x0:x1], piece), f"{THEME}-door-{name}-closed.png")
        save(open_door(opened, rect, piece), f"{THEME}-door-{name}.png")
    save(walled, f"{THEME}-room-walled.png")

    left, right = FOREGROUND_DOOR
    closed_front = front(closed)
    parts = {"left": closed_front[FOREGROUND_TOP:, :left], "center": closed_front[FOREGROUND_TOP:, left:right],
             "right": closed_front[FOREGROUND_TOP:, right:]}
    for name, part in parts.items():
        save(part, f"{THEME}-foreground-{name}.png")
    # The passage itself stays transparent here, so actors walking through it are not covered.
    save(front(opened)[FOREGROUND_TOP:, left:right], f"{THEME}-door-down-front.png")
    for old in ROOM_OUTPUT.glob("*.png"):
        if old.name.startswith(THEME + "-"):
            continue
        print("unexpected file", old.name)
    print("chapel room", closed.shape[1], closed.shape[0])


def trimmed(image):
    alpha = np.array(image)[..., 3]
    ys, xs = np.where(alpha > 24)
    box = (max(0, xs.min() - TRIM_PAD), max(0, ys.min() - TRIM_PAD),
           min(image.width, xs.max() + 1 + TRIM_PAD), min(image.height, ys.max() + 1 + TRIM_PAD))
    return image.crop(box)


def round_portrait(image, center_x, center_y, radius):
    """The face inside a white ring on a soft white disc, for the dialogue box."""
    size = PORTRAIT_SIZE
    scale = 4
    big = size * scale
    crop = image.crop((center_x - radius, center_y - radius, center_x + radius, center_y + radius))
    crop = crop.resize((big, big), Image.LANCZOS)
    disc = Image.new("L", (big, big), 0)
    ring = PORTRAIT_RING * scale
    ImageDraw.Draw(disc).ellipse((ring, ring, big - ring - 1, big - ring - 1), fill=255)
    face = Image.new("RGBA", (big, big), (246, 242, 250, 255))
    face.alpha_composite(crop)
    face.putalpha(disc)
    out = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    border = Image.new("L", (big, big), 0)
    ImageDraw.Draw(border).ellipse((0, 0, big - 1, big - 1), fill=255)
    out.paste(Image.new("RGBA", (big, big), (255, 255, 255, 255)), (0, 0), border)
    outline = Image.new("L", (big, big), 0)
    ImageDraw.Draw(outline).ellipse((0, 0, big - 1, big - 1), outline=255, width=scale * 2)
    out.paste(Image.new("RGBA", (big, big), (205, 198, 214, 255)), (0, 0), outline)
    out.alpha_composite(face)
    return out.resize((size, size), Image.LANCZOS)


def build_keepers():
    for source, key, (center_x, center_y, radius) in KEEPERS:
        image = Image.fromarray(load(source), "RGBA")
        trimmed(image).save(ARTWORK_OUTPUT / f"{key}.png", optimize=True)
        round_portrait(image, center_x, center_y, radius).save(ARTWORK_OUTPUT / f"{key}-dialogue.png", optimize=True)
        print("keeper", key)


def main():
    build_room()
    build_keepers()


if __name__ == "__main__":
    main()
