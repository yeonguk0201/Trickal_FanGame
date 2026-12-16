using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Enemy;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using UnityEngine;

namespace TrickalFanGame.Frontend
{
    // Codex-1 (docs/42): what a codex obstacle leaves when it breaks, in words only, made from its drop data so the
    // codex follows every drop-rate change. Chances follow DestructibleObstacle.Break: an explosion first, then
    // enemies, otherwise the drop table roll (drop count picks, the extra picks never a secret pit), the variant's
    // rare item and its featured artifact. A floor gold pickup may turn into elif (PermanentElif). Base values are
    // used: luck and the difficulty's currency multiplier are left out.
    // Words (user decision 2026-12-16): 100% "항상", 50% or more "자주", below 50% "가끔". No numbers on screen.
    public static class CodexObstacleDrops
    {
        public const string Always = "항상";
        public const string Often = "자주";
        public const string Sometimes = "가끔";
        public const float OftenThreshold = 0.5f;
        // Float sums of weights may miss 1 by a hair; anything this close is a sure thing.
        public const float AlwaysThreshold = 0.9999f;
        public const string ExplosionName = "폭발";
        public const string SpellName = "스펠";
        public const string ArtifactName = "아티팩트";
        public const string SecretPitName = "비밀 구덩이";
        public const string FallbackEnemyName = "적";
        public const string CountSuffix = "나옴";
        // User decision 2026-12-16: a word line names its three likeliest kinds, then "등".
        public const int ListedKinds = 3;
        public const string MoreSuffix = "등";

        public static readonly string[] WordOrder = { Always, Often, Sometimes };

        public readonly struct Chance
        {
            public Chance(string name, float value)
            {
                Name = name;
                Value = value;
            }

            public string Name { get; }
            public float Value { get; }
            public string Word => WordOf(Value);
        }

        public static string WordOf(float chance) =>
            chance >= AlwaysThreshold ? Always : chance >= OftenThreshold ? Often : Sometimes;

        // The pickup name a drop candidate leaves; null for a placeholder candidate or an unknown Prefab.
        public static string PickupName(ResourceDropEntry entry)
        {
            GameObject prefab = entry?.Prefab;
            if (prefab == null) return null;
            if (prefab.GetComponent<SecretPit>() != null) return SecretPitName;
            if (prefab.GetComponent<HealthPickup>() != null) return "하트";
            if (prefab.GetComponent<SPPickup>() != null) return "SP";
            if (prefab.GetComponent<PowerBatteryPickup>() != null) return "배터리";
            if (prefab.TryGetComponent(out RunResourcePickup resource))
                return resource.ResourceType switch
                {
                    RunResourceType.Gold => "골드",
                    RunResourceType.Key => "열쇠",
                    RunResourceType.Bomb => "폭탄",
                    RunResourceType.Elif => "엘리프",
                    _ => null,
                };
            return null;
        }

        public static string EnemyName(GameObject prefab) =>
            prefab == null ? FallbackEnemyName : EnemyDamageName.From(prefab) ?? FallbackEnemyName;

        // The chance the break routes to the drop table and items (no explosion, no enemies).
        public static float DropPathChance(CodexObstacleEntry entry)
        {
            ObstacleVariantDefinition variant = entry?.Variant;
            if (variant == null) return 1f;
            float explosion = variant.ExplosionPrefab != null ? variant.ExplosionChance : 0f;
            float enemies = variant.EnemyPrefab != null ? variant.EnemyChance : 0f;
            return (1f - explosion) * (1f - enemies);
        }

        public static int DropCount(CodexObstacleEntry entry) => entry?.Variant != null ? entry.Variant.DropCount : 1;

        // The chance anything comes from the drop table.
        public static float TableChance(CodexObstacleEntry entry)
        {
            ResourceDropTable table = entry?.DropTable;
            if (table == null || !table.Entries.Any(candidate => PickupName(candidate) != null)) return 0f;
            return DropPathChance(entry) * Mathf.Clamp01(table.DropChance);
        }

        // Every outcome of breaking the kind with the chance it happens at least once, highest first.
        public static List<Chance> Chances(CodexObstacleEntry entry)
        {
            var chances = new List<Chance>();
            if (entry == null || !entry.Breakable) return chances;
            ObstacleVariantDefinition variant = entry.Variant;
            float path = DropPathChance(entry);

            if (variant != null && variant.ExplosionPrefab != null && variant.ExplosionChance > 0f)
                chances.Add(new Chance(ExplosionName, variant.ExplosionChance));
            if (variant != null && variant.EnemyPrefab != null && variant.EnemyChance > 0f)
            {
                float explosion = variant.ExplosionPrefab != null ? variant.ExplosionChance : 0f;
                chances.Add(new Chance($"{EnemyName(variant.EnemyPrefab)} {variant.EnemyCount}마리",
                    (1f - explosion) * variant.EnemyChance));
            }

            ResourceDropTable table = entry.DropTable;
            if (table != null && table.DropChance > 0f)
            {
                float rolled = path * Mathf.Clamp01(table.DropChance);
                foreach (KeyValuePair<string, float> pair in TableKinds(table, DropCount(entry)))
                    chances.Add(new Chance(pair.Key, rolled * pair.Value));
            }

            if (variant != null && variant.RareItemChance > 0f && variant.RareSpells.Count > 0)
            {
                float rare = path * variant.RareItemChance;
                float artifact = variant.ArtifactPickupPrefab != null ? variant.RareArtifactShare : 0f;
                if (artifact < 1f) chances.Add(new Chance(SpellName, rare * (1f - artifact)));
                if (artifact > 0f) chances.Add(new Chance(ArtifactName, rare * artifact));
            }

            if (variant != null && variant.FeaturedArtifact != null && variant.FeaturedArtifactChance > 0f)
                chances.Add(new Chance(variant.FeaturedArtifact.DisplayName, path * variant.FeaturedArtifactChance));

            return chances.Where(chance => chance.Value > 0f)
                .Select((chance, index) => (chance, index))
                .OrderByDescending(pair => pair.chance.Value)
                .ThenBy(pair => pair.index)
                .Select(pair => pair.chance)
                .ToList();
        }

        // For each pickup name, the chance it is among the table's pickups once the drop roll passed. The first pick
        // weighs every candidate; the extra picks leave the secret pit out. A gold pickup turns into elif at
        // PermanentElif.ConversionChance.
        public static Dictionary<string, float> TableKinds(ResourceDropTable table, int dropCount)
        {
            var missing = new Dictionary<string, float>();
            var order = new List<string>();
            for (int pick = 0; pick < Mathf.Max(1, dropCount); pick++)
            {
                List<ResourceDropEntry> candidates = table.Entries
                    .Where(candidate => candidate != null && candidate.Weight > 0 &&
                                        (pick == 0 || !DestructibleObstacle.IsSecretPit(candidate)))
                    .ToList();
                float total = candidates.Sum(candidate => (float)candidate.Weight);
                if (total <= 0f) continue;
                var pickChance = new Dictionary<string, float>();
                foreach (ResourceDropEntry candidate in candidates)
                {
                    string name = PickupName(candidate);
                    if (name == null) continue;
                    float share = candidate.Weight / total;
                    if (name == "골드")
                    {
                        Add(pickChance, "엘리프", share * PermanentElif.ConversionChance);
                        share *= 1f - PermanentElif.ConversionChance;
                    }
                    Add(pickChance, name, share);
                }

                foreach (KeyValuePair<string, float> pair in pickChance)
                {
                    if (!missing.ContainsKey(pair.Key))
                    {
                        missing[pair.Key] = 1f;
                        order.Add(pair.Key);
                    }
                    missing[pair.Key] *= 1f - Mathf.Clamp01(pair.Value);
                }
            }

            var kinds = new Dictionary<string, float>();
            foreach (string name in order) kinds[name] = 1f - missing[name];
            return kinds;
        }

        // The lines under 부수면 나오는 것: how many pickups when that is worth saying (several, or always), then the
        // outcomes grouped by word, 항상 first. Within a word the kinds go from the likeliest down (ties keep the
        // table order); more than three show the first three and "등".
        public static List<string> Lines(CodexObstacleEntry entry)
        {
            var lines = new List<string>();
            if (entry == null || !entry.Breakable) return lines;
            float table = TableChance(entry);
            int count = DropCount(entry);
            if (table > 0f && (count > 1 || table >= AlwaysThreshold))
                lines.Add($"{Emphasis(WordOf(table))} {count}개 {CountSuffix}");
            List<Chance> chances = Chances(entry);
            foreach (string word in WordOrder)
            {
                List<string> names = chances.Where(chance => chance.Word == word).Select(chance => chance.Name)
                    .Distinct().ToList();
                if (names.Count == 0) continue;
                string listed = string.Join(", ", names.Take(ListedKinds));
                lines.Add($"{Emphasis(word)} {listed}{(names.Count > ListedKinds ? " " + MoreSuffix : string.Empty)}");
            }
            if (lines.Count == 0) lines.Add(CodexObstacleCatalog.NoDrops);
            return lines;
        }

        public static string Emphasis(string word) => $"<b>{word}</b>";

        private static void Add(Dictionary<string, float> chances, string name, float value)
        {
            chances.TryGetValue(name, out float current);
            chances[name] = current + value;
        }
    }
}
