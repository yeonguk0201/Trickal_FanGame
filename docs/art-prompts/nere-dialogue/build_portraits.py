# Chapel-1: round dialogue portraits for 네르's expulsion lines, matching nere-dialogue.png
# (320px disc, lavender rim, white ring, pale fill). Usage: python -I build_portraits.py <hurt.png> <angry.png> <out dir>
import sys
from pathlib import Path
from PIL import Image, ImageDraw

SIZE = 320
SCALE = 4  # supersampled masks for smooth edges
RIM = (204, 197, 213, 255)
RING = (255, 255, 255, 255)
FILL = (232, 229, 236, 255)
RING_INNER_RADIUS = 150
RIM_WIDTH = 2

# Square crop (left, top, size) around the face in each source, eyes at about 61% height like nere-dialogue.png.
CROPS = {
    "nere-dialogue-hurt": (30, 45, 760),
    "nere-dialogue-angry": (315, 66, 680),
}


def disc(radius):
    big = Image.new("L", (SIZE * SCALE, SIZE * SCALE), 0)
    c = SIZE * SCALE / 2
    r = radius * SCALE
    ImageDraw.Draw(big).ellipse((c - r, c - r, c + r, c + r), fill=255)
    return big.resize((SIZE, SIZE), Image.LANCZOS)


def portrait(source, crop):
    left, top, size = crop
    art = Image.open(source).convert("RGBA").crop((left, top, left + size, top + size))
    art = art.resize((SIZE, SIZE), Image.LANCZOS)
    inner = Image.new("RGBA", (SIZE, SIZE), FILL)
    inner.alpha_composite(art)
    out = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    out.paste(Image.new("RGBA", (SIZE, SIZE), RIM), mask=disc(SIZE / 2))
    out.paste(Image.new("RGBA", (SIZE, SIZE), RING), mask=disc(SIZE / 2 - RIM_WIDTH))
    out.paste(inner, mask=disc(RING_INNER_RADIUS))
    return out


def main():
    hurt, angry, out_dir = sys.argv[1], sys.argv[2], Path(sys.argv[3])
    for key, source in (("nere-dialogue-hurt", hurt), ("nere-dialogue-angry", angry)):
        portrait(source, CROPS[key]).save(out_dir / f"{key}.png")
        print("wrote", out_dir / f"{key}.png")


if __name__ == "__main__":
    main()
