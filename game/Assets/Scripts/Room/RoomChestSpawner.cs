using System;
using System.Collections.Generic;
using TrickalFanGame.Item;
using TrickalFanGame.Resource;
using UnityEngine;

namespace TrickalFanGame.Room
{
    // The built room a chest goes into: its Template for placement, its Run state and the content root that is
    // destroyed with the floor.
    public sealed class RoomChestSite
    {
        public RoomChestSite(RoomPrefab room, RoomTemplateDefinition template, RoomRunState state, RunProgress progress,
            Transform player = null, bool keyFreeFloor = false)
        {
            Player = player;
            KeyFreeFloor = keyFreeFloor;
            Room = room != null ? room : throw new ArgumentNullException(nameof(room));
            Template = template != null ? template : throw new ArgumentNullException(nameof(template));
            State = state ?? throw new ArgumentNullException(nameof(state));
            Progress = progress != null ? progress : throw new ArgumentNullException(nameof(progress));
        }

        // Balance-1: the artifacts a chest may give (the Run's selection pool) and the Run's floor count, which picks
        // the chest reward rates. Without a pool a normal chest's artifact becomes its fallback spell.
        public IReadOnlyList<ItemDefinition> ArtifactPool { get; private set; }
        public int RunFloorCount { get; private set; }

        public RoomChestSite WithRewards(IReadOnlyList<ItemDefinition> artifactPool, int runFloorCount)
        {
            ArtifactPool = artifactPool;
            RunFloorCount = runFloorCount;
            return this;
        }

        public RoomPrefab Room { get; }
        public RoomTemplateDefinition Template { get; }
        public RoomRunState State { get; }
        public RunProgress Progress { get; }
        // Drop-1: the room is on the key-free floor, so its clear and Layout chests are never golden.
        public bool KeyFreeFloor { get; }
        // A new chest never appears on top of the player, who is usually still in the room when it clears.
        public Transform Player { get; }
        public Vector2? AvoidLocal => Player != null ? Room.transform.InverseTransformPoint(Player.position) : null;
        public Transform Parent => Room.Node != null && Room.Node.ContentRoot != null
            ? Room.Node.ContentRoot.transform
            : Room.transform;

        // The old clear drop fell at the room controller; chests prefer the same point. Ell-1: a multi-cell room's
        // center is the blocked corner, so its chests prefer the center of the cell the player stands in.
        public Vector2 PreferredLocal => RoomShapes.IsMultiCell(Template.Shape)
            ? PreferredMultiCellLocal(Template.Shape, Template.Profile.InteriorSize, AvoidLocal)
            : Room.Controller != null
                ? (Vector2)Room.transform.InverseTransformPoint(Room.Controller.transform.position)
                : Vector2.zero;

        // The center of the room's cell nearest the player (the bend cell without a player).
        public static Vector2 PreferredMultiCellLocal(RoomShapeKind shape, Vector2 interiorSize, Vector2? playerLocal)
        {
            Vector2 best = RoomShapes.LocalCellCenter(shape, RoomShapes.HubCell(shape), interiorSize);
            if (!playerLocal.HasValue) return best;
            float bestDistance = (best - playerLocal.Value).sqrMagnitude;
            foreach (RoomGridPosition cell in RoomShapes.Cells(shape))
            {
                Vector2 center = RoomShapes.LocalCellCenter(shape, cell, interiorSize);
                float distance = (center - playerLocal.Value).sqrMagnitude;
                if (distance >= bestDistance) continue;
                best = center;
                bestDistance = distance;
            }

            return best;
        }
    }

    // Chest-1: puts a chest into a room at a safe position and, when it opens, drops its rolled contents at free points
    // around its solid body as ordinary floor pickups (Chest-2: a golden special reward is an ordinary ItemPickup). The first position is stored in the chest's Run state, so a
    // rebuilt room puts the chest back on the same spot. An opened chest from an earlier build never drops again.
    public static class RoomChestSpawner
    {
        public const string DevelopmentChestPrefix = "dev-chest-";
        public const uint DevelopmentSeedSalt = 0x7A3C51E9u;
        public const uint AuthoredSeedSalt = 0x3C6EF372u;

        public static TreasureChest Spawn(ChestContentTable table, RoomChestSite site, string chestId, ChestKind kind,
            int contentSeed, out string error) =>
            Spawn(table, site, chestId, kind, contentSeed, null, out error);

        // placedLocal skips the placement search for a chest placed for the first time (Jjangsem-1 copies pick their
        // own spot); a chest with a recorded position always returns there.
        public static TreasureChest Spawn(ChestContentTable table, RoomChestSite site, string chestId, ChestKind kind,
            int contentSeed, Vector2? placedLocal, out string error) =>
            Spawn(table, site, chestId, kind, contentSeed, placedLocal, false, out error);

        // forceItem (Balance-1 item pity) is recorded with the chest, so a rebuilt room restores the same item.
        public static TreasureChest Spawn(ChestContentTable table, RoomChestSite site, string chestId, ChestKind kind,
            int contentSeed, Vector2? placedLocal, bool forceItem, out string error)
        {
            if (table == null)
            {
                error = "A chest requires a chest content table.";
                return null;
            }

            if (!table.TryValidate(out error)) return null;

            if (site == null)
            {
                error = "A chest requires a room site.";
                return null;
            }

            ChestRunState existing = site.State.GetChest(chestId);
            if (existing != null && existing.IsDiscarded)
            {
                error = $"Chest '{chestId}' left with its floor.";
                return null;
            }

            Vector2 local;
            if (existing != null && existing.HasPosition) local = existing.LocalPosition;
            else if (placedLocal.HasValue) local = placedLocal.Value;
            else if (!ChestPlacement.TryFindSafeLocalPosition(site.Template, site.Room.gameObject, site.PreferredLocal,
                         OccupiedLocal(site), site.AvoidLocal, out local, out error))
            {
                return null;
            }

            GameObject instance = UnityEngine.Object.Instantiate(table.ChestPrefab.gameObject,
                site.Room.transform.TransformPoint(local), Quaternion.identity, site.Parent);
            instance.name = $"Chest {kind} - {site.State.RoomId} {chestId}";
            TreasureChest chest = instance.GetComponent<TreasureChest>();
            try
            {
                chest.Configure(chestId, kind);
                bool isClosed = chest.Bind(site.State, site.Progress);
                site.State.TryRecordChestPosition(chestId, local);
                site.State.TryRecordChestContentSeed(chestId, contentSeed);
                if (forceItem) site.State.TryRecordChestForcedItem(chestId);
                if (isClosed)
                {
                    ChestContents contents = RollContents(table, site, chestId, kind, contentSeed);
                    chest.Opened += (opened, _) => SpawnContents(table, opened, contents, site);
                }
            }
            catch (Exception exception)
            {
                DestroyObject(instance);
                error = exception.Message;
                return null;
            }

            error = null;
            return chest;
        }

        // The contents of a chest of this room: the Run length's reward rates and the chest's recorded pity flag.
        public static ChestContents RollContents(ChestContentTable table, RoomChestSite site, string chestId,
            ChestKind kind, int contentSeed)
        {
            bool forced = site.State.GetChest(chestId)?.ForcesItem == true;
            return table.RollContents(contentSeed, kind, table.RatesFor(site.RunFloorCount), forced);
        }

        // T7: the chests a Layout authors stand on their cell from the room's first build. Only a chest the Run has
        // not recorded yet is placed here; a recorded one (closed, opened or gone with its floor) is the clear reward
        // spawner's to rebuild, the same as every other chest of the room.
        public static bool TrySpawnAuthoredChests(ChestContentTable table, RoomChestSite site, int roomContentSeed,
            out List<TreasureChest> spawned, out string error)
        {
            spawned = new List<TreasureChest>();
            if (site == null)
            {
                error = "Authored chests require a room site.";
                return false;
            }

            IReadOnlyList<RoomTemplateChest> authored = site.Template.AuthoredChests;
            for (int index = 0; index < authored.Count; index++)
            {
                RoomTemplateChest chest = authored[index];
                if (site.State.GetChest(chest.ChestId) != null) continue;
                TreasureChest placed = Spawn(table, site, chest.ChestId,
                    ChestContentTable.ResolveKindForFloor(chest.Kind, site.KeyFreeFloor),
                    DeriveAuthoredSeed(roomContentSeed, chest.ChestId), chest.LocalPosition, out error);
                if (placed == null)
                {
                    error = $"Authored chest '{chest.ChestId}' could not be placed. {error}";
                    return false;
                }

                spawned.Add(placed);
            }

            error = null;
            return true;
        }

        // Keyed by the stable chest ID, so editing another cell of the Layout never changes this chest's contents.
        public static int DeriveAuthoredSeed(int roomContentSeed, string chestId)
        {
            uint hash = 2166136261u;
            foreach (char character in chestId ?? string.Empty)
                hash = unchecked((hash ^ character) * 16777619u);
            return FloorGenerator.DeriveSeed(roomContentSeed, unchecked((int)hash), AuthoredSeedSalt);
        }

        // Development panel: an extra chest of a chosen kind in the current room, recorded in the room state like
        // any chest, so it opens once and leaves with the floor.
        public static TreasureChest SpawnDevelopmentChest(ChestContentTable table, RoomChestSite site,
            int roomContentSeed, ChestKind kind, out string error)
        {
            if (site == null)
            {
                error = "A development chest requires a room site.";
                return null;
            }

            int number = 1;
            while (site.State.GetChest($"{DevelopmentChestPrefix}{number:00}") != null) number++;
            return Spawn(table, site, $"{DevelopmentChestPrefix}{number:00}", kind,
                FloorGenerator.DeriveSeed(roomContentSeed, number, DevelopmentSeedSalt), out error);
        }

        public static List<GameObject> SpawnContents(ChestContentTable table, TreasureChest chest,
            ChestContents contents, RoomChestSite site)
        {
            List<GameObject> spawned = new();
            if (table == null || chest == null || contents == null || site == null) return spawned;
            // Chest-2: the special reward skips artifacts the opening player already holds at their stack limit.
            // Balance-1: a golden chest falls back to the treasure pool, and a normal chest's artifact comes from it;
            // a normal chest whose artifact finds no candidate gives its fallback spell instead.
            ItemDefinition special = table.ResolveArtifact(contents,
                site.Player != null ? site.Player.GetComponentInParent<PlayerInventory>() : null, site.ArtifactPool,
                site.Progress.RunSeed, $"{site.State.RoomId}:{chest.ChestId}:chest");
            ItemDefinition spellItem = contents.Spell ??
                                       (contents.HasArtifact && special == null ? contents.FallbackSpell : null);
            int batteryIndex = contents.HasBattery ? contents.Consumables.Count : -1;
            // Power-3: the chest's 권능 comes after the battery; none when the player holds the only one there is.
            ItemDefinition power = table.ResolvePower(contents, site.Player != null
                ? ActivePowerOffers.HeldPower(site.Player.GetComponentInParent<PlayerInventory>())
                : null);
            if (power != null && table.PowerPickupPrefab == null) power = null;
            int powerIndex = power != null ? contents.Consumables.Count + (contents.HasBattery ? 1 : 0) : -1;
            int total = contents.Consumables.Count + (contents.HasBattery ? 1 : 0) + (power != null ? 1 : 0) +
                        (spellItem != null ? 1 : 0) + (special != null ? 1 : 0);
            Transform room = site.Room.transform;
            List<Vector2> otherChests = new();
            foreach (TreasureChest other in site.Parent.GetComponentsInChildren<TreasureChest>(false))
                if (other != chest) otherChests.Add(room.InverseTransformPoint(other.transform.position));
            ChestPlacement.TryPlaceDrops(site.Template.Profile.MovementBounds, ChestPlacement.DropBlockers(room.gameObject),
                room.InverseTransformPoint(chest.transform.position), otherChests, total,
                out List<Vector2> positions, site.AvoidLocal, true);
            if (positions.Count < total)
                throw new InvalidOperationException($"No safe floor for chest {chest.ChestId}.");
            for (int index = 0; index < total; index++)
            {
                Vector3 position = room.TransformPoint(positions[index]);
                if (index < contents.Consumables.Count)
                {
                    ResourceDropEntry entry = contents.Consumables[index];
                    GameObject pickup = UnityEngine.Object.Instantiate(entry.Prefab, position, Quaternion.identity,
                        site.Parent);
                    pickup.name = $"Chest Drop {entry.DropId} - {site.State.RoomId} {chest.ChestId}";
                    if (pickup.TryGetComponent(out RunResourcePickup resourcePickup))
                        resourcePickup.BindRunProgress(site.Progress);
                    // Elif-2: each gold pickup in the chest rolls on its own to become a permanent elif.
                    if (site.Progress != null)
                        PermanentElif.TryConvertSpawnedGold(pickup, site.Progress.RunSeed, site.Progress.HasRunSeed,
                            site.State.RoomId, chest.ChestId, index);
                    spawned.Add(pickup);
                    continue;
                }

                if (index == batteryIndex)
                {
                    GameObject battery = UnityEngine.Object.Instantiate(contents.Battery, position,
                        Quaternion.identity, site.Parent);
                    battery.name = $"Chest Battery - {site.State.RoomId} {chest.ChestId}";
                    spawned.Add(battery);
                    continue;
                }

                if (index == powerIndex)
                {
                    ActivePowerPickup powerPickup = UnityEngine.Object.Instantiate(table.PowerPickupPrefab, position,
                        Quaternion.identity, site.Parent);
                    powerPickup.name = $"Chest Power {power.ItemId} - {site.State.RoomId} {chest.ChestId}";
                    // Never held, so it starts with a full gauge. The player is touching the chest, so a held 권능
                    // does not swap until they step off and back on.
                    powerPickup.Configure(power, $"{site.State.RoomId}-{chest.ChestId}-power",
                        ActivePowerPickup.NoStoredCharge, true);
                    spawned.Add(powerPickup.gameObject);
                    continue;
                }

                if (special != null && index == total - 1)
                {
                    ItemPickup artifact = UnityEngine.Object.Instantiate(table.ArtifactPickupPrefab, position,
                        Quaternion.identity, site.Parent);
                    artifact.name = $"Chest Artifact {special.ItemId} - {site.State.RoomId} {chest.ChestId}";
                    artifact.Configure(special);
                    spawned.Add(artifact.gameObject);
                    continue;
                }

                SingleUseItemPickup spell = UnityEngine.Object.Instantiate(table.SpellPickupPrefab, position,
                    Quaternion.identity, site.Parent);
                spell.name = $"Chest Spell {spellItem.ItemId} - {site.State.RoomId} {chest.ChestId}";
                // The player is touching the chest, so a full slot does not swap until they step off and back on.
                spell.Configure(spellItem, $"{site.State.RoomId}-{chest.ChestId}-spell", true);
                spawned.Add(spell.gameObject);
            }

            return spawned;
        }

        internal static List<Vector2> OccupiedLocal(RoomChestSite site)
        {
            List<Vector2> occupied = new();
            foreach (TreasureChest other in site.Parent.GetComponentsInChildren<TreasureChest>(false))
                occupied.Add(site.Room.transform.InverseTransformPoint(other.transform.position));
            return occupied;
        }

        private static void DestroyObject(GameObject target)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(target);
            else UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
