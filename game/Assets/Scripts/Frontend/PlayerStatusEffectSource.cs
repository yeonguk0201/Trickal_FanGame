using System.Collections.Generic;
using TrickalFanGame.Item;
using UnityEngine;

namespace TrickalFanGame.Frontend
{
    // Buff-0: one effect the HUD status row shows. Timed effects carry their remaining seconds; room effects
    // (Timed false) last until the player leaves the room. Key is stable for one kind of effect, so the row can tell a
    // renewed effect from a new one.
    public readonly struct StatusEffectState
    {
        public StatusEffectState(string key, ItemDefinition definition, string artworkKey, bool timed,
            float remainingSeconds, int stacks = 1)
        {
            Key = key;
            Definition = definition;
            ArtworkKey = definition != null ? definition.ItemId : artworkKey;
            Timed = timed;
            RemainingSeconds = timed ? Mathf.Max(0f, remainingSeconds) : 0f;
            Stacks = Mathf.Max(1, stacks);
        }

        public string Key { get; }
        public ItemDefinition Definition { get; }
        // UserArtwork key (the item ID) of the icon.
        public string ArtworkKey { get; }
        public bool Timed { get; }
        public float RemainingSeconds { get; }
        public int Stacks { get; }
    }

    // Buff-0: reads the player's timed and current-room effects for the HUD status row. Presentation only: it never
    // changes an effect. A new timed or room effect needs one entry here.
    public static class PlayerStatusEffectSource
    {
        public const string PoppinStarKey = "power-blast";
        public const string BlanketKey = "power-blanket";
        public const string OverdriveKey = "power-overdrive";
        public const string MeditationKey = "spell-sp-regeneration";
        public const string DamageRecoveryKey = "spell-damage-recovery";
        public const string PulseKey = "spell-room-pulse";
        public const string EnemyDamageReductionKey = "spell-room-enemy-damage-reduction";
        public const string RoomDamageMultiplierKey = "spell-room-damage-multiplier";
        public const string RoomAttackDamageKey = "spell-room-attack-damage";
        public const string RoomSpeedKey = "spell-room-speed";
        public const string RoomCriticalKey = "spell-room-critical";
        public const string RoomHomingKey = "spell-room-homing";
        public const string HappyLuckKey = "spell-room-luck";
        public const string DeathWardKey = "artifact-death-ward";
        public const string KillFrenzyKey = "artifact-kill-frenzy";
        public const string LowHealthRecoveryKey = "artifact-low-health-recovery";

        public static void Collect(GameObject player, List<StatusEffectState> results)
        {
            results.Clear();
            if (player == null) return;
            PlayerInventory inventory = player.GetComponent<PlayerInventory>();

            PlayerPowerEffects power = player.GetComponent<PlayerPowerEffects>();
            if (power != null)
            {
                AddTimed(results, PoppinStarKey, power.LastSource(ItemEffectType.PowerRoomBlast),
                    power.BlastRemainingSeconds);
                AddTimed(results, BlanketKey, power.LastSource(ItemEffectType.PowerProtectiveBlanket),
                    power.BlanketRemainingSeconds);
                AddTimed(results, OverdriveKey, power.LastSource(ItemEffectType.PowerOverdrive),
                    power.OverdriveRemainingSeconds);
            }

            PlayerSingleUseEffects spells = player.GetComponent<PlayerSingleUseEffects>();
            if (spells != null)
            {
                if (spells.IsRegenerating)
                    AddTimed(results, MeditationKey, spells.LastSource(ItemEffectType.RegenerateSPHalvesOverTime),
                        spells.RegenerationRemainingSeconds);
                if (spells.IsDamageRecoveryActive)
                    AddTimed(results, DamageRecoveryKey, spells.LastSource(ItemEffectType.ReduceAndRecoverDamageTaken),
                        spells.DamageRecoveryRemainingSeconds);
                if (spells.IsPulseActive)
                    AddTimed(results, PulseKey, First(spells.LastSource(ItemEffectType.CurrentRoomPulseDamage),
                            spells.LastSource(ItemEffectType.CurrentRoomPulseHeal),
                            spells.LastSource(ItemEffectType.CurrentRoomPulseSP)),
                        spells.PulseRemainingSeconds);
                if (spells.IsEnemyDamageReductionInCurrentRoom)
                    AddTimed(results, EnemyDamageReductionKey,
                        spells.LastSource(ItemEffectType.CurrentRoomEnemyDamageReduction),
                        spells.EnemyDamageReductionRemainingSeconds);
                if (spells.IsRoomDamageMultiplierActive)
                    AddRoom(results, RoomDamageMultiplierKey, spells.LastSource(ItemEffectType.CurrentRoomDamageMultiplier));
                if (spells.RoomAttackDamagePercent > 0f)
                    AddRoom(results, RoomAttackDamageKey,
                        spells.LastSource(ItemEffectType.CurrentRoomBasicAttackDamagePercent));
                if (spells.RoomAttackSpeedPercent > 0f || spells.RoomMoveSpeedPercent > 0f)
                    AddRoom(results, RoomSpeedKey, spells.LastSource(ItemEffectType.CurrentBossRoomSpeedPercent));
                if (spells.RoomCriticalDamagePercent > 0f || spells.RoomCriticalChancePercent > 0f)
                    AddRoom(results, RoomCriticalKey, spells.LastSource(ItemEffectType.CurrentRoomCriticalBonus));
                if (spells.RoomHomingCoefficient > 0f)
                    AddRoom(results, RoomHomingKey, spells.LastSource(ItemEffectType.CurrentRoomBasicAttackHoming));
            }

            PlayerLuck luck = player.GetComponent<PlayerLuck>();
            if (luck != null && luck.TryGetTemporaryLuck(PlayerSingleUseEffects.HappyBoostLuckSource, out _, out _, out _))
                results.Add(new StatusEffectState(HappyLuckKey,
                    spells != null ? spells.LastSource(ItemEffectType.CurrentRoomLuckBoost) : null,
                    PlayerSingleUseEffects.HappyBoostLuckSource, false, 0f));

            float now = Time.time;
            PlayerDeathWard deathWard = player.GetComponent<PlayerDeathWard>();
            if (deathWard != null && now < deathWard.InvulnerableUntil)
                AddTimed(results, DeathWardKey, HeldArtifact(inventory, ItemEffectType.NegateLethalDamageOnce),
                    deathWard.InvulnerableUntil - now);

            PlayerKillFrenzy frenzy = player.GetComponent<PlayerKillFrenzy>();
            if (frenzy != null && frenzy.Stacks > 0 && now < frenzy.EndTime)
                results.Add(new StatusEffectState(KillFrenzyKey, HeldArtifact(inventory, ItemEffectType.KillFrenzy),
                    null, true, frenzy.EndTime - now, frenzy.Stacks));

            PlayerLowHealthRecovery recovery = player.GetComponent<PlayerLowHealthRecovery>();
            if (recovery != null && recovery.IsActive)
                AddTimed(results, LowHealthRecoveryKey,
                    HeldArtifact(inventory, ItemEffectType.HealOverTimeBelowHealthOnce),
                    recovery.StartedAt + recovery.DurationSeconds - now);
        }

        private static void AddTimed(List<StatusEffectState> results, string key, ItemDefinition source, float remaining)
        {
            if (remaining > 0f) results.Add(new StatusEffectState(key, source, null, true, remaining));
        }

        private static void AddRoom(List<StatusEffectState> results, string key, ItemDefinition source) =>
            results.Add(new StatusEffectState(key, source, null, false, 0f));

        private static ItemDefinition First(params ItemDefinition[] definitions)
        {
            foreach (ItemDefinition definition in definitions)
                if (definition != null) return definition;
            return null;
        }

        // An artifact effect has no executor that remembers its item, so the held artifact with that effect is used.
        private static ItemDefinition HeldArtifact(PlayerInventory inventory, ItemEffectType type)
        {
            if (inventory == null) return null;
            foreach (ItemDefinition definition in inventory.AcquiredDefinitions)
            {
                if (definition == null || definition.Kind != ItemKind.Artifact) continue;
                foreach (ItemEffectEntry effect in definition.Effects)
                    if (effect.EffectType == type) return definition;
            }

            return null;
        }
    }
}
