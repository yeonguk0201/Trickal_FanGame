using System;
using System.Collections.Generic;
using TrickalFanGame.Data;
using UnityEngine;

namespace TrickalFanGame.Meta
{
    // Codex-0 (docs/39): every item this PC's profile has ever picked up, for the codex. It lives on this PC only
    // (offline play, no server): the record is written the moment an item is acquired in a Run, so an abandoned or
    // unsent Run still counts. Keyed by the device key, so a nickname change keeps it and a new player starts empty.
    public static class ItemDiscoveryLog
    {
        public const string KeyPrefix = "TrickalFanGame.Codex.Discovered.";

        [Serializable]
        private sealed class Snapshot
        {
            public List<string> itemIds = new();
        }

        private static HashSet<string> discovered;
        private static string loadedKey;

        public static event Action<string> Discovered;

        public static string Key => KeyPrefix + LocalProfile.ClientProfileId;

        public static bool IsDiscovered(string itemId) =>
            !string.IsNullOrWhiteSpace(itemId) && Load().Contains(itemId);

        public static IReadOnlyCollection<string> All => Load();

        // Returns true the first time an item is seen. Only a playing game records: Edit Mode verifiers acquire
        // items too, and they must not fill the codex of the PC they run on.
        public static bool Record(string itemId)
        {
            if (!Application.isPlaying || string.IsNullOrWhiteSpace(itemId)) return false;
            if (!Load().Add(itemId)) return false;
            Save();
            Discovered?.Invoke(itemId);
            return true;
        }

        // Development tools only (the Frontend dev menu): fill or empty the codex.
        public static void ReplaceAll(IEnumerable<string> itemIds)
        {
            HashSet<string> set = Load();
            set.Clear();
            if (itemIds != null)
                foreach (string id in itemIds)
                    if (!string.IsNullOrWhiteSpace(id)) set.Add(id);
            Save();
        }

        // Verifiers show the codex with a chosen record; the PC's saved record is neither read nor written meanwhile.
        public static IDisposable OverrideForVerification(IEnumerable<string> itemIds)
        {
            HashSet<string> previous = overrideSet;
            overrideSet = new HashSet<string>(itemIds ?? Array.Empty<string>(), StringComparer.Ordinal);
            return new Restore(() => overrideSet = previous);
        }

        private static HashSet<string> overrideSet;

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
                if (snapshot?.itemIds != null)
                    foreach (string id in snapshot.itemIds)
                        if (!string.IsNullOrWhiteSpace(id)) discovered.Add(id);
            }
            catch (ArgumentException exception)
            {
                Debug.LogWarning($"[ItemDiscoveryLog] Ignored an unreadable codex record: {exception.Message}");
            }
            return discovered;
        }

        private static void Save()
        {
            if (overrideSet != null) return;
            var snapshot = new Snapshot { itemIds = new List<string>(discovered) };
            snapshot.itemIds.Sort(StringComparer.Ordinal);
            PlayerPrefs.SetString(loadedKey, JsonUtility.ToJson(snapshot));
            PlayerPrefs.Save();
        }
    }
}
