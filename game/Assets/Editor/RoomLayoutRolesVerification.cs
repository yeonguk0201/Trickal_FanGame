using System;
using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Layout-Roles (2026-11-26): a room Layout may set its SpawnPoints' roles ("roles: 1=melee, 3=lane+rear") and keep
    // enemies out of its Encounter waves ("exclude: leaper"). Such a room fights only the Encounters that still fit,
    // fixed Layout waves keep the enemies they name, and the importer requires one fitting Encounter per floor and door
    // set. Rooms without these lines keep every rule as before.
    public static class RoomLayoutRolesVerification
    {
        private const int SeedSearch = 768;

        [MenuItem("Trickal Fan Game/Tools/Verify Room Layout Roles")]
        public static void Verify()
        {
            VerifyFormat();
            Week18Obstacle2Setup.OpenGameScene();
            FloorGenerator generator = GameObject.Find(Week8RandomRoomSetup.GeneratorObjectName)
                ?.GetComponent<FloorGenerator>();
            Assert(generator != null, "Layout-Roles requires the Game Scene generator.");
            VerifyTemplate(generator);
            string generation = VerifyGeneration(generator);
            Debug.Log("Room layout roles verification passed: roles/exclude parse and round-trip, extra charge lanes " +
                      "hold fixed chargers, excluded enemies never come from Encounters but stay in fixed waves, and " +
                      $"the importer needs one fitting Encounter. {generation}");
        }

        private static void VerifyFormat()
        {
            Assert(RoomLayoutFormat.TryParseSpawnRoles("1=melee, 3=lane+rear, 5=rear", 6,
                       out Dictionary<int, SpawnPointPlacementRole> roles, out string error) &&
                   roles.Count == 3 && roles[0] == SpawnPointPlacementRole.MeleePressure &&
                   roles[2] == (SpawnPointPlacementRole.ChargeLane | SpawnPointPlacementRole.RearFiring) &&
                   roles[4] == SpawnPointPlacementRole.RearFiring,
                error ?? "roles must parse per SpawnPoint.");
            Assert(RoomLayoutFormat.FormatSpawnRoles(roles) == "1=melee, 3=rear+lane, 5=rear",
                $"roles must write back in a fixed order, got '{RoomLayoutFormat.FormatSpawnRoles(roles)}'.");
            // Layout-Fly: 'fly' is a role of its own and never combines with the combat roles.
            Assert(RoomLayoutFormat.TryParseSpawnRoles("1=fly", 6, out roles, out error) &&
                   roles.Count == 1 && roles[0] == SpawnPointPlacementRole.Flight,
                error ?? "roles '1=fly' must parse as a flight point.");
            foreach (string broken in new[] { "", "7=melee", "0=rear", "1=", "1=fly+melee", "1=melee+melee", "1=melee, 1=rear", "melee" })
                Assert(!RoomLayoutFormat.TryParseSpawnRoles(broken, 6, out _, out _), $"roles '{broken}' must be rejected.");
            Assert(RoomLayoutFormat.TryParseExcluded("leaper, charging", out EncounterEnemyRole[] excluded, out error) &&
                   excluded.SequenceEqual(new[] { EncounterEnemyRole.Leaper, EncounterEnemyRole.Charging }),
                error ?? "exclude must parse enemy IDs.");
            foreach (string broken in new[] { "", "boss", "dragon", "leaper, leaper" })
                Assert(!RoomLayoutFormat.TryParseExcluded(broken, out _, out _), $"exclude '{broken}' must be rejected.");
        }

        private static void VerifyTemplate(FloorGenerator generator)
        {
            // Every authored Large room now names its own roles, so a copy is put back to the importer's plain roles.
            RoomTemplateDefinition source = generator.RoomTemplates.First(template =>
                template != null && RoomLayoutImporter.IsImportedTemplate(template) &&
                template.Profile.ProfileId == Week14Room6Setup.LargeProfileId);
            RoomTemplateDefinition template = UnityEngine.Object.Instantiate(source);
            try
            {
                template.ConfigureEncounterRestrictions(null, null);
                template.ConfigureLayoutWaves(Array.Empty<RoomLayoutWave>());
                SetRoles(template, RoomLayoutImporter.BuildSpawnPointRoles(
                    RoomLayoutFormat.FindProfile(template.Profile.ProfileId), template.SpawnPoints));
                Assert(!template.RestrictsEncounters && template.TryValidate(out string error), "A plain room keeps the old rules.");

                // Three charge lanes: a fixed wave of three chargers is placed, one per lane.
                SpawnPointPlacementRole[] lanes = template.SpawnPointRoles.ToArray();
                foreach (int index in new[] { 0, 2, 4 }) lanes[index] |= SpawnPointPlacementRole.ChargeLane;
                Assert(RoomLayoutFormat.TryParseWave("charging*3", out RoomLayoutWave chargers, out error), error);
                template.ConfigureLayoutWaves(new[] { chargers });
                Assert(!template.TryResolveLayoutWave(0, 2, null, 5, 1.5f, 2f, out _, out _, out _),
                    "Three chargers need three charge lanes.");
                template.ConfigureEncounterRestrictions(lanes, null);
                Assert(template.RestrictsEncounters && template.TryValidate(out error), error);
                Assert(template.TryResolveLayoutWave(0, 2, null, 5, 1.5f, 2f, out ResolvedEncounterSpawn[] placed,
                           out _, out error) && placed.Length == 3 &&
                       placed.Select(spawn => spawn.SpawnPointIndex).OrderBy(index => index).SequenceEqual(new[] { 0, 2, 4 }),
                    error ?? "Three chargers must stand on the three charge lanes.");

                // Excluded enemies leave Encounter waves but stay in the Layout's fixed waves.
                template.ConfigureEncounterRestrictions(lanes, new[] { EncounterEnemyRole.Charging, EncounterEnemyRole.Chaser });
                Assert(template.TryResolveLayoutWave(0, 2, null, 5, 1.5f, 2f, out _, out _, out error),
                    error ?? "A fixed wave keeps an excluded enemy it names.");
                template.ConfigureLayoutWaves(Array.Empty<RoomLayoutWave>());
                int checkedWaves = 0;
                foreach (EncounterDefinition encounter in generator.EncounterDefinitions.Where(definition =>
                             definition != null && definition.Supports(template.Profile, 3)))
                    for (int seed = 0; seed < 24; seed++)
                    for (int wave = 0; wave < encounter.Waves.Count; wave++)
                    {
                        if (!encounter.TryResolveWave(template, 3, null, wave, seed, out ResolvedEncounterSpawn[] spawns,
                                out _)) continue;
                        checkedWaves++;
                        Assert(spawns.All(spawn => spawn.Role is not (EncounterEnemyRole.Charging or EncounterEnemyRole.Chaser)),
                            $"Encounter '{encounter.EncounterId}' placed an excluded enemy.");
                    }

                Assert(checkedWaves > 0, "Some Encounter must still fit the narrowed room.");
                Assert(RoomLayoutImporter.TryValidateBuilt(template, generator, out error), error);

                // Nothing left to fight: the importer names the problem.
                template.ConfigureEncounterRestrictions(lanes, RoomLayoutFormat.EnemyIds.Values.ToArray());
                Assert(!RoomLayoutImporter.TryValidateBuilt(template, generator, out error) &&
                       error.Contains("No Encounter fits"),
                    "Excluding every enemy must be rejected with a reason.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(template);
            }
        }

        // Real floors with a narrowed room (in memory, then restored): authored points 1~6 take only rear firing and
        // 불효자손-활발·산사모-활발 are excluded. Generation never fails and the room obeys both.
        private static string VerifyGeneration(FloorGenerator generator)
        {
            RoomTemplateDefinition template = generator.RoomTemplates.First(candidate =>
                candidate != null && RoomLayoutImporter.IsImportedTemplate(candidate) &&
                candidate.Profile.ProfileId == Week14Room6Setup.LargeProfileId && !candidate.HasLayoutWaves);
            SpawnPointPlacementRole[] original = template.SpawnPointRoles.ToArray();
            // The room may already narrow its Encounters; both are put back exactly.
            bool originalCustomRoles = template.HasCustomSpawnPointRoles;
            EncounterEnemyRole[] originalExcluded = template.ExcludedEnemies.ToArray();
            int authored = Density0Setup.AuthoredSpawnPointCount(template);
            try
            {
                SpawnPointPlacementRole[] rear = original.ToArray();
                for (int index = 0; index < authored; index++) rear[index] = SpawnPointPlacementRole.RearFiring;
                EncounterEnemyRole[] excluded = { EncounterEnemyRole.Leaper, EncounterEnemyRole.FastChaser };
                template.ConfigureEncounterRestrictions(rear, excluded);
                Assert(RoomLayoutImporter.TryValidateBuilt(template, generator, out string error), error);
                int rooms = 0, enemies = 0;
                for (int seed = 1; seed <= SeedSearch && rooms < 6; seed++)
                {
                    Assert(generator.TryGenerateForSeed(seed, out GeneratedFloorGraph graph, out error),
                        $"Seed {seed} failed with a narrowed room. {error}");
                    foreach (GeneratedRoomNode node in graph.Nodes.Where(node => node.Template == template &&
                                                                                 node.Encounter != null))
                    {
                        rooms++;
                        foreach (ResolvedEncounterSpawn spawn in node.ResolvedEncounterWaves.SelectMany(wave => wave))
                        {
                            enemies++;
                            Assert(!excluded.Contains(spawn.Role),
                                $"Seed {seed} room {node.RoomId} placed excluded {spawn.Role}.");
                            Assert(template.SupportsEnemyRole(spawn.SpawnPointIndex, spawn.Role),
                                $"Seed {seed} room {node.RoomId} put {spawn.Role} on SpawnPoint {spawn.SpawnPointIndex + 1} " +
                                "against its role.");
                            Assert(spawn.SpawnPointIndex >= authored ||
                                   RoomTemplateDefinition.RequiredPlacementRole(spawn.Role) is SpawnPointPlacementRole.None or
                                       SpawnPointPlacementRole.RearFiring,
                                $"Seed {seed} room {node.RoomId} put a non-ranged {spawn.Role} on a ranged-only point.");
                        }
                    }
                }

                Assert(rooms > 0, $"No seed up to {SeedSearch} placed {template.TemplateId}.");
                return $"{rooms} generated {template.TemplateId} rooms ({enemies} enemies) kept ranged-only points " +
                       "and the exclusions.";
            }
            finally
            {
                template.ConfigureEncounterRestrictions(originalCustomRoles ? original : null, originalExcluded);
                SetRoles(template, original);
            }
        }

        // ConfigureEncounterRestrictions(null, …) keeps the roles, so the original array is put back by field.
        private static void SetRoles(RoomTemplateDefinition template, SpawnPointPlacementRole[] roles)
        {
            SerializedObject serialized = new(template);
            SerializedProperty property = serialized.FindProperty("spawnPointRoles");
            property.arraySize = roles.Length;
            for (int index = 0; index < roles.Length; index++)
                property.GetArrayElementAtIndex(index).intValue = (int)roles[index];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
