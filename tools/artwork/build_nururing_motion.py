"""Build Nururing's movement, attack and defeat artwork from its idle drawing."""

import math
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter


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


def paint_face(body, surprised):
    face = body.copy()
    # Blend the gold on either side of the original eyes and mouth before drawing the new expression.
    for left, top, right, bottom in ((55, 126, 74, 153), (97, 125, 118, 156), (70, 156, 95, 172)):
        patch = Image.new("RGBA", (right - left, bottom - top))
        for y in range(top, bottom):
            start, end = body.getpixel((left, y)), body.getpixel((right, y))
            for x in range(right - left):
                mix = x / (right - left - 1)
                patch.putpixel((x, y - top), tuple(round(a + (b - a) * mix) for a, b in zip(start, end)))
        mask = Image.new("L", patch.size)
        ImageDraw.Draw(mask).rounded_rectangle((1, 1, patch.width - 2, patch.height - 2), 4, fill=255)
        face.paste(patch, (left, top), mask.filter(ImageFilter.GaussianBlur(0.65)))

    overlay = Image.new("RGBA", (body.width * 4, body.height * 4))
    draw = ImageDraw.Draw(overlay)
    ink = "#56240f"

    def oval(box, fill, outline=None):
        draw.ellipse(tuple(coord * 4 for coord in box), fill=fill, outline=outline, width=7)

    if surprised:
        for x, y in ((64, 139), (107, 141)):
            oval((x - 8, y - 9, x + 8, y + 9), "#fff9e3", ink)
            oval((x - 4, y - 3, x + 2, y + 4), ink)
            oval((x - 3, y - 2, x - 1, y), "#fffefa")
        oval((76, 155, 89, 171), ink)
        oval((79, 165, 86, 169), "#e67d58")
    else:
        for x, y in ((64, 142), (107, 144)):
            draw.arc(((x - 8) * 4, (y - 7) * 4, (x + 8) * 4, (y + 3) * 4), 13, 167, ink, 9)
        draw.arc((76 * 4, 161 * 4, 91 * 4, 172 * 4), 200, 340, ink, 8)
    face.alpha_composite(overlay.resize(body.size, Image.Resampling.LANCZOS))
    return face


def save_defeat_frames(body):
    startled = paint_face(body, surprised=True)
    fallen = paint_face(body, surprised=False)
    folder = ART / "Enemies/FairyKingdom/Death"
    # The common Unity view supplies the hop and recoil; these drawings supply the changing silhouette.
    for index, (face, angle, width, height) in enumerate((
        (startled, -3, 0.98, 1.01),
        (startled, -20, 0.96, 0.97),
        (fallen, -49, 0.98, 0.79),
        (fallen, -79, 1.04, 0.58),
    )):
        drawing = face.rotate(angle, Image.Resampling.BICUBIC, expand=True)
        drawing = drawing.crop(drawing.getbbox())
        drawing = drawing.resize((round(drawing.width * width), round(drawing.height * height)),
                                 Image.Resampling.LANCZOS)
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
    save_defeat_frames(body)


if __name__ == "__main__":
    main()
