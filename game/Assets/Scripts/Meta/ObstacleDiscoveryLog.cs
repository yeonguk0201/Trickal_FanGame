using System;
using System.Collections.Generic;
using TrickalFanGame.Data;
using UnityEngine;

namespace TrickalFanGame.Meta
{
    // Codex-1 (docs/42): every obstacle kind (variant ID such as "rock" or "sist-vault") this PC's profile has ever
    // broken, for the 도감 장애물 tab. Like ItemDiscoveryLog it lives on this PC only (offline play, no server), is
    // written the moment an obstacle breaks, and is keyed by the device key. Traps need no record: the codex always
    // shows them.
    public static class ObstacleDiscoveryLog
    {
        public const string KeyPrefix = "TrickalFanGame.Codex.ObstaclesBroken.";

        [Serializable]
        private sealed class Snapshot
        {
            public List<string> variantIds = new();
        }

        private static HashSet<string> discovered;
        private static string loadedKey;
        private static HashSet<string> overrideSet;

        public static event Action<string> Discovered;

        public static string Key => KeyPrefix + LocalProfile.ClientProfileId;

        public static bool IsDiscovered(string variantId) =>
            !string.IsNullOrWhiteSpace(variantId) && Load().Contains(variantId);

        public static IReadOnlyCollection<string> All => Load();

        // Returns true the first time a kind is broken. Only a playing game records: Edit Mode verifiers break
        // obstacles too, and they must not fill the codex of the PC they run on.
        public static bool Record(string variantId)
        {
            if (!Application.isPlaying || string.IsNullOrWhiteSpace(variantId)) return false;
            if (!Load().Add(variantId)) return false;
            Save();
            Discovered?.Invoke(variantId);
            return true;
        }

        // Development tools only (the Frontend dev menu): fill or empty the record.
        public static void ReplaceAll(IEnumerable<string> variantIds)
        {
            HashSet<string> set = Load();
            set.Clear();
            if (variantIds != null)
                foreach (string id in variantIds)
                    if (!string.IsNullOrWhiteSpace(id)) set.Add(id);
            Save();
        }

        // Verifiers show the codex with a chosen record; the PC's saved record is neither read nor written meanwhile.
        public static IDisposable OverrideForVerification(IEnumerable<string> variantIds)
        {
            HashSet<string> previous = overrideSet;
            overrideSet = new HashSet<string>(variantIds ?? Array.Empty<string>(), StringComparer.Ordinal);
            return new Restore(() => overrideSet = previous);
        }

        private sealed class Restore : IDisposable
        {
            private Action undo;
            public Restore(Action configuredUndo) => undo = configuredUndo;

            public void Dispose()
            {
                undo?.Invoke();
                undo = null;
            }
        }

        private static HashSet<string> Load()
        {
            if (overrideSet != null) return overrideSet;
            string key = Key;
            if (discovered != null && loadedKey == key) return discovered;
            discovered = new HashSet<string>(StringComparer.Ordinal);
            loadedKey = key;
            string json = PlayerPrefs.GetString(key, string.Empty);
            if (string.IsNullOrEmpty(json)) return discovered;
            try
            {
                Snapshot snapshot = JsonUtility.FromJson<Snapshot>(json);
                if (snapshot?.variantIds != null)
                    foreach (string id in snapshot.variantIds)
                        if (!string.IsNullOrWhiteSpace(id)) discovered.Add(id == "clay-pot" ? "pumpkin" : id);
            }
            catch (ArgumentException exception)
            {
                Debug.LogWarning($"[ObstacleDiscoveryLog] Ignored an unreadable codex record: {exception.Message}");
            }
            return discovered;
        }

        private static void Save()
        {
            if (overrideSet != null) return;
            var snapshot = new Snapshot { variantIds = new List<string>(discovered) };
            snapshot.variantIds.Sort(StringComparer.Ordinal);
            PlayerPrefs.SetString(loadedKey, JsonUtility.ToJson(snapshot));
            PlayerPrefs.Save();
        }
    }
}
