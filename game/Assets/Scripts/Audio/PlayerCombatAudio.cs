using System;
using System.Collections.Generic;
using TrickalFanGame.Combat;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using UnityEngine;

namespace TrickalFanGame.Audio
{
    // Sound-0: turns the player's combat events into sound cues. It sits on
    // the player so every subscription dies with the player, and it is the
    // only place that knows which moment maps to which cue; the gameplay
    // scripts only raise events and never name a sound.
    [DisallowMultipleComponent]
    public sealed class PlayerCombatAudio : MonoBehaviour
    {
        private static readonly int CueCount = Enum.GetValues(typeof(CombatSfxCue)).Length;

        // Sound pass 2026-11-21: how quickly the running fades when the dash ends.
        public const float DashRunFadeSeconds = 0.1f;
        public const float WingDashFadeSeconds = 0.25f;
        // The recorded run's footfalls are slower than Erpin's dash reads on
        // screen, so the loop plays sped up (tools/sound-mixer reads this value).
        public const float DashRunPitch = 1.55f;

        private readonly int[] requestCounts = new int[CueCount];
        private readonly List<HomingSkillProjectile> trackedShots = new();
        // The run or wind voice while the dash lasts; 0 when silent.
        private int dashRunVoice;
        private float dashEndFadeSeconds = DashRunFadeSeconds;

        public bool IsDashRunActive => dashRunVoice != 0 || dashRunRequested;
        private bool dashRunRequested;

        // 샤샤의 항아리 water loop: a short fade in on press, a longer one out on release.
        public const float WaterLoopFadeInSeconds = 0.05f;
        public const float WaterLoopFadeOutSeconds = 0.2f;
        private PlayerWaterStream waterStream;
        private int waterVoice;
        private bool waterLoopRequested;
        public bool IsWaterLoopActive => waterLoopRequested;

        private Health health;
        private PlayerCombatEvents combatEvents;
        private PlayerProjectileAttack projectileAttack;
        private PlayerSkill lowerGradeSkill;
        private PlayerUltimate highGradeSkill;
        private PlayerSP sp;
        private PlayerSpellSlot spellSlot;
        private PlayerPowerSlot powerSlot;
        private bool cached;
        // Set while resolving a hit that rolled a critical. Health raises
        // AnyDamageResolved — which carries the critical flag — just before
        // the basic attack hit event, so the flag is still true when the hit
        // arrives and picks the louder cue.
        private bool lastHitWasCritical;

        // How many times each cue has been asked for, whether or not a clip
        // was configured or the retrigger guard let it through. The verifier
        // asserts on this, so routing can be checked without audio hardware.
        public int GetRequestCount(CombatSfxCue cue) => requestCounts[(int)cue];

        private void Awake() => CacheComponents();

        private void OnEnable()
        {
            CacheComponents();
            if (health != null) health.DamageApplied += OnDamageApplied;
            if (health != null) health.ShieldAbsorbedDamage += OnShieldAbsorbedDamage;
            if (combatEvents != null) combatEvents.BasicAttackHit += OnBasicAttackHit;
            Health.AnyDamageResolved -= OnAnyDamageResolved;
            Health.AnyDamageResolved += OnAnyDamageResolved;
            if (projectileAttack != null) projectileAttack.Fired += OnBasicAttackFired;
            if (lowerGradeSkill != null)
            {
                lowerGradeSkill.SalvoStarted += OnSalvoStarted;
                lowerGradeSkill.ProjectileLaunched += OnProjectileLaunched;
            }

            if (highGradeSkill != null)
            {
                highGradeSkill.DashStarted += OnDashStarted;
                highGradeSkill.DashEnded += OnDashEnded;
            }

            if (health != null) health.Healed += OnHealed;
            if (sp != null) sp.Restored += OnSpRestored;
            if (spellSlot != null) spellSlot.ItemUsed += OnSpellUsed;
            if (powerSlot != null) powerSlot.PowerUsed += OnPowerUsed;
        }

        private void OnDisable() => Unsubscribe();

        // Health.AnyDamageResolved is static, so a subscription left behind
        // outlives this component and the next damage anywhere in the game
        // would reach a destroyed object. OnDisable covers the normal path;
        // this covers a destroy that never disabled it first.
        private void OnDestroy() => Unsubscribe();

        private void Unsubscribe()
        {
            if (health != null) health.DamageApplied -= OnDamageApplied;
            if (health != null) health.ShieldAbsorbedDamage -= OnShieldAbsorbedDamage;
            if (combatEvents != null) combatEvents.BasicAttackHit -= OnBasicAttackHit;
            Health.AnyDamageResolved -= OnAnyDamageResolved;
            if (projectileAttack != null) projectileAttack.Fired -= OnBasicAttackFired;
            if (lowerGradeSkill != null)
            {
                lowerGradeSkill.SalvoStarted -= OnSalvoStarted;
                lowerGradeSkill.ProjectileLaunched -= OnProjectileLaunched;
            }

            if (highGradeSkill != null)
            {
                highGradeSkill.DashStarted -= OnDashStarted;
                highGradeSkill.DashEnded -= OnDashEnded;
            }

            if (health != null) health.Healed -= OnHealed;
            if (sp != null) sp.Restored -= OnSpRestored;
            if (spellSlot != null) spellSlot.ItemUsed -= OnSpellUsed;
            if (powerSlot != null) powerSlot.PowerUsed -= OnPowerUsed;

            foreach (HomingSkillProjectile shot in trackedShots)
                if (shot != null) shot.Exploded -= OnShotExploded;
            trackedShots.Clear();
            StopDashRun(0f);
            StopWaterLoop(0f);
        }

        private void CacheComponents()
        {
            if (cached) return;
            cached = true;
            health = GetComponent<Health>();
            combatEvents = GetComponent<PlayerCombatEvents>();
            projectileAttack = GetComponent<PlayerProjectileAttack>();
            lowerGradeSkill = GetComponent<PlayerSkill>();
            highGradeSkill = GetComponent<PlayerUltimate>();
            sp = GetComponent<PlayerSP>();
            spellSlot = GetComponent<PlayerSpellSlot>();
            powerSlot = GetComponent<PlayerPowerSlot>();
        }

        private void OnBasicAttackFired() => Play(CombatSfxCue.BasicAttack);

        // A critical replaces the ordinary hit rather than stacking on it.
        private void OnBasicAttackHit(PlayerBasicAttackHitEvent hit)
        {
            Play(lastHitWasCritical ? CombatSfxCue.HitCritical : CombatSfxCue.HitEnemy);
            lastHitWasCritical = false;
        }

        private void OnHealed(float amount)
        {
            if (amount <= 0f) return;
            Play(CombatSfxCue.Heal);
        }

        private void OnSpRestored() => Play(CombatSfxCue.SpGain);

        // One slot holds both kinds of spell, so the kind picks the sound.
        private void OnSpellUsed(ItemDefinition definition)
        {
            if (IsTeleportSpell(definition))
            {
                Play(CombatSfxCue.SpellTeleport);
                return;
            }

            Play(definition != null && definition.Kind == ItemKind.JjangsemSpell
                ? CombatSfxCue.JjangsemSpellCast
                : CombatSfxCue.SpellCast);
        }

        // Sound-2: a spell that moves the player to another room sounds as a teleport.
        public static bool IsTeleportSpell(ItemDefinition definition)
        {
            if (definition == null) return false;
            foreach (ItemEffectEntry effect in definition.Effects)
                if (effect != null && effect.EffectType is ItemEffectType.TeleportToBossRoom
                        or ItemEffectType.TeleportToGoldiShop)
                    return true;
            return definition.EffectType is ItemEffectType.TeleportToBossRoom or ItemEffectType.TeleportToGoldiShop;
        }

        // Configurable power sounds are scheduled by their effects.
        private void OnPowerUsed(ItemDefinition definition)
        {
            if (definition != null)
            {
                foreach (ItemEffectEntry effect in definition.Effects)
                {
                    if (effect.EffectType is ItemEffectType.PowerOverdrive or ItemEffectType.PowerStunRoomEnemies
                        or ItemEffectType.PowerRoomBlast or ItemEffectType.PowerSmite
                        or ItemEffectType.PowerProtectiveBlanket or ItemEffectType.PowerGainShield)
                        return;
                }
            }

            Play(CombatSfxCue.PowerCast);
        }

        // Damage over time on an enemy: poison, burn, the damage aura, a
        // spell's pulse. They all arrive as Periodic delivery, which is what
        // separates a tick from a hit; the basic attack has its own event
        // above and never reaches here.
        public void OnAnyDamageResolved(Health target, DamageContext context, DamageResult result)
        {
            if (target == null || result.FinalDamage <= 0f) return;
            // Remember a critical basic attack for the hit event that follows.
            if (context.Source == gameObject && result.IsCritical &&
                context.SourceType is DamageSourceType.PlayerProjectile or DamageSourceType.PlayerAttack)
            {
                lastHitWasCritical = true;
            }

            if (context.DeliveryType != DamageDeliveryType.Periodic) return;
            if (!PlayerCombatEvents.IsPlayerDamage(context.SourceType)) return;
            // The player's own ticks are the hurt sound, not this one.
            if (target.gameObject == gameObject || target.GetComponent<PlayerCombatEvents>() != null) return;
            Play(CombatSfxCue.EnemyTickDamage);
        }

        private void OnShieldAbsorbedDamage() => Play(CombatSfxCue.ShieldAbsorb);

        // Health lost from any damage source, including traps and status ticks.
        private void OnDamageApplied(DamageContext context, float damage, float remaining)
        {
            if (damage <= 0f) return;
            Play(CombatSfxCue.PlayerHurt);
        }

        private void OnSalvoStarted() => Play(CombatSfxCue.SkillLowerCast);

        private void OnProjectileLaunched(HomingSkillProjectile shot)
        {
            Play(CombatSfxCue.SkillLowerShot);
            // A shot destroys itself once it explodes or expires, so drop the
            // dead entries here instead of letting a long run pile them up.
            trackedShots.RemoveAll(tracked => tracked == null);
            if (shot == null) return;
            shot.Exploded += OnShotExploded;
            trackedShots.Add(shot);
        }

        private void OnShotExploded() => Play(CombatSfxCue.SkillLowerBurst);

        private void OnDashStarted()
        {
            bool winged = GetComponent<PlayerFlight>()?.IsFlying == true &&
                GetComponent<PlayerInventory>()?.CharacterId == PlayerInventory.DefaultCharacterId;
            if (!winged) Play(CombatSfxCue.SkillUpperDash);
            StartDashRun(winged);
        }

        private void StartDashRun(bool winged)
        {
            StopDashRun(0f);
            CombatSfxCue cue = winged ? CombatSfxCue.SkillUpperWingWind : CombatSfxCue.SkillUpperRun;
            dashEndFadeSeconds = winged ? WingDashFadeSeconds : DashRunFadeSeconds;
            requestCounts[(int)cue]++;
            dashRunRequested = true;
            dashRunVoice = GameAudioController.Instance != null
                ? GameAudioController.Instance.PlayCombatVoice(cue, loop: !winged, pitch: winged ? 1f : DashRunPitch)
                : 0;
        }

        public void StopDashRun(float fadeSeconds = DashRunFadeSeconds)
        {
            if (dashRunVoice > 0) GameAudioController.Instance?.StopCombatVoice(dashRunVoice, fadeSeconds);
            dashRunVoice = 0;
            dashRunRequested = false;
        }

        // A dash that ends without its event (the player removed mid-dash)
        // must not leave the run looping.
        private void Update()
        {
            if (dashRunRequested && highGradeSkill != null && !highGradeSkill.IsDashing) StopDashRun(dashEndFadeSeconds);
            TickWaterLoop();
        }

        // 샤샤의 항아리: the water runs while the stream is held. The component is added when the jar is picked
        // up, so it is looked up until found. A voice the retrigger guard refused is asked for again next frame.
        private void TickWaterLoop()
        {
            if (waterStream == null) waterStream = GetComponent<PlayerWaterStream>();
            GameAudioController controller = GameAudioController.Instance;
            bool firing = waterStream != null && waterStream.enabled && waterStream.IsFiring;
            if (!firing)
            {
                StopWaterLoop(WaterLoopFadeOutSeconds);
                return;
            }

            if (!waterLoopRequested) requestCounts[(int)CombatSfxCue.ShashaWaterLoop]++;
            waterLoopRequested = true;
            if (controller == null) return;
            // The stream keeps IsFiring through a pause (its Update stops), so the water is muted instead.
            float gain = Time.timeScale <= 0f ? 0f : 1f;
            if (controller.IsCombatVoicePlaying(waterVoice))
            {
                controller.SetCombatVoiceGain(waterVoice, gain);
                return;
            }

            // Stop the old handle before replacing it, so a voice that only read as not playing is not left looping.
            controller.StopCombatVoice(waterVoice, 0f);
            waterVoice = controller.PlayCombatVoice(CombatSfxCue.ShashaWaterLoop, true, 1f, gain);
            controller.FadeInCombatVoice(waterVoice, WaterLoopFadeInSeconds);
        }

        private void StopWaterLoop(float fadeSeconds)
        {
            if (waterVoice > 0) GameAudioController.Instance?.StopCombatVoice(waterVoice, fadeSeconds);
            waterVoice = 0;
            waterLoopRequested = false;
        }

        // Only a dash that lands on an enemy makes the impact sound; running
        // out of time or cancelling it does not.
        private void OnDashEnded(UltimateEndReason reason)
        {
            StopDashRun(dashEndFadeSeconds);
            if (reason != UltimateEndReason.Impact) return;
            Play(CombatSfxCue.SkillUpperImpact);
        }

        private void Play(CombatSfxCue cue)
        {
            requestCounts[(int)cue]++;
            GameAudioController.Instance?.PlayCombatCue(cue);
        }
    }
}
