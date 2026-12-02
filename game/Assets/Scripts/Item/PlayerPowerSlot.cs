using System;
using TrickalFanGame.Combat;
using TrickalFanGame.Room;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrickalFanGame.Item
{
    // The 교주의 권능 slot (Power-1, contract 23 §9). It holds one 권능 and its gauge. Winning a combat room's fight for
    // the first time adds its size profile's charge (Charge-0: 1, the large room 2) and defeating a boss adds 2, up to
    // the 권능's requirement; R uses a full gauge, empties it and keeps the 권능. Touching another 권능 swaps: the held
    // one drops with its gauge. Charge-0: a new 권능 instance starts full; a dropped instance comes back with its gauge,
    // so swapping back and forth never refills it.
    // Battery-0 (plan 33 §3.4): while an overcharge source (마도공학배터리) is held the gauge stores up to twice the
    // requirement; R spends one requirement's worth and keeps the rest. A swapped-out 권능 keeps its overcharge on
    // the floor, and losing the last source cuts the held gauge back to the requirement (a dropped one is cut when
    // it is picked up again).
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Health), typeof(PlayerInventory), typeof(PlayerPowerEffects))]
    public sealed class PlayerPowerSlot : MonoBehaviour
    {
        public const string UseKeyLabel = "R";
        private const string GeneratedInstancePrefix = "runtime-power-";
        // Charge-0 (doc 33 P8): a boss room charges this much whatever its size.
        public const int BossClearCharge = 2;

        [SerializeField] private RunProgress runProgress;
        [SerializeField] private ActivePowerPickup pickupPrefab;

        private Health health;
        private PlayerInventory inventory;
        private PlayerPowerEffects effects;
        private RunProgress subscribedProgress;
        private ItemDefinition heldDefinition;
        private string heldInstanceId;
        private int charge;
        private bool isUsing;
        private int generatedInstanceCount;
        private int overchargeSources;

        public RunProgress Progress => runProgress;
        public ActivePowerPickup PickupPrefab => pickupPrefab;
        public ItemDefinition HeldDefinition => heldDefinition;
        public string HeldInstanceId => heldInstanceId;
        public bool HasPower => heldDefinition != null;
        public int Charge => charge;
        public int RequiredCharge => heldDefinition != null ? heldDefinition.ActiveChargeRooms : 0;
        public bool IsFullyCharged => HasPower && charge >= RequiredCharge;
        // Battery-0: the gauge can hold one more requirement's worth while an overcharge source is held.
        public bool HasOvercharge => overchargeSources > 0;
        public int ChargeCapacity => HasOvercharge ? RequiredCharge * 2 : RequiredCharge;
        public int Overcharge => Mathf.Max(0, charge - RequiredCharge);
        public bool IsAtCapacity => HasPower && charge >= ChargeCapacity;
        public event Action Changed;
        public event Action<ItemDefinition> PowerUsed;

        private void Awake()
        {
            health = GetComponent<Health>();
            inventory = GetComponent<PlayerInventory>();
            effects = GetComponent<PlayerPowerEffects>();
            if (runProgress == null) runProgress = FindFirstObjectByType<RunProgress>();
        }

        private void OnEnable() => BindProgress(runProgress);

        private void OnDisable() => BindProgress(null);

        private void Update()
        {
            if (Keyboard.current?.rKey.wasPressedThisFrame == true) TryUse();
        }

        public void Configure(RunProgress configuredProgress, ActivePowerPickup configuredPickupPrefab)
        {
            runProgress = configuredProgress;
            pickupPrefab = configuredPickupPrefab;
            if (isActiveAndEnabled) BindProgress(runProgress);
        }

        public bool CanCollect(ActivePowerPickup pickup) =>
            pickup != null && !pickup.IsCollected && CanGrant(pickup.Definition);

        // Power-2: whether a 3택1 card or a shop purchase can put this 권능 in the slot now.
        public bool CanGrant(ItemDefinition definition)
        {
            EnsureReferences();
            return definition != null && definition.IsValid && definition.IsActivePower &&
                   health != null && !health.IsDead &&
                   runProgress != null && !runProgress.IsProgressionStopped &&
                   // A held 권능 is dropped on a swap, which needs the pickup Prefab; never lose it instead.
                   (!HasPower || pickupPrefab != null);
        }

        public bool TryCollect(ActivePowerPickup pickup)
        {
            if (!CanCollect(pickup)) return false;

            pickup.AssignInstanceId(GeneratedInstancePrefix + ++generatedInstanceCount);
            Hold(pickup.Definition, pickup.InstanceId,
                pickup.HasStoredCharge ? pickup.StoredCharge : ActivePowerPickup.NoStoredCharge,
                pickup.transform.position, pickup.transform.parent, pickup.MarkCollected);
            return true;
        }

        // Power-2: a 권능 taken from a 3택1 or bought in a shop goes straight into the slot as a new instance with a
        // full gauge (Charge-0); a held one drops at dropPosition under dropParent (the room) with its gauge, as on a swap.
        public bool TryGrant(ItemDefinition definition, Vector3 dropPosition, Transform dropParent)
        {
            if (!CanGrant(definition)) return false;
            Hold(definition, GeneratedInstancePrefix + ++generatedInstanceCount, ActivePowerPickup.NoStoredCharge,
                dropPosition, dropParent, null);
            return true;
        }

        private void Hold(ItemDefinition definition, string instanceId, int storedCharge, Vector3 dropPosition,
            Transform dropParent, Action consumeSource)
        {
            ItemDefinition previousDefinition = heldDefinition;
            string previousInstanceId = heldInstanceId;
            int previousCharge = charge;

            heldDefinition = definition;
            heldInstanceId = instanceId;
            // Charge-0: only an instance that has never been held has no stored gauge, and it starts full.
            // Battery-0: a stored overcharge comes back only while an overcharge source is still held.
            charge = storedCharge >= 0 ? Mathf.Clamp(storedCharge, 0, ChargeCapacity) : RequiredCharge;
            consumeSource?.Invoke();
            inventory.TryRecordSingleUseAcquisition(heldDefinition, heldInstanceId);

            if (previousDefinition != null)
            {
                ActivePowerPickup dropped = Instantiate(pickupPrefab, dropPosition, Quaternion.identity, dropParent);
                dropped.name = $"Active Power ({previousDefinition.ItemId})";
                dropped.Configure(previousDefinition, previousInstanceId, previousCharge, true);
            }

            Debug.Log($"[PlayerPowerSlot] Holding {heldDefinition.DisplayName} ({charge}/{RequiredCharge}).", this);
            Changed?.Invoke();
        }

        // Adds charge as if that many rooms had been cleared: the base gauge fills first, then the overcharge.
        // Returns the charge actually added; anything past the capacity is lost.
        public int AddCharge(int amount)
        {
            if (!HasPower || amount <= 0 || charge >= ChargeCapacity) return 0;
            int previous = charge;
            charge = Mathf.Min(ChargeCapacity, charge + amount);
            Changed?.Invoke();
            return charge - previous;
        }

        // Battery-0: an overcharge source (마도공학배터리) entered the inventory. Any number of sources still stores
        // only one extra gauge.
        public void AddOverchargeSource()
        {
            overchargeSources++;
            Changed?.Invoke();
        }

        // Battery-0 (plan 33 P7): an overcharge source left the inventory. Losing the last one cuts the held gauge
        // back to the requirement; a dropped 권능 is cut when it is picked up again (Hold).
        public void RemoveOverchargeSource()
        {
            if (overchargeSources <= 0) return;
            overchargeSources--;
            if (!HasOvercharge && HasPower) charge = Mathf.Min(charge, RequiredCharge);
            Changed?.Invoke();
        }

        // Development panel only: empties the gauge so room-clear charging can be checked by hand.
        public void EmptyChargeForDevelopment()
        {
            if (!HasPower || charge == 0) return;
            charge = 0;
            Changed?.Invoke();
        }

        public PowerSlotUseResult GetUseState()
        {
            EnsureReferences();
            if (isUsing) return PowerSlotUseResult.AlreadyUsing;
            if (!HasPower) return PowerSlotUseResult.Empty;
            if (Time.timeScale <= 0f) return PowerSlotUseResult.Paused;
            if (health == null || health.IsDead) return PowerSlotUseResult.PlayerDead;
            if (runProgress == null || runProgress.IsProgressionStopped) return PowerSlotUseResult.RunStopped;
            if (runProgress.IsRewardSelectionPending) return PowerSlotUseResult.RewardSelectionOpen;
            if (!IsFullyCharged) return PowerSlotUseResult.NotCharged;
            return effects != null && effects.CanExecute(heldDefinition, out _)
                ? PowerSlotUseResult.Used
                : PowerSlotUseResult.ConditionNotMet;
        }

        public bool CanUse => GetUseState() == PowerSlotUseResult.Used;

        public PowerSlotUseResult TryUse()
        {
            PowerSlotUseResult state = GetUseState();
            if (state != PowerSlotUseResult.Used)
            {
                if (state == PowerSlotUseResult.ConditionNotMet && effects != null)
                {
                    effects.CanExecute(heldDefinition, out string reason);
                    Debug.Log($"[PlayerPowerSlot] {heldDefinition.DisplayName} was not used: {reason}", this);
                }
                return state;
            }

            // Spend the gauge before running the effect, so a re-entrant press never yields a second use. An
            // overcharge (Battery-0) stays as the next full gauge.
            ItemDefinition used = heldDefinition;
            charge = Mathf.Max(0, charge - RequiredCharge);
            isUsing = true;
            try
            {
                effects.Execute(used);
            }
            finally
            {
                isUsing = false;
                Changed?.Invoke();
            }

            PowerUsed?.Invoke(used);
            Debug.Log($"[PlayerPowerSlot] Used {used.DisplayName}.", this);
            return PowerSlotUseResult.Used;
        }

        private void BindProgress(RunProgress progress)
        {
            if (subscribedProgress == progress) return;
            if (subscribedProgress != null) subscribedProgress.RoomCleared -= HandleRoomCleared;
            subscribedProgress = progress;
            if (subscribedProgress != null) subscribedProgress.RoomCleared += HandleRoomCleared;
        }

        // Only combat and boss rooms charge the gauge; the start, treasure, shop and secret rooms have no fight.
        private void HandleRoomCleared(string roomId)
        {
            if (!HasPower || health == null || health.IsDead) return;
            if (AddCharge(GetClearCharge(roomId)) > 0)
                Debug.Log($"[PlayerPowerSlot] {heldDefinition.DisplayName} charged {charge}/{RequiredCharge}.", this);
        }

        // Charge-0: how much clearing this room adds. A combat room adds its size profile's value (the large room 2),
        // a boss room BossClearCharge, any other room nothing. Charge past the gauge is lost in AddCharge.
        public int GetClearCharge(string roomId)
        {
            if (runProgress == null || runProgress.GeneratedGraph == null) return 0;
            foreach (GeneratedRoomNode node in runProgress.GeneratedGraph.Nodes)
            {
                if (node == null || !string.Equals(node.RoomId, roomId, StringComparison.Ordinal)) continue;
                if (node.Role == GeneratedRoomRole.Boss) return BossClearCharge;
                if (!node.IsCombatRoom) return 0;
                RoomProfile profile = node.Template != null ? node.Template.Profile : null;
                return profile != null ? profile.PowerClearCharge : RoomProfile.DefaultPowerClearCharge;
            }

            return 0;
        }

        private void EnsureReferences()
        {
            if (health == null || inventory == null || effects == null) Awake();
        }
    }
}
