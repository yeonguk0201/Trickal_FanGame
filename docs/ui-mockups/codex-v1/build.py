"""Build the offline codex (도감) menu concept from the backend item catalog and existing project artwork."""
import base64
import io
import json
import re
import subprocess
from pathlib import Path

from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
ARTWORK = ROOT / "game/Assets/Resources/UserArtwork"
ITEMS = ROOT / "game/Assets/Items"
THUMB = 320

# The catalog is TypeScript; transpile it with the backend's own typescript and print the entries as JSON.
CATALOG_JS = r"""
const fs = require('fs'), path = require('path');
const ts = require(path.join(process.argv[1], 'node_modules', 'typescript'));
const src = fs.readFileSync(path.join(process.argv[1], 'src/contracts/item-catalog.ts'), 'utf8');
const js = ts.transpileModule(src, { compilerOptions: { module: ts.ModuleKind.CommonJS } }).outputText;
const mod = { exports: {} };
new Function('module', 'exports', 'require', js)(mod, mod.exports, require);
process.stdout.write(JSON.stringify(mod.exports.ITEM_CATALOG.map(x => ({ id: x.id, name: x.name,
  desc: x.description, rarity: x.rarity, active: x.isActive, maxStacks: x.maxStacks,
  effects: [...x.effects, ...(x.exclusiveEffects || [])] }))));
"""
RARITY = {"COMMON": 0, "UNCOMMON": 1, "RARE": 2, "EPIC": 3}
# ItemKind in game/Assets/Scripts/Item/ItemKind.cs: 0 Artifact, 2 SingleUseSpell, 3 JjangsemSpell, 5 Active (권능).
SECTION = {0: "artifact", 2: "spell", 3: "jjangsem", 5: "power"}

# Stack summary (mockup only). Names for the effects that carry a stack rule in the catalog; the Unity codex should
# build these lines from ItemEffectStackRule rather than from a hand list.
# key: effect type -> (name, magnitude format, secondary name, secondary format, integer-step name, threshold name)
PCT = lambda v: f"{v * 100:g}%p"
HALF_HEART = lambda v: "반 칸" if v == 1 else f"{v / 2:g}칸"
STACK_NAMES = {
    "AttackDamageAura": ("주변 피해", PCT),
    "MoveSpeedPercentBelowHealth": ("이동속도", PCT),
    "HealOnKillEveryN": ("처치 회복", PCT),
    "DistanceDamage": ("거리 추가 피해", PCT),
    "ProjectileLifetimePercent": ("사거리 증가", PCT),
    "SplitOnHit": ("분열", PCT),
    "DirectDamagePercentVsDebuffed": ("디버프 적 피해", PCT),
    "MaxSP": ("최대 SP 증가", PCT),
    "UltimateCooldownReductionPercent": ("고학년 쿨타임 감소", PCT),
    "HealOverTimeBelowHealthOnce": ("회복량", PCT),
    "BasicAttackHitLightning": ("번개 피해", PCT),
    "Flight": ("비행", PCT),
    "BasicAttackPoison": ("중독 확률", PCT),
    "PlayerSizePercent": ("몸 크기 증가", PCT),
    "HealOnLowerGradeSkillEveryN": ("저학년 스킬 회복", PCT),
    "ShieldOnCombatRoomEntry": ("방어막", HALF_HEART),
    "ExecuteBelowHealth": ("즉시 처치 기준", PCT),
    "BasicAttackHitExplosion": ("폭발 피해", PCT),
    "BasicAttackBurn": ("화상 확률", PCT),
    "BasicAttackShock": ("감전 확률", PCT),
    "DirectDamagePercentVsBurning": ("화상 적 직접 피해", PCT),
    "SkillDamagePercentVsShocked": ("감전 적 스킬 피해", PCT),
    "CriticalBonusVsShocked": ("감전 적 치명타 보너스", PCT),
    "KillFrenzy": ("처치 연격 기본 공격 피해", PCT),
    "KillFrenzyKnockbackPercent": ("처치 연격 넉백", PCT),
    "NegateLethalDamageOnce": ("사망 피해 무효화", PCT),
    "WaterStreamAttack": ("물줄기 공격", PCT),
    "MariDynamite": ("다이너마이트", PCT),
}
SECONDARY = {"KillFrenzy": ("공격속도", PCT)}
INTEGER_STEP = {"HealOnKillEveryN": "필요 처치 수", "BasicAttackHitLightning": "필요 적중 수",
                "BasicAttackHitExplosion": "필요 적중 수", "HealOnLowerGradeSkillEveryN": "필요 시전 수"}
# ItemEffectStackRule.IsAcquireEffect: these act on every pickup whatever the rule says.
ACQUIRE = {"GainGoldOnAcquire", "GainPermanentElifRollOnAcquire", "ShieldOnAcquireMaxHealthPercent", "PowerOvercharge"}


# Effects without a rule repeat in full per stack; these few repeat differently (ArtifactEffectDescription.Repeated).
REPEAT_NOTES = {"MoveSpeedPenaltyPercent": "이동속도 감소는 곱으로 쌓임", "BounceBetweenEnemies": "스택마다 튕김 +1회"}
STACK_NAMES["SkillProjectileBonusAtSP"] = ("에르핀 전용 투사체 추가", PCT)


def step_text(rule):
    at = [rule["stepStartStack"] + i * rule["stepInterval"] for i in range(rule["stepCount"])]
    if rule["stepInterval"] == 1:
        return f"{at[0]}~{at[-1]}스택은 스택마다"
    return "·".join(map(str, at)) + "스택에"


def stack_lines(entry):
    """How each further stack changes the artifact, in short lines (ItemEffectStackRule semantics)."""
    lines, plain, acquire, notes = [], False, False, []
    cap = entry["maxStacks"]
    for effect in entry["effects"]:
        rule, kind = effect.get("stack"), effect["type"]
        if kind in ACQUIRE:
            acquire = True
            continue
        if not rule:
            plain = True
            if kind in REPEAT_NOTES and REPEAT_NOTES[kind] not in notes:
                notes.append(REPEAT_NOTES[kind])
            continue
        name, fmt = STACK_NAMES.get(kind, (kind, PCT))
        limit = rule.get("limit", 0)
        last_step = (rule["stepStartStack"] + (rule["stepCount"] - 1) * rule["stepInterval"]
                     if rule.get("stepStartStack") else 0)
        until = f" ({limit}스택까지)" if limit > 1 and limit not in (cap, last_step) else ""
        grows = []
        if rule.get("magnitudePerStack"):
            grows.append(f"{name} +{fmt(rule['magnitudePerStack'])}")
        if rule.get("secondaryMagnitudePerStack"):
            sname, sfmt = SECONDARY.get(kind, ("보조 효과", PCT))
            grows.append(f"{sname} +{sfmt(rule['secondaryMagnitudePerStack'])}")
        if rule.get("radiusPerStack"):
            grows.append(f"반경 +{rule['radiusPerStack']:g}m")
        steps = []
        if rule.get("stepStartStack"):
            at = step_text(rule)
            if rule.get("integerAmountPerStep"):
                steps.append(f"{at} {INTEGER_STEP.get(kind, '횟수')} {rule['integerAmountPerStep']:+d}")
            if rule.get("healthThresholdPerStep"):
                steps.append(f"{at} 발동 HP 기준 +{PCT(rule['healthThresholdPerStep'])}")
            if rule.get("magnitudePerStep"):
                steps.append(f"{at} {name} +{fmt(rule['magnitudePerStep'])}")
        if grows:
            lines.append("스택당 " + ", ".join(grows) + ("" if steps else until))
        for i, text in enumerate(steps):
            lines.append(text + (until if i == len(steps) - 1 and not grows else ""))
        if not grows and not steps:
            lines.append(f"{name}: 중첩되지 않음" if limit == 1 else f"{name}: {limit}스택까지 중첩")
    if plain:
        # Rule lines first; the plain "adds up" line and its exceptions follow.
        lines.append("그 밖의 효과는 스택마다 그대로 더해짐" if lines
                     else "효과가 스택마다 그대로 더해짐" if notes else "모든 효과가 스택마다 그대로 더해짐")
        lines.extend(notes)
    if acquire:
        lines.append("획득 효과는 얻을 때마다 다시 발동")
    if cap > 0:
        lines.append(f"효과 최대 {cap}스택")
    return lines


def load_catalog():
    out = subprocess.run(["node", "-e", CATALOG_JS, str(ROOT / "backend")], capture_output=True, check=True)
    return json.loads(out.stdout.decode("utf-8"))


def item_kind(item_id: str):
    asset = ITEMS / f"{item_id}.asset"
    if not asset.exists():
        return None
    text = asset.read_text(encoding="utf-8")
    kind = re.search(r"^  kind: (\d+)", text, re.M)
    active = re.search(r"^  isActive: (\d+)", text, re.M)
    if not kind or not active or active.group(1) != "1":
        return None
    return int(kind.group(1))


def data_uri(data: bytes, mime: str) -> str:
    return f"data:{mime};base64," + base64.b64encode(data).decode("ascii")


def webp_uri(path: Path, size, quality=86) -> str:
    image = Image.open(path).convert("RGBA")
    image.thumbnail(size, Image.LANCZOS)
    buffer = io.BytesIO()
    image.save(buffer, "WEBP", quality=quality, method=4)
    return data_uri(buffer.getvalue(), "image/webp")


items = []
for entry in load_catalog():
    section = SECTION.get(item_kind(entry["id"]))
    art = ARTWORK / f"{entry['id']}.png"
    if section is None or not entry["active"] or not art.exists():
        continue
    items.append({"id": entry["id"], "name": entry["name"], "desc": entry["desc"], "rarity": RARITY[entry["rarity"]],
                  "section": section, "maxStacks": entry["maxStacks"],
                  "stack": stack_lines(entry) if section == "artifact" else [], "src": webp_uri(art, (THUMB, THUMB))})

counts = {s: sum(1 for i in items if i["section"] == s) for s in ("artifact", "spell", "jjangsem", "power")}
template = (HERE / "template.html").read_text(encoding="utf-8")
template = template.replace("__ITEMS__", json.dumps(items, ensure_ascii=False))
template = template.replace("__FONT__", data_uri((ROOT / "game/Assets/Fonts/ONE Mobile POP.ttf").read_bytes(), "font/ttf"))
template = template.replace("__BACKGROUND__", webp_uri(ARTWORK / "menu-library-background.png", (1920, 1080), 82))
template = template.replace("__ARROW__", webp_uri(ROOT / "game/Assets/Art/UI/Menu/UI_Menu_ArrowLeft.png", (128, 128)))
(HERE / "codex-preview.html").write_text(template, encoding="utf-8")
print(HERE / "codex-preview.html", counts)
