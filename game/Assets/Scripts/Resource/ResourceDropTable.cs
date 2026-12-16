using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrickalFanGame.Resource
{
    [Serializable]
    public sealed class ResourceDropEntry
    {
        [Tooltip("드롭 후보의 안정 ID입니다. 기존 ID의 의미를 바꾸거나 재사용하지 않습니다.")]
        [SerializeField] private string dropId;
        [Tooltip("비워 두면 기능이 생기기 전까지 자리만 차지하는 후보로, 선택되어도 아무것도 떨어뜨리지 않습니다.")]
        [SerializeField] private GameObject prefab;
        [SerializeField, Min(1)] private int weight = 1;

        public ResourceDropEntry(string configuredDropId, GameObject configuredPrefab, int configuredWeight)
        {
            dropId = configuredDropId;
            prefab = configuredPrefab;
            weight = configuredWeight;
        }

        public string DropId => dropId;
        public GameObject Prefab => prefab;
        public int Weight => weight;
    }

    // One seeded roll: first whether anything drops, then one weighted candidate. Each drop source (room clear,
    // later obstacle kinds) owns its own table so chances and candidates can be tuned without code changes.
    [CreateAssetMenu(menuName = "Trickal Fan Game/Resource Drop Table", fileName = "ResourceDropTable")]
    public sealed class ResourceDropTable : ScriptableObject
    {
        [SerializeField, Range(0f, 1f)] private float dropChance;
        [SerializeField] private ResourceDropEntry[] entries = Array.Empty<ResourceDropEntry>();
        [Tooltip("주력 드롭 ID입니다. 정하면 버터 같은 재화 확률 배율이 이 후보의 확률은 그대로 두고 나머지 확률에만 곱해집니다. " +
                 "비워 두면 드롭 확률 전체에 곱합니다.")]
        [SerializeField] private string mainDropId;

        public float DropChance => dropChance;
        public IReadOnlyList<ResourceDropEntry> Entries => entries;
        // Drop-1: the candidate a special box is known for. Empty means none (rocks, room clears, shop decor).
        // Unity saves an unset string as empty; both read as no main drop.
        public string MainDropId => string.IsNullOrEmpty(mainDropId) ? null : mainDropId;
        public bool HasMainDrop => !string.IsNullOrEmpty(mainDropId);

        public void Configure(float configuredDropChance, ResourceDropEntry[] configuredEntries) =>
            Configure(configuredDropChance, configuredEntries, null);

        public void Configure(float configuredDropChance, ResourceDropEntry[] configuredEntries,
            string configuredMainDropId)
        {
            dropChance = Mathf.Clamp01(configuredDropChance);
            entries = configuredEntries ?? Array.Empty<ResourceDropEntry>();
            mainDropId = string.IsNullOrEmpty(configuredMainDropId) ? null : configuredMainDropId;
        }

        public bool TryValidate(out string error)
        {
            if (dropChance < 0f || dropChance > 1f)
            {
                error = $"{name} drop chance must be within 0..1.";
                return false;
            }

            if (entries == null || entries.Length == 0)
            {
                error = $"{name} needs at least one drop candidate.";
                return false;
            }

            HashSet<string> ids = new(StringComparer.Ordinal);
            foreach (ResourceDropEntry entry in entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.DropId) || !ids.Add(entry.DropId))
                {
                    error = $"{name} drop candidates need unique stable IDs.";
                    return false;
                }

                if (entry.Weight <= 0)
                {
                    error = $"{name} candidate '{entry.DropId}' needs a positive weight.";
                    return false;
                }
            }

            if (HasMainDrop && Array.FindIndex(entries, entry => entry?.DropId == mainDropId) < 0)
            {
                error = $"{name} main drop '{mainDropId}' is not one of its candidates.";
                return false;
            }

            error = null;
            return true;
        }

        // Drop-1: the chance this table drops its main candidate and the chance it drops any other candidate, before
        // luck. currencyScale (버터 currencyChance) multiplies only the rest when the table has a main drop, and the
        // whole chance when it has none. Unavailable candidates leave the split like they leave the weighted pick.
        public void SplitChance(float currencyScale, Predicate<ResourceDropEntry> isAvailable, out float main,
            out float rest)
        {
            int totalWeight = 0;
            int mainWeight = 0;
            foreach (ResourceDropEntry candidate in entries)
            {
                if (candidate == null || (isAvailable != null && !isAvailable(candidate))) continue;
                totalWeight += candidate.Weight;
                if (HasMainDrop && candidate.DropId == mainDropId) mainWeight += candidate.Weight;
            }

            float scale = Mathf.Max(0f, currencyScale);
            if (!HasMainDrop || totalWeight <= 0)
            {
                main = 0f;
                rest = Mathf.Clamp01(dropChance * scale);
                return;
            }

            main = Mathf.Clamp01(dropChance * mainWeight / totalWeight);
            rest = Mathf.Clamp(dropChance * (totalWeight - mainWeight) / totalWeight * scale, 0f, 1f - main);
        }

        public bool TryRoll(int seed, out ResourceDropEntry entry) => TryRoll(seed, null, out entry);

        // Unavailable candidates (such as the secret pit on a floor without a secret room) leave the weighted pick,
        // so the drop chance stays the same and the remaining candidates share their weight.
        public bool TryRoll(int seed, Predicate<ResourceDropEntry> isAvailable, out ResourceDropEntry entry) =>
            TryRoll(seed, isAvailable, Run.RunDifficulty.Current.currencyChance, out entry);

        // currencyScale: the difficulty's currency chance (버터 1.5), passed in so a check can roll another difficulty.
        public bool TryRoll(int seed, Predicate<ResourceDropEntry> isAvailable, float currencyScale,
            out ResourceDropEntry entry)
        {
            entry = null;
            if (!TryValidate(out _))
            {
                return false;
            }

            uint state = unchecked((uint)seed);
            if (!HasMainDrop)
            {
                // Luck-0: luck raises the drop chance; which pickup comes out has no better order and keeps its weights.
                float chance = Mathf.Clamp01(dropChance * currencyScale);
                if (NextUnit(ref state) >= TrickalFanGame.Item.Luck.Chance(chance, TrickalFanGame.Item.Luck.Current))
                {
                    return false;
                }

                return TryPick(ref state, isAvailable, out entry);
            }

            // Drop-1: the main candidate keeps its own chance and 버터 scales only the rest. Luck still raises the
            // whole chance, and the main candidate keeps its share of whatever drops.
            SplitChance(currencyScale, isAvailable, out float main, out float rest);
            float total = Mathf.Clamp01(main + rest);
            float lucky = TrickalFanGame.Item.Luck.Chance(total, TrickalFanGame.Item.Luck.Current);
            float roll = NextUnit(ref state);
            if (total <= 0f || roll >= lucky) return false;
            if (roll / lucky * total < main)
            {
                foreach (ResourceDropEntry candidate in entries)
                {
                    if (candidate.DropId != mainDropId || (isAvailable != null && !isAvailable(candidate))) continue;
                    entry = candidate;
                    return true;
                }
            }

            return TryPick(ref state, candidate => candidate.DropId != mainDropId &&
                                                   (isAvailable == null || isAvailable(candidate)), out entry);
        }

        // Obstacle-5: one weighted candidate without the drop chance, for the extra pickups of a source that already
        // passed its chance roll.
        public bool TryPick(int seed, Predicate<ResourceDropEntry> isAvailable, out ResourceDropEntry entry)
        {
            entry = null;
            if (!TryValidate(out _)) return false;
            uint state = unchecked((uint)seed);
            return TryPick(ref state, isAvailable, out entry);
        }

        private bool TryPick(ref uint state, Predicate<ResourceDropEntry> isAvailable, out ResourceDropEntry entry)
        {
            entry = null;
            int totalWeight = 0;
            foreach (ResourceDropEntry candidate in entries)
                if (isAvailable == null || isAvailable(candidate)) totalWeight += candidate.Weight;
            if (totalWeight <= 0) return false;
            int pick = Mathf.Min(totalWeight - 1, (int)(NextUnit(ref state) * totalWeight));
            foreach (ResourceDropEntry candidate in entries)
            {
                if (isAvailable != null && !isAvailable(candidate)) continue;
                if (pick < candidate.Weight)
                {
                    entry = candidate;
                    return true;
                }

                pick -= candidate.Weight;
            }

            return false;
        }

        // SplitMix32 step mapped to [0, 1); independent of UnityEngine.Random so seeds replay exactly.
        private static float NextUnit(ref uint state)
        {
            unchecked
            {
                state += 0x9E3779B9u;
                uint value = state;
                value = (value ^ (value >> 16)) * 0x85EBCA6Bu;
                value = (value ^ (value >> 13)) * 0xC2B2AE35u;
                value ^= value >> 16;
                return (value >> 8) * (1f / 16777216f);
            }
        }
    }
}
