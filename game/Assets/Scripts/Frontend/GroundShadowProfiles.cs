using System;
using System.Collections.Generic;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using TrickalFanGame.Shop;
using UnityEngine;

namespace TrickalFanGame.Frontend
{
    // User-reviewed values live in Resources, independent of shared prefab variants and object names.
    public static class GroundShadowProfiles
    {
        public const string SpellProfileId = "single-spell-afterimage";
        // 잠복형 under the floor (mound, including the warning) has its own reviewed shadow (2026-11-04).
        public const string AmbushBurrowedProfileId = "AmbushFairy-burrowed";
        [Serializable] public sealed class Entry
        {
            public int number;
            public string id;
            public float widthMultiplier, thickness, offsetX, offsetY, opacity;
        }
        [Serializable] private sealed class Catalog { public Entry[] entries; }
        private static Dictionary<string, Entry> entries;

        public static bool TryGet(string id, out Entry entry)
        {
            if (entries == null)
            {
                entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
                TextAsset asset = Resources.Load<TextAsset>("GroundShadowProfiles");
                if (asset != null)
                    foreach (Entry value in JsonUtility.FromJson<Catalog>(asset.text).entries)
                        entries.Add(value.id, value);
            }
            entry = null;
            return !string.IsNullOrEmpty(id) && entries.TryGetValue(id, out entry);
        }

        public static string ResolveId(GameObject owner, string explicitId)
        {
            if (owner.GetComponent<PlayerMovement>() != null) return "player-erpin";
            var item = owner.GetComponent<ItemPickup>();
            if (item != null) return ResolveItemId(item.Definition);
            var spell = owner.GetComponent<SingleUseItemPickup>();
            if (spell != null) return ResolveItemId(spell.Definition);
            var power = owner.GetComponent<ActivePowerPickup>();
            if (power != null) return ResolveItemId(power.Definition);
            var resource = owner.GetComponent<RunResourcePickup>();
            if (resource != null) return resource.ResourceType switch
            {
                RunResourceType.Key => "KeyPickup", RunResourceType.Bomb => "BombPickup", _ => "ElifPickup",
            };
            if (owner.GetComponent<HealthPickup>() != null) return "HealthPickup";
            if (owner.GetComponent<SPPickup>() != null) return "SPPickup";
            // Battery-1: the 권능 battery pack.
            if (owner.GetComponent<PowerBatteryPickup>() != null) return "PowerBatteryPickup";
            if (owner.GetComponent<PlacedBomb>() != null) return "PlacedBomb";
            var chest = owner.GetComponent<TreasureChest>();
            if (chest != null) return "chest-" + chest.Kind + "-" + chest.IsOpened;
            var trap = owner.GetComponent<RoomTrap>();
            if (trap != null) return RoomTrap.ArtworkIdOf(trap.Kind);
            // 새마음금고 황금 기둥 keeps the gold-rock kind but has its own drawing and shadow.
            if (owner.GetComponent<TrickalFanGame.Enemy.SaemaeumGoldPillar>() != null)
                return TrickalFanGame.Enemy.SaemaeumGoldPillar.ShadowProfileId;
            // Shop room decorations share one shadow per kind of art (2026-11-26).
            var decor = owner.GetComponent<ShopDecorPiece>();
            if (decor != null && !string.IsNullOrEmpty(decor.ShadowProfileId)) return decor.ShadowProfileId;
            var obstacle = owner.GetComponent<DestructibleObstacle>();
            if (obstacle != null && string.IsNullOrEmpty(explicitId))
            {
                string id = obstacle.VariantId == "tree" ? "tree" : "obstacle-" + obstacle.VariantId;
                if (TryGet(id, out _)) return id;
            }
            var artwork = owner.GetComponent<FairyKingdomArtworkView>();
            if (artwork != null)
            {
                switch (artwork.ArtworkId)
                {
                    case "crumb-minion-pink": return "BuseureogiCrumbMinion";
                    case "crumb-minion-cream": return "crumb-cream";
                    case "crumb-minion-chocolate": return "crumb-chocolate";
                    case "terrain-pillar": return "pillar";
                }
            }
            var ambush = owner.GetComponent<TrickalFanGame.Enemy.AmbushEnemyController>();
            if (ambush != null && ambush.IsBurrowed && TryGet(AmbushBurrowedProfileId, out _))
                return AmbushBurrowedProfileId;
            var keeper = owner.GetComponent<ShopKeeper>();
            if (keeper != null && keeper.Portrait != null)
                return keeper.Portrait.sprite == UserArtwork.Load(ShopKeeper.GoldiArtworkKey) ? "npc-goldi" : "npc-sist";
            var chapelKeeper = owner.GetComponent<TrickalFanGame.Chapel.ChapelKeeper>();
            if (chapelKeeper != null)
                return chapelKeeper.Kind == TrickalFanGame.Room.ChapelKeeperKind.Speaky ? "npc-speaky-as-nere" : "npc-nere";
            return explicitId;
        }

        public static string ResolveItemId(ItemDefinition definition) => definition == null ? null :
            definition.Kind == ItemKind.Artifact ? definition.ItemId : SpellProfileId;
    }
}
