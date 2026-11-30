"""Pack Blender's fixed-pivot RGBA output into the two runtime sprite sheets."""
import argparse
from pathlib import Path

from PIL import Image


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("frames", type=Path)
    parser.add_argument("destination", type=Path)
    args = parser.parse_args()
    for sequence in ("fall", "impact"):
        sheet = Image.new("RGBA", (1024, 512))
        for index in range(8):
            with Image.open(args.frames / f"{sequence}-{index:02}.png") as frame:
                if frame.mode != "RGBA" or frame.size != (256, 256):
                    raise ValueError(f"Unexpected frame format: {frame.filename}")
                alpha = frame.getchannel("A")
                minimum, maximum = alpha.getextrema()
                if minimum != 0 or maximum == 0:
                    raise ValueError(f"Incomplete alpha range: {frame.filename}")
                left, top, right, bottom = alpha.getbbox()
                if left == 0 or top == 0 or right == frame.width or bottom == frame.height:
                    raise ValueError(f"Artwork reaches the cell border: {frame.filename}")
                sheet.paste(frame, (index % 4 * 256, index // 4 * 256))
        sheet.save(args.destination / f"poppin-star-{sequence}.png")


if __name__ == "__main__":
    main()
