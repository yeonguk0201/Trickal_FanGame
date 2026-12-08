using System;
using System.Linq;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;
using static TrickalFanGame.Editor.ArtifactVerificationFixtures;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Honey-1: 베니의 꿀단지's contract and art, its place outside every reward pool and in the beehive, the shot speed
    // factor past the floor, the per-stack honey slow, the honey debuff with the common slow limit (D21), and the
    // pass re-hit of a pierced enemy (contract 24 §4.3).
    public static class Honey1HoneyPotVerification
    {
        private static readonly Vector2 Origin = new(-6300f, 6300f);

        [MenuItem("Trickal Fan Game/Items/Setup and Verify Honey-1 Honey Pot")]
        public static void SetupAndVerifyBatch()
        {
            Honey1HoneyPotSetup.Setup();
            string path = ArtifactSetupUtility.ItemPath(Honey1HoneyPotSetup.ItemId);
            string guid = AssetDatabase.AssetPathToGUID(path);
            Honey1HoneyPotSetup.Setup();
            Assert(!string.IsNullOrEmpty(guid) && guid == AssetDatabase.AssetPathToGUID(path),
                "Honey-1 setup changed or lost the honey pot GUID.");
            Verify();
        }

        [MenuItem("Trickal Fan Game/Items/Verify Honey-1 Honey Pot")]
        public static void Verify()
        {
            ItemDefinition item = LoadItem(Honey1HoneyPotSetup.ItemId);
            ValidateContract(item);
            ValidatePlacement(item);
            // Opening the Game Scene unloads assets nothing references, so load the item again.
            item = LoadItem(Honey1HoneyPotSetup.ItemId);
            ValidateStats(item);
            ValidateHoneyDebuff();
            ValidatePassRehit();
            Debug.Log("Honey-1 verification passed: 베니의 꿀단지 is an Uncommon artifact only the beehive drops, " +
                      "with its art and honey icon. Shots fly ×0.8, then ×0.95 per stack past the floor; a hit " +
                      "slows the enemy 30% (+3%p per stack) for 2 s as a renewing debuff; every slow together " +
                      "stops at −90% (bosses −50%); and a slow pierced shot re-hits the enemy it passes every 0.2 s.");
        }

        // Every piece Honey-1 touches: the shared projectile, status effects, reward pools, codex and descriptions.
        [MenuItem("Trickal Fan Game/Items/Verify Honey-1 With Regressions")]
        public static void VerifyWithRegressionsBatch()
        {
            Verify();
            Honey0BeehiveVerification.Verify();
            Week23Artifact2Verification.Verify();
            Week23Passive1Verification.Verify();
            Debuff0EnemyDebuffIconsVerification.Verify();
            Pool0ItemPoolVerification.Verify();
            Stack0ArtifactStackVerification.Verify();
            Week16Reward3Verification.Verify();
            Week22Flight0Verification.Verify();
            Week20DevPanelVerification.Verify();
            Debug.Log("Honey-1 regression verification passed.");
        }

        private static void ValidateContract(ItemDefinition item)
        {
            Assert(item.DisplayName == "베니의 꿀단지" && item.Kind == ItemKind.Artifact &&
                   item.Rarity == ItemRarity.Uncommon && item.MaxStacks == 0 && item.IsActive,
                "베니의 꿀단지 must be an active Uncommon artifact with no stack limit.");
            Assert(item.Effects.Count == 3 &&
                   item.Effects[0].EffectType == ItemEffectType.AttackDamagePercent &&
                   Near(item.Effects[0].Magnitude, 0.03f) &&
                   item.Effects[1].EffectType == ItemEffectType.ProjectileSpeedFactor &&
                   Near(item.Effects[1].Magnitude, 0.8f) && Near(item.Effects[1].SecondaryMagnitude, 0.95f) &&
                   item.Effects[2].EffectType == ItemEffectType.BasicAttackHoneySlow &&
                   Near(item.Effects[2].Magnitude, 0.3f) && Near(item.Effects[2].DurationSeconds, 2f),
                "베니의 꿀단지 effects must be attack +3%, shot speed ×0.8/×0.95 and a 30% 2-second slow.");
            ItemEffectStackRule rule = item.GetStackRule(ItemEffectType.BasicAttackHoneySlow);
            Assert(rule != null && rule.StackLimit == 0 && Near(rule.MagnitudePerStack, 0.03f),
                "The honey slow must grow 3%p per further stack without a limit.");
            Assert((int)ItemEffectType.BasicAttackHoneySlow == 99 && (int)ItemEffectType.ProjectileSpeedFactor == 100,
                "The honey effect type numbers are stable contract values.");
            string one = ArtifactEffectDescription.PlainText(ArtifactEffectDescription.Build(item, 1));
            string two = ArtifactEffectDescription.PlainText(ArtifactEffectDescription.Build(item, 2));
            Assert(one.Contains("공격력 +3%") && one.Contains("탄속 -20%") && one.Contains("이동속도 -30%") &&
                   two.Contains("탄속 -24%") && two.Contains("이동속도 -33%") && !one.Contains("Run") &&
                   !one.Contains("모험 동안"),
                $"Unexpected honey pot description: '{one}' / '{two}'.");
            Assert(CodexStackSummary.HasName(ItemEffectType.BasicAttackHoneySlow),
                "The codex needs a short name for the honey slow.");
            Assert(UserArtwork.Load(item.ItemId) != null, "베니의 꿀단지 needs its item artwork.");
            Assert(EnemyDebuffIconsView.LoadIcon(DebuffKind.Honey) != null, "The honey debuff needs its icon.");
        }

        private static void ValidatePlacement(ItemDefinition item)
        {
            Assert(ObstacleExclusivePool.IsExclusive(item) && item.PoolSources == ItemPoolSource.None &&
                   Pool0ItemPoolSetup.ExpectedSources(item) == ItemPoolSource.None,
                "베니의 꿀단지 must stay out of every reward pool.");
            Week18Obstacle2Setup.OpenGameScene();
            RoomGraphAssembler assembler = LoadAssembler();
            Assert(!assembler.SelectionRewardPool.Contains(item),
                "The selection reward pool and the shop must never offer 베니의 꿀단지.");
            ObstacleVariantDefinition hive = AssetDatabase.LoadAssetAtPath<ObstacleVariantDefinition>(
                Honey0BeehiveSetup.VariantPath);
            Assert(hive != null && hive.FeaturedArtifact == item &&
                   Mathf.Approximately(hive.FeaturedArtifactChance, 0.15f),
                "The beehive must drop 베니의 꿀단지 at 15%.");
        }

        private static void ValidateStats(ItemDefinition item)
        {
            GameObject root = new("Honey-1 Stats Verification");
            try
            {
                GameObject player = CreatePlayer(root.transform, Origin);
                PlayerStats stats = player.GetComponent<PlayerStats>();
                PlayerInventory inventory = player.GetComponent<PlayerInventory>();
                float baseSpeed = stats.ProjectileSpeedMultiplier;
                float baseAttack = stats.AttackDamage;
                bool acquired = inventory.TryAcquire(item);
                Assert(acquired && Near(stats.ProjectileSpeedMultiplier, baseSpeed * 0.8f) &&
                       Near(stats.AttackDamage, baseAttack * 1.03f) &&
                       Near(stats.BasicAttackHitEffects.Honey.Slow, 0.3f) &&
                       Near(stats.BasicAttackHitEffects.Honey.DurationSeconds, 2f),
                    "One honey pot must slow shots ×0.8, add 3% attack and slow hit enemies 30% for 2 s " +
                    $"(acquired {acquired}, speed {baseSpeed}→{stats.ProjectileSpeedMultiplier}, attack " +
                    $"{baseAttack}→{stats.AttackDamage}, honey {stats.BasicAttackHoney.Slow}/" +
                    $"{stats.BasicAttackHoney.DurationSeconds}).");
                Assert(inventory.TryAcquire(item) && Near(stats.ProjectileSpeedMultiplier, baseSpeed * 0.76f) &&
                       Near(stats.BasicAttackHoney.Slow, 0.33f),
                    "A second honey pot must take shots to ×0.76 and the slow to 33%.");
                for (int stack = 3; stack <= 8; stack++) inventory.TryAcquire(item);
                float eight = 0.8f * Mathf.Pow(0.95f, 7);
                Assert(Near(stats.ProjectileSpeedMultiplier, baseSpeed * eight) &&
                       stats.ProjectileSpeedMultiplier < PlayerStats.MinimumProjectileSpeedMultiplier &&
                       Near(stats.BasicAttackHoney.Slow, 0.3f + 0.03f * 7),
                    "Eight honey pots must pass the shot speed floor (no limit) and keep growing the slow.");
                Assert(inventory.ReplaceArtifacts(Enumerable.Repeat(item, 3).ToArray()) &&
                       Near(stats.ProjectileSpeedMultiplier, baseSpeed * 0.8f * 0.95f * 0.95f) &&
                       Near(stats.BasicAttackHoney.Slow, 0.36f),
                    "Rebuilding the held artifacts must give the same honey values for three stacks.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void ValidateHoneyDebuff()
        {
            GameObject root = new("Honey-1 Debuff Verification");
            try
            {
                Health enemy = CreateEnemy(root.transform, Origin, 100f);
                HoneySettings honey = new(0.3f, 2f);
                Assert(EnemyStatusEffects.TryApplyHoney(enemy, honey), "Honey must apply without a roll.");
                EnemyStatusEffects effects = enemy.GetComponent<EnemyStatusEffects>();
                float now = Time.time;
                Assert(effects.IsHoneyed && effects.HasDebuff && effects.DebuffStacks(DebuffKind.Honey) == 1 &&
                       Near(EnemyStatusEffects.MoveSpeedMultiplierOf(effects), 0.7f),
                    "A honeyed enemy must be debuffed and move at 70%.");
                effects.ApplyHoney(new HoneySettings(0.33f, 2f), now + 1f);
                Assert(effects.DebuffStacks(DebuffKind.Honey) == 1 && Near(effects.HoneySlow, 0.33f) &&
                       Near(effects.HoneyEndTime, now + 3f),
                    "Honey must renew to the latest slow without stacking.");
                effects.Tick(now + 2.9f);
                Assert(effects.IsHoneyed, "Honey must last until its renewed end.");
                effects.Tick(now + 3.01f);
                Assert(!effects.IsHoneyed && !effects.HasDebuff, "Honey must end after its duration.");

                // D21: shock −40% × honey −90% would leave 6%; the common limit keeps 10% (bosses 50%).
                effects.ApplyShock(new ShockSettings(1f, 0.1f, 2.5f, 4), now);
                for (int stack = 0; stack < 3; stack++) effects.ApplyShock(new ShockSettings(1f, 0.1f, 2.5f, 4), now);
                effects.ApplyHoney(new HoneySettings(0.9f, 2f), now);
                Assert(Near(effects.MoveSpeedMultiplier, 0.06f) &&
                       Near(EnemyStatusEffects.MoveSpeedMultiplierOf(effects),
                           EnemyStatusEffects.MinimumEnemySlowMultiplier) &&
                       Near(EnemyStatusEffects.LimitSlow(0.06f, true), EnemyStatusEffects.MinimumBossSlowMultiplier) &&
                       Near(EnemyStatusEffects.LimitSlow(0.8f, true), 0.8f) &&
                       Near(EnemyStatusEffects.MinimumEnemySlowMultiplier, 0.1f) &&
                       Near(EnemyStatusEffects.MinimumBossSlowMultiplier, 0.5f),
                    "Every slow together must stop at −90% for an enemy and −50% for a boss.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // A slow pierced shot that still overlaps the enemy hits it again every 0.2 s without using a pierce. An
        // unpierced shot vanishes on the hit, so it never re-hits.
        private static void ValidatePassRehit()
        {
            GameObject root = new("Honey-1 Pass Re-hit Verification");
            try
            {
                GameObject player = CreatePlayer(root.transform, Origin + Vector2.left * 20f);
                Health owner = player.GetComponent<Health>();
                Health enemy = CreateEnemy(root.transform, Origin, 100f);
                DamageContext damage = new(player, DamageSourceType.PlayerProjectile, 1f);
                ProjectileHitEffects effects = new(false, honey: new HoneySettings(0.3f, 2f));
                Projectile shot = Launch(root.transform, Origin, Vector2.right * 0.1f, owner, damage, effects, 1);
                Physics2D.SyncTransforms();
                Hit(shot, enemy);
                Assert(Near(enemy.CurrentHealth, 99f) && !shot.IsSpent && shot.PassingTargetCount == 1 &&
                       enemy.GetComponent<EnemyStatusEffects>().IsHoneyed,
                    "A piercing honey shot must hit, honey the enemy and keep passing through it.");
                Assert(!shot.TickPassRehits(0.1f) && Near(enemy.CurrentHealth, 99f),
                    "A pass re-hit must wait 0.2 s.");
                Assert(!shot.TickPassRehits(0.11f) && Near(enemy.CurrentHealth, 98f),
                    "A shot still overlapping the pierced enemy must hit it again after 0.2 s.");
                Assert(!shot.TickPassRehits(0.21f) && Near(enemy.CurrentHealth, 97f),
                    "The re-hit must repeat every 0.2 s while the shot overlaps the enemy.");
                shot.transform.position = Origin + Vector2.right * 5f;
                Physics2D.SyncTransforms();
                Assert(!shot.TickPassRehits(0.21f) && Near(enemy.CurrentHealth, 97f) && shot.PassingTargetCount == 0,
                    "A shot past the enemy must stop re-hitting it.");

                Health other = CreateEnemy(root.transform, Origin + Vector2.up * 10f, 100f);
                Projectile plain = Launch(root.transform, Origin + Vector2.up * 10f, Vector2.right * 0.1f, owner,
                    damage, effects);
                Physics2D.SyncTransforms();
                Hit(plain, other);
                Assert(plain == null || plain.IsSpent, "A shot without a pierce must vanish on the hit.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
