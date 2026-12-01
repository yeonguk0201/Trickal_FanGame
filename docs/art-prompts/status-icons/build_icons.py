"""Resize three approved square PNGs for Unity without changing their framing."""

import argparse
from pathlib import Path

from PIL import Image

OUTPUT = Path(__file__).resolve().parents[3] / "game/Assets/Resources/StatusIcons"
SIZE = 128


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--poison", required=True, type=Path)
    parser.add_argument("--burn", required=True, type=Path)
    parser.add_argument("--shock", required=True, type=Path)
    args = parser.parse_args()

    sprites = {}
    for icon_id, source in vars(args).items():
        with Image.open(source) as image:
            sprite = image.convert("RGBA")
        if sprite.width != sprite.height or sprite.getchannel("A").getextrema()[0] != 0:
            parser.error(f"{source} must be square with a transparent background")
        sprites[icon_id] = sprite.resize((SIZE, SIZE), Image.Resampling.LANCZOS)

    for icon_id, sprite in sprites.items():
        sprite.save(OUTPUT / f"{icon_id}.png")


if __name__ == "__main__":
    main()
