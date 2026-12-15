// Values the beta launch still has to decide (docs/38 §6). Leave a value null until it is decided: the pages
// then show a "coming soon" state instead of a broken link.
export const SITE = {
  gameName: "던전 앤 볼",
  version: "0.1.0",
  versionLabel: "Beta 0.1.0",
  // YouTube video id of the intro video, e.g. "dQw4w9WgXcQ". Null until the video is public.
  introVideoId: "Iuf-u3SZ6Kk" as string | null,
  // Build download (G1 hosting). Null until the build is uploaded.
  downloadUrl: "https://gaeballbing.itch.io/dungeon-and-ball" as string | null,
  downloadSize: "754MB" as string | null,
  releasedAt: "2026-12",
  exeName: "DungeonAndBall.exe",
  platform: "Windows 10 / 11 (64비트)",
  // One-line notice on the home page. Null hides it.
  notice: null as { text: string; date: string } | null,
};

// In-game keys (2026-12-07 code: PlayerMovement WASD, PlayerAttack arrows, PlayerSkill Space,
// PlayerUltimate Q, PlayerSpellSlot Shift, PlayerPowerSlot R, PlayerBombController F, E shop/chapel/portal interact, Esc pause).
// Same keys and order as Unity GameControls.Bindings (pause key strip and home help 조작 tab, Help-0 2026-12-15).
export const CONTROLS: { keys: string[]; label: string }[] = [
  { keys: ["W", "A", "S", "D"], label: "이동" },
  { keys: ["←", "↑", "↓", "→"], label: "기본 공격" },
  { keys: ["Space"], label: "저학년 스킬" },
  { keys: ["Q"], label: "고학년 스킬" },
  { keys: ["Shift"], label: "스펠" },
  { keys: ["R"], label: "교주의 권능" },
  { keys: ["F"], label: "폭탄" },
  { keys: ["E"], label: "상호작용" },
  { keys: ["Esc"], label: "일시정지" },
];

const CHARACTER_PORTRAITS: Record<string, string> = {
  erpin: "/site/erpin.webp",
};

export function characterPortrait(characterId: string): string | null {
  return CHARACTER_PORTRAITS[characterId] ?? null;
}

// Item icons are exported from game/Assets/Resources/UserArtwork into public/items/<itemId>.webp.
export type ItemKind = "artifact" | "spell" | "power";

export const ITEM_KIND_LABELS: Record<ItemKind, string> = { artifact: "아티팩트", spell: "스펠", power: "권능" };

// Item IDs are stable keys whose prefix fixes the kind (docs/game/items.md): active- = 권능; single-spell-, jjangsem-
// and the old spell- = 스펠; artifact- and item- = 아티팩트.
export function itemKind(itemId: string): ItemKind {
  if (itemId.startsWith("active-")) return "power";
  if (/^(single-spell|jjangsem|spell)-/.test(itemId)) return "spell";
  return "artifact";
}

export function itemIcon(itemId: string): string {
  return `/items/${itemId}.webp`;
}

export const RARITY_LABEL: Record<string, string> = {
  COMMON: "일반",
  UNCOMMON: "고급",
  RARE: "희귀",
  EPIC: "전설",
};

// Known issues on the feedback page. Static until there is an admin screen (docs/38 §4.3): edit here and redeploy.
export const KNOWN_ISSUES: { status: "fixing" | "known"; text: string }[] = [
  { status: "known", text: "첫 실행 때 Windows 보안 경고가 뜰 수 있어요. ‘추가 정보 → 실행’을 눌러 주세요." },
];
