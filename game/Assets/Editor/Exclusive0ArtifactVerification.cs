using System;
using System.Linq;
using TMPro;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using static TrickalFanGame.Editor.ArtifactVerificationFixtures;

namespace TrickalFanGame.Editor
{
    public static class Exclusive0ArtifactVerification
    {
        private static readonly Vector2 Origin = new(-7000f, 7000f);
        private const float Start = 64f;

        [MenuItem("Trickal Fan Game/Exclusive-0/Setup and Verify Exclusive Artifacts")]
        public static void SetupAndVerifyBatch()
        {
            string staffPath = ArtifactSetupUtility.ItemPath(Exclusive0ArtifactSetup.StaffId);
            string cutterPath = ArtifactSetupUtility.ItemPath(Exclusive0ArtifactSetup.CutterId);
            string staffGuid = AssetDatabase.AssetPathToGUID(staffPath);
            string cutterGuid = AssetDatabase.AssetPathToGUID(cutterPath);
            Exclusive0ArtifactSetup.Setup();
            Exclusive0ArtifactSetup.Setup();
            Assert(!string.IsNullOrEmpty(staffGuid) && staffGuid == AssetDatabase.AssetPathToGUID(staffPath) &&
                   !string.IsNullOrEmpty(cutterGuid) && cutterGuid == AssetDatabase.AssetPathToGUID(cutterPath),
                "Running Exclusive-0 setup twice must keep the staff and cutter assets and GUIDs.");
            Verify();
        }

        // The staff and cutter contracts feed the Phase G catalog checks, the staff salvo, the cutter split and the
        // status target bonuses; the jar description is checked by Passive-4.
        [MenuItem("Trickal Fan Game/Exclusive-0/Verify Exclusive Artifacts With Regressions")]
        public static void VerifyWithRegressionsBatch()
        {
            SetupAndVerifyBatch();
            PhaseGArtifactContractVerification.Verify();
            PhaseGConditionalEffectsVerification.Verify();
            PhaseGProjectileEffectsVerification.Verify();
            Week23Artifact2Verification.Verify();
            Week23Passive4Verification.Verify();
            Pool0ItemPoolVerification.Verify();
            Debug.Log("Exclusive-0 exclusive artifact verification with regressions passed.");
        }

        [MenuItem("Trickal Fan Game/Exclusive-0/Verify Exclusive Artifacts")]
        public static void Verify()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ItemDefinition staff = LoadItem(Exclusive0ArtifactSetup.StaffId);
            ItemDefinition cutter = LoadItem(Exclusive0ArtifactSetup.CutterId);
            VerifyContracts(staff, cutter);
            VerifyStaff(staff);
            VerifyCutter(cutter);
            Debug.Log("Exclusive-0 verification passed: 에르핀의 지팡이 gives everyone attack +5%, maximum SP +1 and an 8% " +
                      "shorter high-grade cooldown, and 에르핀 alone two more lower-grade projectiles; 다야의 다이아몬드 " +
                      "커터 adds attack +8%, move speed +3% and +20% direct damage to poisoned, burning or shocked enemies.");
        }

        private static void VerifyContracts(ItemDefinition staff, ItemDefinition cutter)
        {
            Assert((int)ItemEffectType.UltimateCooldownReductionPercent == 91 &&
                   (int)ItemEffectType.DirectDamagePercentVsDebuffed == 92,
                "Exclusive-0 effect numbers must stay 91 and 92 for serialized assets.");
            Assert(staff.HasExclusiveEffects && staff.ExclusiveCharacterId == Exclusive0ArtifactSetup.ErpinId &&
                   staff.ExclusiveEffects.Count == 1 &&
                   staff.ExclusiveEffects[0].EffectType == ItemEffectType.SkillProjectileBonusAtSP &&
                   staff.ExclusiveEffects[0].IntegerAmount == 2 &&
                   staff.Effects.All(effect => effect.EffectType != ItemEffectType.SkillProjectileBonusAtSP),
                "에르핀의 지팡이 must hold its two lower-grade projectiles only as an 에르핀-exclusive effect.");
            Assert(!cutter.HasExclusiveEffects, "다야의 다이아몬드 커터 must not be character-exclusive.");
            Assert(ArtifactEffectDescription.Build(staff) == Exclusive0ArtifactSetup.StaffDescription,
                "에르핀의 지팡이 description drifted: " + ArtifactEffectDescription.Build(staff));
            Assert(ArtifactEffectDescription.Build(cutter) == Exclusive0ArtifactSetup.CutterDescription,
                "다야의 다이아몬드 커터 description drifted: " + ArtifactEffectDescription.Build(cutter));

            ItemDefinition jar = LoadItem(Exclusive0ArtifactSetup.JarId);
            Assert(ArtifactEffectDescription.Build(jar) == "기본 공격이 벽까지 뻗는 물줄기로 변경",
                "샤샤의 항아리 must read without the parenthesized note: " + ArtifactEffectDescription.Build(jar));

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            Assert(font != null && new[] { staff, cutter, jar }.All(item => font.HasCharacters(item.DisplayName +
                    ArtifactEffectDescription.PlainText(ArtifactEffectDescription.Build(item)).Replace("\n", string.Empty))),
                "The Frontend font must hold every glyph of the staff, cutter and jar names and descriptions.");

            // Exclusive effects must name their character, and only passive artifacts may carry them.
            ItemDefinition invalid = ScriptableObject.CreateInstance<ItemDefinition>();
            try
            {
                invalid.ConfigureContract("item-test-exclusive", "test", ItemRarity.Common, true, 1,
                    new ItemEffectEntry(ItemEffectType.AttackDamagePercent, 0.05f));
                invalid.ConfigureExclusive(" ", Exclusive0ArtifactSetup.StaffExclusiveEffects);
                Assert(!invalid.IsValid, "Exclusive effects without a character must be rejected.");
                invalid.ConfigureExclusive(Exclusive0ArtifactSetup.ErpinId);
                Assert(invalid.IsValid && !invalid.HasExclusiveEffects,
                    "Clearing the exclusive effects must leave a valid, non-exclusive artifact.");
            }
            finally
            {
                Object.DestroyImmediate(invalid);
            }

            Assert(!new ItemEffectEntry(ItemEffectType.UltimateCooldownReductionPercent, 1f).TryValidate(out _) &&
                   !new ItemEffectEntry(ItemEffectType.UltimateCooldownReductionPercent).TryValidate(out _) &&
                   !new ItemEffectEntry(ItemEffectType.DirectDamagePercentVsDebuffed).TryValidate(out _),
                "Cooldown reductions must lie within (0, 1) and the debuffed bonus must be positive.");
        }

        private static void VerifyStaff(ItemDefinition staff)
        {
            GameObject root = new("Exclusive-0 Staff Verification");
            try
            {
                // 에르핀: every effect, the exclusive projectiles included.
                GameObject erpin = CreatePlayer(root.transform, Origin, typeof(PlayerUltimate));
                PlayerInventory erpinInventory = erpin.GetComponent<PlayerInventory>();
                erpinInventory.ConfigureCharacter(Exclusive0ArtifactSetup.ErpinId);
                AssertStaffBase(erpin, erpinInventory, staff, "에르핀");
                PlayerStats erpinStats = erpin.GetComponent<PlayerStats>();
                Assert(erpinInventory.IsExclusiveActive(staff) && erpinStats.GetLowerGradeSkillProjectileBonus(1) == 2,
                    "에르핀 must gain two lower-grade projectiles from the staff.");

                // Another character: the shared effects only.
                GameObject other = CreatePlayer(root.transform, Origin + Vector2.right * 10f, typeof(PlayerUltimate));
                PlayerInventory otherInventory = other.GetComponent<PlayerInventory>();
                otherInventory.ConfigureCharacter("exclusive-0-other");
                AssertStaffBase(other, otherInventory, staff, "another character");
                Assert(!otherInventory.IsExclusiveActive(staff) &&
                       other.GetComponent<PlayerStats>().GetLowerGradeSkillProjectileBonus(1) == 0,
                    "A character other than 에르핀 must not gain the staff's exclusive projectiles.");

                // No RunSession in the scene (test rooms): the player body is 에르핀.
                GameObject fallback = CreatePlayer(root.transform, Origin + Vector2.left * 10f);
                PlayerInventory fallbackInventory = fallback.GetComponent<PlayerInventory>();
                Assert(fallbackInventory.CharacterId == PlayerInventory.DefaultCharacterId &&
                       PlayerInventory.DefaultCharacterId == Exclusive0ArtifactSetup.ErpinId &&
                       fallbackInventory.TryAcquire(staff) &&
                       fallback.GetComponent<PlayerStats>().GetLowerGradeSkillProjectileBonus(1) == 2,
                    "Without a RunSession the inventory must treat the player as 에르핀.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void AssertStaffBase(GameObject player, PlayerInventory inventory, ItemDefinition staff,
            string who)
        {
            PlayerStats stats = player.GetComponent<PlayerStats>();
            PlayerSP playerSP = player.GetComponent<PlayerSP>();
            PlayerUltimate ultimate = player.GetComponent<PlayerUltimate>();
            Invoke(ultimate, "Awake");
            float attack = stats.AttackDamage;
            int maxSP = playerSP.MaxSP;
            float cooldown = ultimate.Cooldown;
            Assert(inventory.TryAcquire(staff) && !inventory.TryAcquire(staff),
                $"에르핀의 지팡이 must be acquirable once by {who}.");
            Assert(Near(stats.AttackDamage, attack * 1.05f) && playerSP.MaxSP == maxSP + 1 &&
                   Near(stats.UltimateCooldownMultiplier, 0.92f) && Near(ultimate.Cooldown, cooldown * 0.92f),
                $"에르핀의 지팡이 must give {who} attack +5%, maximum SP +1 and an 8% shorter high-grade cooldown.");
        }

        private static void VerifyCutter(ItemDefinition cutter)
        {
            GameObject root = new("Exclusive-0 Cutter Verification");
            try
            {
                GameObject player = CreatePlayer(root.transform, Origin + Vector2.down * 20f);
                PlayerStats stats = player.GetComponent<PlayerStats>();
                float attack = stats.AttackDamage;
                float moveSpeed = stats.MoveSpeed;
                Assert(player.GetComponent<PlayerInventory>().TryAcquire(cutter),
                    "다야의 다이아몬드 커터 must be acquirable.");
                Assert(Near(stats.AttackDamage, attack * 1.08f) && Near(stats.MoveSpeed, moveSpeed * 1.03f) &&
                       stats.ProjectileSplitSettings.IsEnabled && stats.ProjectileSplitSettings.SplitsOnHit,
                    "다야의 다이아몬드 커터 must add attack +8% and move speed +3% and keep its split on hit.");

                Health poisoned = CreateEnemy(root.transform, Origin, 1000f);
                poisoned.gameObject.AddComponent<EnemyStatusEffects>()
                    .ApplyPoison(player, 10f, new PoisonSettings(1f, 0.1f, 4f, 1f, 3), Start);
                Health burning = CreateEnemy(root.transform, Origin + Vector2.right * 5f, 1000f);
                burning.gameObject.AddComponent<EnemyStatusEffects>()
                    .ApplyBurn(player, 10f, new BurnSettings(1f, 0.1f, 4f, 1f), Start);
                Health shocked = CreateEnemy(root.transform, Origin + Vector2.left * 5f, 1000f);
                shocked.gameObject.AddComponent<EnemyStatusEffects>().ApplyShock(new ShockSettings(1f, 0.1f, 4f, 3), Start);
                foreach (Health target in new[] { poisoned, burning, shocked })
                {
                    Assert(target.GetComponent<EnemyStatusEffects>().HasDebuff,
                        $"{target.name}: poison, burn and shock must each count as a debuff (HasDebuff).");
                    Assert(Near(Dealt(target, new DamageContext(player, DamageSourceType.PlayerProjectile, 10f)), 12f) &&
                           Near(Dealt(target, new DamageContext(player, DamageSourceType.PlayerSkillExplosion, 10f)),
                               12f) &&
                           Near(Dealt(target, new DamageContext(player, DamageSourceType.PlayerItemExplosion, 10f)),
                               12f),
                        $"Basic attacks, skills and artifact hits must deal +20% to {target.name} with a debuff.");
                    Assert(Near(Dealt(target, new DamageContext(player, DamageSourceType.PlayerStatusEffect, 10f,
                               deliveryType: DamageDeliveryType.Periodic)), 10f) &&
                           Near(Dealt(target, new DamageContext(player, DamageSourceType.PlayerBomb, 10f)), 10f),
                        "Status ticks and bombs must not gain the debuffed target bonus.");
                }

                Health plain = CreateEnemy(root.transform, Origin + Vector2.up * 5f, 1000f);
                Assert(Near(Dealt(plain, new DamageContext(player, DamageSourceType.PlayerProjectile, 10f)), 10f),
                    "An enemy without a debuff must take the plain damage.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static float Dealt(Health target, DamageContext context)
        {
            float before = target.CurrentHealth;
            target.TakeDamage(context);
            return before - target.CurrentHealth;
        }
    }
}
