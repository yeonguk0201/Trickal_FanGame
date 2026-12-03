using System;
using System.Collections.Generic;
using TrickalFanGame.Room;
using UnityEngine;

namespace TrickalFanGame.Item
{
    // How a temporary luck source ends.
    public enum TemporaryLuckExpiry
    {
        // When the player leaves the room it was gained in.
        LeaveRoom = 0,
        // After its seconds run out.
        Seconds = 1,
    }

    // Luck-0 (docs/34 L5): the player's luck is 0 + artifacts + temporary sources. Each temporary source keeps its own
    // amount and expiry; setting a source again replaces it. Added at runtime where luck is first needed (the
    // development panel now, the luck artifacts and 행복해져라~ later), so Scenes and Prefabs stay as they are.
    [DisallowMultipleComponent]
    public sealed class PlayerLuck : MonoBehaviour
    {
        private readonly struct TemporarySource
        {
            public TemporarySource(int amount, TemporaryLuckExpiry expiry, float remainingSeconds, string roomId)
            {
                Amount = amount;
                Expiry = expiry;
                RemainingSeconds = remainingSeconds;
                RoomId = roomId;
            }

            public int Amount { get; }
            public TemporaryLuckExpiry Expiry { get; }
            public float RemainingSeconds { get; }
            // The room a LeaveRoom source was gained in.
            public string RoomId { get; }
        }

        private readonly Dictionary<string, TemporarySource> temporary = new(StringComparer.Ordinal);
        private readonly List<string> expired = new();
        private RunProgress runProgress;
        private int artifactLuck;

        private static PlayerLuck active;

        // The player whose luck the game rolls with (Luck.Current): the last one enabled or changed. A destroyed one
        // reads as none.
        public static PlayerLuck Active => active != null ? active : null;

        public int ArtifactLuck => artifactLuck;
        public int TemporaryLuck
        {
            get
            {
                int total = 0;
                foreach (TemporarySource source in temporary.Values) total += source.Amount;
                return total;
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Development panel only: luck added on top of everything else.
        public int DevelopmentLuck { get; private set; }

        public void SetDevelopmentLuck(int luck)
        {
            active = this;
            DevelopmentLuck = luck;
            Changed?.Invoke();
        }
#endif

        public int Total
        {
            get
            {
                int total = artifactLuck + TemporaryLuck;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                total += DevelopmentLuck;
#endif
                return total;
            }
        }

        public IReadOnlyCollection<string> TemporarySourceIds => temporary.Keys;
        public event Action Changed;

        private void OnEnable()
        {
            active = this;
        }

        private void OnDisable()
        {
            if (active == this) active = null;
        }

        private void OnDestroy()
        {
            if (runProgress != null) runProgress.RoomChanged -= HandleRoomChanged;
        }

        private void Update() => AdvanceTemporaryLuck(Time.deltaTime);

        // Magic-1 style rebuild: PlayerInventory clears the artifact share and adds the held artifacts' luck again.
        public void ClearArtifactLuck()
        {
            if (artifactLuck == 0) return;
            artifactLuck = 0;
            Changed?.Invoke();
        }

        public void AddArtifactLuck(int amount)
        {
            if (amount == 0) return;
            active = this;
            artifactLuck += amount;
            Changed?.Invoke();
        }

        public void BindRunProgress(RunProgress configuredRunProgress)
        {
            if (runProgress == configuredRunProgress) return;
            if (runProgress != null) runProgress.RoomChanged -= HandleRoomChanged;
            runProgress = configuredRunProgress;
            if (runProgress != null) runProgress.RoomChanged += HandleRoomChanged;
        }

        // Sets or replaces one source. A room source needs the Run progress to know when the room is left; without a
        // bound one it looks for the scene's.
        public void SetTemporaryLuck(string sourceId, int amount, TemporaryLuckExpiry expiry, float seconds = 0f)
        {
            if (string.IsNullOrWhiteSpace(sourceId)) throw new ArgumentException("A luck source needs an ID.");
            if (expiry == TemporaryLuckExpiry.Seconds && seconds <= 0f)
                throw new ArgumentOutOfRangeException(nameof(seconds), "Timed luck needs a positive duration.");
            if (expiry == TemporaryLuckExpiry.LeaveRoom && runProgress == null)
                BindRunProgress(FindAnyObjectByType<RunProgress>());
            active = this;
            temporary[sourceId] = new TemporarySource(amount, expiry, seconds,
                expiry == TemporaryLuckExpiry.LeaveRoom ? CurrentRoomId(runProgress) : null);
            Changed?.Invoke();
        }

        public bool TryGetTemporaryLuck(string sourceId, out int amount, out TemporaryLuckExpiry expiry,
            out float remainingSeconds)
        {
            bool found = temporary.TryGetValue(sourceId ?? string.Empty, out TemporarySource source);
            amount = source.Amount;
            expiry = source.Expiry;
            remainingSeconds = source.RemainingSeconds;
            return found;
        }

        public bool RemoveTemporaryLuck(string sourceId)
        {
            if (!temporary.Remove(sourceId ?? string.Empty)) return false;
            Changed?.Invoke();
            return true;
        }

        public void ClearTemporaryLuck()
        {
            if (temporary.Count == 0) return;
            temporary.Clear();
            Changed?.Invoke();
        }

        // Timed sources lose deltaSeconds and end at zero.
        public void AdvanceTemporaryLuck(float deltaSeconds)
        {
            if (temporary.Count == 0 || deltaSeconds <= 0f) return;
            expired.Clear();
            List<string> ids = new(temporary.Keys);
            foreach (string id in ids)
            {
                TemporarySource source = temporary[id];
                if (source.Expiry != TemporaryLuckExpiry.Seconds) continue;
                float remaining = source.RemainingSeconds - deltaSeconds;
                if (remaining <= 0f) expired.Add(id);
                else temporary[id] = new TemporarySource(source.Amount, source.Expiry, remaining, source.RoomId);
            }

            RemoveAll(expired);
        }

        // Room sources end when the player is in another room than the one they were gained in. Without a room
        // (keptRoomId null) every room source ends.
        public void EndRoomTemporaryLuck(string keptRoomId = null)
        {
            expired.Clear();
            foreach (KeyValuePair<string, TemporarySource> pair in temporary)
                if (pair.Value.Expiry == TemporaryLuckExpiry.LeaveRoom &&
                    (keptRoomId == null || !string.Equals(pair.Value.RoomId, keptRoomId, StringComparison.Ordinal)))
                    expired.Add(pair.Key);
            RemoveAll(expired);
        }

        private void HandleRoomChanged(int floor, int room) =>
            EndRoomTemporaryLuck(floor > 0 && room > 0 ? FloorGenerator.BuildRoomId(floor, room) : null);

        private static string CurrentRoomId(RunProgress progress) =>
            progress != null && progress.CurrentFloor > 0 && progress.CurrentRoom > 0
                ? FloorGenerator.BuildRoomId(progress.CurrentFloor, progress.CurrentRoom)
                : null;

        private void RemoveAll(List<string> ids)
        {
            if (ids.Count == 0) return;
            foreach (string id in ids) temporary.Remove(id);
            ids.Clear();
            Changed?.Invoke();
        }
    }
}
