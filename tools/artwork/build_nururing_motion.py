"""Build Nururing's motion atlases and export its separately drawn defeat frames."""

import math
from pathlib import Path

from PIL import Image


ART = Path(__file__).resolve().parents[2] / "game/Assets/Art"
CELL_WIDTH, CELL_HEIGHT = 352, 288
# Match the catalog's crop and keep its center at the center of every cell.
SOURCE_RECT = (90, 49, 1350, 1051)
NEUTRAL_WIDTH = 256
NEUTRAL_HEIGHT = (SOURCE_RECT[3] - SOURCE_RECT[1]) * NEUTRAL_WIDTH / 1260
CENTER = CELL_WIDTH / 2
FLOOR = (CELL_HEIGHT + NEUTRAL_HEIGHT) / 2


def pose(source, width, height, lean, ripple=0, phase=0):
    mesh = []

    def source_edge(y):
        source_y = FLOOR + (y - FLOOR) / height
        from_floor = (FLOOR - source_y) / NEUTRAL_HEIGHT
        upper_weight = min(1, max(0, from_floor))
        shift = lean * upper_weight**1.3
        shift += ripple * math.sin(phase - 5 * from_floor) * math.sin(math.pi * upper_weight / 2)
        row_width = 1 + (width - 1) * (1 - 0.35 * upper_weight)
        return (
            CENTER + (-CENTER - shift) / row_width,
            source_y,
            CENTER + (CENTER - shift) / row_width,
        )

    for top in range(0, CELL_HEIGHT, 4):
        bottom = top + 4
        left_top, source_top, right_top = source_edge(top)
        left_bottom, source_bottom, right_bottom = source_edge(bottom)
        mesh.append(((0, top, CELL_WIDTH, bottom), (
            left_top, source_top, left_bottom, source_bottom,
            right_bottom, source_bottom, right_top, source_top,
        )))
    return source.transform(source.size, Image.Transform.MESH, mesh, Image.Resampling.BICUBIC)


def save_atlas(frames, path):
    atlas = Image.new("RGBA", (CELL_WIDTH * 4, CELL_HEIGHT * 2))
    for index, frame in enumerate(frames):
        bounds = frame.getbbox()
        if bounds is None or bounds[0] < 4 or bounds[1] < 4 or (
            bounds[2] > CELL_WIDTH - 4 or bounds[3] > CELL_HEIGHT - 4
        ):
            raise ValueError(f"{path.name} frame {index} is empty or clipped")
        atlas.paste(frame, (index % 4 * CELL_WIDTH, index // 4 * CELL_HEIGHT))
    atlas.save(path, optimize=True)


def save_defeat_frames():
    folder = ART / "Enemies/FairyKingdom/Death"
    with Image.open(folder / "Source/Nururing_Death_Sheet.png") as sheet:
        cell_width, cell_height = sheet.width // 2, sheet.height // 2
        drawings = []
        for index in range(4):
            x, y = index % 2 * cell_width, index // 2 * cell_height
            cell = sheet.crop((x, y, x + cell_width, y + cell_height))
            visible = cell.getchannel("A").point(lambda alpha: 255 if alpha > 16 else 0)
            bounds = visible.getbbox()
            if bounds is None or bounds[0] == 0 or bounds[1] == 0 or (
                bounds[2] == cell.width or bounds[3] == cell.height
            ):
                raise ValueError(f"Nururing defeat frame {index} is empty or clipped")
            drawings.append(cell.crop(bounds))

    # Use the first pose to set a shared scale. Retain the artist's shape and size changes in the other poses.
    scale = NEUTRAL_HEIGHT / drawings[0].height
    for index, drawing in enumerate(drawings):
        size = (round(drawing.width * scale), round(drawing.height * scale))
        drawing = drawing.resize(size, Image.Resampling.LANCZOS)
        if drawing.width > CELL_WIDTH - 8 or drawing.height > CELL_HEIGHT - 8:
            raise ValueError(f"Nururing defeat frame {index} exceeds its canvas")
        anchored = Image.new("RGBA", (CELL_WIDTH, CELL_HEIGHT))
        anchored.paste(drawing, ((CELL_WIDTH - drawing.width) // 2, CELL_HEIGHT - drawing.height - 1))
        anchored.save(folder / f"Nururing_Death_{index}.png", optimize=True)


def main():
    with Image.open(ART / "Drafts/FairyKingdom/Enemies/nururing.png") as original:
        body = original.crop(SOURCE_RECT).resize(
            (NEUTRAL_WIDTH, round(NEUTRAL_HEIGHT)), Image.Resampling.LANCZOS,
        )
    neutral = Image.new("RGBA", (CELL_WIDTH, CELL_HEIGHT))
    neutral.paste(body, (round(CENTER - body.width / 2), round(FLOOR - body.height)))

    walk = []
    for index in range(8):
        phase = math.tau * index / 8
        wave = math.sin(phase)
        walk.append(pose(neutral, 1 + 0.045 * wave, 1 - 0.055 * wave, 0, 5, phase))

    # The drawing faces left. Pull the topping back in anticipation, then lead the ram with the body.
    attack = [pose(neutral, *shape) for shape in (
        (1.035, 0.96, 4),
        (1.085, 0.86, 12),
        (1.13, 0.76, 22),
        (1.145, 0.92, -31),
        (1.17, 0.81, -20),
        (1.09, 0.88, -10),
        (0.98, 1.035, 5),
        (1.01, 0.985, -2),
    )]
    save_atlas(walk, ART / "Enemies/FairyKingdom/Walking/Nururing_Wiggle.png")
    save_atlas(attack, ART / "Enemies/FairyKingdom/Attacking/Nururing_BodySlam.png")
    save_defeat_frames()


if __name__ == "__main__":
    main()
