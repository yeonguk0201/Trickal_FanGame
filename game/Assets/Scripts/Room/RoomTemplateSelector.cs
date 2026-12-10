using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TrickalFanGame.Room
{
    public static class RoomTemplateSelector
    {
        public const string StartingRoomTemplateId = "small-standard";
        private const uint TemplateSalt = 0xB5297A4Du;
        private const uint DrawSalt = 0x68E31DA4u;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Development panel only: every room that can use this template gets it, so a new Layout is reachable
        // without searching seeds. Rooms it does not fit keep their seeded template.
        public static string DevelopmentForcedTemplateId { get; set; }
#endif
        private const float OverlapTolerance = 0.0001f;

        public static bool TryAssign(
            GeneratedFloorGraph graph,
            IReadOnlyList<RoomTemplateDefinition> templates,
            int contentVersion,
            Vector2 gridSpacing,
            out string error)
        {
            if (graph == null)
            {
                error = "Room template selection requires a generated floor graph.";
                return false;
            }

            if (contentVersion < 1)
            {
                error = "Room template selection requires a positive content version.";
                return false;
            }

            if (gridSpacing.x <= 0f || gridSpacing.y <= 0f)
            {
                error = "Room template selection requires positive grid spacing.";
                return false;
            }

            if (templates == null || templates.Count == 0)
            {
                error = "Room template selection requires at least one template.";
                return false;
            }

            RoomTemplateDefinition[] orderedTemplates = templates
                .OrderBy(template => template != null ? template.TemplateId : string.Empty, StringComparer.Ordinal)
                .ToArray();
            RoomProfile[] profiles = orderedTemplates
                .Where(template => template != null && template.Profile != null)
                .Select(template => template.Profile)
                .Distinct()
                .ToArray();
            if (!RoomContractCatalog.TryValidate(profiles, orderedTemplates, out error))
            {
                error = $"Room template selection has an invalid catalog. {error}";
                return false;
            }

            foreach (GeneratedFloor floor in graph.Floors.OrderBy(candidate => candidate.FloorNumber))
            {
                List<GeneratedRoomNode> assigned = new();
                // Boss-Room-0: a boss room with an exclusive template is placed first, so nothing already placed
                // can push it off its (large) template; the other rooms then keep their room-number order.
                foreach (GeneratedRoomNode node in floor.Nodes
                             .OrderBy(candidate => HasExclusiveBossTemplate(candidate, orderedTemplates) ? 0 : 1)
                             .ThenBy(candidate => candidate.RoomNumber))
                {
                    RoomTemplateDefinition[] candidates = Candidates(node, orderedTemplates);
                    if (candidates.Any(template => template.IsExclusiveBossRoom))
                        candidates = candidates.Where(template => template.IsExclusiveBossRoom).ToArray();
                    if (node.Role == GeneratedRoomRole.Start)
                    {
                        candidates = candidates
                            .Where(template => string.Equals(
                                template.TemplateId,
                                StartingRoomTemplateId,
                                StringComparison.Ordinal))
                            .ToArray();
                    }
                    if (candidates.Length == 0)
                    {
                        if (node.Role == GeneratedRoomRole.Start)
                        {
                            error = $"Starting room {node.RoomId} requires compatible template " +
                                    $"'{StartingRoomTemplateId}'.";
                            return false;
                        }

                        error = $"Room {node.RoomId} has no template compatible with RoomType {node.RoomType} " +
                                "and its connection directions.";
                        return false;
                    }

                    // A weighted draw without replacement: a candidate that would overlap an assigned room leaves
                    // the draw and the rest keep their relative weights.
                    List<RoomTemplateDefinition> remaining = new(candidates);
                    RoomTemplateDefinition selected = TakeDevelopmentForced(node, remaining);
                    if (selected != null && OverlapsAnyAssigned(node, selected, assigned, gridSpacing)) selected = null;
                    for (int draw = 0; selected == null && remaining.Count > 0; draw++)
                    {
                        int index = PickWeighted(remaining, StableSeed(node.ContentSeed, contentVersion, draw));
                        RoomTemplateDefinition candidate = remaining[index];
                        remaining.RemoveAt(index);
                        if (!OverlapsAnyAssigned(node, candidate, assigned, gridSpacing)) selected = candidate;
                    }

                    if (selected == null)
                    {
                        error = $"Room {node.RoomId} has no size-compatible template at grid position " +
                                $"{node.GridPosition} with spacing {gridSpacing}.";
                        return false;
                    }

                    node.AssignTemplate(selected);
                    assigned.Add(node);
                }
            }

            error = null;
            return true;
        }

        private static RoomTemplateDefinition[] Candidates(GeneratedRoomNode node,
            IEnumerable<RoomTemplateDefinition> templates) =>
            templates
                .Where(template => template.Shape == node.Shape &&
                                   template.SupportsRoomType(node.RoomType) &&
                                   template.SupportsFloor(node.FloorNumber) &&
                                   template.SupportsConnections(node.DirectionalConnections) &&
                                   // Layout-Only: intermediate rooms draw from the room Layout files only.
                                   !(node.Role == GeneratedRoomRole.Intermediate &&
                                     template.IsRetiredFromIntermediateRooms))
                .ToArray();

        private static bool HasExclusiveBossTemplate(GeneratedRoomNode node,
            IEnumerable<RoomTemplateDefinition> templates) =>
            node.RoomType == RoomType.Boss && Candidates(node, templates).Any(template => template.IsExclusiveBossRoom);

        public static bool LayoutsOverlap(
            RoomGridPosition firstPosition,
            Vector2 firstSize,
            RoomGridPosition secondPosition,
            Vector2 secondSize,
            Vector2 gridSpacing)
        {
            Vector2 firstCenter = new(firstPosition.X * gridSpacing.x, firstPosition.Y * gridSpacing.y);
            Vector2 secondCenter = new(secondPosition.X * gridSpacing.x, secondPosition.Y * gridSpacing.y);
            Vector2 separation = new(
                Mathf.Abs(firstCenter.x - secondCenter.x),
                Mathf.Abs(firstCenter.y - secondCenter.y));
            Vector2 requiredSeparation = (firstSize + secondSize) * 0.5f;
            return separation.x < requiredSeparation.x - OverlapTolerance &&
                   separation.y < requiredSeparation.y - OverlapTolerance;
        }

        private static bool OverlapsAnyAssigned(
            GeneratedRoomNode node,
            RoomTemplateDefinition candidate,
            IReadOnlyList<GeneratedRoomNode> assigned,
            Vector2 gridSpacing)
        {
            // Ell-0: a multi-cell room covers one rectangle per cell, so a room may sit in its empty cell.
            Rect[] rects = RoomShapes.WorldRects(node.GridPosition, node.Shape, candidate.Profile.InteriorSize,
                gridSpacing);
            foreach (GeneratedRoomNode other in assigned)
            {
                Rect[] otherRects = RoomShapes.WorldRects(other.GridPosition, other.Shape,
                    other.Template.Profile.InteriorSize, gridSpacing);
                foreach (Rect rect in rects)
                foreach (Rect otherRect in otherRects)
                    if (RectsOverlap(rect, otherRect)) return true;
            }

            return false;
        }

        // Ell-0: two placed rooms overlap when any of their cell rectangles do, so a room may sit in the empty
        // cell of a multi-cell room.
        public static bool NodesOverlap(GeneratedRoomNode first, GeneratedRoomNode second, Vector2 gridSpacing)
        {
            Rect[] firstRects = RoomShapes.WorldRects(first.GridPosition, first.Shape,
                first.Template.Profile.InteriorSize, gridSpacing);
            Rect[] secondRects = RoomShapes.WorldRects(second.GridPosition, second.Shape,
                second.Template.Profile.InteriorSize, gridSpacing);
            return firstRects.Any(rect => secondRects.Any(other => RectsOverlap(rect, other)));
        }

        // Same rule as LayoutsOverlap: touching edges do not overlap.
        public static bool RectsOverlap(Rect first, Rect second)
        {
            Vector2 separation = new(Mathf.Abs(first.center.x - second.center.x),
                Mathf.Abs(first.center.y - second.center.y));
            Vector2 requiredSeparation = (first.size + second.size) * 0.5f;
            return separation.x < requiredSeparation.x - OverlapTolerance &&
                   separation.y < requiredSeparation.y - OverlapTolerance;
        }

        // The index a seed picks among candidates, each with a chance proportional to its selection weight.
        public static int PickWeighted(IReadOnlyList<RoomTemplateDefinition> candidates, int seed)
        {
            long total = 0;
            foreach (RoomTemplateDefinition candidate in candidates) total += candidate.SelectionWeight;
            long pick = unchecked((uint)seed) % total;
            for (int index = 0; index < candidates.Count; index++)
            {
                if (pick < candidates[index].SelectionWeight) return index;
                pick -= candidates[index].SelectionWeight;
            }

            return candidates.Count - 1;
        }

        private static int StableSeed(int contentSeed, int contentVersion, int draw) =>
            FloorGenerator.DeriveSeed(FloorGenerator.DeriveSeed(contentSeed, contentVersion, TemplateSalt), draw,
                DrawSalt);

        private static RoomTemplateDefinition TakeDevelopmentForced(GeneratedRoomNode node,
            List<RoomTemplateDefinition> remaining)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (string.IsNullOrEmpty(DevelopmentForcedTemplateId) || node.Role == GeneratedRoomRole.Start) return null;
            for (int index = 0; index < remaining.Count; index++)
            {
                if (!string.Equals(remaining[index].TemplateId, DevelopmentForcedTemplateId, StringComparison.Ordinal))
                    continue;
                RoomTemplateDefinition forced = remaining[index];
                remaining.RemoveAt(index);
                return forced;
            }
#endif
            return null;
        }
    }
}
