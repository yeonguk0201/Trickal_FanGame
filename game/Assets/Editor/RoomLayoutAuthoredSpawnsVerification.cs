using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Authored-Spawns (user decision, 2026-11-26): a room Layout has only the SpawnPoints its grid marks ('1'~'9' from 1
    // without a gap, then extra 's' in reading order, at most 16) unless it keeps the old fill with "spawns: auto";
    // trees break like rocks for routes and sight; only SpawnPoints that take rear firing need the sight coverage.
    public static class RoomLayoutAuthoredSpawnsVerification
    {
        [MenuItem("Trickal Fan Game/Tools/Verify Room Layout Authored Spawns")]
        public static void Verify()
        {
            string file = RoomLayoutImporter.ListFiles(RoomLayoutImporter.LayoutFolderPath)
                .First(path => Path.GetFileName(path).StartsWith("basic-", StringComparison.Ordinal));
            string name = Path.GetFileName(file);
            string source = File.ReadAllText(file, Encoding.UTF8).Replace("\r\n", "\n");
            // Only the basic header lines, so the file's own roles, waves or fill do not leak into these grids.
            string[] keys = { "id:", "profile:", "weight:", "difficulty:", "floors:", "note:" };
            string head = string.Concat(source
                .Substring(0, source.IndexOf(RoomLayoutFormat.GridMarker, StringComparison.Ordinal)).Split('\n')
                .Where(line => keys.Any(key => line.StartsWith(key, StringComparison.Ordinal)))
                .Select(line => line + "\n"));
            int profileCount = RoomLayoutFormat.FindProfile(Week14Room1Setup.BasicProfileId).SpawnPointCount;
            string[] empty = Enumerable.Repeat(new string('.', 13), 7).ToArray();

            // Numbered 1~7 and three extras along the bottom row; extras follow in reading order.
            string[] grid = (string[])empty.Clone();
            grid[3] = "..1.2.3.4.5..";
            grid[1] = "..6.......7..";
            grid[5] = "..s...s...s..";
            Assert(Parse(head, grid, name, out RoomLayoutDocument document, out string error), error);
            Assert(document.SpawnPoints.Length == 10 && !document.AutoSpawns &&
                   document.SpawnPoints[7] == document.Profile.CellCenter(2, 5) &&
                   document.SpawnPoints[9] == document.Profile.CellCenter(10, 5),
                "Numbered SpawnPoints come first, then the extras in reading order.");
            Assert(RoomLayoutImporter.ResolveSpawnPoints(document).SequenceEqual(document.SpawnPoints),
                "A room without 'spawns: auto' keeps exactly its marked SpawnPoints.");
            Assert(Parse(head + "roles: 10=rear\nwave1: sniper@9/10\n", grid, name, out _, out error), error);
            Assert(!Parse(head + "wave1: sniper@11\n", grid, name, out _, out error) && error.Contains("does not exist"),
                "A pin past the last SpawnPoint must be rejected.");
            Assert(!Parse(head + "roles: 11=rear\n", grid, name, out _, out error) && error.Contains("does not exist"),
                "A role past the last SpawnPoint must be rejected.");

            string[] gap = (string[])grid.Clone();
            gap[1] = "..........7..";
            Assert(!Parse(head, gap, name, out _, out error) && error.Contains("without a gap"),
                "A numbering gap must be rejected.");
            // Layout-Fixed (2026-11-28): the profile count is no longer a minimum; one SpawnPoint is enough.
            string[] few = (string[])empty.Clone();
            few[3] = "......1......";
            Assert(Parse(head, few, name, out RoomLayoutDocument single, out error) &&
                   single.SpawnPoints.Length == 1 && profileCount > 1,
                $"A combat room with fewer points than the profile's old count must parse. {error}");
            string[] many = (string[])empty.Clone();
            many[3] = "..1.2.3.4.5..";
            many[1] = ".s.s.s.s.s.s.";
            many[5] = ".s.s.s.s.s.s.";
            Assert(!Parse(head, many, name, out _, out error) && error.Contains($"at most {RoomLayoutFormat.MaximumSpawnPoints}"),
                "More than 16 SpawnPoints must be rejected.");

            // The old fill stays for rooms that ask for it.
            string autoSource = RoomLayoutImporter.ListFiles(RoomLayoutImporter.LayoutFolderPath)
                .Select(path => File.ReadAllText(path, Encoding.UTF8))
                .FirstOrDefault(text => text.Contains("spawns: auto") && text.Contains("profile: wide"));
            if (autoSource != null)
            {
                string autoId = autoSource.Split('\n').First(line => line.StartsWith("id:")).Substring(3).Trim();
                Assert(RoomLayoutFormat.TryParse(autoSource, autoId + RoomLayoutFormat.FileSuffix,
                           out RoomLayoutDocument autoDocument, out error) && autoDocument.AutoSpawns, error);
                Assert(RoomLayoutImporter.ResolveSpawnPoints(autoDocument).Length ==
                       Density0Setup.SpawnPointTarget(Week14Room3Setup.WideProfileId),
                    "'spawns: auto' fills up to the size's target as before.");
            }

            // Trees break like rocks: a SpawnPoint walled in by trees is still reachable.
            string[] grove = (string[])empty.Clone();
            grove[2] = ".....TTT.....";
            grove[3] = "...1.T4T.2...";
            grove[4] = "...3.TTT.5...";
            Assert(Parse(head, grove, name, out RoomLayoutDocument groveDocument, out error), error);
            Assert(RoomLayoutImporter.TryValidateGeometry(groveDocument, out error),
                $"A SpawnPoint inside a ring of trees must pass (trees break). {error}");

            VerifyRearOnlySight();
            Debug.Log("Room layout authored spawns verification passed: numbered 1~9 then extra 's' in reading order up " +
                      "to 16, gaps/minimum/overflow and dangling roles or pins rejected, 'spawns: auto' keeps the old " +
                      "fill, trees break for routes and sight, and only rear-firing SpawnPoints need sight coverage.");
        }

        // A permanent box around a SpawnPoint (one opening) leaves it little sight: rear firing fails, melee only passes.
        private static void VerifyRearOnlySight()
        {
            Vector2 size = RoomLayout.RoomSize;
            Rect floor = FairyVillageRoomGeometry.WalkableFloor(size);
            RoomTemplateDoor[] doors = Week14Room3Setup.BuildDoorContracts(size);
            Vector2 point = new(-2f, 0f);
            List<RoomObstacleFootprint> walls = new();
            foreach (Vector2Int cell in new[]
                     {
                         new Vector2Int(-3, 1), new Vector2Int(-2, 1), new Vector2Int(-1, 1), new Vector2Int(-3, 0),
                         new Vector2Int(-1, 0), new Vector2Int(-3, -1), new Vector2Int(-1, -1),
                     })
                walls.Add(new RoomObstacleFootprint($"wall-{walls.Count}", new Rect(cell.x - 0.5f, cell.y - 0.5f, 1f, 1f),
                    false));
            Vector2[] points = { point };
            bool rear = RoomObstacleLayout.TryValidate("sight-probe", floor, floor, doors, points, walls,
                new[] { SpawnPointPlacementRole.RearFiring }, out string rearError);
            bool melee = RoomObstacleLayout.TryValidate("sight-probe", floor, floor, doors, points, walls,
                new[] { SpawnPointPlacementRole.MeleePressure }, out string meleeError);
            Assert(!rear && rearError.Contains("sees only"), $"A walled-in rear SpawnPoint must fail its sight. {rearError}");
            Assert(melee, $"A melee-only SpawnPoint needs no sight coverage. {meleeError}");
        }

        private static bool Parse(string head, string[] grid, string name, out RoomLayoutDocument document,
            out string error) =>
            RoomLayoutFormat.TryParse(head + RoomLayoutFormat.GridMarker + "\n" + string.Join("\n", grid) + "\n", name,
                out document, out error);

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
