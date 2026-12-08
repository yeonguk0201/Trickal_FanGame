using System;
using System.Linq;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static TrickalFanGame.Editor.ArtifactVerificationFixtures;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Shotgun-0 (docs/plans/active/35 §2.3): 엘프식 산탄총's contract, pool, description and codex lines, the stack
    // steps of its volley costs (attack speed ×0.7 → ×0.85 → ×1, shot speed ×0.8 → ×0.8 → ×0.9, then only critical
    // chance), the 80% shot damage, the rebuild, and the drone keeping its own clock (D22).
    public static class Shotgun0ElfShotgunVerification
    {
        private static readonly Vector2 Origin = new(-7600f, 7600f);

        [MenuItem("Trickal Fan Game/Items/Setup and Verify Shotgun-0 Elf Shotgun")]
        public static void SetupAndVerifyBatch()
        {
            Shotgun0ElfShotgunSetup.Setup();
            string path = ArtifactSetupUtility.ItemPath(Shotgun0ElfShotgunSetup.ItemId);
            string guid = AssetDatabase.AssetPathToGUID(path);
            Shotgun0ElfShotgunSetup.Setup();
            Assert(!string.IsNullOrEmpty(guid) && guid == AssetDatabase.AssetPathToGUID(path),
                "Shotgun-0 setup changed or lost the shotgun GUID.");
            Verify();
        }

        [MenuItem("Trickal Fan Game/Items/Verify Shotgun-0 Elf Shotgun")]
        public static void Verify()
        {
            ItemDefinition item = LoadItem(Shotgun0ElfShotgunSetup.ItemId);
            ValidateContract(item);
            ValidatePlacement(item);
            // Opening the Game Scene unloads assets nothing references, so load the item again.
            item = LoadItem(Shotgun0ElfShotgunSetup.ItemId);
            ValidateStacks(item);
            ValidateDrone(item);
            Debug.Log("Shotgun-0 verification passed: 엘프식 산탄총 is a Rare build artifact. One fires two 80% shots " +
                      "at ×0.7 attack speed and ×0.8 shot speed; two ease the attack speed to ×0.85; three remove it " +
                      "and ease the shot speed to ×0.9; every stack adds 4%p critical chance; the drone ignores the " +
                      "attack speed cost.");
        }

        // The shared stat and stack pieces Shotgun-0 touches: pools, stacks, the drone, basic shot modifiers, the
        // reward card, the panel and the Backend contract.
        [MenuItem("Trickal Fan Game/Items/Verify Shotgun-0 With Regressions")]
        public static void VerifyWithRegressionsBatch()
        {
            SetupAndVerifyBatch();
            Regression(Honey1HoneyPotVerification.Verify);
            Regression(Drone0EnhancedDroneVerification.Verify);
            Regression(Pool0ItemPoolVerification.Verify);
            Regression(Stack0ArtifactStackVerification.Verify);
            Regression(Week21Range0Verification.Verify);
            Regression(Week16Reward2Verification.Verify);
            Regression(Week20DevPanelVerification.Verify);
            Regression(BetaVerify0ContractVerification.Verify);
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            Debug.Log("Shotgun-0 regression verification passed.");
        }

        private static void Regression(Action verification)
        {
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            verification();
        }

        private static void ValidateContract(ItemDefinition item)
        {
            Assert((int)ItemEffectType.AttackSpeedFactor == 120 && (int)ItemEffectType.BasicShotDamageFactor == 121,
                "The Shotgun-0 effect type numbers are stable contract values.");
            Assert(item.DisplayName == "엘프식 산탄총" && item.Kind == ItemKind.Artifact &&
                   item.Rarity == ItemRarity.Rare && item.MaxStacks == 0 && item.IsActive,
                "엘프식 산탄총 must be an active Rare artifact with no stack limit.");
            Assert(item.Effects.Count == 5 &&
                   item.Effects[0].EffectType == ItemEffectType.MultiShot && item.Effects[0].IntegerAmount == 1 &&
                   item.Effects[1].EffectType == ItemEffectType.BasicShotDamageFactor &&
                   Near(item.Effects[1].Magnitude, 0.8f) &&
                   item.Effects[2].EffectType == ItemEffectType.AttackSpeedFactor &&
                   Near(item.Effects[2].Magnitude, 0.7f) &&
                   item.Effects[3].EffectType == ItemEffectType.ProjectileSpeedFactor &&
                   Near(item.Effects[3].Magnitude, 0.8f) &&
                   item.Effects[4].EffectType == ItemEffectType.CriticalChance &&
                   Near(item.Effects[4].Magnitude, 0.04f),
                "엘프식 산탄총 effects must be +1 shot, 80% shot damage, attack speed ×0.7, shot speed ×0.8 and " +
                "4%p critical chance.");
            ItemEffectStackRule shots = item.GetStackRule(ItemEffectType.MultiShot);
            ItemEffectStackRule damage = item.GetStackRule(ItemEffectType.BasicShotDamageFactor);
            ItemEffectStackRule speed = item.GetStackRule(ItemEffectType.AttackSpeedFactor);
            ItemEffectStackRule shotSpeed = item.GetStackRule(ItemEffectType.ProjectileSpeedFactor);
            Assert(shots != null && shots.StackLimit == 1 && !shots.Grows &&
                   damage != null && damage.StackLimit == 1 && !damage.Grows &&
                   speed != null && speed.StackLimit == 3 && Near(speed.MagnitudePerStack, 0.15f) &&
                   shotSpeed != null && shotSpeed.StackLimit == 3 && shotSpeed.StepStartStack == 3 &&
                   shotSpeed.StepCount == 1 && Near(shotSpeed.MagnitudePerStep, 0.1f) &&
                   item.GetStackRule(ItemEffectType.CriticalChance) == null,
                "The shotgun stack rules must keep one extra shot, ease attack speed by 0.15 to the third stack, " +
                "ease shot speed by 0.1 at the third and let critical chance add up.");

            string[] text = Enumerable.Range(1, 4)
                .Select(stacks => ArtifactEffectDescription.PlainText(ArtifactEffectDescription.Build(item, stacks)))
                .ToArray();
            Assert(text[0].Contains("투사체 +1") && text[0].Contains("탄당 피해 80%") &&
                   text[0].Contains("공격속도 -30%") && text[0].Contains("탄속 -20%") &&
                   text[0].Contains("치명타 확률 +4%p") &&
                   text[1].Contains("공격속도 -15%") && text[1].Contains("탄속 -20%") &&
                   text[1].Contains("치명타 확률 +8%p") && text[1].Contains("투사체 +1") &&
                   !text[2].Contains("공격속도") && text[2].Contains("탄속 -10%") &&
                   text[2].Contains("치명타 확률 +12%p") &&
                   !text[3].Contains("공격속도") && text[3].Contains("탄속 -10%") &&
                   text[3].Contains("치명타 확률 +16%p") && !text[0].Contains("Run") && !text[0].Contains("모험 동안"),
                "Unexpected shotgun description: " + string.Join(" / ", text));
            foreach (ItemEffectType type in new[]
                     {
                         ItemEffectType.MultiShot, ItemEffectType.BasicShotDamageFactor,
                         ItemEffectType.AttackSpeedFactor, ItemEffectType.ProjectileSpeedFactor,
                     })
                Assert(CodexStackSummary.HasName(type), $"The codex needs a short name for {type}.");
            Assert(UserArtwork.Load(item.ItemId) != null, "엘프식 산탄총 needs its item artwork.");
        }

        private static void ValidatePlacement(ItemDefinition item)
        {
            Assert(item.PoolSources == Pool0ItemPoolSetup.ExpectedSources(item) &&
                   item.IsInPool(ItemPoolSource.Treasure) && !item.IsInPool(ItemPoolSource.Shop),
                "엘프식 산탄총 must be a build (treasure) artifact.");
            Week18Obstacle2Setup.OpenGameScene();
            RoomGraphAssembler assembler = LoadAssembler();
            Assert(assembler.SelectionRewardPool.Contains(item),
                "엘프식 산탄총 must be in the selection reward pool.");
        }

        private static void ValidateStacks(ItemDefinition item)
        {
            GameObject root = new("Shotgun-0 Stack Verification");
            try
            {
                GameObject player = CreatePlayer(root.transform, Origin);
                PlayerStats stats = player.GetComponent<PlayerStats>();
                PlayerInventory inventory = player.GetComponent<PlayerInventory>();
                float attackSpeed = stats.AttackSpeed;
                float shotSpeed = stats.ProjectileSpeedMultiplier;
                float critical = stats.CriticalChance;
                DamageContext plain = stats.CreateDirectDamageContext(player, DamageSourceType.PlayerProjectile,
                    stats.BasicShotDamageFactor);

                Assert(inventory.TryAcquire(item) && stats.ProjectileCount == 2 &&
                       Near(stats.BasicShotDamageFactor, 0.8f) && Near(stats.AttackSpeed, attackSpeed * 0.7f) &&
                       Near(stats.ProjectileSpeedMultiplier, shotSpeed * 0.8f) &&
                       Near(stats.CriticalChance, critical + 0.04f),
                    "One shotgun must fire 2 shots of 80% at ×0.7 attack speed and ×0.8 shot speed with +4%p critical " +
                    $"(shots {stats.ProjectileCount}, damage {stats.BasicShotDamageFactor}, attack speed " +
                    $"{attackSpeed}→{stats.AttackSpeed}, shot speed {shotSpeed}→{stats.ProjectileSpeedMultiplier}).");
                DamageContext shot = stats.CreateDirectDamageContext(player, DamageSourceType.PlayerProjectile,
                    stats.BasicShotDamageFactor);
                Assert(Near(shot.Multiplier, plain.Multiplier * 0.8f),
                    "A basic shot must carry 80% of its damage multiplier.");

                Assert(inventory.TryAcquire(item) && stats.ProjectileCount == 2 &&
                       Near(stats.BasicShotDamageFactor, 0.8f) && Near(stats.AttackSpeed, attackSpeed * 0.85f) &&
                       Near(stats.ProjectileSpeedMultiplier, shotSpeed * 0.8f) &&
                       Near(stats.CriticalChance, critical + 0.08f),
                    "Two shotguns must keep 2 shots of 80% and ease attack speed to ×0.85.");
                Assert(inventory.TryAcquire(item) && stats.ProjectileCount == 2 &&
                       Near(stats.AttackSpeed, attackSpeed) && Near(stats.AttackSpeedFactor, 1f) &&
                       Near(stats.ProjectileSpeedMultiplier, shotSpeed * 0.9f) &&
                       Near(stats.CriticalChance, critical + 0.12f),
                    "Three shotguns must remove the attack speed cost and ease shot speed to ×0.9.");
                Assert(inventory.TryAcquire(item) && stats.ProjectileCount == 2 &&
                       Near(stats.BasicShotDamageFactor, 0.8f) && Near(stats.AttackSpeed, attackSpeed) &&
                       Near(stats.ProjectileSpeedMultiplier, shotSpeed * 0.9f) &&
                       Near(stats.CriticalChance, critical + 0.16f) &&
                       ArtifactRewardSelector.GetStackWeight(item, 4) > 0,
                    "A fourth shotgun must add only critical chance and keep being offered.");

                // The cost is a share of the final attack speed: at the cap it still costs 30%.
                // A rebuild clears the artifact attack speed share, so the bonus is added after it.
                Assert(inventory.ReplaceArtifacts(new[] { item }), "Rebuilding into one shotgun must succeed.");
                stats.AddAttackSpeedPercent(10f);
                Assert(Near(stats.AttackSpeed, attackSpeed * PlayerStats.MaximumAttackSpeedMultiplier * 0.7f),
                    "The shotgun attack speed cost must apply after the attack speed cap.");
                stats.AddAttackSpeedPercent(-10f);

                Assert(inventory.ReplaceArtifacts(Enumerable.Repeat(item, 3).ToArray()) &&
                       Near(stats.AttackSpeed, attackSpeed) &&
                       Near(stats.ProjectileSpeedMultiplier, shotSpeed * 0.9f) &&
                       Near(stats.CriticalChance, critical + 0.12f) && stats.ProjectileCount == 2,
                    "Rebuilding three shotguns must give the third-stack values.");
                Assert(inventory.ReplaceArtifacts(new[] { LoadItem("item-01") }) && stats.ProjectileCount == 1 &&
                       Near(stats.BasicShotDamageFactor, 1f) && Near(stats.AttackSpeedFactor, 1f) &&
                       Near(stats.ProjectileSpeedMultiplier, shotSpeed),
                    "A rebuild without the shotgun must clear every shotgun factor.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // D22: the drone fires one shot on its own clock, so the attack speed the volley costs never slows it.
        private static void ValidateDrone(ItemDefinition item)
        {
            GameObject root = new("Shotgun-0 Drone Verification");
            try
            {
                GameObject player = CreatePlayer(root.transform, Origin, typeof(PlayerProjectileAttack));
                PlayerProjectileAttack attack = player.GetComponent<PlayerProjectileAttack>();
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ErpinProjectileArtworkSetup.BasicPrefabPath);
                SerializedObject serialized = new(attack);
                serialized.FindProperty("projectilePrefab").objectReferenceValue = prefab.GetComponent<Projectile>();
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Invoke(attack, "Awake");
                PlayerInventory inventory = player.GetComponent<PlayerInventory>();
                PlayerStats stats = player.GetComponent<PlayerStats>();
                Assert(inventory.TryAcquire(LoadItem(Drone0EnhancedDroneSetup.ItemId)),
                    "The drone check needs 엘레나의 강화드론.");
                PlayerEnhancedDrone drone = player.GetComponent<PlayerEnhancedDrone>();
                float interval = drone.FireInterval;
                float basicInterval = attack.AttackInterval;
                Assert(inventory.TryAcquire(item) && Near(drone.FireInterval, interval) &&
                       Near(attack.AttackInterval, basicInterval / 0.7f) && stats.ProjectileCount == 2,
                    "The shotgun must slow the basic attack but not the drone " +
                    $"(drone {interval}→{drone.FireInterval}, basic {basicInterval}→{attack.AttackInterval}).");
            }
            finally
            {
                Object.DestroyImmediate(root);
                foreach (Transform transform in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,
                             FindObjectsSortMode.None))
                    if (transform != null && transform.parent == null &&
                        transform.name.StartsWith(PlayerEnhancedDrone.DroneObjectName, StringComparison.Ordinal))
                        Object.DestroyImmediate(transform.gameObject);
            }
        }
    }
}
