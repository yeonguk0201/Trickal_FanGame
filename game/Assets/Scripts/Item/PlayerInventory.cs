using System;
using System.Collections.Generic;
using TrickalFanGame.Combat;
using TrickalFanGame.Meta;
using TrickalFanGame.Player;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using TrickalFanGame.Run;
using UnityEngine;

namespace TrickalFanGame.Item
{
    [RequireComponent(typeof(PlayerStats), typeof(Health), typeof(PlayerSP))]
    public sealed class PlayerInventory : MonoBehaviour
    {
        [SerializeField] private RunProgress runProgress;

        private readonly List<AcquiredItem> acquiredItems = new();
        private readonly List<ItemDefinition> acquiredDefinitions = new();
        private readonly Dictionary<string, int> stackCounts = new();
        private readonly HashSet<string> recordedSingleUseInstanceIds = new(StringComparer.Ordinal);
        private readonly HashSet<string> spentArtifactIds = new(StringComparer.Ordinal);
        // Offline-1: the rarity of every item recorded for the Run result, for the local experience calculation.
        private readonly Dictionary<string, ItemRarity> recordedRarities = new(StringComparer.Ordinal);
        private PlayerStats stats;
        private Health health;
        private PlayerSP playerSP;
        private string characterId;
        // Magic-1: what this inventory added to the SP maximum and to the 권능 overcharge sources, so a rebuild can
        // apply only the difference instead of cutting what the player has and adding it back.
        private int appliedMaxSP;
        private int appliedOverchargeSources;
        private bool isRebuilding;
        private int rebuildMaxSP;
        private int rebuildOverchargeSources;
        private int rebuildPendingCharge;

        // Exclusive-0: the playable character this player body belongs to when no RunSession says otherwise
        // (item test rooms, verification harnesses). It matches RunSession's default character.
        public const string DefaultCharacterId = "erpin";
        public const string MultiShotItemId = "item-06";
        public const string PierceItemId = "item-11";

        public IReadOnlyList<AcquiredItem> AcquiredItems => acquiredItems;
        public IReadOnlyList<ItemDefinition> AcquiredDefinitions => acquiredDefinitions;
        public bool IsMultiShotPierceSynergyActive { get; private set; }
        // Elif-2: the permanent elif rolled by the last 아이시아의 지갑 acquired (development panel, verification).
        public int LastPermanentElifRoll { get; private set; } = -1;
        // The Run's character, which decides whether character-exclusive effects apply.
        public string CharacterId
        {
            get
            {
                if (string.IsNullOrWhiteSpace(characterId))
                {
                    RunSession session = FindFirstObjectByType<RunSession>();
                    string sessionCharacterId = session != null ? session.CharacterId : null;
                    return string.IsNullOrWhiteSpace(sessionCharacterId) ? DefaultCharacterId : sessionCharacterId;
                }

                return characterId;
            }
        }

        public event Action<ItemDefinition, int> ItemAcquired;
        public event Action<string> SynergyActivated;
        // An artifact whose once-per-Run effect is used up (레비의 단도). Its stats stay; the HUD shows it grey.
        public event Action<string> ArtifactSpent;
        // Magic-1 (롤렛의 마술도구): the held artifacts were replaced. Views that list them should rebuild.
        public event Action ArtifactsReplaced;

        private void Awake()
        {
            stats = GetComponent<PlayerStats>();
            health = GetComponent<Health>();
            playerSP = GetComponent<PlayerSP>();
            if (runProgress == null)
            {
                runProgress = GetComponent<RunProgress>();
            }
            if (runProgress == null)
            {
                runProgress = FindFirstObjectByType<RunProgress>();
            }
        }

        // RunSession calls this when the Run starts, before any item is picked up.
        public void ConfigureCharacter(string configuredCharacterId)
        {
            characterId = configuredCharacterId;
        }

        public bool IsExclusiveActive(ItemDefinition definition)
        {
            return definition != null && definition.IsExclusiveTo(CharacterId);
        }

        public bool TryAcquire(ItemDefinition definition)
        {
            if (definition == null || !definition.IsValid)
            {
                Debug.LogError("[PlayerInventory] Cannot acquire an invalid item definition.", this);
                return false;
            }

            if (definition.IsSingleUse)
            {
                Debug.LogError(
                    $"[PlayerInventory] {definition.ItemId} is single-use and must be held in the spell slot.", this);
                return false;
            }

            if (definition.IsActivePower)
            {
                Debug.LogError(
                    $"[PlayerInventory] {definition.ItemId} is a 권능 and must be held in the 권능 slot.", this);
                return false;
            }

            // Stack-0: an artifact is always acquired; past its effect cap only the parts that keep growing change. The
            // legacy held spells (spell-) keep maxStacks as their acquisition limit.
            stackCounts.TryGetValue(definition.ItemId, out int currentStacks);
            if (definition.Kind != ItemKind.Artifact && definition.MaxStacks > 0 &&
                currentStacks >= definition.MaxStacks)
            {
                Debug.Log($"[PlayerInventory] {definition.DisplayName} is already at its stack limit.", this);
                return false;
            }

            int newStackCount = currentStacks + 1;
            stackCounts[definition.ItemId] = newStackCount;
            if (currentStacks == 0)
            {
                acquiredDefinitions.Add(definition);
            }
            ApplyEffect(definition, newStackCount);
            EvaluateSynergies();

            RecordAcquisition(definition);

            ItemAcquired?.Invoke(definition, newStackCount);
            Debug.Log($"[PlayerInventory] Acquired {definition.DisplayName} x{newStackCount}.", this);
            return true;
        }

        // Magic-1: every held artifact stack in acquisition order; an artifact held three times appears three times.
        public List<ItemDefinition> GetHeldArtifactStacks()
        {
            List<ItemDefinition> result = new();
            foreach (ItemDefinition definition in acquiredDefinitions)
            {
                if (definition == null || definition.Kind != ItemKind.Artifact) continue;
                int count = GetStackCount(definition.ItemId);
                for (int index = 0; index < count; index++) result.Add(definition);
            }

            return result;
        }

        // Magic-1 (롤렛의 마술도구, plan 33 §3.6, contract 23 §10): the held artifacts become exactly these stacks.
        // Every artifact effect is cleared and the new stacks are applied again in order. Nothing is recorded for the
        // Run result: the record stays the log of what was picked up. Acquire effects (gold, 엘리프, shield, 권능
        // charge) fire only for stacks the player did not hold before (G6). Legacy held spells are not touched.
        public bool ReplaceArtifacts(IReadOnlyList<ItemDefinition> stacks)
        {
            if (stacks == null)
            {
                Debug.LogError("[PlayerInventory] Replacing artifacts needs a stack list.", this);
                return false;
            }

            foreach (ItemDefinition definition in stacks)
            {
                if (definition == null || !definition.IsValid || definition.Kind != ItemKind.Artifact)
                {
                    Debug.LogError("[PlayerInventory] Only valid artifacts can replace the held artifacts.", this);
                    return false;
                }
            }

            if (stats == null) Awake();
            Dictionary<string, int> previous = new(StringComparer.Ordinal);
            foreach (ItemDefinition definition in acquiredDefinitions)
                if (definition != null && definition.Kind == ItemKind.Artifact)
                    previous[definition.ItemId] = GetStackCount(definition.ItemId);

            isRebuilding = true;
            rebuildMaxSP = 0;
            rebuildOverchargeSources = 0;
            rebuildPendingCharge = 0;
            stats.BeginArtifactRebuild();
            ClearArtifactComponents();
            foreach (string itemId in previous.Keys) stackCounts.Remove(itemId);
            acquiredDefinitions.RemoveAll(definition => definition != null && definition.Kind == ItemKind.Artifact);

            foreach (ItemDefinition definition in stacks)
            {
                stackCounts.TryGetValue(definition.ItemId, out int currentStacks);
                int newStackCount = currentStacks + 1;
                stackCounts[definition.ItemId] = newStackCount;
                if (currentStacks == 0) acquiredDefinitions.Add(definition);
                // Codex-0: an artifact that arrives through a replacement (a duplicated or rerolled set) is held, so
                // the codex counts it as found even though the Run record does not log it as a pickup.
                ItemDiscoveryLog.Record(definition.ItemId);
                previous.TryGetValue(definition.ItemId, out int heldBefore);
                ApplyEffect(definition, newStackCount, newStackCount > heldBefore);
            }

            FinishArtifactRebuild();
            IsMultiShotPierceSynergyActive = false;
            EvaluateSynergies();
            ArtifactsReplaced?.Invoke();
            Debug.Log($"[PlayerInventory] Artifacts replaced: {stacks.Count} stack(s) in " +
                      $"{acquiredDefinitions.Count} kind(s).", this);
            return true;
        }

        private void ClearArtifactComponents()
        {
            if (TryGetComponent(out PlayerDamageAura aura)) aura.ClearArtifactConfiguration();
            if (TryGetComponent(out PlayerBasicAttackLightning lightning)) lightning.ClearArtifactConfiguration();
            if (TryGetComponent(out PlayerLowHealthRecovery recovery)) recovery.ClearArtifactConfiguration();
            if (TryGetComponent(out PlayerSkillCastHeal castHeal)) castHeal.ClearArtifactConfiguration();
            if (TryGetComponent(out PlayerCombatRoomShield roomShield)) roomShield.ClearArtifactConfiguration();
            if (TryGetComponent(out PlayerBasicAttackExplosion explosion)) explosion.ClearArtifactConfiguration();
            if (TryGetComponent(out PlayerDynamite dynamite)) dynamite.ClearArtifactConfiguration();
            if (TryGetComponent(out PlayerDeathWard deathWard)) deathWard.ClearArtifactConfiguration();
            if (TryGetComponent(out PlayerKillFrenzy frenzy)) frenzy.ClearArtifactConfiguration();
            if (TryGetComponent(out PlayerWaterStream water)) water.ClearArtifactConfiguration();
            if (TryGetComponent(out PlayerLuck luck)) luck.ClearArtifactLuck();
            if (TryGetComponent(out PlayerEnhancedDrone drone)) drone.ClearArtifactConfiguration();
        }

        private void FinishArtifactRebuild()
        {
            isRebuilding = false;
            if (playerSP != null)
            {
                if (rebuildMaxSP > appliedMaxSP) playerSP.AddMaxSP(rebuildMaxSP - appliedMaxSP);
                else if (rebuildMaxSP < appliedMaxSP) playerSP.RemoveMaxSP(appliedMaxSP - rebuildMaxSP);
            }

            appliedMaxSP = rebuildMaxSP;
            PlayerPowerSlot powerSlot = GetComponent<PlayerPowerSlot>();
            if (powerSlot != null)
            {
                // Sources are added before any is removed, so a battery that stays never cuts the gauge.
                for (int index = appliedOverchargeSources; index < rebuildOverchargeSources; index++)
                    powerSlot.AddOverchargeSource();
                for (int index = rebuildOverchargeSources; index < appliedOverchargeSources; index++)
                    powerSlot.RemoveOverchargeSource();
                if (rebuildPendingCharge > 0) powerSlot.AddCharge(rebuildPendingCharge);
            }

            appliedOverchargeSources = rebuildOverchargeSources;
            stats.EndArtifactRebuild();
            if (TryGetComponent(out PlayerBodySize bodySize)) bodySize.SetSizeMultiplier(stats.PlayerSizeMultiplier);
            if (!HoldsArtifactEffect(ItemEffectType.Flight) && TryGetComponent(out PlayerFlight flight))
                flight.StopFlying();
        }

        private bool HoldsArtifactEffect(ItemEffectType effectType)
        {
            foreach (ItemDefinition definition in acquiredDefinitions)
            {
                if (definition == null || definition.Kind != ItemKind.Artifact) continue;
                foreach (ItemEffectEntry effect in definition.Effects)
                    if (effect != null && effect.EffectType == effectType) return true;
            }

            return false;
        }

        public bool TryGetRecordedRarity(string itemId, out ItemRarity rarity)
        {
            rarity = ItemRarity.Common;
            return itemId != null && recordedRarities.TryGetValue(itemId, out rarity);
        }

        // A single-use item or 권능 is recorded for the Run result once per pickup instance, when it first enters its
        // slot. Swapping it out and picking the same instance up again does not record it twice (contract 23 §4.1, §9.4).
        public bool TryRecordSingleUseAcquisition(ItemDefinition definition, string instanceId)
        {
            if (definition == null || !definition.IsValid || !(definition.IsSingleUse || definition.IsActivePower) ||
                string.IsNullOrWhiteSpace(instanceId))
            {
                Debug.LogError("[PlayerInventory] A single-use acquisition needs a valid definition and instance ID.",
                    this);
                return false;
            }

            if (!recordedSingleUseInstanceIds.Add(instanceId))
            {
                return false;
            }

            RecordAcquisition(definition);
            return true;
        }

        private void RecordAcquisition(ItemDefinition definition)
        {
            int floor = Mathf.Max(1, runProgress != null ? runProgress.CurrentFloor : 1);
            recordedRarities[definition.ItemId] = definition.Rarity;
            // Codex-0: the codex marks an item found the moment it is picked up, whether or not the Run is saved.
            ItemDiscoveryLog.Record(definition.ItemId);
            acquiredItems.Add(new AcquiredItem(
                definition.ItemId,
                floor,
                acquiredItems.Count + 1,
                Time.realtimeSinceStartup));
        }

        public bool IsArtifactSpent(string itemId)
        {
            return itemId != null && spentArtifactIds.Contains(itemId);
        }

        public void MarkArtifactSpent(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || GetStackCount(itemId) <= 0 || !spentArtifactIds.Add(itemId)) return;
            ArtifactSpent?.Invoke(itemId);
        }

        public int GetStackCount(string itemId)
        {
            return stackCounts.TryGetValue(itemId, out int count) ? count : 0;
        }

        // Pool-1: true when every effect of the artifact raises a stat that is already at its overall cap, so taking
        // it again would do nothing. Rewards and shops skip it (ArtifactRewardSelector.IsEligible).
        public bool AreAllEffectsAtOverallCap(ItemDefinition definition)
        {
            if (definition == null || definition.Effects.Count == 0) return false;
            if (stats == null) stats = GetComponent<PlayerStats>();
            if (stats == null) return false;
            // A penalty is not a reason to take the item, so only the benefits decide (중량 조끼 at 15 hearts).
            bool hasBenefit = false;
            foreach (ItemEffectEntry effect in definition.Effects)
            {
                if (effect != null && effect.EffectType is ItemEffectType.MoveSpeedPenaltyPercent or
                        ItemEffectType.BasicAttackDamagePenaltyPercent or ItemEffectType.ProjectileSpeedFactor or
                        ItemEffectType.AttackSpeedFactor or ItemEffectType.BasicShotDamageFactor) continue;
                if (effect == null || !stats.IsAtOverallCap(effect.EffectType)) return false;
                hasBenefit = true;
            }

            return hasBenefit;
        }

        private void ApplyEffect(ItemDefinition definition, int stacks, bool acquire = true)
        {
            if (definition.Effects.Count == 0)
            {
                ApplyLegacyEffect(definition.EffectType, definition.EffectValue);
                return;
            }

            ApplyEffects(definition, definition.Effects, stacks, acquire);
            if (IsExclusiveActive(definition))
            {
                ApplyEffects(definition, definition.ExclusiveEffects, stacks, acquire);
            }
        }

        // Stack-0 (plan 33 §3.7): the stack just acquired applies each effect by its rule. Without a rule, or with only
        // a limit, the effect repeats in full until the limit. A growing effect applies its base values on the first
        // stack and its grown values after that. Acquire effects (gold, shield, charge) act on every acquisition.
        // Magic-1: acquire is false for a stack the player already held before a rebuild; its acquire effect is not
        // given again, and the battery only counts as an overcharge source.
        private void ApplyEffects(ItemDefinition definition, IReadOnlyList<ItemEffectEntry> effects, int stacks,
            bool acquire)
        {
            foreach (ItemEffectEntry effect in effects)
            {
                if (!acquire && ItemEffectStackRule.IsAcquireEffect(effect.EffectType))
                {
                    if (effect.EffectType == ItemEffectType.PowerOvercharge) rebuildOverchargeSources++;
                    continue;
                }

                ItemEffectStackRule rule = definition.GetStackRule(effect.EffectType);
                if (rule != null && !ItemEffectStackRule.IsAcquireEffect(effect.EffectType))
                {
                    if (rule.StackLimit > 0 && stacks > rule.StackLimit) continue;
                    if (stacks > 1 && rule.Grows)
                    {
                        ApplyGrowth(definition, rule.Resolve(effect, stacks - 1), rule.Resolve(effect, stacks));
                        continue;
                    }
                }

                ApplyFull(definition, effect);
            }
        }

        // A growing effect moves from its values at one stack fewer to its values now. Additive receivers take the
        // difference; receivers that hold one setting take the new values.
        private void ApplyGrowth(ItemDefinition definition, ItemEffectEntry previous, ItemEffectEntry current)
        {
            switch (current.EffectType)
            {
                case ItemEffectType.BasicAttackHitLightning:
                    GetOrAdd<PlayerBasicAttackLightning>().SetStrength(current.IntegerAmount, current.Magnitude);
                    break;
                case ItemEffectType.HealOverTimeBelowHealthOnce:
                    GetOrAdd<PlayerLowHealthRecovery>().SetHealRatio(current.Magnitude);
                    break;
                case ItemEffectType.ShieldOnCombatRoomEntry:
                    GetOrAdd<PlayerCombatRoomShield>().AddShieldPerRoom(current.Magnitude - previous.Magnitude);
                    break;
                case ItemEffectType.AttackDamageAura:
                    GetOrAdd<PlayerDamageAura>().AddAttackDamageStack(current.Magnitude - previous.Magnitude,
                        current.Radius, current.IntervalSeconds);
                    break;
                case ItemEffectType.HealOnKillEveryN:
                    stats.SetPeriodicKillHeal(current.Magnitude, current.IntegerAmount);
                    break;
                case ItemEffectType.HealOnLowerGradeSkillEveryN:
                    GetOrAdd<PlayerSkillCastHeal>().SetStrength(current.Magnitude, current.IntegerAmount);
                    break;
                case ItemEffectType.DistanceDamage:
                    stats.AddDistanceDamage(current.Magnitude - previous.Magnitude, current.MinimumDistance,
                        current.MaximumDistance);
                    break;
                case ItemEffectType.DirectDamagePercentVsDebuffed:
                    stats.AddDebuffedTargetDirectDamagePercent(current.Magnitude - previous.Magnitude);
                    break;
                case ItemEffectType.UltimateCooldownReductionPercent:
                    stats.ReplaceUltimateCooldownReduction(previous.Magnitude, current.Magnitude);
                    break;
                case ItemEffectType.ExecuteBelowHealth:
                    stats.AddExecuteHealthThreshold(current.Magnitude);
                    break;
                case ItemEffectType.KillFrenzy:
                    GetOrAdd<PlayerKillFrenzy>().SetBonusPerStack(current.Magnitude, current.SecondaryMagnitude);
                    break;
                case ItemEffectType.KillFrenzyKnockbackPercent:
                    GetOrAdd<PlayerKillFrenzy>().AddKnockbackPerStack(current.Magnitude - previous.Magnitude);
                    break;
                case ItemEffectType.SkillDamagePercentVsShocked:
                    stats.AddShockedTargetSkillDamagePercent(current.Magnitude - previous.Magnitude);
                    break;
                case ItemEffectType.BasicAttackHitExplosion:
                    GetOrAdd<PlayerBasicAttackExplosion>().SetStrength(current.IntegerAmount, current.Magnitude,
                        current.Radius);
                    break;
                case ItemEffectType.BasicAttackBurn:
                    stats.AddBasicAttackBurn(current.Magnitude - previous.Magnitude, current.SecondaryMagnitude,
                        current.DurationSeconds, current.IntervalSeconds);
                    break;
                case ItemEffectType.DirectDamagePercentVsBurning:
                    stats.AddBurningTargetDirectDamagePercent(current.Magnitude - previous.Magnitude);
                    break;
                case ItemEffectType.MoveSpeedPercentBelowHealth:
                    stats.AddMoveSpeedPercentBelowHealth(current.Magnitude - previous.Magnitude,
                        current.HealthThreshold);
                    break;
                case ItemEffectType.BasicAttackPoison:
                    stats.AddBasicAttackPoison(current.Magnitude - previous.Magnitude, current.SecondaryMagnitude,
                        current.DurationSeconds, current.IntervalSeconds, current.IntegerAmount);
                    break;
                case ItemEffectType.BasicAttackShock:
                    stats.AddBasicAttackShock(current.Magnitude - previous.Magnitude, current.SecondaryMagnitude,
                        current.DurationSeconds, current.IntegerAmount);
                    break;
                case ItemEffectType.BasicAttackHoneySlow:
                    stats.AddBasicAttackHoneySlow(current.Magnitude - previous.Magnitude, current.DurationSeconds);
                    break;
                // Shotgun-0: factors move from the previous stack's value to the current one.
                case ItemEffectType.ProjectileSpeedFactor:
                    if (previous.Magnitude > 0f) stats.MultiplyProjectileSpeedFactor(current.Magnitude / previous.Magnitude);
                    break;
                case ItemEffectType.AttackSpeedFactor:
                    if (previous.Magnitude > 0f) stats.MultiplyAttackSpeedFactor(current.Magnitude / previous.Magnitude);
                    break;
                default:
                    // ItemEffectStackRule.TryValidate keeps growth on the types above, so this is a missed case.
                    Debug.LogError($"[PlayerInventory] {definition.ItemId} {current.EffectType} has no stack growth.",
                        this);
                    break;
            }
        }

        private void ApplyFull(ItemDefinition definition, ItemEffectEntry effect)
        {
            switch (effect.EffectType)
            {
                case ItemEffectType.AttackDamage:
                    stats.AddAttackDamage(effect.Magnitude);
                    break;
                case ItemEffectType.AttackDamagePercent:
                    stats.AddAttackDamagePercent(effect.Magnitude);
                    break;
                case ItemEffectType.Luck:
                    // Luck-1: each held stack adds its luck; a rebuild clears the share first (ClearArtifactComponents).
                    GetOrAdd<PlayerLuck>().AddArtifactLuck(effect.IntegerAmount);
                    break;
                case ItemEffectType.CriticalChance:
                    stats.AddCriticalChance(effect.Magnitude);
                    break;
                case ItemEffectType.AttackSpeedPercent:
                    stats.AddAttackSpeedPercent(effect.Magnitude);
                    break;
                case ItemEffectType.MoveSpeedPercent:
                    stats.AddMoveSpeedPercent(effect.Magnitude);
                    break;
                case ItemEffectType.MoveSpeedPenaltyPercent:
                    stats.AddMoveSpeedPenaltyPercent(effect.Magnitude);
                    break;
                case ItemEffectType.ProjectileSpeedPercent:
                    stats.AddProjectileSpeedPercent(effect.Magnitude);
                    break;
                case ItemEffectType.ProjectileLifetimePercent:
                    stats.AddProjectileLifetimePercent(effect.Magnitude);
                    break;
                case ItemEffectType.NextCombatRoomAttackDamagePercent:
                    GetOrCreateSpellEffects().AddNextCombatRoomAttackDamagePercent(effect.Magnitude);
                    break;
                case ItemEffectType.BossRoomAttackSpeedPercent:
                    GetOrCreateSpellEffects().AddBossRoomAttackSpeedPercent(effect.Magnitude);
                    break;
                case ItemEffectType.BossRoomMoveSpeedPercent:
                    GetOrCreateSpellEffects().AddBossRoomMoveSpeedPercent(effect.Magnitude);
                    break;
                case ItemEffectType.MaxHealthDamageAura:
                    PlayerDamageAura aura = GetComponent<PlayerDamageAura>();
                    if (aura == null)
                    {
                        aura = gameObject.AddComponent<PlayerDamageAura>();
                    }
                    aura.AddStack(effect.Magnitude, effect.Radius, effect.IntervalSeconds);
                    break;
                case ItemEffectType.AttackDamageAura:
                    PlayerDamageAura attackAura = GetComponent<PlayerDamageAura>();
                    if (attackAura == null)
                    {
                        attackAura = gameObject.AddComponent<PlayerDamageAura>();
                    }
                    attackAura.AddAttackDamageStack(effect.Magnitude, effect.Radius, effect.IntervalSeconds);
                    break;
                case ItemEffectType.SkillDamagePercent:
                    stats.AddSkillDamagePercent(effect.Magnitude);
                    break;
                case ItemEffectType.UltimateCooldownReductionPercent:
                    stats.AddUltimateCooldownReduction(effect.Magnitude);
                    break;
                case ItemEffectType.DirectDamagePercentVsDebuffed:
                    stats.AddDebuffedTargetDirectDamagePercent(effect.Magnitude);
                    break;
                case ItemEffectType.UltimateDamagePercent:
                    stats.AddUltimateDamagePercent(effect.Magnitude);
                    break;
                case ItemEffectType.BasicAttackDamagePenaltyPercent:
                    stats.AddBasicAttackDamagePenaltyPercent(effect.Magnitude);
                    break;
                case ItemEffectType.ShieldGainBonus:
                    stats.AddShieldGainBonus(effect.Magnitude);
                    break;
                case ItemEffectType.MaxHealth:
                case ItemEffectType.MaxHealthFlat:
                    stats.AddMaxHealth(effect.Magnitude, true);
                    break;
                case ItemEffectType.ShieldOnAcquireMaxHealthPercent:
                    if (health != null)
                    {
                        // Pool-2: a shield this sets counts as a gain and gets the shield gain bonus.
                        float acquiredShield = health.GetMaxHealthRatioAmount(effect.Magnitude);
                        if (acquiredShield > health.CurrentShield)
                            health.SetShield(acquiredShield + health.ShieldGainBonus);
                    }
                    break;
                case ItemEffectType.MoveSpeed:
                    stats.AddMoveSpeed(effect.Magnitude);
                    break;
                case ItemEffectType.MoveSpeedPercentBelowHealth:
                    stats.AddMoveSpeedPercentBelowHealth(effect.Magnitude, effect.HealthThreshold);
                    break;
                case ItemEffectType.MultiShot:
                    stats.AddProjectiles(effect.IntegerAmount);
                    break;
                case ItemEffectType.Pierce:
                    stats.AddPierce(effect.IntegerAmount);
                    break;
                case ItemEffectType.HealOnKill:
                    stats.AddHealOnKill(effect.Magnitude);
                    break;
                case ItemEffectType.HealOnKillMaxHealthPercent:
                    stats.AddHealOnKillMaxHealthPercent(effect.Magnitude);
                    break;
                case ItemEffectType.HealOnKillEveryN:
                    stats.AddPeriodicKillHeal(effect.Magnitude, effect.IntegerAmount);
                    break;
                case ItemEffectType.DistanceDamage:
                    stats.AddDistanceDamage(
                        effect.Magnitude,
                        effect.MinimumDistance,
                        effect.MaximumDistance);
                    break;
                case ItemEffectType.SplitAfterPierce:
                    stats.ConfigureProjectileSplit(
                        effect.IntegerAmount,
                        effect.SecondaryMagnitude,
                        effect.MaximumDistance,
                        effect.SpreadAngleDegrees,
                        effect.ScaleMultiplier);
                    break;
                case ItemEffectType.MaxSP:
                    if (isRebuilding)
                    {
                        rebuildMaxSP += Mathf.Max(0, effect.IntegerAmount);
                    }
                    else if (playerSP != null && playerSP.AddMaxSP(effect.IntegerAmount))
                    {
                        appliedMaxSP += effect.IntegerAmount;
                    }
                    break;
                case ItemEffectType.SkillProjectileBonusAtSP:
                    stats.AddLowerGradeSkillProjectileBonus(
                        effect.IntegerAmount,
                        Mathf.CeilToInt(effect.HealthThreshold));
                    break;
                case ItemEffectType.HealOverTimeBelowHealthOnce:
                    PlayerLowHealthRecovery recovery = GetComponent<PlayerLowHealthRecovery>();
                    if (recovery == null)
                    {
                        recovery = gameObject.AddComponent<PlayerLowHealthRecovery>();
                    }
                    recovery.BindRunProgress(runProgress);
                    recovery.Configure(effect.HealthThreshold, effect.Magnitude, effect.DurationSeconds);
                    break;
                case ItemEffectType.BasicAttackHitLightning:
                    PlayerBasicAttackLightning lightning = GetComponent<PlayerBasicAttackLightning>();
                    if (lightning == null)
                    {
                        lightning = gameObject.AddComponent<PlayerBasicAttackLightning>();
                    }
                    lightning.Configure(effect.IntegerAmount, effect.Magnitude);
                    break;
                case ItemEffectType.ProjectileSizePercent:
                    stats.AddProjectileSizePercent(effect.Magnitude);
                    break;
                case ItemEffectType.BasicAttackDamagePercent:
                    stats.AddBasicAttackDamagePercent(effect.Magnitude);
                    break;
                case ItemEffectType.PlayerSizePercent:
                    stats.AddPlayerSizePercent(effect.Magnitude);
                    PlayerBodySize bodySize = GetComponent<PlayerBodySize>();
                    if (bodySize == null)
                    {
                        bodySize = gameObject.AddComponent<PlayerBodySize>();
                    }
                    bodySize.SetSizeMultiplier(stats.PlayerSizeMultiplier);
                    break;
                case ItemEffectType.BasicAttackPoison:
                    stats.AddBasicAttackPoison(
                        effect.Magnitude,
                        effect.SecondaryMagnitude,
                        effect.DurationSeconds,
                        effect.IntervalSeconds,
                        effect.IntegerAmount);
                    break;
                case ItemEffectType.Flight:
                    PlayerFlight flight = GetComponent<PlayerFlight>();
                    if (flight == null)
                    {
                        flight = gameObject.AddComponent<PlayerFlight>();
                    }
                    flight.TryStartFlying();
                    break;
                case ItemEffectType.HealOnLowerGradeSkillEveryN:
                    GetOrAdd<PlayerSkillCastHeal>().AddStack(effect.Magnitude, effect.IntegerAmount);
                    break;
                case ItemEffectType.ShieldOnCombatRoomEntry:
                    PlayerCombatRoomShield roomShield = GetOrAdd<PlayerCombatRoomShield>();
                    roomShield.BindRunProgress(runProgress);
                    roomShield.AddShieldPerRoom(effect.Magnitude);
                    break;
                case ItemEffectType.ExecuteBelowHealth:
                    stats.AddExecuteHealthThreshold(effect.Magnitude);
                    break;
                case ItemEffectType.BasicAttackHitExplosion:
                    GetOrAdd<PlayerBasicAttackExplosion>().Configure(
                        effect.IntegerAmount,
                        effect.Magnitude,
                        effect.Radius);
                    break;
                case ItemEffectType.MariDynamite:
                    GetOrAdd<PlayerDynamite>().Configure(
                        effect.Magnitude,
                        effect.Radius,
                        effect.IntegerAmount,
                        effect.SecondaryMagnitude);
                    break;
                case ItemEffectType.PowerOvercharge:
                    // Battery-0: the slot stores one more gauge, and acquiring adds charge (base gauge first).
                    if (isRebuilding)
                    {
                        rebuildOverchargeSources++;
                        rebuildPendingCharge += Mathf.Max(0, effect.IntegerAmount);
                        break;
                    }

                    PlayerPowerSlot powerSlot = GetComponent<PlayerPowerSlot>();
                    if (powerSlot != null)
                    {
                        powerSlot.AddOverchargeSource();
                        appliedOverchargeSources++;
                        powerSlot.AddCharge(effect.IntegerAmount);
                    }
                    break;
                case ItemEffectType.BasicAttackBurn:
                    stats.AddBasicAttackBurn(
                        effect.Magnitude,
                        effect.SecondaryMagnitude,
                        effect.DurationSeconds,
                        effect.IntervalSeconds);
                    // Obstacle-7: holding a burn artifact sets trees on fire.
                    stats.AddBurnSource();
                    break;
                case ItemEffectType.BasicAttackShock:
                    stats.AddBasicAttackShock(
                        effect.Magnitude,
                        effect.SecondaryMagnitude,
                        effect.DurationSeconds,
                        effect.IntegerAmount);
                    break;
                case ItemEffectType.BasicAttackHoneySlow:
                    stats.AddBasicAttackHoneySlow(effect.Magnitude, effect.DurationSeconds);
                    break;
                case ItemEffectType.ProjectileSpeedFactor:
                    // The first held stack takes the first factor; every further stack (also when a rebuild
                    // applies the stacks again in order) multiplies in the second.
                    stats.MultiplyProjectileSpeedFactor(GetStackCount(definition.ItemId) <= 1
                        ? effect.Magnitude
                        : effect.SecondaryMagnitude);
                    break;
                case ItemEffectType.AttackSpeedFactor:
                    stats.MultiplyAttackSpeedFactor(effect.Magnitude);
                    break;
                case ItemEffectType.BasicShotDamageFactor:
                    stats.MultiplyBasicShotDamageFactor(effect.Magnitude);
                    break;
                case ItemEffectType.StatusTickDamagePercent:
                    stats.AddStatusTickDamagePercent(effect.Magnitude);
                    break;
                case ItemEffectType.DirectDamagePercentVsBurning:
                    stats.AddBurningTargetDirectDamagePercent(effect.Magnitude);
                    break;
                case ItemEffectType.SkillDamagePercentVsShocked:
                    stats.AddShockedTargetSkillDamagePercent(effect.Magnitude);
                    break;
                case ItemEffectType.CriticalBonusVsShocked:
                    stats.AddShockedTargetCriticalBonus(effect.Magnitude, effect.SecondaryMagnitude);
                    break;
                case ItemEffectType.CriticalDamage:
                    stats.AddCriticalDamage(effect.Magnitude);
                    break;
                case ItemEffectType.NegateLethalDamageOnce:
                    GetOrAdd<PlayerDeathWard>().Configure(effect.DurationSeconds, definition.ItemId);
                    break;
                case ItemEffectType.KillFrenzy:
                    GetOrAdd<PlayerKillFrenzy>().Configure(
                        effect.Magnitude,
                        effect.SecondaryMagnitude,
                        effect.IntegerAmount,
                        effect.DurationSeconds,
                        effect.IntervalSeconds);
                    break;
                case ItemEffectType.KillFrenzyKnockbackPercent:
                    GetOrAdd<PlayerKillFrenzy>().AddKnockbackPerStack(effect.Magnitude);
                    break;
                case ItemEffectType.GainGoldOnAcquire:
                    // The wallet drops what does not fit under its limit.
                    runProgress?.TryAddResource(RunResourceType.Gold, Mathf.RoundToInt(effect.Magnitude));
                    break;
                case ItemEffectType.GainPermanentElifRollOnAcquire:
                    // The wallet holds one stack, so this runs once per Run (contract 27 §3.2).
                    if (runProgress != null)
                    {
                        LastPermanentElifRoll = PermanentElif.RollWallet(runProgress.RunSeed, definition.ItemId);
                        runProgress.TryAddResource(RunResourceType.Elif, LastPermanentElifRoll);
                    }
                    break;
                case ItemEffectType.BounceBetweenEnemies:
                    stats.AddProjectileBounce(
                        effect.IntegerAmount,
                        effect.Radius,
                        effect.ScaleMultiplier,
                        effect.SecondaryMagnitude,
                        effect.IntervalSeconds,
                        effect.Magnitude);
                    break;
                case ItemEffectType.SplitOnHit:
                    stats.ConfigureProjectileSplitOnHit(
                        effect.SecondaryMagnitude,
                        effect.MaximumDistance,
                        effect.ScaleMultiplier);
                    break;
                case ItemEffectType.WaterStreamAttack:
                    stats.EnableWaterStream();
                    GetOrAdd<PlayerWaterStream>().Configure(effect.Magnitude, effect.SecondaryMagnitude);
                    break;
                case ItemEffectType.EnhancedDrone:
                    // Drone-0: every stack adds one; the drone counts drones and growth from the held stacks.
                    GetOrAdd<PlayerEnhancedDrone>().AddStack(effect, definition.ItemId);
                    break;
                case ItemEffectType.EnhancedDroneStrength:
                    GetOrAdd<PlayerEnhancedDrone>().ConfigureExclusive(effect);
                    break;
                default:
                    // G-2 through G-6 connect the remaining validated contract types to runtime systems.
                    break;
            }
        }

        private void ApplyLegacyEffect(ItemEffectType effectType, float effectValue)
        {
            switch (effectType)
            {
                case ItemEffectType.AttackDamage:
                    stats.AddAttackDamage(effectValue);
                    break;
                case ItemEffectType.AttackDamagePercent:
                    stats.AddAttackDamagePercent(effectValue);
                    break;
                case ItemEffectType.SkillDamagePercent:
                    stats.AddSkillDamagePercent(effectValue);
                    break;
                case ItemEffectType.MaxHealth:
                    stats.AddMaxHealth(effectValue, true);
                    break;
                case ItemEffectType.MoveSpeed:
                    stats.AddMoveSpeed(effectValue);
                    break;
                case ItemEffectType.MultiShot:
                    stats.AddProjectiles(Mathf.RoundToInt(effectValue));
                    break;
                case ItemEffectType.Pierce:
                    stats.AddPierce(Mathf.RoundToInt(effectValue));
                    break;
                case ItemEffectType.HealOnKill:
                    stats.AddHealOnKill(effectValue);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(effectType), effectType, null);
            }
        }

        private T GetOrAdd<T>() where T : Component
        {
            T component = GetComponent<T>();
            return component != null ? component : gameObject.AddComponent<T>();
        }

        private PlayerSpellEffects GetOrCreateSpellEffects()
        {
            PlayerSpellEffects spellEffects = GetComponent<PlayerSpellEffects>();
            if (spellEffects == null)
            {
                spellEffects = gameObject.AddComponent<PlayerSpellEffects>();
            }

            spellEffects.ConfigureRunProgress(runProgress);
            return spellEffects;
        }

        private void EvaluateSynergies()
        {
            if (IsMultiShotPierceSynergyActive ||
                GetStackCount(MultiShotItemId) == 0 ||
                GetStackCount(PierceItemId) == 0)
            {
                return;
            }

            IsMultiShotPierceSynergyActive = true;
            const string synergyName = "MULTI_SHOT + PIERCE";
            SynergyActivated?.Invoke(synergyName);
            Debug.Log(
                $"[PlayerInventory] Synergy activated: {synergyName}. All multi-shot projectiles now pierce.",
                this);
        }
    }
}
