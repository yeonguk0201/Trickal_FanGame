using System;
using System.Linq;
using System.Reflection;
using TMPro;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static TrickalFanGame.Editor.ArtifactVerificationFixtures;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Drone-0 (docs/plans/active/35-remaining-artifacts-spells-plan.md §2.2): 엘레나의 강화드론. Checks the asset and
    // its pool, the description, the stack rule (one drone per stack up to three, then +3%p per drone), the Elena
    // exclusive strength (forced too), that a drone fires exactly one shot carrying the basic shot's settings with a
    // shorter range and a weak knockback, and the hit and kill rules (own lightning/muffin counters, execution
    // inherited, no kill reward, the enemy still dies).
    public static class Drone0EnhancedDroneVerification
    {
        private static readonly Vector2 Origin = new(-7400f, 7400f);

        public static void SetupAndVerifyBatch()
        {
            Drone0EnhancedDroneSetup.Setup();
            Drone0EnhancedDroneSetup.Setup();
            Verify();
        }

        // The reward pool, the artifact rebuild and stacks, the basic shot and its hit artifacts, the exclusive
        // structure, the reward card fit, the panel, the artwork and the Backend contract.
        public static void VerifyWithRegressionsBatch()
        {
            SetupAndVerifyBatch();
            Regression(Pool0ItemPoolVerification.Verify);
            Regression(Stack0ArtifactStackVerification.Verify);
            Regression(Exclusive0ArtifactVerification.Verify);
            Regression(Week23Artifact2Verification.Verify);
            Regression(Week23Passive3Verification.Verify);
            Regression(Week23Passive4Verification.Verify);
            Regression(Week21Range0Verification.Verify);
            Regression(Week16Reward2Verification.Verify);
            Regression(UserArtworkVerification.Verify);
            Regression(Week20DevPanelVerification.Verify);
            Regression(BetaVerify0ContractVerification.Verify);
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            Debug.Log("Drone-0 regression verification passed.");
        }

        private static void Regression(Action verification)
        {
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            verification();
        }

        [MenuItem("Trickal Fan Game/Item/Verify Drone-0 Enhanced Drone")]
        public static void Verify()
        {
            ItemDefinition drone = ValidateAsset();
            ValidateStacks(drone);
            ValidateFiring(drone);
            ValidateHitsAndKills();
            Debug.Log("Drone-0 verification passed: 엘레나의 강화드론 is an Epic treasure artifact; drones grow to three " +
                      "and then hit harder, Elena's strength is 1.5s and 30%, each drone fires one basic-like shot " +
                      "with a shorter range and weak knockback, and drone hits keep their own counters without kill " +
                      "rewards.");
        }

        private static ItemDefinition ValidateAsset()
        {
            Assert((int)ItemEffectType.EnhancedDrone == 110 && (int)ItemEffectType.EnhancedDroneStrength == 111,
                "The drone effects must keep their values 110 and 111.");
            Assert(Enum.GetValues(typeof(DamageSourceType)).Cast<DamageSourceType>().Max() ==
                   DamageSourceType.PlayerDrone && (int)DamageSourceType.PlayerDrone == 16,
                "PlayerDrone must be appended as damage source 16.");

            ItemDefinition drone = LoadItem(Drone0EnhancedDroneSetup.ItemId);
            Assert(drone.DisplayName == Drone0EnhancedDroneSetup.DisplayName && drone.Kind == ItemKind.Artifact &&
                   drone.Rarity == ItemRarity.Epic && drone.IsActive && drone.MaxStacks == 0 &&
                   drone.StackRules.Count == 0,
                "엘레나의 강화드론 must be an active Epic artifact with no stack limit or stack rule (D1).");
            Assert(drone.PoolSources == ItemPoolSource.Treasure && !ArtifactUnlocks.RequiresUnlock(drone.ItemId),
                "엘레나의 강화드론 must be an unlocked treasure find.");
            Assert(drone.Effects.Count == 1 && drone.Effects[0].EffectType == ItemEffectType.EnhancedDrone &&
                   Near(drone.Effects[0].Magnitude, 0.20f) && Near(drone.Effects[0].IntervalSeconds, 2f) &&
                   drone.Effects[0].IntegerAmount == 3 && Near(drone.Effects[0].SecondaryMagnitude, 0.03f),
                "The drone must fire every 2s at attack speed 1 for 20% of attack, up to 3 drones, then +3%p per stack.");
            Assert(drone.HasExclusiveEffects && drone.ExclusiveCharacterId == "elena" &&
                   drone.ExclusiveEffects.Count == 1 &&
                   drone.ExclusiveEffects[0].EffectType == ItemEffectType.EnhancedDroneStrength &&
                   Near(drone.ExclusiveEffects[0].Magnitude, 0.30f) &&
                   Near(drone.ExclusiveEffects[0].IntervalSeconds, 1.5f),
                "Elena's exclusive strength must be 1.5s and 30% (D19).");
            Assert(!new ItemEffectEntry(ItemEffectType.EnhancedDrone, 0.1f).TryValidate(out _) &&
                   !new ItemEffectEntry(ItemEffectType.EnhancedDroneStrength, 0.15f).TryValidate(out _),
                "A drone effect without an interval or drone count must be invalid.");
            Assert(UserArtwork.Load(drone.ItemId) != null, "The drone needs its supplied artwork.");

            string one = ArtifactEffectDescription.Build(drone);
            string three = ArtifactEffectDescription.Build(drone, 3);
            string five = ArtifactEffectDescription.Build(drone, 5);
            Assert(one.StartsWith("드론 1대가 2초마다(공격속도 적용) 가까운 적에게 공격력의 20% 투사체 발사 (중복 획득 시 드론 +1, 최대 3대)",
                       StringComparison.Ordinal) &&
                   one.Contains("엘레나 전용: 1.5초마다 공격력의 30%") && !one.Contains("모험"),
                "The one-copy description must name the drone, its stacking and Elena's line: " + one);
            Assert(three.StartsWith("드론 3대가 2초마다(공격속도 적용) 가까운 적에게 공격력의 20% 투사체 발사\n",
                       StringComparison.Ordinal) &&
                   five.StartsWith("드론 3대가 2초마다(공격속도 적용) 가까운 적에게 공격력의 26% 투사체 발사\n",
                       StringComparison.Ordinal) &&
                   five.Contains("1.5초마다 공격력의 36%"),
                "The held description must show 3 drones, then the grown damage: " + three + " / " + five);
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            Assert(font != null && font.HasCharacters(drone.DisplayName + ArtifactEffectDescription.PlainText(one)),
                "The Frontend font is missing Drone-0 glyphs.");

            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            RoomGraphAssembler assembler = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<RoomGraphAssembler>(true)).Single();
            Assert(assembler.SelectionRewardPool.Contains(drone),
                "엘레나의 강화드론 must be in the selection reward pool.");
            return drone;
        }

        private static void ValidateStacks(ItemDefinition drone)
        {
            GameObject root = new("Drone-0 Stack Rig");
            try
            {
                GameObject player = CreateDronePlayer(root.transform, Origin);
                PlayerInventory inventory = player.GetComponent<PlayerInventory>();
                bool acquired = inventory.TryAcquire(drone);
                PlayerEnhancedDrone drones = player.GetComponent<PlayerEnhancedDrone>();
                Assert(acquired && drones != null &&
                       drones.DroneCount == 1 && Near(drones.DamageRatio, 0.20f) && Near(drones.FireInterval, 2f) &&
                       !drones.IsExclusiveActive && CountDroneObjects() == 1,
                    "One drone for the first stack, 20% every 2s, no Elena strength for Erpin.");
                inventory.TryAcquire(drone);
                inventory.TryAcquire(drone);
                Assert(drones.DroneCount == 3 && Near(drones.DamageRatio, 0.20f) && CountDroneObjects() == 3,
                    "The second and third stacks must each add a drone.");
                inventory.TryAcquire(drone);
                inventory.TryAcquire(drone);
                Assert(drones.DroneCount == 3 && drones.ExtraStacks == 2 && Near(drones.DamageRatio, 0.26f) &&
                       CountDroneObjects() == 3 && ArtifactRewardSelector.GetStackWeight(drone, 5) > 0,
                    "Past three drones every stack must add 3%p damage per drone and keep being offered.");

                ItemEffectEntry strength = drone.ExclusiveEffects[0];
                drones.SetDevelopmentExclusive(strength);
                Assert(drones.IsExclusiveActive && Near(drones.DamageRatio, 0.36f) && Near(drones.FireInterval, 1.5f),
                    "The forced Elena strength must be 30% + growth and 1.5s.");
                drones.SetDevelopmentExclusive(null);
                PlayerStats stats = player.GetComponent<PlayerStats>();
                stats.AddAttackSpeedPercent(1f);
                Assert(Near(drones.BaseFireInterval, 2f) && Near(drones.FireInterval, 2f / stats.AttackSpeed) &&
                       drones.FireInterval < 2f,
                    "Attack speed must shorten the drone interval like the basic attack cooldown.");
                stats.AddAttackSpeedPercent(-1f);
                drones.SetDevelopmentExclusive(null);

                Assert(inventory.ReplaceArtifacts(new[] { drone }) && drones.DroneCount == 1 &&
                       Near(drones.DamageRatio, 0.20f) && CountDroneObjects() == 1,
                    "A rebuild into one drone must leave one drone.");
                Assert(inventory.ReplaceArtifacts(new[] { LoadItem("item-01") }) && !drones.IsConfigured &&
                       CountDroneObjects() == 0,
                    "A rebuild without the drone must remove every drone.");

                inventory.ConfigureCharacter(Drone0EnhancedDroneSetup.ExclusiveCharacterId);
                Assert(inventory.ReplaceArtifacts(new[] { drone, drone, drone, drone }) && drones.IsExclusiveActive &&
                       drones.DroneCount == 3 && Near(drones.DamageRatio, 0.33f) && Near(drones.FireInterval, 1.5f),
                    "Elena with four stacks must get three drones at 33% every 1.5s (D12, D19).");
            }
            finally
            {
                Object.DestroyImmediate(root);
                DestroyDroneObjects();
            }
        }

        private static void ValidateFiring(ItemDefinition drone)
        {
            GameObject root = new("Drone-0 Firing Rig");
            try
            {
                GameObject player = CreateDronePlayer(root.transform, Origin + Vector2.down * 40f);
                PlayerInventory inventory = player.GetComponent<PlayerInventory>();
                PlayerStats stats = player.GetComponent<PlayerStats>();
                PlayerProjectileAttack attack = player.GetComponent<PlayerProjectileAttack>();
                bool acquired = inventory.TryAcquire(drone);
                PlayerEnhancedDrone drones = player.GetComponent<PlayerEnhancedDrone>();
                Assert(acquired && drones != null, "The drone must be acquired.");
                Assert(Near(drones.ShotLifetime, attack.ProjectileLifetime * PlayerEnhancedDrone.RangeShare) &&
                       drones.Range < attack.ProjectileSpeed * attack.ProjectileLifetime,
                    "The drone's range must be a little shorter than the basic attack's (D16).");

                Vector2 dronePosition = drones.DronePosition(0);
                Health far = CreateEnemy(root.transform, dronePosition + Vector2.right * (drones.Range + 1f), 100f);
                Physics2D.SyncTransforms();
                Assert(drones.TryFire(0, 10f) == null, "An enemy out of range must not be shot at.");

                // 다중 투사체 and the water stream must not change the drone's single shot.
                stats.AddProjectiles(2);
                Assert(inventory.TryAcquire(LoadItem("artifact-shasha-jar")) && stats.HasWaterStream,
                    "샤샤의 항아리 must turn the player's basic attack into the stream.");
                stats.AddPierce(1);
                Health near = CreateEnemy(root.transform, dronePosition + Vector2.right * 2f, 100f);
                Physics2D.SyncTransforms();
                int before = Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Length;
                Projectile shot = drones.TryFire(0, 10f);
                Assert(shot != null && Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Length ==
                       before + 1,
                    "A drone must fire exactly one ordinary shot, whatever 다중 투사체 or 샤샤의 항아리 do.");
                Assert(shot.DamageContext.SourceType == DamageSourceType.PlayerDrone &&
                       shot.DamageContext.Source == player && Near(shot.DamageContext.Multiplier, 0.20f) &&
                       Near(shot.DamageContext.BaseDamage, stats.AttackDamage) &&
                       Near(shot.Lifetime, drones.ShotLifetime) &&
                       Near(shot.KnockbackScale, PlayerEnhancedDrone.KnockbackScale) &&
                       Near(shot.Velocity.magnitude, attack.ProjectileSpeed) && shot.Velocity.x > 0f &&
                       Mathf.Abs(shot.Velocity.normalized.y) < 0.2f,
                    "The drone shot must fly at the nearest enemy at shot speed for 20% of attack with weak knockback.");
                Assert(Near(shot.transform.localScale.x,
                           attack.ProjectilePrefab.transform.localScale.x * stats.ProjectileSizeMultiplier *
                           PlayerEnhancedDrone.ShotScale),
                    "The drone shot inherits the shot size, drawn a little smaller.");
                SpriteRenderer laser = shot.GetComponent<SpriteRenderer>();
                Assert(laser.sprite != null && laser.sprite == DroneLaserImpact.Shot &&
                       laser.color == Color.white && laser.sprite.texture.width == 1983 &&
                       laser.sprite.texture.height == 793 &&
                       Near(laser.sprite.pixelsPerUnit, 246f),
                    "Drone shots must use the unscaled red laser atlas and collider-sized disc.");
                Assert(drones.ShotsFired == 1 && drones.LastShot == shot, "The drone must count its shot.");
                Assert(drones.DroneFacesRight(0), "A drone that shot to the right must face right.");
                Assert(far != null && near != null, "Both test enemies must exist.");
            }
            finally
            {
                Object.DestroyImmediate(root);
                foreach (Projectile shot in Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None))
                    if (shot.name == "Drone Shot") Object.DestroyImmediate(shot.gameObject);
                DestroyDroneObjects();
            }
        }

        private static void ValidateHitsAndKills()
        {
            GameObject root = new("Drone-0 Hit Rig");
            try
            {
                GameObject player = CreateDronePlayer(root.transform, Origin + Vector2.down * 80f);
                PlayerInventory inventory = player.GetComponent<PlayerInventory>();
                PlayerStats stats = player.GetComponent<PlayerStats>();
                PlayerCombatEvents events = player.GetComponent<PlayerCombatEvents>();
                int basicHits = 0, droneHits = 0, kills = 0;
                events.BasicAttackHit += _ => basicHits++;
                events.DroneHit += _ => droneHits++;
                events.EnemyKilled += _ => kills++;

                ItemDefinition card = LoadItem("artifact-clear-weather-card");
                bool acquired = inventory.TryAcquire(card);
                PlayerBasicAttackLightning lightning = player.GetComponent<PlayerBasicAttackLightning>();
                Assert(acquired && lightning != null, "날씨는 맑음 카드 must be acquired.");
                Invoke(lightning, "OnEnable");
                Health enemy = CreateEnemy(root.transform, Origin + Vector2.down * 75f, 100000f);
                for (int hit = 0; hit < lightning.RequiredHitCount; hit++)
                    enemy.TakeDamage(DroneDamage(stats, player));
                Assert(droneHits == lightning.RequiredHitCount && basicHits == 0 && lightning.HitProgress == 0 &&
                       lightning.TriggerCount == 0 && lightning.DroneTriggerCount == 1 &&
                       lightning.DroneHitProgress == 0,
                    "Drone hits must fill only the drone's own lightning counter (D13).");
                enemy.TakeDamage(stats.CreateDirectDamageContext(player, DamageSourceType.PlayerProjectile));
                Assert(basicHits == 1 && lightning.HitProgress == 1 && lightning.DroneHitProgress == 0,
                    "A basic attack hit must not move the drone counter.");

                Health victim = CreateEnemy(root.transform, Origin + Vector2.down * 70f, 1f);
                bool died = false;
                victim.Died += () => died = true;
                victim.TakeDamage(DroneDamage(stats, player, 1000f));
                Assert(victim.IsDead && died && kills == 0,
                    "A drone kill must kill the enemy (room clear, drops) but give no kill reward (D14).");

                stats.AddExecuteHealthThreshold(0.5f);
                Health executed = CreateEnemy(root.transform, Origin + Vector2.down * 65f, 100f);
                executed.TakeDamage(new DamageContext(player, DamageSourceType.PlayerDrone, 60f));
                Assert(executed.IsDead && kills == 0,
                    "림의 낫 must execute through a drone hit (D15) without a kill reward.");
                Health credited = CreateEnemy(root.transform, Origin + Vector2.down * 60f, 1f);
                credited.TakeDamage(stats.CreateDirectDamageContext(player, DamageSourceType.PlayerProjectile, 1000f));
                Assert(credited.IsDead && kills == 1, "A basic attack kill must still give its kill reward.");
            }
            finally
            {
                Object.DestroyImmediate(root);
                DestroyDroneObjects();
            }
        }

        private static DamageContext DroneDamage(PlayerStats stats, GameObject player, float multiplier = 0.1f) =>
            stats.CreateDirectDamageContext(player, DamageSourceType.PlayerDrone, multiplier);

        private static GameObject CreateDronePlayer(Transform parent, Vector2 position)
        {
            GameObject player = CreatePlayer(parent, position, typeof(PlayerProjectileAttack));
            PlayerProjectileAttack attack = player.GetComponent<PlayerProjectileAttack>();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ErpinProjectileArtworkSetup.BasicPrefabPath);
            Assert(prefab != null && prefab.GetComponent<Projectile>() != null, "The player shot Prefab is missing.");
            SerializedObject serialized = new(attack);
            serialized.FindProperty("projectilePrefab").objectReferenceValue = prefab.GetComponent<Projectile>();
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Invoke(attack, "Awake");
            return player;
        }

        private static int CountDroneObjects() =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Count(transform => transform.parent == null &&
                                    transform.name.StartsWith(PlayerEnhancedDrone.DroneObjectName,
                                        StringComparison.Ordinal));

        private static void DestroyDroneObjects()
        {
            foreach (Transform transform in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
                if (transform != null && transform.parent == null &&
                    transform.name.StartsWith(PlayerEnhancedDrone.DroneObjectName, StringComparison.Ordinal))
                    Object.DestroyImmediate(transform.gameObject);
        }

        private static void Invoke(object target, string methodName)
        {
            target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)?
                .Invoke(target, null);
        }

        private static bool Near(float actual, float expected) => Mathf.Abs(actual - expected) <= Tolerance;

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Drone-0 verification failed: " + message);
        }
    }
}
