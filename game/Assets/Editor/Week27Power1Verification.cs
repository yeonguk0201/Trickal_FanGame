using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using TrickalFanGame.Combat;
using TrickalFanGame.Enemy;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Power-1: verifies the 교주의 권능 contract (Active = 5, active- prefix, six assets), the slot (one 권능, a new one
    // starts full since Charge-0, a swapped one drops and comes back with its gauge, one Run record per instance, combat and boss
    // room clears charge once each up to the requirement, R needs a full gauge and is blocked while paused, dead or
    // stopped), every effect's numbers, the shared enemy stun, the pools that must not hold 권능, and the Game Scene.
    public static class Week27Power1Verification
    {
        private const float Step = 0.5f;

        public static void SetupAndVerifyBatch()
        {
            Week27Power1Setup.Setup();
            string[] paths = Week27Power1Setup.Specs.Select(spec => spec.AssetPath)
                .Append(Week27Power1Setup.PickupPrefabPath).Append(Week13FrontendSetup.GameScenePath).ToArray();
            string[] guids = paths.Select(AssetDatabase.AssetPathToGUID).ToArray();
            Week27Power1Setup.Setup();
            Assert(guids.All(guid => !string.IsNullOrWhiteSpace(guid)) &&
                   guids.SequenceEqual(paths.Select(AssetDatabase.AssetPathToGUID)),
                "Power-1 setup changed a 권능 asset, the pickup Prefab or the Game Scene GUID.");
            Verify();
        }

        [MenuItem("Trickal Fan Game/Week 27/Verify Power-1 Active Powers")]
        public static void Verify()
        {
            ValidateKindContract();
            ValidateAssets();
            ValidateSlotRuntime();
            ValidateEffects();
            ValidateStun();
            ValidateHudRuntime();
            ValidatePrefabAndPools();
            ValidateGameScene();
            Debug.Log("Power-1 verification passed: Active = 5 with the active- prefix, six 권능 assets, one held 권능 " +
                      "that starts full and drops with its gauge on a swap, one Run record per instance, one charge " +
                      "per non-large combat room clear up to the requirement, R blocked until full and while paused, " +
                      "dead or stopped, every effect's numbers, the shared stun, no 권능 in shared pools, and the " +
                      "Game Scene slot and HUD.");
        }

        private static void ValidateKindContract()
        {
            Assert((int)ItemKind.Active == 5 && !Enum.IsDefined(typeof(ItemKind), 4),
                "ItemKind.Active must be 5, and Trinket 4 stays reserved.");
            Assert(ItemDefinition.IsItemIdValidForKind("active-poppin-star", ItemKind.Active) &&
                   !ItemDefinition.IsItemIdValidForKind("active-poppin-star", ItemKind.Artifact) &&
                   !ItemDefinition.IsItemIdValidForKind("active-poppin-star", ItemKind.SingleUseSpell) &&
                   !ItemDefinition.IsItemIdValidForKind("artifact-life-gem", ItemKind.Active) &&
                   !ItemDefinition.IsItemIdValidForKind("single-spell-random-coin", ItemKind.Active),
                "The active- prefix must belong to 권능 only.");
            Assert(ItemKindText.GetDisplayName(ItemKind.Active) == "교주의 권능" &&
                   ItemKindText.IsActivePower(ItemKind.Active) && !ItemKindText.IsSingleUse(ItemKind.Active),
                "A 권능 reads 교주의 권능 and is not a single-use item.");

            ItemDefinition noCharge = CreatePower("active-power1-no-charge", 0);
            ItemDefinition stacked = CreatePower("active-power1-stacked", 2, 2);
            try
            {
                Assert(!noCharge.IsValid, "A 권능 needs a positive charge requirement.");
                Assert(!stacked.IsValid, "A 권능 must have maxStacks = 1.");
            }
            finally
            {
                Object.DestroyImmediate(noCharge);
                Object.DestroyImmediate(stacked);
            }
        }

        private static void ValidateAssets()
        {
            string[] expectedIds =
            {
                "active-poppin-star", "active-security-blanket", "active-divine-punishment",
                "active-solar-plexus-strike", "active-freeloader-shield", "active-sudden-acceleration",
            };
            Assert(Week27Power1Setup.Specs.Select(spec => spec.Id).SequenceEqual(expectedIds),
                "The 권능 IDs must match contract 23 §9.2.");
            int[] expectedCharge = { 2, 3, 3, 4, 4, 5 };
            for (int index = 0; index < expectedIds.Length; index++)
            {
                Week27Power1Setup.PowerSpec spec = Week27Power1Setup.Specs[index];
                ItemDefinition power = AssetDatabase.LoadAssetAtPath<ItemDefinition>(spec.AssetPath);
                Assert(power != null, $"Run Power-1 setup first: {spec.AssetPath} is missing.");
                Assert(power.ItemId == spec.Id && power.DisplayName == spec.Name && power.Kind == ItemKind.Active &&
                       power.Rarity == ItemRarity.Rare && power.IsActive && power.MaxStacks == 1 &&
                       power.ActiveChargeRooms == expectedCharge[index] && power.IsValid,
                    $"{spec.Id} must be a valid Rare 권능 needing {expectedCharge[index]} rooms.");
                Assert(power.Effects.Count == spec.Effects.Length &&
                       power.Effects.All(effect => effect.EffectType >= ItemEffectType.PowerRoomBlast),
                    $"{spec.Id} must use only the 권능 effect types (65~).");
                string description = ArtifactEffectDescription.Build(power);
                Assert(!string.IsNullOrEmpty(description) && !description.Contains("Power"),
                    $"{spec.Id} needs a Korean effect description.");
            }

            ItemEffectType[] powerTypes = Enum.GetValues(typeof(ItemEffectType)).Cast<ItemEffectType>()
                .Where(type => (int)type is >= 65 and <= 72).ToArray();
            Assert(powerTypes.Length == 8 && (int)ItemEffectType.PowerRoomBlast == 65 &&
                   (int)ItemEffectType.PowerRestoreSP == 72,
                "The 권능 effect types must be appended as 65~72.");
            // Contract 23 §9.5: no other item uses a 권능 effect type.
            foreach (string guid in AssetDatabase.FindAssets("t:ItemDefinition"))
            {
                ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (item == null || item.IsActivePower) continue;
                Assert(item.Effects.All(effect => effect == null || (int)effect.EffectType is < 65 or > 72),
                    $"{item.ItemId} must not use a 권능 effect type.");
            }
        }

        private static void ValidateSlotRuntime()
        {
            ActivePowerPickup prefab = LoadPrefab();
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            FloorGenerator generator = FindAll<FloorGenerator>(scene).Single();
            Assert(generator.TryGenerateForSeed(20261015, out GeneratedFloorGraph graph, out string error),
                "Power-1 test graph generation failed: " + error);

            TestRig rig = TestRig.Create("Slot");
            GameObject floor = new("Power-1 Verification Floor");
            ItemDefinition star = Load(Week27Power1Setup.PoppinStarId);
            ItemDefinition shield = Load(Week27Power1Setup.FreeloaderShieldId);
            float previousTimeScale = Time.timeScale;
            try
            {
                Time.timeScale = 1f;
                RunProgress progress = rig.Progress;
                Assert(progress.TrySetGeneratedGraph(graph, out error), "Power-1 progress rejected the graph: " + error);
                PlayerPowerSlot slot = rig.Slot;
                slot.Configure(progress, prefab);
                InvokeLifecycle(slot, "OnEnable");

                // Charge-0: a new 권능 starts with a full gauge and is recorded once.
                Assert(slot.TryCollect(Spawn(prefab, floor, star, "power1-star")) && slot.HeldDefinition == star &&
                       slot.Charge == 2 && slot.RequiredCharge == 2 && slot.IsFullyCharged,
                    "A new 권능 must start with a full gauge.");
                Assert(rig.Inventory.AcquiredItems.Count == 1 && rig.Inventory.AcquiredItems[0].ItemId == star.ItemId &&
                       rig.Inventory.AcquiredDefinitions.Count == 0,
                    "A 권능 is recorded for the Run once and never joins the artifact list.");
                Assert(!rig.Inventory.TryAcquire(star), "PlayerInventory.TryAcquire must reject a 권능.");
                slot.EmptyChargeForDevelopment();
                Assert(slot.Charge == 0 && slot.TryUse() == PowerSlotUseResult.NotCharged,
                    "An empty gauge must not be used.");

                // Only combat and boss room clears charge, once per room, up to the requirement.
                GeneratedFloor first = graph.FindFloor(1);
                string start = first.StartingRoomId;
                // Charge-0: a large room charges 2, so this one-per-room check uses rooms of the other sizes.
                string[] combat = first.Nodes.Where(node => node.IsCombatRoom && slot.GetClearCharge(node.RoomId) == 1)
                    .Select(node => node.RoomId).ToArray();
                Assert(combat.Length >= 3, "The test floor needs three combat rooms.");
                progress.RecordRoomCleared(start);
                Assert(slot.Charge == 0, "The start room must not charge the gauge.");
                progress.RecordRoomCleared(combat[0]);
                progress.RecordRoomCleared(combat[0]);
                Assert(slot.Charge == 1, "A combat room charges once, even when reported twice.");
                progress.RecordRoomCleared(combat[1]);
                progress.RecordRoomCleared(combat[2]);
                Assert(slot.Charge == 2 && slot.IsFullyCharged, "The gauge stops at its requirement.");

                // Swap: the held 권능 drops with its gauge; the new one starts full; swapping back restores it.
                ActivePowerPickup shieldPickup = Spawn(prefab, floor, shield, "power1-shield");
                shieldPickup.transform.position = new Vector3(2f, 1f, 0f);
                Assert(slot.TryCollect(shieldPickup) && slot.HeldDefinition == shield &&
                       slot.Charge == shield.ActiveChargeRooms,
                    "A swapped-in new 권능 must start full.");
                slot.EmptyChargeForDevelopment();
                ActivePowerPickup[] onFloor = FloorPickups(floor);
                Assert(onFloor.Length == 1 && onFloor[0].Definition == star && onFloor[0].InstanceId == "power1-star" &&
                       onFloor[0].HasStoredCharge && onFloor[0].StoredCharge == 2 && onFloor[0].WaitsForPlayerExit &&
                       onFloor[0].transform.position == new Vector3(2f, 1f, 0f),
                    "A swap must drop the held 권능 at the pickup position with its gauge.");
                Assert(slot.AddCharge(1) == 1 && slot.Charge == 1, "The new 권능 must charge on its own.");
                Assert(slot.TryCollect(onFloor[0]) && slot.HeldDefinition == star && slot.Charge == 2,
                    "Picking a dropped 권능 up again must restore its gauge.");
                onFloor = FloorPickups(floor);
                Assert(onFloor.Length == 1 && onFloor[0].Definition == shield && onFloor[0].StoredCharge == 1,
                    "The other 권능 must drop with its own gauge.");
                Assert(rig.Inventory.AcquiredItems.Count == 2, "Swapping back must not record a 권능 again.");

                // A swap that cannot drop the held 권능 must not happen.
                slot.Configure(progress, null);
                Assert(!slot.TryCollect(onFloor[0]) && !onFloor[0].IsCollected && slot.HeldDefinition == star,
                    "A swap without the pickup Prefab must be refused.");
                slot.Configure(progress, prefab);

                // A full gauge with no enemy in the room is refused and kept (팝핀 스타 needs a target).
                List<Health> enemies = new();
                rig.Effects.ConfigureEnemySourceForVerification(() => enemies);
                Assert(slot.TryUse() == PowerSlotUseResult.ConditionNotMet && slot.Charge == 2,
                    "A 권능 with no target must not spend the gauge.");
                enemies.Add(CreateEnemy(rig.Root, "Target", 1000f, false));
                Time.timeScale = 0f;
                Assert(slot.TryUse() == PowerSlotUseResult.Paused && slot.Charge == 2, "R is blocked while paused.");
                Time.timeScale = 1f;
                Assert(slot.TryUse() == PowerSlotUseResult.Used && slot.Charge == 0 && slot.HeldDefinition == star,
                    "A use empties the gauge and keeps the 권능.");
                Assert(slot.TryUse() == PowerSlotUseResult.NotCharged, "A second press must not use it again.");

                slot.AddCharge(5);
                progress.StopProgression();
                Assert(slot.TryUse() == PowerSlotUseResult.RunStopped && slot.Charge == 2 &&
                       !slot.TryCollect(onFloor[0]),
                    "After the Run ends a 권능 cannot be used or collected.");
                progress.ResetProgress();
                Health health = rig.Player.GetComponent<Health>();
                health.TakeDamage(health.MaxHealth * 10f);
                Assert(health.IsDead && slot.TryUse() == PowerSlotUseResult.PlayerDead && slot.Charge == 2,
                    "A dead player cannot use a 권능.");
            }
            finally
            {
                Time.timeScale = previousTimeScale;
                rig.Dispose();
                Object.DestroyImmediate(floor);
            }
        }

        private static void ValidateEffects()
        {
            float previousTimeScale = Time.timeScale;
            Time.timeScale = 1f;
            try
            {
                ValidatePoppinStar();
                ValidateBlanket();
                ValidateDivinePunishment();
                ValidateSolarPlexus();
                ValidateShield();
                ValidateOverdrive();
            }
            finally
            {
                Time.timeScale = previousTimeScale;
            }
        }

        private static void ValidatePoppinStar()
        {
            Sprite[] meteor = CombatEffectArtwork.Frames("poppin-star-meteor", 1, 1, new Vector2(.327f, .322f));
            Assert(meteor.Length == 1 && meteor[0].rect.size == new Vector2(512f, 512f),
                "팝핀 스타 needs its 512px painted meteor.");
            Sprite[] eruption = CombatEffectArtwork.Frames("poppin-star-eruption", 3, 1, new Vector2(.5f, .194f));
            Assert(eruption.Length == 3 && eruption.All(frame => frame.rect.size == new Vector2(512f, 512f)),
                "팝핀 스타 needs three 512px eruption poses.");
            Assert(Mathf.Approximately(PlayerPowerEffects.MeteorFallSeconds, .87f),
                "팝핀 스타's default fall takes 0.87 seconds.");
            PoppinStarTiming timing = Resources.Load<PoppinStarTiming>(PoppinStarTiming.ResourceName);
            float fallSeconds = timing != null ? timing.FallSeconds : PlayerPowerEffects.MeteorFallSeconds;
            Shader shapes = Resources.Load<Shader>("CombatEffects/PowerEffectShapes");
            Shader additive = Resources.Load<Shader>("CombatEffects/PowerEffectAdditive");
            Shader smoke = Resources.Load<Shader>("CombatEffects/PowerEffectSmoke");
            Shader silhouette = Resources.Load<Shader>("CombatEffects/PowerEffectSilhouette");
            Shader lightning = Resources.Load<Shader>("CombatEffects/ClearWeatherLightning");
            Assert(shapes != null && !ShaderUtil.ShaderHasError(shapes) &&
                additive != null && !ShaderUtil.ShaderHasError(additive) &&
                smoke != null && !ShaderUtil.ShaderHasError(smoke) &&
                silhouette != null && !ShaderUtil.ShaderHasError(silhouette) &&
                lightning != null && !ShaderUtil.ShaderHasError(lightning),
                "Power impact shapes, glows, smoke, silhouettes and lightning need valid 2D shaders.");

            TestRig rig = TestRig.Create("Star");
            try
            {
                Health boss = CreateEnemy(rig.Root, "Boss", 1000f, true);
                Health[] minions = Enumerable.Range(0, 6).Select(index => CreateEnemy(rig.Root, $"Minion {index}", 1000f, false))
                    .ToArray();
                rig.Effects.ConfigureEnemySourceForVerification(() => minions.Append(boss));
                float attack = rig.Stats.AttackDamage;
                rig.Use(Week27Power1Setup.PoppinStarId);
                rig.Effects.Advance(fallSeconds - .01f);
                Assert(boss.CurrentHealth == 1000f && minions.All(minion => minion.CurrentHealth == 1000f) &&
                       rig.Effects.LastHitCount == 0 && rig.Effects.BlastDamageBonus == 0f,
                    "팝핀 스타 cannot deal damage or grant a bonus before the meteor lands.");
                rig.Slot.AddCharge(10);
                Assert(rig.Slot.TryUse() == PowerSlotUseResult.ConditionNotMet && rig.Slot.IsFullyCharged,
                    "A second meteor cannot consume the restored gauge during the same fall.");
                Time.timeScale = 0f;
                rig.Effects.Advance(1f);
                Time.timeScale = 1f;
                Assert(boss.CurrentHealth == 1000f, "A paused fall cannot finish the meteor.");
                rig.Effects.Advance(.02f);
                Assert(Mathf.Approximately(boss.CurrentHealth, 1000f - attack) &&
                       minions.All(minion => Mathf.Approximately(minion.CurrentHealth, 1000f - attack * 2f)),
                    "팝핀 스타 deals 100% attack to a boss and 200% to other enemies.");
                Assert(rig.Effects.LastHitCount == 7 && Mathf.Approximately(rig.Effects.BlastDamageBonus, 0.4f) &&
                       Mathf.Approximately(rig.Stats.AttackDamage, attack * 1.4f),
                    "Seven hits give the +40% damage cap.");
                rig.Effects.Advance(5.9f);
                Assert(rig.Effects.BlastDamageBonus > 0f, "The damage bonus lasts six seconds.");
                rig.Effects.Advance(0.2f);
                Assert(rig.Effects.BlastDamageBonus == 0f && Mathf.Approximately(rig.Stats.AttackDamage, attack),
                    "The damage bonus ends after six seconds.");

                float bossHealth = boss.CurrentHealth;
                Assert(rig.Slot.TryUse() == PowerSlotUseResult.Used, "The next meteor can fall after impact.");
                rig.Progress.RecordRoomEntry(1, 2);
                rig.Effects.Advance(fallSeconds);
                Assert(boss.CurrentHealth == bossHealth && rig.Effects.LastHitCount == 0 &&
                       rig.Effects.BlastDamageBonus == 0f,
                    "Leaving the room before landing cancels the old room's meteor.");
            }
            finally
            {
                rig.Dispose();
            }
        }

        private static void ValidateBlanket()
        {
            TestRig rig = TestRig.Create("Blanket");
            try
            {
                Health health = rig.Player.GetComponent<Health>();
                health.TakeDamage(6f);
                float before = health.CurrentHealth;
                rig.Use(Week27Power1Setup.SecurityBlanketId);
                health.TakeDamage(new DamageContext(null, DamageSourceType.EnemyContact, 2f, allowsHalfHeart: true));
                Assert(Mathf.Approximately(health.CurrentHealth, before - 1f),
                    "애착 담요 takes half a heart off a one heart hit.");
                SkipHitInvulnerability(health);
                health.TakeDamage(new DamageContext(null, DamageSourceType.EnemyContact, 1f, allowsHalfHeart: true));
                Assert(Mathf.Approximately(health.CurrentHealth, before - 2f),
                    "A half heart hit stays half a heart (the reduction never goes below half a heart).");
                float afterHits = health.CurrentHealth;
                rig.Effects.Advance(3f);
                Assert(Mathf.Approximately(health.CurrentHealth, afterHits + 1f) && rig.Effects.BlanketDeliveredTicks == 1,
                    "애착 담요 heals half a heart every three seconds.");
                rig.Effects.Advance(3f);
                Assert(Mathf.Approximately(health.CurrentHealth, afterHits + 2f) && rig.Effects.IsBlanketActive,
                    "애착 담요 still lasts after six seconds.");
                rig.Effects.Advance(6f);
                Assert(Mathf.Approximately(health.CurrentHealth, afterHits + 4f) && !rig.Effects.IsBlanketActive &&
                       health.PowerDamageReduction == 0f,
                    "애착 담요 heals two hearts in total and ends after twelve seconds.");
            }
            finally
            {
                rig.Dispose();
            }
        }

        private static void ValidateDivinePunishment()
        {
            TestRig rig = TestRig.Create("Smite");
            try
            {
                Health tough = CreateEnemy(rig.Root, "Tough", 900f, false);
                Health weak = CreateEnemy(rig.Root, "Weak", 300f, false);
                Health near = CreateEnemy(rig.Root, "Near", 500f, false);
                weak.transform.position = new Vector3(10f, 0f, 0f);
                near.transform.position = new Vector3(1.2f, 0f, 0f);
                rig.Effects.ConfigureEnemySourceForVerification(() => new[] { weak, tough, near });
                float attack = rig.Stats.AttackDamage;
                rig.Use(Week27Power1Setup.DivinePunishmentId);
                Assert(rig.Effects.LastSmiteTarget == tough && Mathf.Approximately(tough.CurrentHealth, 900f),
                    "찐짜천벌 warns first and cannot hit before its strike.");
                rig.Effects.Advance(PlayerPowerEffects.SmiteStrikeSeconds + .01f);
                Assert(rig.Effects.LastSmiteTarget == tough && Mathf.Approximately(tough.CurrentHealth, 900f - attack * 5f) &&
                       Mathf.Approximately(weak.CurrentHealth, 300f),
                    "찐짜천벌 strikes the enemy with the most health for 500% attack.");
                EnemyStatusEffects status = tough.GetComponent<EnemyStatusEffects>();
                Assert(status != null && status.ShockStacks == 4, "찐짜천벌 adds four shock stacks.");
                EnemyStatusEffects nearStatus = near.GetComponent<EnemyStatusEffects>();
                Assert(Mathf.Approximately(near.CurrentHealth, 500f - attack * 0.9f) && nearStatus != null &&
                       nearStatus.ShockStacks == PlayerPowerEffects.SmiteSplashShockStacks &&
                       rig.Effects.LastSmiteSplashCount == 1,
                    "찐짜천벌 splashes 90% attack and two shock stacks on enemies within 1.5 of the target.");

                Health boss = CreateEnemy(rig.Root, "Boss", 100f, true);
                near.transform.position = new Vector3(10f, 0f, 0f);
                rig.Effects.ConfigureEnemySourceForVerification(() => new[] { weak, tough, boss });
                rig.Slot.AddCharge(10);
                Assert(rig.Slot.TryUse() == PowerSlotUseResult.Used && rig.Effects.LastSmiteTarget == boss,
                    "찐짜천벌 strikes a boss first.");
                rig.Effects.Advance(PlayerPowerEffects.SmiteStrikeSeconds + .01f);
                Assert(boss.CurrentHealth < 100f, "The boss takes the strike once the warning ends.");

                float toughHealth = tough.CurrentHealth;
                rig.Effects.ConfigureEnemySourceForVerification(() => new[] { weak, tough });
                rig.Slot.AddCharge(10);
                Assert(rig.Slot.TryUse() == PowerSlotUseResult.Used, "찐짜천벌 can be used again.");
                rig.Progress.RecordRoomEntry(1, 2);
                rig.Effects.Advance(PlayerPowerEffects.SmiteStrikeSeconds + .01f);
                Assert(Mathf.Approximately(tough.CurrentHealth, toughHealth),
                    "Leaving the room during the warning cancels 찐짜천벌.");
            }
            finally
            {
                rig.Dispose();
            }
        }

        private static void ValidateSolarPlexus()
        {
            TestRig rig = TestRig.Create("Stun");
            try
            {
                Health boss = CreateEnemy(rig.Root, "Boss", 1000f, true);
                Health minion = CreateEnemy(rig.Root, "Minion", 1000f, false);
                rig.Effects.ConfigureEnemySourceForVerification(() => new[] { boss, minion });
                rig.Use(Week27Power1Setup.SolarPlexusStrikeId);
                Assert(!boss.GetComponent<KnockbackReceiver>().IsStunned && !minion.GetComponent<KnockbackReceiver>().IsStunned,
                    "명치 꽂기 stuns each enemy only when its punch lands.");
                rig.Effects.Advance(PlayerPowerEffects.PunchWindupSeconds + PlayerPowerEffects.PunchStaggerSeconds + .01f);
                Assert(boss.GetComponent<KnockbackReceiver>().IsStunned && minion.GetComponent<KnockbackReceiver>().IsStunned,
                    "명치 꽂기 stuns every enemy, bosses included.");
                Assert(Mathf.Approximately(minion.IncomingDamageBonus, 0.5f) &&
                       Mathf.Approximately(boss.IncomingDamageBonus, 0.5f),
                    "명치 꽂기 makes every enemy take 50% more damage.");
                minion.TakeDamage(new DamageContext(rig.Player, DamageSourceType.PlayerAttack, 10f));
                Assert(Mathf.Approximately(minion.CurrentHealth, 985f), "A 10 damage hit deals 15 while vulnerable.");
            }
            finally
            {
                rig.Dispose();
            }
        }

        private static void ValidateShield()
        {
            TestRig rig = TestRig.Create("Shield");
            try
            {
                Health health = rig.Player.GetComponent<Health>();
                health.SetHealthAndShieldLimit(30f);
                rig.Use(Week27Power1Setup.FreeloaderShieldId);
                Assert(Mathf.Approximately(health.CurrentShield, 2f), "날먹보호막 gives one heart of shield.");
                health.SetHealthAndShieldLimit(health.CurrentHealth + health.CurrentShield);
                rig.Slot.AddCharge(10);
                Assert(rig.Slot.TryUse() == PowerSlotUseResult.ConditionNotMet && rig.Slot.IsFullyCharged,
                    "At the health + shield limit 날먹보호막 is refused and keeps its gauge.");
            }
            finally
            {
                rig.Dispose();
            }
        }

        private static void ValidateOverdrive()
        {
            TestRig rig = TestRig.Create("Overdrive", true);
            try
            {
                PlayerSP sp = rig.Player.GetComponent<PlayerSP>();
                sp.TrySpend(sp.CurrentSP);
                float attackSpeed = rig.Stats.AttackSpeed;
                float moveSpeed = rig.Stats.MoveSpeed;
                PlayerUltimate ultimate = rig.Player.GetComponent<PlayerUltimate>();
                InvokeLifecycle(rig.Player.GetComponent<PlayerMovement>(), "Awake");
                InvokeLifecycle(ultimate, "Awake");
                FieldInfo nextReady = typeof(PlayerUltimate).GetField("nextReadyTime",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                float full = ultimate.Cooldown;
                float reduction = Load(Week27Power1Setup.SuddenAccelerationId).Effects
                    .First(effect => effect.EffectType == ItemEffectType.PowerOverdrive).ScaleMultiplier;
                Assert(Mathf.Approximately(reduction, 0.4f), "급발진 cuts the high-grade cooldown by 40% (its asset).");

                // Power-3 C rule 1: a running cooldown loses 40% of the full cooldown at once.
                nextReady.SetValue(ultimate, Time.time + 20f);
                int spBefore = sp.CurrentSP;
                rig.Use(Week27Power1Setup.SuddenAccelerationId);
                Assert(sp.CurrentSP == spBefore + 1, "급발진 restores one SP at once.");
                Assert(Mathf.Approximately(rig.Stats.AttackSpeed, attackSpeed * 1.6f) &&
                       Mathf.Approximately(rig.Stats.MoveSpeed, moveSpeed * 1.2f),
                    "급발진 gives attack speed +60% and move speed +20%.");
                float cutReadyTime = Time.time + 20f - full * reduction;
                Assert(Mathf.Abs(ultimate.NextReadyTime - cutReadyTime) < 0.01f,
                    "급발진 must cut a running high-grade cooldown by 40% of the full cooldown at once.");
                Assert(Mathf.Abs(GameHudView.HighGradeCooldownFillShare(ultimate, Time.time) -
                                 (20f - full * reduction) / full) < 0.001f,
                    "The HUD overlay must drop by the 급발진 cut at once (share of the full cooldown).");
                Assert(Mathf.Approximately(ultimate.CooldownStartMultiplier, 1f - reduction),
                    "During 급발진 a cooldown that starts must get 60% of its length.");

                // Rule 3: the remaining cooldown no longer runs faster while 급발진 lasts.
                rig.Effects.Advance(6f);
                Assert(Mathf.Abs(ultimate.NextReadyTime - cutReadyTime) < 0.01f,
                    "급발진 must no longer make the remaining high-grade cooldown run faster.");

                // Rule 2: cooldowns that start during 급발진 are 60% long, for an ended and a cancelled dash.
                float dashStart = Mathf.Max(ultimate.NextReadyTime, Time.time) + 1f;
                Assert(ultimate.TryActivate(dashStart), "The 급발진 check needs the high grade to start.");
                float dashEnd = dashStart + ultimate.MaximumDuration;
                ultimate.Tick(dashEnd);
                Assert(Mathf.Approximately(ultimate.RunningCooldownLength, full * (1f - reduction)) &&
                       Mathf.Abs(ultimate.NextReadyTime - (dashEnd + full * (1f - reduction))) < 0.01f,
                    "A high-grade cooldown started during 급발진 must be 60% long from its start.");
                Assert(Mathf.Abs(GameHudView.HighGradeCooldownFillShare(ultimate, dashEnd) - (1f - reduction)) < 0.001f,
                    "The HUD overlay of a cooldown started during 급발진 must start at 60% of the full cooldown.");
                ultimate.Tick(dashEnd + ultimate.CoastRecoveryDuration);
                float cancelStart = ultimate.NextReadyTime;
                Assert(ultimate.TryActivate(cancelStart) && ultimate.TryCancel(cancelStart + 1f),
                    "The 급발진 check needs a cancelled high grade.");
                float cancelledLength = full * 0.8f * (1f - reduction);
                float cancelledReadyTime = cancelStart + 1f + cancelledLength;
                Assert(Mathf.Approximately(ultimate.RunningCooldownLength, cancelledLength) &&
                       Mathf.Abs(ultimate.NextReadyTime - cancelledReadyTime) < 0.01f,
                    "A cancelled high grade during 급발진 must keep both cuts (80% x 60%).");
                Assert(Mathf.Abs(GameHudView.HighGradeCooldownFillShare(ultimate, cancelStart + 1f) -
                                 0.8f * (1f - reduction)) < 0.001f,
                    "The HUD overlay of a cancel during 급발진 must start at 48% of the full cooldown.");
                ultimate.Tick(cancelStart + 1f + ultimate.CoastRecoveryDuration);

                rig.Effects.Advance(9.1f);
                Assert(!rig.Effects.IsOverdriveActive && Mathf.Approximately(rig.Stats.AttackSpeed, attackSpeed) &&
                       Mathf.Approximately(rig.Stats.MoveSpeed, moveSpeed),
                    "급발진 ends after fifteen seconds.");
                Assert(Mathf.Approximately(ultimate.CooldownStartMultiplier, 1f) &&
                       Mathf.Approximately(ultimate.RunningCooldownLength, cancelledLength) &&
                       Mathf.Abs(ultimate.NextReadyTime - cancelledReadyTime) < 0.01f,
                    "A cooldown started during 급발진 must keep its length after 급발진 ends.");
                float afterStart = ultimate.NextReadyTime;
                Assert(ultimate.TryActivate(afterStart), "The high grade must start again after the short cooldown.");
                ultimate.Tick(afterStart + ultimate.MaximumDuration);
                Assert(Mathf.Approximately(ultimate.RunningCooldownLength, full),
                    "A high-grade cooldown started after 급발진 must be full length again.");
                Assert(Mathf.Abs(GameHudView.HighGradeCooldownFillShare(ultimate,
                           afterStart + ultimate.MaximumDuration) - 1f) < 0.001f,
                    "The HUD overlay of a normal cooldown must start full.");
                ultimate.Tick(afterStart + ultimate.MaximumDuration + ultimate.CoastRecoveryDuration);
                float normalCancelStart = ultimate.NextReadyTime;
                Assert(ultimate.TryActivate(normalCancelStart) && ultimate.TryCancel(normalCancelStart + 1f),
                    "The HUD check needs a cancelled high grade after 급발진.");
                Assert(Mathf.Abs(GameHudView.HighGradeCooldownFillShare(ultimate, normalCancelStart + 1f) - 0.8f) < 0.001f,
                    "The HUD overlay of a Q-cancel cooldown must start at 80% of the full cooldown.");
                ultimate.Tick(normalCancelStart + 1f + ultimate.CoastRecoveryDuration);

                // A ready high grade gains nothing at once from 급발진.
                nextReady.SetValue(ultimate, Time.time - 1f);
                rig.Use(Week27Power1Setup.SuddenAccelerationId);
                Assert(Mathf.Approximately(ultimate.NextReadyTime, Time.time - 1f),
                    "급발진 must not move a ready high grade's cooldown.");
                rig.Effects.Advance(15.1f);
                Assert(!rig.Effects.IsOverdriveActive && Mathf.Approximately(ultimate.CooldownStartMultiplier, 1f),
                    "급발진 must return the cooldown length to normal when it ends.");
            }
            finally
            {
                rig.Dispose();
            }
        }

        // The shared stun (깜짝상자 will reuse it): a knockback during the stun never shortens it.
        private static void ValidateStun()
        {
            GameObject root = new("Power-1 Stun Verification");
            try
            {
                Health enemy = CreateEnemy(root, "Enemy", 100f, false);
                KnockbackReceiver receiver = enemy.GetComponent<KnockbackReceiver>();
                Assert(receiver.ApplyStun(3f) && receiver.IsStunned && receiver.IsActive,
                    "ApplyStun must stun the enemy.");
                receiver.Apply(Vector2.right, 5f, 0.1f, 0f);
                receiver.Tick(Time.time + 0.2f);
                Assert(receiver.IsStunned, "A knockback during a stun must not end the stun early.");
                receiver.Tick(Time.time + 3.1f);
                Assert(!receiver.IsActive, "The stun must end after its duration.");
                Assert(!receiver.ApplyStun(0f), "A zero stun must be ignored.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void ValidateHudRuntime()
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            GamePowerHudView configured = FindAll<GamePowerHudView>(scene).Single();
            TestRig rig = TestRig.Create("HUD");
            GameObject hudClone = Object.Instantiate(configured.gameObject);
            GameObject floor = new("Power-1 HUD Floor");
            float previousTimeScale = Time.timeScale;
            try
            {
                Time.timeScale = 1f;
                rig.Slot.Configure(rig.Progress, LoadPrefab());
                GamePowerHudView hud = hudClone.GetComponent<GamePowerHudView>();
                hud.Configure(rig.Slot, hud.Icon, hud.NameText, hud.GaugeText, hud.KeyText, hud.GaugeCells.ToArray());
                Assert(hud.Icon.sprite == null && !hud.KeyText.gameObject.activeSelf &&
                       (hud.KeyBacking == null || !hud.KeyBacking.gameObject.activeSelf) &&
                       hud.GaugeCells.All(cell => !cell.gameObject.activeSelf),
                    "An empty 권능 slot must show an empty icon without gauge cells or a use key.");

                ItemDefinition blanket = Load(Week27Power1Setup.SecurityBlanketId);
                Assert(rig.Slot.TryCollect(Spawn(LoadPrefab(), floor, blanket, "power1-hud")), "HUD slot must collect.");
                rig.Slot.EmptyChargeForDevelopment();
                hud.RefreshNow();
                Assert(hud.Icon.sprite == UserArtwork.Load(blanket.ItemId) &&
                       hud.GaugeCells.Count(cell => cell.gameObject.activeSelf) == 3 &&
                       hud.GaugeCells.Take(3).All(cell => cell.color == GamePowerHudView.EmptyCellColor) &&
                       hud.KeyText.gameObject.activeSelf && hud.KeyText.text == GamePowerHudView.KeyLabel &&
                       hud.KeyBacking != null && hud.KeyBacking.gameObject.activeSelf &&
                       !hud.IsShowingUsable && hud.Icon.color == GamePowerHudView.UnusableTint,
                    "A charging 권능 must show its icon greyed with the R strip and three empty cells.");
                RectTransform iconRect = hud.Icon.rectTransform;
                RectTransform strip = hud.KeyBacking.rectTransform;
                float aspect = hud.Icon.sprite.rect.width / hud.Icon.sprite.rect.height;
                float drawnWidth = Mathf.Min(iconRect.sizeDelta.x, iconRect.sizeDelta.y * aspect);
                Assert(Mathf.Abs(strip.sizeDelta.x - drawnWidth) < 0.01f &&
                       strip.sizeDelta.y == GamePowerHudView.KeyStripHeight,
                    "The R strip must span the drawn artwork's width.");
                rig.Slot.AddCharge(2);
                hud.RefreshNow();
                Assert(!hud.IsShowingFull && hud.GaugeCells.Take(2).All(cell => cell.color == hud.FilledColor &&
                           cell.sprite == hud.FilledCellSprite) &&
                       hud.GaugeCells[2].color == GamePowerHudView.EmptyCellColor,
                    "A partly charged gauge must keep the sky-blue filled cells.");
                rig.Slot.AddCharge(1);
                hud.RefreshNow();
                Assert(hud.IsShowingFull && hud.GaugeCells.Take(3).All(cell =>
                           cell.color == GamePowerHudView.FullCellColor && cell.sprite == null) &&
                       hud.KeyText.gameObject.activeSelf && hud.KeyText.text == GamePowerHudView.KeyLabel &&
                       hud.IsShowingUsable && hud.Icon.color == Color.white,
                    "A full gauge must show filled cells and the un-greyed icon with the R strip.");
            }
            finally
            {
                Time.timeScale = previousTimeScale;
                Object.DestroyImmediate(hudClone);
                Object.DestroyImmediate(floor);
                rig.Dispose();
            }
        }

        private static void ValidatePrefabAndPools()
        {
            ActivePowerPickup prefab = LoadPrefab();
            Assert(prefab.Display != null && prefab.Definition == null && string.IsNullOrEmpty(prefab.InstanceId) &&
                   !prefab.HasStoredCharge,
                "The 권능 pickup Prefab must be an empty template with a display renderer.");
            Collider2D collider = prefab.GetComponent<Collider2D>();
            Assert(collider != null && collider.isTrigger, "The 권능 pickup Prefab needs a trigger collider.");

            // Contract 23 §3, §9.3: 권능 never join the shared pools.
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            RoomGraphAssembler assembler = FindAll<RoomGraphAssembler>(scene).Single();
            Assert(assembler.SelectionRewardPool.All(item => item == null || !item.IsActivePower),
                "The selection reward pool (and the shop that shares it) must not hold a 권능.");
            ChestContentTable table = assembler.ChestContentTable;
            if (table != null)
            {
                Assert(table.Spells.Concat(table.JjangsemSpells).Concat(table.GoldenExclusiveArtifacts)
                        .All(item => item == null || !item.IsActivePower),
                    "Chest pools must not hold a 권능.");
            }
        }

        private static void ValidateGameScene()
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            PlayerMovement player = FindAll<PlayerMovement>(scene).Single();
            PlayerPowerSlot[] slots = FindAll<PlayerPowerSlot>(scene);
            Assert(slots.Length == 1 && slots[0].gameObject == player.gameObject,
                "The Game Scene must have exactly one 권능 slot, on the player.");
            RunProgress progress = FindAll<RunProgress>(scene).Single();
            Assert(slots[0].Progress == progress &&
                   AssetDatabase.GetAssetPath(slots[0].PickupPrefab) == Week27Power1Setup.PickupPrefabPath,
                "The 권능 slot must reference the scene RunProgress and the pickup Prefab.");
            PlayerPowerEffects effects = player.GetComponent<PlayerPowerEffects>();
            Assert(effects != null && effects.RoomGraph == FindAll<RoomGraphController>(scene).Single(),
                "The 권능 executor must reference the scene room graph.");

            GamePowerHudView[] huds = FindAll<GamePowerHudView>(scene);
            Assert(huds.Length == 1 && huds[0].Slot == slots[0] && huds[0].Icon != null &&
                   huds[0].KeyText != null && huds[0].KeyBacking != null &&
                   huds[0].GaugeCells.Count == Week27Power1Setup.MaximumGaugeCells &&
                   huds[0].GaugeCells.All(cell => cell != null),
                "The Game HUD must have exactly one 권능 view bound to the player slot with five gauge cells.");
            Assert(huds[0].name == Week27Power1Setup.HudPanelName && huds[0].transform.parent != null &&
                   huds[0].transform.parent.name == "ReferenceFrame",
                "The 권능 HUD must live in the game HUD reference frame.");
            TMP_FontAsset font = huds[0].KeyText.font;
            Assert(font != null && font.HasCharacters(GamePowerHudView.AllFixedText) &&
                   Week27Power1Setup.Specs.All(spec => font.HasCharacters(spec.Name)),
                "The HUD font must contain every fixed label and 권능 name glyph.");
            Assert(huds[0].GetComponentsInChildren<Graphic>(true).All(graphic => !graphic.raycastTarget),
                "The 권능 HUD must not block input.");
        }

        private sealed class TestRig : IDisposable
        {
            public GameObject Root;
            public GameObject Player;
            public RunProgress Progress;
            public PlayerPowerSlot Slot;
            public PlayerPowerEffects Effects;
            public PlayerStats Stats;
            public PlayerInventory Inventory;
            private readonly List<ItemDefinition> loaded = new();
            private GameObject floor;

            public static TestRig Create(string label, bool withUltimate = false)
            {
                TestRig rig = new() { Root = new GameObject($"Power-1 {label} Verification") };
                GameObject progressObject = new("Progress", typeof(RunProgress));
                progressObject.transform.SetParent(rig.Root.transform);
                rig.Progress = progressObject.GetComponent<RunProgress>();
                rig.Player = new GameObject("Player", typeof(Rigidbody2D), typeof(Health), typeof(PlayerSP),
                    typeof(PlayerStats), typeof(PlayerInventory));
                rig.Player.GetComponent<Rigidbody2D>().gravityScale = 0f;
                rig.Player.transform.SetParent(rig.Root.transform);
                if (withUltimate) rig.Player.AddComponent<PlayerUltimate>();
                rig.Slot = rig.Player.AddComponent<PlayerPowerSlot>();
                rig.Effects = rig.Player.GetComponent<PlayerPowerEffects>();
                rig.Stats = rig.Player.GetComponent<PlayerStats>();
                rig.Inventory = rig.Player.GetComponent<PlayerInventory>();
                Health health = rig.Player.GetComponent<Health>();
                health.EnableHealthUnits();
                InvokeLifecycle(health, "Awake");
                InvokeLifecycle(rig.Player.GetComponent<PlayerSP>(), "Awake");
                InvokeLifecycle(rig.Stats, "Awake");
                InvokeLifecycle(rig.Inventory, "Awake");
                InvokeLifecycle(rig.Effects, "Awake");
                rig.Slot.Configure(rig.Progress, null);
                InvokeLifecycle(rig.Slot, "Awake");
                rig.floor = new GameObject("Floor");
                rig.floor.transform.SetParent(rig.Root.transform);
                return rig;
            }

            // Collects the 권능, fills its gauge and uses it through the slot.
            public void Use(string itemId)
            {
                ItemDefinition power = Load(itemId);
                Slot.Configure(Progress, LoadPrefab());
                ActivePowerPickup pickup = Spawn(LoadPrefab(), floor, power, "power1-" + itemId);
                Assert(Slot.TryCollect(pickup) && Slot.HeldDefinition == power, $"The rig must hold {itemId}.");
                Slot.AddCharge(power.ActiveChargeRooms);
                PowerSlotUseResult result = Slot.TryUse();
                if (result != PowerSlotUseResult.Used)
                {
                    Effects.CanExecute(power, out string reason);
                    throw new InvalidOperationException($"{itemId} could not be used: {result} {reason}");
                }
            }

            public void Dispose() => Object.DestroyImmediate(Root);
        }

        private static Health CreateEnemy(GameObject root, string name, float maximumHealth, bool isBoss)
        {
            GameObject enemy = new(name, typeof(Rigidbody2D), typeof(Health), typeof(KnockbackReceiver));
            enemy.transform.SetParent(root.transform);
            enemy.GetComponent<Rigidbody2D>().gravityScale = 0f;
            Health health = enemy.GetComponent<Health>();
            SerializedObject serialized = new(health);
            serialized.FindProperty("maxHealth").floatValue = maximumHealth;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            InvokeLifecycle(health, "Awake");
            InvokeLifecycle(enemy.GetComponent<KnockbackReceiver>(), "Awake");
            if (isBoss) enemy.AddComponent<BossController>();
            return health;
        }

        private static void SkipHitInvulnerability(Health health)
        {
            DamageInvulnerability window = health.GetComponent<DamageInvulnerability>();
            if (window != null) window.ResetHitWindow();
        }

        private static ItemDefinition CreatePower(string itemId, int chargeRooms, int maxStacks = 1)
        {
            ItemDefinition definition = ScriptableObject.CreateInstance<ItemDefinition>();
            definition.name = itemId;
            definition.ConfigureContract(itemId, "검증용 권능", ItemKind.Active, ItemRarity.Rare, true, maxStacks,
                new ItemEffectEntry(ItemEffectType.PowerGainShield, 2f));
            definition.ConfigureActiveCharge(chargeRooms);
            return definition;
        }

        private static ItemDefinition Load(string itemId)
        {
            ItemDefinition definition = AssetDatabase.LoadAssetAtPath<ItemDefinition>($"Assets/Items/{itemId}.asset");
            Assert(definition != null, $"Run Power-1 setup first: {itemId} is missing.");
            return definition;
        }

        private static ActivePowerPickup LoadPrefab()
        {
            ActivePowerPickup prefab = AssetDatabase.LoadAssetAtPath<ActivePowerPickup>(Week27Power1Setup.PickupPrefabPath);
            Assert(prefab != null, "Run Power-1 setup first: the 권능 pickup Prefab is missing.");
            return prefab;
        }

        private static ActivePowerPickup Spawn(ActivePowerPickup prefab, GameObject floor, ItemDefinition definition,
            string instanceId)
        {
            ActivePowerPickup pickup = Object.Instantiate(prefab, floor.transform);
            pickup.Configure(definition, instanceId, ActivePowerPickup.NoStoredCharge, false);
            return pickup;
        }

        private static ActivePowerPickup[] FloorPickups(GameObject floor) => floor
            .GetComponentsInChildren<ActivePowerPickup>(true).Where(pickup => !pickup.IsCollected).ToArray();

        private static void InvokeLifecycle(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            method?.Invoke(target, null);
        }

        private static T[] FindAll<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
