using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrickalFanGame.Room
{
    // Chest-0: picks a chest position in a room. The result is the Layout grid point nearest the preferred point that
    // the player can stand on and walk to from the doors, clear of every obstacle (destructible ones count as intact),
    // of each required door passage including the safe entry point, of chests already placed, of floor trap cells
    // (Trap-1) and of the avoided point (the player when a room clears). The search only reads the Template and the
    // room's authored obstacles and traps. Paths follow the player's feet, so one-cell gaps stay open, and a point
    // with room for a full chest's contents is preferred over a nearer one without. A point the player walks to
    // without breaking anything comes first; failing that, one reached by breaking hit-breakable obstacles.
    // A solid chest drops its contents outside its body: FindContentPositions picks free points on expanding rings around it.
    public static class ChestPlacement
    {
        public const float ChestWorldSize = 0.8f;
        // The largest floor pickup (bomb) has a 0.25 world radius.
        public const float MaximumPickupRadius = 0.25f;
        // Content rings: the first clears the chest body's corners (half size × √2) by a pickup, the second takes what
        // does not fit.
        public const float InnerContentRadius = ChestWorldSize * 0.5f * 1.4143f + MaximumPickupRadius + 0.05f;
        public const float OuterContentRadius = InnerContentRadius + MaximumPickupRadius * 2f;
        public const int MaximumContentCount = 7;
        // Room for a pickup between two chests.
        public const float MinimumChestSpacing = ChestWorldSize + MaximumPickupRadius * 2f + 0.2f;
        // The chest body never appears on top of the avoided point (the player's center).
        public const float AvoidClearance = ChestWorldSize * 0.5f + RoomObstacleLayout.ActorRadius + 0.1f;

        private const int RingSteps = 12;
        // Spreads consecutive picks around the ring instead of filling one side first.
        private static readonly int[] RingOrder = { 0, 6, 3, 9, 1, 7, 4, 10, 2, 8, 5, 11 };

        public static float ChestHalfSize => ChestWorldSize * 0.5f;

        public static bool TryFindSafeLocalPosition(RoomTemplateDefinition template, GameObject room,
            Vector2 preferredLocal, IReadOnlyList<Vector2> occupiedLocal, out Vector2 position, out string error) =>
            TryFindSafeLocalPosition(template, room, preferredLocal, occupiedLocal, null, out position, out error);

        public static bool TryFindSafeLocalPosition(RoomTemplateDefinition template, GameObject room,
            Vector2 preferredLocal, IReadOnlyList<Vector2> occupiedLocal, Vector2? avoidLocal, out Vector2 position,
            out string error) =>
            TryFindSafeLocalPosition(template, room, preferredLocal, occupiedLocal, avoidLocal, MinimumChestSpacing,
                out position, out error);

        // minimumSpacing is the center distance kept from occupiedLocal. Jjangsem-1 copies fall back to
        // ChestWorldSize (bodies touching but not overlapping) when the room has no room left at the full spacing;
        // chests push freely, so the player can still separate them.
        // A chest copy (Jjangsem-1 멜룬카드) next to its original: the full spacing first, then bodies touching, and
        // only when the room has no floor left, on a floor trap (2026-11-30: tall-pendulum-steps keeps its diamond
        // chest among periodic spikes, so its copy stands on one and is opened between the spikes).
        public static bool TryFindCopyLocalPosition(RoomTemplateDefinition template, GameObject room,
            Vector2 originalLocal, IReadOnlyList<Vector2> occupiedLocal, Vector2? avoidLocal, out Vector2 position,
            out string error) =>
            TryFindSafeLocalPosition(template, room, originalLocal, occupiedLocal, avoidLocal, MinimumChestSpacing,
                out position, out error) ||
            TryFindSafeLocalPosition(template, room, originalLocal, occupiedLocal, avoidLocal, ChestWorldSize,
                out position, out error) ||
            TryFindSafeLocalPosition(template, room, originalLocal, occupiedLocal, avoidLocal, ChestWorldSize, true,
                out position, out error);

        public static bool TryFindSafeLocalPosition(RoomTemplateDefinition template, GameObject room,
            Vector2 preferredLocal, IReadOnlyList<Vector2> occupiedLocal, Vector2? avoidLocal, float minimumSpacing,
            out Vector2 position, out string error) =>
            TryFindSafeLocalPosition(template, room, preferredLocal, occupiedLocal, avoidLocal, minimumSpacing, false,
                out position, out error);

        // allowOnFloorTraps lifts only the floor trap rule; walls, obstacles, pits and door passages still apply.
        public static bool TryFindSafeLocalPosition(RoomTemplateDefinition template, GameObject room,
            Vector2 preferredLocal, IReadOnlyList<Vector2> occupiedLocal, Vector2? avoidLocal, float minimumSpacing,
            bool allowOnFloorTraps, out Vector2 position, out string error)
        {
            position = default;
            if (template == null || template.Profile == null)
            {
                error = "Chest placement requires a Room Template with a profile.";
                return false;
            }

            if (template.DoorSlots.Count == 0)
            {
                error = $"Template '{template.TemplateId}' has no door to reach a chest from.";
                return false;
            }

            if (!RoomObstacleLayout.TryCollectFootprints(room, out List<RoomObstacleFootprint> footprints, out error))
                return false;

            List<RoomObstacleFootprint> floorTraps = allowOnFloorTraps
                ? new List<RoomObstacleFootprint>()
                : RoomObstacleLayout.CollectFloorTraps(room);
            Rect bounds = template.Profile.MovementBounds;
            Vector2 origin = template.DoorSlots[0].SafeEntryPosition;
            List<Rect> doorPassages = new();
            foreach (RoomTemplateDoor door in template.DoorSlots)
            {
                doorPassages.Add(RoomObstacleLayout.Expand(RoomTemplateGeometry.RequiredDoorPassageBounds(door),
                    RoomObstacleLayout.ActorRadius + ChestHalfSize));
            }

            // A point reached with every obstacle standing comes first. Only when there is none, a point reached by
            // breaking the obstacles player attacks break (fire, rocks; not a bomb-or-key vault); the chest itself
            // still stands clear of them intact.
            if (TrySearch(CreateReachability(bounds, origin, footprints), out position)) return true;
            List<RoomObstacleFootprint> afterHits = WithoutHitBreakable(room, footprints);
            if (afterHits.Count < footprints.Count)
            {
                Func<Vector2, bool> reachableAfterHits = CreateReachability(bounds, origin, afterHits);
                if (TrySearch(point => reachableAfterHits(point) &&
                                       IsClear(point, footprints, RoomObstacleLayout.ActorRadius), out position))
                    return true;
            }

            error = $"Template '{template.TemplateId}' has no safe chest position left.";
            return false;

            bool TrySearch(Func<Vector2, bool> isReachable, out Vector2 result) =>
                TrySearchGrid(bounds, footprints, floorTraps, doorPassages, isReachable, preferredLocal, occupiedLocal,
                    avoidLocal, minimumSpacing, out result);
        }

        // The obstacles left once every one that player attacks break is gone (Obstacle-5 vaults stay).
        private static List<RoomObstacleFootprint> WithoutHitBreakable(GameObject room,
            IReadOnlyList<RoomObstacleFootprint> footprints)
        {
            HashSet<string> breakable = new(StringComparer.Ordinal);
            foreach (DestructibleObstacle obstacle in room.GetComponentsInChildren<DestructibleObstacle>(true))
                if (obstacle.BreakRule == ObstacleBreakRule.Hits) breakable.Add(obstacle.ObstacleId ?? string.Empty);
            List<RoomObstacleFootprint> remaining = new();
            foreach (RoomObstacleFootprint footprint in footprints)
                if (!footprint.IsDestructible || !breakable.Contains(footprint.ObstacleId ?? string.Empty))
                    remaining.Add(footprint);
            return remaining;
        }

        private static bool TrySearchGrid(Rect bounds, IReadOnlyList<RoomObstacleFootprint> footprints,
            IReadOnlyList<RoomObstacleFootprint> floorTraps, IReadOnlyList<Rect> doorPassages,
            Func<Vector2, bool> isReachable, Vector2 preferredLocal, IReadOnlyList<Vector2> occupiedLocal,
            Vector2? avoidLocal, float minimumSpacing, out Vector2 position)
        {
            position = default;
            // A point with room for a full chest's contents around it wins over a nearer one without (a one-cell
            // corridor is walkable but too narrow to spread the contents).
            float step = RoomObstacleLayout.GridStep;
            bool found = false, foundRoomy = false;
            float bestDistance = float.MaxValue, bestRoomyDistance = float.MaxValue;
            Vector2 roomy = default;
            for (float y = Mathf.Ceil(bounds.yMin / step) * step; y <= bounds.yMax; y += step)
            for (float x = Mathf.Ceil(bounds.xMin / step) * step; x <= bounds.xMax; x += step)
            {
                Vector2 candidate = new(x, y);
                float distance = (candidate - preferredLocal).sqrMagnitude;
                if ((distance >= bestDistance && distance >= bestRoomyDistance) ||
                    !IsSafe(candidate, isReachable, doorPassages, occupiedLocal, minimumSpacing) ||
                    OverlapsFloorTrap(candidate, floorTraps) ||
                    (avoidLocal.HasValue &&
                     (candidate - avoidLocal.Value).sqrMagnitude < AvoidClearance * AvoidClearance))
                {
                    continue;
                }

                if (distance < bestDistance)
                {
                    position = candidate;
                    bestDistance = distance;
                    found = true;
                }

                if (distance < bestRoomyDistance &&
                    TryFindContentPositions(bounds, footprints, candidate, occupiedLocal, MaximumContentCount, out _))
                {
                    roomy = candidate;
                    bestRoomyDistance = distance;
                    foundRoomy = true;
                }
            }

            if (foundRoomy) position = roomy;
            return found;
        }

        // Whether a chest can stand on a point that the player walks to from origin. The path follows the player's
        // feet (LaneRadius, like the Layout door check), so one-cell gaps between obstacles stay open; the chest point
        // itself keeps ActorRadius of clearance.
        public static Func<Vector2, bool> CreateReachability(Rect movementBounds, Vector2 origin,
            IReadOnlyList<RoomObstacleFootprint> footprints) =>
            RoomObstacleLayout.CreateReachability(movementBounds, origin, footprints, RoomObstacleLayout.LaneRadius);

        public static bool IsSafe(Vector2 candidate, Func<Vector2, bool> isReachable, IReadOnlyList<Rect> doorPassages,
            IReadOnlyList<Vector2> occupiedLocal) =>
            IsSafe(candidate, isReachable, doorPassages, occupiedLocal, MinimumChestSpacing);

        public static bool IsSafe(Vector2 candidate, Func<Vector2, bool> isReachable, IReadOnlyList<Rect> doorPassages,
            IReadOnlyList<Vector2> occupiedLocal, float minimumSpacing)
        {
            if (!isReachable(candidate)) return false;
            foreach (Rect passage in doorPassages)
                if (passage.Contains(candidate)) return false;
            if (occupiedLocal == null) return true;
            foreach (Vector2 occupied in occupiedLocal)
                if ((candidate - occupied).sqrMagnitude < minimumSpacing * minimumSpacing) return false;
            return true;
        }

        // Whether a chest body centered on the point covers part of a floor trap cell.
        public static bool OverlapsFloorTrap(Vector2 candidate, IReadOnlyList<RoomObstacleFootprint> floorTraps)
        {
            if (floorTraps == null) return false;
            Rect body = new(candidate - Vector2.one * ChestHalfSize, Vector2.one * ChestWorldSize);
            foreach (RoomObstacleFootprint trap in floorTraps)
                if (RoomObstacleLayout.Overlaps(body, trap.Bounds)) return true;
            return false;
        }

        // Keep the two-ring capacity probe for chest sites. Actual drops can search farther.
        public static bool TryFindContentPositions(Rect movementBounds, IReadOnlyList<RoomObstacleFootprint> footprints,
            Vector2 chestLocal, IReadOnlyList<Vector2> otherChestsLocal, int count, out List<Vector2> positions) =>
            TryPlaceDrops(movementBounds, footprints, chestLocal, otherChestsLocal, count, out positions,
                null, true, true);

        public static List<RoomObstacleFootprint> DropBlockers(GameObject room)
        {
            if (!RoomObstacleLayout.TryCollectFootprints(room, out var blockers, out string error, skipBroken: true))
                throw new InvalidOperationException(error);
            blockers.AddRange(RoomObstacleLayout.CollectFloorTraps(room));
            return blockers;
        }

        // The first direction points away from the player. Search each ring in increasing angular distance.
        // False means distinct spots ran out. Only reuse a point that passed every safety check.
        public static bool TryPlaceDrops(Rect bounds, IReadOnlyList<RoomObstacleFootprint> blockers,
            Vector2 origin, IReadOnlyList<Vector2> chests, int count, out List<Vector2> positions,
            Vector2? player, bool solidChest, bool probe = false)
        {
            List<Vector2> found = new();
            positions = found;
            if (count <= 0) return true;
            Rect inner = RoomObstacleLayout.Expand(bounds, -MaximumPickupRadius);
            float chestReach = ChestHalfSize * Mathf.Sqrt(2f) + MaximumPickupRadius;
            Vector2 away = origin - (player ?? origin);
            bool directed = away.sqrMagnitude > 0.0001f;
            float start = directed ? Mathf.Atan2(away.y, away.x) : Mathf.PI * 0.5f;
            float first = solidChest ? InnerContentRadius : DestructibleObstacle.DropRingRadius;
            if (!solidChest && count == 1 && !directed) Consider(origin);
            int rings = probe ? 2 : 4;
            for (int ring = 0; ring < rings && found.Count < count; ring++)
            {
                float radius = first + ring * MaximumPickupRadius * 2f;
                for (int i = 0; i < RingSteps && found.Count < count; i++)
                {
                    int step = directed ? (i % 2 == 0 ? -i / 2 : (i + 1) / 2) : RingOrder[i];
                    float angle = start + step * Mathf.PI * 2f / RingSteps;
                    Consider(origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                }
            }

            // A dense trap layout can block every ray. Find the nearest safe grid point before giving up.
            if (!probe && found.Count == 0)
            {
                float nearest = float.PositiveInfinity;
                for (float y = inner.yMin; y < inner.yMax; y += MaximumPickupRadius)
                for (float x = inner.xMin; x < inner.xMax; x += MaximumPickupRadius)
                {
                    Vector2 point = new(x, y);
                    float distance = (point - origin).sqrMagnitude;
                    if (distance >= nearest || !Safe(point)) continue;
                    nearest = distance;
                    found.Clear();
                    found.Add(point);
                }
            }

            bool enough = found.Count == count;
            while (found.Count > 0 && found.Count < count) found.Add(found[0]);
            return enough;

            bool Safe(Vector2 point)
            {
                if (!inner.Contains(point) || !IsClear(point, blockers, MaximumPickupRadius)) return false;
                if (player.HasValue && (point - player.Value).sqrMagnitude < AvoidClearance * AvoidClearance)
                    return false;
                if (solidChest && (point - origin).sqrMagnitude < chestReach * chestReach) return false;
                if (chests != null)
                    foreach (Vector2 chest in chests)
                        if ((point - chest).sqrMagnitude < chestReach * chestReach) return false;
                return true;
            }

            void Consider(Vector2 point)
            {
                if (!Safe(point)) return;
                foreach (Vector2 chosen in found)
                    if ((point - chosen).sqrMagnitude < 4f * MaximumPickupRadius * MaximumPickupRadius) return;
                found.Add(point);
            }
        }

        public static bool IsClear(Vector2 point, IReadOnlyList<RoomObstacleFootprint> footprints, float clearance)
        {
            foreach (RoomObstacleFootprint footprint in footprints)
            {
                Rect rect = footprint.Bounds;
                float dx = Mathf.Max(rect.xMin - point.x, 0f, point.x - rect.xMax);
                float dy = Mathf.Max(rect.yMin - point.y, 0f, point.y - rect.yMax);
                if (dx * dx + dy * dy < clearance * clearance - 0.0001f) return false;
            }

            return true;
        }
    }
}
