"use client";

import { useState } from "react";
import { itemIcon } from "@/lib/site-config";

// Rarity tint behind the artwork, the same colors as the in-game frames (UserArtwork.FrameColor).
const RARITY_BG: Record<string, string> = {
  COMMON: "#f1ece2",
  UNCOMMON: "#cfeec4",
  RARE: "#cfe0fb",
  EPIC: "#e3d0f6",
};

// Small item artwork. Items without exported artwork fall back to an empty tile.
export default function ItemIcon({ itemId, rarity, size = 40 }: { itemId: string; rarity?: string; size?: number }) {
  const [missing, setMissing] = useState(false);
  return (
    <span
      className="item-icon"
      style={{ width: size, height: size, background: (rarity && RARITY_BG[rarity]) || "#f1ece2" }}
      aria-hidden="true"
    >
      {!missing && (
        // Plain img: icons are already small webp files and the error fallback needs the native onError.
        // eslint-disable-next-line @next/next/no-img-element
        <img src={itemIcon(itemId)} alt="" width={size} height={size} loading="lazy" onError={() => setMissing(true)} />
      )}
    </span>
  );
}
