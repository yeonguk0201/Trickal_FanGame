using System;
using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Enemy;
using TrickalFanGame.Player;
using UnityEngine;

namespace TrickalFanGame.Room
{
    public readonly struct RoomObstacleFootprint
    {
        public RoomObstacleFootprint(string obstacleId, Rect bounds, bool isDestructible, bool isPit = false,
            bool requiresSafePathAvoidance = true)
        {
            ObstacleId = obstacleId;
            Bounds = bounds;
            IsDestructible = isDestructible && !isPit;
            IsPit = isPit;
            RequiresSafePathAvoidance = requiresSafePathAvoidance;
        }

        public string ObstacleId { get; }
        // Room-local collider rectangle.
        public Rect Bounds { get; }
        public bool IsDestructible { get; }
        // Terrain-0: a pit blocks walking like an obstacle but projectiles and sightlines pass over it.
        public bool IsPit { get; }
        // Floor-trap metadata: only permanent floor spikes require a route around their cells.
        public bool RequiresSafePathAvoidance { get; }
        public bool BlocksProjectiles => !IsPit;
        public string Kind => IsPit ? "pit" : "obstacle";
    }

    // Placement checks use intact geometry. Connectivity and combat sight coverage use geometry after removing
    // destructible obstacles: rooms may require breaking a barrier. Pits and static obstacles remain blocking.
    // Floor traps are checked separately; only permanent floor spikes require an avoidance route.
    public static class RoomObstacleLayout
    {
        public const float ActorRadius = 0.5f;
        // Walls, obstacles and pits stop only the feet of the player (0.3) and of walking enemies (0.35), so a
        // one-cell lane is a real route. Door and SpawnPoint connectivity use the larger feet; placement keeps the
        // body radius.
        public static float LaneRadius => Mathf.Max(PlayerFeet.Radius, EnemyFeet.Radius);
        public const float ProjectileClearance = 0.1f;
        public const float ReachabilityCellSize = 0.25f;
        public const float SightSampleSpacing = 1f;
        public const float MinimumSightCoverage = 0.35f;
        public const float GridStep = 0.5f;
        // Grid-1: the narrowest gap a Layout may leave open between walls, obstacles and pits (one Layout cell).
        public const float MinimumPassageWidth = 1f;
        // Entry-Hold (2026-11-26): a floor trap only stays out of the door passage, like an obstacle. The player
        // stops for RoomGraphController.EntryMovementHold after a door, so the old 1.5 clearance from the safe entry
        // (3 x 3) is no longer needed to keep a held key off a trap.
        // Room-0 (2026-12-16): the passage reaches the safe entry plus the feet (LaneRadius), not the body
        // (ActorRadius): 0.65 + 0.35 = 1.0, so it bans one cell deep x 3 wide instead of two. Walls and obstacles stop
        // only the feet, and the reachability check still proves the entry joins the room.
        public static float DoorPassageDepthMargin => LaneRadius;
        private const float Tolerance = 0.0001f;

        public static bool TryCollectFootprints(GameObject roomPrefab, out List<RoomObstacleFootprint> footprints,
            out string error, bool skipBroken = false)
        {
            footprints = new List<RoomObstacleFootprint>();
            if (roomPrefab == null)
            {
                error = "Obstacle Layout requires a Room Prefab.";
                return false;
            }

            Transform root = roomPrefab.transform;
            foreach (DestructibleObstacle obstacle in roomPrefab.GetComponentsInChildren<DestructibleObstacle>(true))
            {
                if (skipBroken && obstacle.IsBroken) continue;
                if (!TryReadBox(root, obstacle.gameObject, obstacle.ObstacleId, out Rect bounds, out error))
                    return false;
                footprints.Add(new RoomObstacleFootprint(obstacle.ObstacleId, bounds, true));
            }

            foreach (RoomStaticObstacle obstacle in roomPrefab.GetComponentsInChildren<RoomStaticObstacle>(true))
            {
                if (!TryReadBox(root, obstacle.gameObject, obstacle.ObstacleId, out Rect bounds, out error))
                    return false;
                footprints.Add(new RoomObstacleFootprint(obstacle.ObstacleId, bounds, false));
            }

            foreach (RoomPit pit in roomPrefab.GetComponentsInChildren<RoomPit>(true))
            {
                if (!TryReadBox(root, pit.gameObject, pit.PitId, out Rect bounds, out error))
                    return false;
                footprints.Add(new RoomObstacleFootprint(pit.PitId, bounds, false, true));
            }

            // Ell-1: a multi-cell room's empty cell is solid wall to every Layout check (routes, sight, chests).
            RoomPrefab shaped = roomPrefab.GetComponent<RoomPrefab>();
            if (shaped != null && RoomShapes.IsMultiCell(shaped.Shape))
            {
                Rect[] blocked = RoomShapes.BlockedRects(shaped.Shape);
                for (int index = 0; index < blocked.Length; index++)
                {
                    footprints.Add(new RoomObstacleFootprint($"{RoomShapes.BlockedFootprintPrefix}-{index + 1}",
                        blocked[index], false));
                }
            }

            error = null;
            return true;
        }

        // Trap-1: the 1x1 cells of a room's floor traps. They carry no collider, so they are not footprints.
        public static List<RoomObstacleFootprint> CollectFloorTraps(GameObject roomPrefab)
        {
            List<RoomObstacleFootprint> traps = new();
            if (roomPrefab == null) return traps;
            Transform root = roomPrefab.transform;
            foreach (RoomTrap trap in roomPrefab.GetComponentsInChildren<RoomTrap>(true))
            {
                if (!trap.IsFloorTrap) continue;
                Vector2 center = root.InverseTransformPoint(trap.transform.position);
                traps.Add(new RoomObstacleFootprint(trap.TrapId,
                    new Rect(center - Vector2.one * RoomTrap.CellSize * 0.5f, Vector2.one * RoomTrap.CellSize), false,
                    requiresSafePathAvoidance: trap.Kind == RoomTrapKind.FloorSpikes));
            }

            return traps;
        }

        // Trap-1: floor traps sit on 1x1 cells of the Layout grid, clear of obstacles, pits, chests, SpawnPoints and
        // each door's safe entry point. After destruction, doors must stay connected without touching permanent
        // floor spikes. Periodic spikes and other floor traps may be crossed; their placement checks still apply.
        public static bool TryValidateFloorTraps(
            string layoutId,
            Rect movementBounds,
            IReadOnlyList<RoomTemplateDoor> doors,
            IReadOnlyList<Vector2> spawnPoints,
            IReadOnlyList<RoomObstacleFootprint> footprints,
            IReadOnlyList<RoomObstacleFootprint> floorTraps,
            out string error)
        {
            if (floorTraps == null || floorTraps.Count == 0)
            {
                error = null;
                return true;
            }

            IReadOnlyList<RoomObstacleFootprint> solid = footprints ?? Array.Empty<RoomObstacleFootprint>();
            HashSet<string> ids = new(StringComparer.Ordinal);
            foreach (RoomObstacleFootprint footprint in solid) ids.Add(footprint.ObstacleId ?? string.Empty);
            for (int index = 0; index < floorTraps.Count; index++)
            {
                RoomObstacleFootprint trap = floorTraps[index];
                Rect bounds = trap.Bounds;
                if (!ids.Add(trap.ObstacleId ?? string.Empty))
                {
                    error = $"Layout '{layoutId}' duplicates floor trap ID '{trap.ObstacleId}'.";
                    return false;
                }

                if (bounds.xMin < movementBounds.xMin - Tolerance || bounds.xMax > movementBounds.xMax + Tolerance ||
                    bounds.yMin < movementBounds.yMin - Tolerance || bounds.yMax > movementBounds.yMax + Tolerance)
                {
                    error = $"Layout '{layoutId}' floor trap '{trap.ObstacleId}' leaves the movement bounds.";
                    return false;
                }

                if (!Approximately(bounds.size, Vector2.one) || !OnGrid(bounds.center.x) || !OnGrid(bounds.center.y))
                {
                    error = $"Layout '{layoutId}' floor trap '{trap.ObstacleId}' must be a 1x1 unit on the " +
                            $"{GridStep} grid.";
                    return false;
                }

                for (int other = 0; other < index; other++)
                {
                    if (!Overlaps(bounds, floorTraps[other].Bounds)) continue;
                    error = $"Layout '{layoutId}' floor traps '{floorTraps[other].ObstacleId}' and " +
                            $"'{trap.ObstacleId}' overlap.";
                    return false;
                }

                foreach (RoomObstacleFootprint footprint in solid)
                {
                    if (!Overlaps(bounds, footprint.Bounds)) continue;
                    error = $"Layout '{layoutId}' floor trap '{trap.ObstacleId}' overlaps {footprint.Kind} " +
                            $"'{footprint.ObstacleId}'.";
                    return false;
                }

                foreach (RoomTemplateDoor door in doors)
                {
                    Rect passage = ExpandAlongDoor(RoomTemplateGeometry.RequiredDoorPassageBounds(door),
                        door.Direction, DoorPassageDepthMargin);
                    if (!Overlaps(passage, bounds)) continue;
                    error = $"Layout '{layoutId}' floor trap '{trap.ObstacleId}' sits in the {door.Direction} " +
                            "required door passage.";
                    return false;
                }

                for (int spawn = 0; spawn < spawnPoints.Count; spawn++)
                {
                    if (Distance(spawnPoints[spawn], bounds) >= ActorRadius - Tolerance) continue;
                    error = $"Layout '{layoutId}' floor trap '{trap.ObstacleId}' overlaps SpawnPoint {spawn + 1}.";
                    return false;
                }
            }

            if (doors.Count == 0)
            {
                error = null;
                return true;
            }

            List<RoomObstacleFootprint> permanentTraps = new();
            foreach (RoomObstacleFootprint trap in floorTraps)
                if (trap.RequiresSafePathAvoidance) permanentTraps.Add(trap);
            ReachabilityGrid grid = new(movementBounds, AfterDestruction(solid), LaneRadius, permanentTraps,
                PlayerFeet.Radius);
            bool[] reachable = grid.FloodFrom(doors[0].SafeEntryPosition);
            foreach (RoomTemplateDoor door in doors)
            {
                if (grid.IsReachable(reachable, door.SafeEntryPosition)) continue;
                error = $"Layout '{layoutId}' has no path from the {doors[0].Direction} safe entry to the " +
                        $"{door.Direction} safe entry that avoids permanent floor spikes after destruction.";
                return false;
            }

            error = null;
            return true;
        }

        public static bool TryValidate(
            string layoutId,
            Rect movementBounds,
            Rect encounterBounds,
            IReadOnlyList<RoomTemplateDoor> doors,
            IReadOnlyList<Vector2> spawnPoints,
            IReadOnlyList<RoomObstacleFootprint> footprints,
            out string error) =>
            TryValidate(layoutId, movementBounds, encounterBounds, doors, spawnPoints, footprints, null, out error);

        // Authored-Spawns (2026-11-26): with spawnRoles, only SpawnPoints that take rear firing need the sight
        // coverage; a melee-only point may hide.
        public static bool TryValidate(
            string layoutId,
            Rect movementBounds,
            Rect encounterBounds,
            IReadOnlyList<RoomTemplateDoor> doors,
            IReadOnlyList<Vector2> spawnPoints,
            IReadOnlyList<RoomObstacleFootprint> footprints,
            IReadOnlyList<SpawnPointPlacementRole> spawnRoles,
            out string error)
        {
            if (footprints == null || footprints.Count == 0)
            {
                error = null;
                return true;
            }

            if (!TryValidateFootprints(layoutId, movementBounds, footprints, out error)) return false;

            // Obstacles and pits only have to stay out of the door opening itself: the door width, and the depth to
            // the safe entry plus the feet radius (Room-0) so an arriving player's feet never meet one. They may flank
            // the opening: it is wider than a body, and the reachability check below still judges every route with
            // the feet circle. Chests keep their wider clearance in ChestPlacement.
            foreach (RoomTemplateDoor door in doors)
            {
                Rect passage = ExpandAlongDoor(RoomTemplateGeometry.RequiredDoorPassageBounds(door), door.Direction,
                    DoorPassageDepthMargin);
                foreach (RoomObstacleFootprint footprint in footprints)
                {
                    if (Overlaps(passage, footprint.Bounds))
                    {
                        error = $"Layout '{layoutId}' {footprint.Kind} '{footprint.ObstacleId}' blocks the " +
                                $"{door.Direction} required door passage.";
                        return false;
                    }
                }
            }

            for (int index = 0; index < spawnPoints.Count; index++)
            {
                foreach (RoomObstacleFootprint footprint in footprints)
                {
                    if (Distance(spawnPoints[index], footprint.Bounds) < ActorRadius - Tolerance)
                    {
                        error = $"Layout '{layoutId}' SpawnPoint {index + 1} overlaps {footprint.Kind} " +
                                $"'{footprint.ObstacleId}'.";
                        return false;
                    }
                }
            }

            List<RoomObstacleFootprint> remaining = AfterDestruction(footprints);
            ReachabilityGrid grid = new(movementBounds, remaining, LaneRadius);
            if (doors.Count == 0)
            {
                error = $"Layout '{layoutId}' has no door to anchor its required passages.";
                return false;
            }

            bool[] reachable = grid.FloodFrom(doors[0].SafeEntryPosition);
            foreach (RoomTemplateDoor door in doors)
            {
                if (!grid.IsReachable(reachable, door.SafeEntryPosition))
                {
                    error = $"Layout '{layoutId}' obstacles or pits cut the {door.Direction} safe entry off from the " +
                            $"{doors[0].Direction} safe entry.";
                    return false;
                }
            }

            // Layout-Fly (2026-11-28): a flight point (쥬비 only) may stand on a pit island; its enemy must still fly
            // to the doors, over pits but not past what stays solid.
            ReachabilityGrid flightGrid = null;
            bool[] flightReachable = null;
            for (int index = 0; index < spawnPoints.Count; index++)
            {
                bool flight = spawnRoles != null && index < spawnRoles.Count &&
                              spawnRoles[index] == SpawnPointPlacementRole.Flight;
                if (flight)
                {
                    if (flightGrid == null)
                    {
                        flightGrid = new ReachabilityGrid(movementBounds,
                            remaining.Where(footprint => !footprint.IsPit).ToList(), LaneRadius);
                        flightReachable = flightGrid.FloodFrom(doors[0].SafeEntryPosition);
                    }

                    if (flightGrid.IsReachable(flightReachable, spawnPoints[index])) continue;
                    error = $"Layout '{layoutId}' flight SpawnPoint {index + 1} is walled in even over the pits.";
                    return false;
                }

                if (!grid.IsReachable(reachable, spawnPoints[index]))
                {
                    error = $"Layout '{layoutId}' SpawnPoint {index + 1} is not reachable from the doors.";
                    return false;
                }
            }

            List<Vector2> samples = new();
            for (float x = encounterBounds.xMin + SightSampleSpacing * 0.5f; x < encounterBounds.xMax; x += SightSampleSpacing)
            for (float y = encounterBounds.yMin + SightSampleSpacing * 0.5f; y < encounterBounds.yMax; y += SightSampleSpacing)
            {
                Vector2 sample = new(x, y);
                if (grid.IsReachable(reachable, sample)) samples.Add(sample);
            }

            if (samples.Count == 0)
            {
                error = $"Layout '{layoutId}' has no reachable combat area.";
                return false;
            }

            for (int index = 0; index < spawnPoints.Count; index++)
            {
                if (spawnRoles != null && index < spawnRoles.Count &&
                    (spawnRoles[index] & SpawnPointPlacementRole.RearFiring) == 0) continue;
                float coverage = SightCoverage(spawnPoints[index], samples, remaining);
                if (coverage < MinimumSightCoverage)
                {
                    error = $"Layout '{layoutId}' SpawnPoint {index + 1} sees only {coverage:P0} of the combat area; " +
                            $"ranged enemies need at least {MinimumSightCoverage:P0}.";
                    return false;
                }
            }

            error = null;
            return true;
        }

        // Whether an actor-sized circle centered on a point can stand there and walk to it from origin, on the same
        // grid TryValidate uses for doors and SpawnPoints. walkRadius (ActorRadius by default) only sets the path
        // flood; the point itself still needs ActorRadius of clearance. On the 0.25 flood grid a 0.5 radius never
        // fits a one-cell gap, so callers that need the paths the player really walks pass LaneRadius.
        public static Func<Vector2, bool> CreateReachability(Rect movementBounds, Vector2 origin,
            IReadOnlyList<RoomObstacleFootprint> footprints, float walkRadius = ActorRadius)
        {
            IReadOnlyList<RoomObstacleFootprint> solid = footprints ?? Array.Empty<RoomObstacleFootprint>();
            ReachabilityGrid grid = new(movementBounds, solid, walkRadius);
            bool[] reached = grid.FloodFrom(origin);
            Rect inner = Expand(movementBounds, -ActorRadius + Tolerance);
            return point =>
            {
                if (!inner.Contains(point) || !grid.IsReachable(reached, point)) return false;
                foreach (RoomObstacleFootprint footprint in solid)
                    if (Distance(point, footprint.Bounds) < ActorRadius - Tolerance) return false;
                return true;
            };
        }

        public static List<RoomObstacleFootprint> AfterDestruction(IReadOnlyList<RoomObstacleFootprint> footprints)
        {
            List<RoomObstacleFootprint> remaining = new();
            if (footprints != null)
                foreach (RoomObstacleFootprint footprint in footprints)
                    if (!footprint.IsDestructible) remaining.Add(footprint);
            return remaining;
        }

        public static float SightCoverage(Vector2 origin, IReadOnlyList<Vector2> samples,
            IReadOnlyList<RoomObstacleFootprint> footprints)
        {
            if (samples.Count == 0) return 0f;
            int visible = 0;
            foreach (Vector2 sample in samples)
            {
                bool blocked = false;
                foreach (RoomObstacleFootprint footprint in footprints)
                {
                    if (footprint.BlocksProjectiles &&
                        SegmentIntersects(origin, sample, Expand(footprint.Bounds, ProjectileClearance)))
                    {
                        blocked = true;
                        break;
                    }
                }

                if (!blocked) visible++;
            }

            return visible / (float)samples.Count;
        }

        private static bool TryValidateFootprints(string layoutId, Rect movementBounds,
            IReadOnlyList<RoomObstacleFootprint> footprints, out string error)
        {
            HashSet<string> ids = new(StringComparer.Ordinal);
            for (int index = 0; index < footprints.Count; index++)
            {
                RoomObstacleFootprint footprint = footprints[index];
                if (!ids.Add(footprint.ObstacleId ?? string.Empty))
                {
                    error = $"Layout '{layoutId}' duplicates {footprint.Kind} ID '{footprint.ObstacleId}'.";
                    return false;
                }

                Rect bounds = footprint.Bounds;
                if (bounds.xMin < movementBounds.xMin - Tolerance || bounds.xMax > movementBounds.xMax + Tolerance ||
                    bounds.yMin < movementBounds.yMin - Tolerance || bounds.yMax > movementBounds.yMax + Tolerance)
                {
                    error = $"Layout '{layoutId}' {footprint.Kind} '{footprint.ObstacleId}' leaves the movement bounds.";
                    return false;
                }

                if (footprint.IsDestructible &&
                    (!Approximately(bounds.size, Vector2.one) || !OnGrid(bounds.center.x) || !OnGrid(bounds.center.y)))
                {
                    error = $"Layout '{layoutId}' destructible obstacle '{footprint.ObstacleId}' must be a 1x1 unit " +
                            $"on the {GridStep} grid.";
                    return false;
                }

                if (footprint.IsPit &&
                    (bounds.width < GridStep * 2f - Tolerance || bounds.height < GridStep * 2f - Tolerance ||
                     !OnGrid(bounds.xMin) || !OnGrid(bounds.xMax) || !OnGrid(bounds.yMin) || !OnGrid(bounds.yMax)))
                {
                    error = $"Layout '{layoutId}' pit '{footprint.ObstacleId}' must be at least 1x1 with edges on " +
                            $"the {GridStep} grid.";
                    return false;
                }

                for (int other = 0; other < index; other++)
                {
                    if (Overlaps(bounds, footprints[other].Bounds))
                    {
                        error = $"Layout '{layoutId}' {footprints[other].Kind} '{footprints[other].ObstacleId}' " +
                                $"and {footprint.Kind} '{footprint.ObstacleId}' overlap.";
                        return false;
                    }
                }
            }

            return TryValidatePassageWidths(layoutId, movementBounds, footprints, out error);
        }

        // Grid-1: a gap between the walls, obstacles and pits is either closed or at least one cell wide. A narrower
        // gap looks passable, but no actor fits through it. Gaps are measured between the GridStep cells each
        // footprint occupies, so a collider smaller than its cell (a chest) does not open a sliver beside it.
        private static bool TryValidatePassageWidths(string layoutId, Rect movementBounds,
            IReadOnlyList<RoomObstacleFootprint> footprints, out string error)
        {
            for (int index = 0; index < footprints.Count; index++)
            {
                RoomObstacleFootprint footprint = footprints[index];
                Rect bounds = OccupiedCells(footprint.Bounds);
                (string wall, float gap)[] walls =
                {
                    ("left wall", bounds.xMin - movementBounds.xMin),
                    ("right wall", movementBounds.xMax - bounds.xMax),
                    ("bottom wall", bounds.yMin - movementBounds.yMin),
                    ("top wall", movementBounds.yMax - bounds.yMax),
                };
                foreach ((string wall, float gap) in walls)
                {
                    if (!IsNarrowGap(gap)) continue;
                    error = $"Layout '{layoutId}' leaves a {gap:0.##}-unit gap between the {wall} and " +
                            $"{footprint.Kind} '{footprint.ObstacleId}'; close it or keep it {MinimumPassageWidth} wide.";
                    return false;
                }

                for (int other = 0; other < index; other++)
                {
                    Rect otherBounds = OccupiedCells(footprints[other].Bounds);
                    float gap = Gap(bounds, otherBounds);
                    if (!IsNarrowGap(gap) || IsBridged(bounds, otherBounds, footprints, index, other)) continue;
                    error = $"Layout '{layoutId}' leaves a {gap:0.##}-unit gap between {footprints[other].Kind} " +
                            $"'{footprints[other].ObstacleId}' and {footprint.Kind} '{footprint.ObstacleId}'; close " +
                            $"it or keep it {MinimumPassageWidth} wide.";
                    return false;
                }
            }

            error = null;
            return true;
        }

        private static Rect OccupiedCells(Rect bounds) => Rect.MinMaxRect(
            Mathf.Floor(bounds.xMin / GridStep + Tolerance) * GridStep,
            Mathf.Floor(bounds.yMin / GridStep + Tolerance) * GridStep,
            Mathf.Ceil(bounds.xMax / GridStep - Tolerance) * GridStep,
            Mathf.Ceil(bounds.yMax / GridStep - Tolerance) * GridStep);

        private static bool IsNarrowGap(float gap) => gap > Tolerance && gap < MinimumPassageWidth - Tolerance;

        // Ell-2: the space between two footprints is no gap when other footprints fill it. A ㄱ/ㄴ room's blocked
        // quadrant is several touching rectangles (RoomShapes.BlockedRects), so an obstacle at one of their seams sits
        // 0.5 from one rectangle while the next one closes that corner. The space is the rectangle between the two
        // (their overlap on an axis where they overlap, a line where they only touch); it is sampled at 0.25 steps.
        private static bool IsBridged(Rect first, Rect second, IReadOnlyList<RoomObstacleFootprint> footprints,
            int firstIndex, int secondIndex)
        {
            (float min, float max) x = Between(first.xMin, first.xMax, second.xMin, second.xMax);
            (float min, float max) y = Between(first.yMin, first.yMax, second.yMin, second.yMax);
            foreach (float sampleX in Samples(x.min, x.max))
            foreach (float sampleY in Samples(y.min, y.max))
            {
                bool covered = false;
                for (int index = 0; index < footprints.Count && !covered; index++)
                {
                    if (index == firstIndex || index == secondIndex) continue;
                    Rect cells = OccupiedCells(footprints[index].Bounds);
                    covered = sampleX >= cells.xMin - Tolerance && sampleX <= cells.xMax + Tolerance &&
                              sampleY >= cells.yMin - Tolerance && sampleY <= cells.yMax + Tolerance;
                }

                if (!covered) return false;
            }

            return true;

            static (float, float) Between(float aMin, float aMax, float bMin, float bMax) =>
                aMax <= bMin + Tolerance ? (aMax, bMin)
                : bMax <= aMin + Tolerance ? (bMax, aMin)
                : (Mathf.Max(aMin, bMin), Mathf.Min(aMax, bMax));

            static IEnumerable<float> Samples(float min, float max)
            {
                if (max - min < Tolerance)
                {
                    yield return min;
                    yield break;
                }

                for (float value = min + 0.125f; value < max; value += 0.25f) yield return value;
            }
        }

        // Shortest distance between two rectangles; 0 when they touch.
        private static float Gap(Rect first, Rect second)
        {
            float dx = Mathf.Max(first.xMin - second.xMax, second.xMin - first.xMax, 0f);
            float dy = Mathf.Max(first.yMin - second.yMax, second.yMin - first.yMax, 0f);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static bool TryReadBox(Transform root, GameObject owner, string obstacleId, out Rect bounds,
            out string error)
        {
            bounds = default;
            BoxCollider2D box = owner.GetComponent<BoxCollider2D>();
            if (box == null || box.isTrigger)
            {
                error = $"Layout obstacle '{obstacleId}' needs a solid BoxCollider2D.";
                return false;
            }

            if (Quaternion.Angle(Quaternion.identity, Quaternion.Inverse(root.rotation) * owner.transform.rotation) > 0.01f)
            {
                error = $"Layout obstacle '{obstacleId}' must stay axis-aligned.";
                return false;
            }

            // Trap-Hitbox: 불 and 가시 돌 have a box smaller than the drawing's cell, but still take the whole cell.
            bool cellTrap = owner.TryGetComponent(out RoomTrap trap) && !trap.IsFloorTrap;
            Vector2 half = (cellTrap ? Vector2.one * RoomTrap.CellSize : box.size) * 0.5f;
            Vector2 center = cellTrap ? Vector2.zero : box.offset;
            Vector2 first = root.InverseTransformPoint(owner.transform.TransformPoint(center - half));
            Vector2 second = root.InverseTransformPoint(owner.transform.TransformPoint(center + half));
            bounds = Rect.MinMaxRect(Mathf.Min(first.x, second.x), Mathf.Min(first.y, second.y),
                Mathf.Max(first.x, second.x), Mathf.Max(first.y, second.y));
            error = null;
            return true;
        }

        public static Rect Expand(Rect rect, float amount) =>
            Rect.MinMaxRect(rect.xMin - amount, rect.yMin - amount, rect.xMax + amount, rect.yMax + amount);

        // Grows a door passage only along the way through the door, leaving its width unchanged.
        private static Rect ExpandAlongDoor(Rect passage, RoomDoorDirection direction, float amount) =>
            direction == RoomDoorDirection.Left || direction == RoomDoorDirection.Right
                ? Rect.MinMaxRect(passage.xMin - amount, passage.yMin, passage.xMax + amount, passage.yMax)
                : Rect.MinMaxRect(passage.xMin, passage.yMin - amount, passage.xMax, passage.yMax + amount);

        // Touching edges do not count; obstacles may sit side by side.
        public static bool Overlaps(Rect first, Rect second) =>
            first.xMin < second.xMax - Tolerance && second.xMin < first.xMax - Tolerance &&
            first.yMin < second.yMax - Tolerance && second.yMin < first.yMax - Tolerance;

        private static float Distance(Vector2 point, Rect rect)
        {
            float dx = Mathf.Max(rect.xMin - point.x, 0f, point.x - rect.xMax);
            float dy = Mathf.Max(rect.yMin - point.y, 0f, point.y - rect.yMax);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        // Liang-Barsky clip of the segment against the rectangle.
        private static bool SegmentIntersects(Vector2 from, Vector2 to, Rect rect)
        {
            float enter = 0f;
            float exit = 1f;
            Vector2 delta = to - from;
            return Clip(-delta.x, from.x - rect.xMin, ref enter, ref exit) &&
                   Clip(delta.x, rect.xMax - from.x, ref enter, ref exit) &&
                   Clip(-delta.y, from.y - rect.yMin, ref enter, ref exit) &&
                   Clip(delta.y, rect.yMax - from.y, ref enter, ref exit);
        }

        private static bool Clip(float direction, float distance, ref float enter, ref float exit)
        {
            if (Mathf.Abs(direction) < 1e-7f) return distance >= 0f;
            float t = distance / direction;
            if (direction < 0f) enter = Mathf.Max(enter, t);
            else exit = Mathf.Min(exit, t);
            return enter <= exit;
        }

        private static bool OnGrid(float value) =>
            Mathf.Abs(value / GridStep - Mathf.Round(value / GridStep)) < Tolerance;

        private static bool Approximately(Vector2 first, Vector2 second) =>
            (first - second).sqrMagnitude < Tolerance;

        // Cells whose centers keep a circle of the given radius clear of every obstacle and pit and inside the movement
        // bounds.
        // The avoided rectangles (floor trap cells) are kept clear by their own, smaller radius.
        private sealed class ReachabilityGrid
        {
            private readonly Rect bounds;
            private readonly int width;
            private readonly int height;
            private readonly bool[] free;

            public ReachabilityGrid(Rect movementBounds, IReadOnlyList<RoomObstacleFootprint> footprints, float radius,
                IReadOnlyList<RoomObstacleFootprint> avoided = null, float avoidedRadius = 0f)
            {
                bounds = movementBounds;
                width = Mathf.Max(1, Mathf.RoundToInt(movementBounds.width / ReachabilityCellSize));
                height = Mathf.Max(1, Mathf.RoundToInt(movementBounds.height / ReachabilityCellSize));
                free = new bool[width * height];
                Rect inner = Expand(movementBounds, -radius + Tolerance);
                for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    Vector2 center = Center(x, y);
                    bool clear = inner.Contains(center);
                    for (int index = 0; clear && index < footprints.Count; index++)
                    {
                        clear = Distance(center, footprints[index].Bounds) >= radius - Tolerance;
                    }

                    for (int index = 0; clear && avoided != null && index < avoided.Count; index++)
                    {
                        clear = Distance(center, avoided[index].Bounds) >= avoidedRadius - Tolerance;
                    }

                    free[y * width + x] = clear;
                }
            }

            public bool[] FloodFrom(Vector2 start)
            {
                bool[] reached = new bool[free.Length];
                Stack<int> pending = new();
                foreach (int first in Around(start))
                {
                    if (!free[first] || reached[first]) continue;
                    reached[first] = true;
                    pending.Push(first);
                }

                while (pending.Count > 0)
                {
                    int cell = pending.Pop();
                    int x = cell % width;
                    int y = cell / width;
                    Visit(x + 1, y, reached, pending);
                    Visit(x - 1, y, reached, pending);
                    Visit(x, y + 1, reached, pending);
                    Visit(x, y - 1, reached, pending);
                }

                return reached;
            }

            public bool IsReachable(bool[] reached, Vector2 point)
            {
                foreach (int cell in Around(point))
                    if (reached[cell]) return true;
                return false;
            }

            private void Visit(int x, int y, bool[] reached, Stack<int> pending)
            {
                if (x < 0 || y < 0 || x >= width || y >= height) return;
                int cell = y * width + x;
                if (reached[cell] || !free[cell]) return;
                reached[cell] = true;
                pending.Push(cell);
            }

            private Vector2 Center(int x, int y) =>
                new(bounds.xMin + (x + 0.5f) * ReachabilityCellSize, bounds.yMin + (y + 0.5f) * ReachabilityCellSize);

            // Grid-1: the up to four cells whose centers surround the point. A point exactly ActorRadius from an
            // obstacle often lies on a cell edge, and the one cell holding it can sit just inside that radius
            // depending on where the floor starts, so a single cell would judge a legal point by its alignment.
            private IEnumerable<int> Around(Vector2 point)
            {
                int left = Mathf.FloorToInt((point.x - bounds.xMin) / ReachabilityCellSize - 0.5f);
                int bottom = Mathf.FloorToInt((point.y - bounds.yMin) / ReachabilityCellSize - 0.5f);
                for (int y = bottom; y <= bottom + 1; y++)
                for (int x = left; x <= left + 1; x++)
                    yield return Mathf.Clamp(y, 0, height - 1) * width + Mathf.Clamp(x, 0, width - 1);
            }
        }
    }
}
