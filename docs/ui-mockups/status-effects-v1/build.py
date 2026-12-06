"""Build the offline status-effect row concept from existing project artwork."""
import base64
import io
import json
from pathlib import Path

from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
ARTWORK = ROOT / "game/Assets/Resources/UserArtwork"
ICON_SIZE = 192

# Timed and room-bound effects that the HUD row shows. dur = seconds (0 = until the player leaves the room).
# fit: card = full-bleed spell/power card art, object = transparent artifact art.
EFFECTS = [
    ("active-poppin-star", "팝핀 스타", 6, False, "card", 5),
    ("active-security-blanket", "애착 담요", 6, False, "card", 0),
    ("active-sudden-acceleration", "급발진", 15, False, "card", 0),
    ("artifact-levi-dagger", "레비의 단도 (무적)", 5, False, "object", 0),
    ("artifact-life-gem", "생명의 보석 (회복)", 3, False, "object", 0),
    ("artifact-shushushushuk-glove", "슈슈슈슉 글러브", 5, False, "object", 3),
    ("jjangsem-bigwood-fruit", "빅우드의 열매", 10, False, "card", 0),
    ("single-spell-meditation-time", "명상의 시간", 12, False, "card", 0),
    ("jjangsem-pastel-light", "파스텔빛 소풍", 18, True, "card", 0),
    ("jjangsem-suspicious-potion", "수상한 물약", 10, True, "card", 0),
    ("jjangsem-thread-of-reason", "이성의 끈", 0, True, "card", 0),
    ("single-spell-be-happy", "행복해져라~", 0, True, "card", 9),
    ("single-spell-catch-that-one", "저놈 잡아라", 0, True, "card", 0),
    ("single-spell-decisive-strike", "회심의 일격", 0, True, "card", 0),
    ("single-spell-eshur-grimoire", "에슈르의 마도서", 0, True, "card", 9),
    ("single-spell-final-sprint", "막판 스퍼트", 0, True, "card", 0),
]


# Artifact rarity (ItemRarity) from game/Assets/Items/<itemId>.asset: transparent artifact art gets a rarity
# gradient behind it. 0 Common, 1 Uncommon, 2 Rare, 3 Epic.
RARITY = {
    "artifact-levi-dagger": 3,
    "artifact-life-gem": 2,
    "artifact-shushushushuk-glove": 3,
}


def data_uri(data: bytes, mime: str) -> str:
    return f"data:{mime};base64," + base64.b64encode(data).decode("ascii")


def icon_uri(item_id: str) -> str:
    image = Image.open(ARTWORK / f"{item_id}.png").convert("RGBA")
    image.thumbnail((ICON_SIZE, ICON_SIZE * 4 // 3), Image.LANCZOS)
    buffer = io.BytesIO()
    image.save(buffer, "PNG", optimize=True)
    return data_uri(buffer.getvalue(), "image/png")


effects = [
    {"id": item_id, "name": name, "duration": duration, "room": room, "fit": fit, "maxStacks": stacks,
     "rarity": RARITY.get(item_id, 0), "src": icon_uri(item_id)}
    for item_id, name, duration, room, fit, stacks in EFFECTS
]

template = (HERE / "template.html").read_text(encoding="utf-8")
template = template.replace("__EFFECTS__", json.dumps(effects, ensure_ascii=False))
template = template.replace("__FONT__", data_uri((ROOT / "game/Assets/Fonts/ONE Mobile POP.ttf").read_bytes(), "font/ttf"))
template = template.replace("__HEART__", data_uri((ROOT / "game/Assets/Art/UI/HudHeart.png").read_bytes(), "image/png"))
(HERE / "status-effects-preview.html").write_text(template, encoding="utf-8")
print(HERE / "status-effects-preview.html")
