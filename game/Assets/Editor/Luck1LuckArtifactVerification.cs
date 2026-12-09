using System;
using System.Collections.Generic;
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
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Luck-1 (docs/plans/active/34-luck-plan.md): 우이의 네잎클로버 (luck +1) and 빛바랜 꽃 (luck -1, attack +25%, attack speed +15%,
    // move speed +5%) are Epic artifacts with no stack limit. Each stack adds its luck and stats, a rebuild (롤렛의
    // 마술도구) recounts the luck from the new stacks, and every reward draw skips both until the account unlocks them.
    public static class Luck1LuckArtifactVerification
    {
        public static void SetupAndVerifyBatch()
        {
            Luck1LuckArtifactSetup.Setup();
            Luck1LuckArtifactSetup.Setup();
            Verify();
        }

        // The reward pools the artifacts join, the artifact rebuild, the luck rules, the panel and the artwork.
        public static void VerifyWithRegressionsBatch()
        {
            SetupAndVerifyBatch();
            Regression(Luck0LuckVerification.Verify);
            Regression(Pool0ItemPoolVerification.Verify);
            Regression(Week16Reward3Verification.Verify);
            Regression(Magic1RoletMagicToolVerification.Verify);
            Regression(Stack0ArtifactStackVerification.Verify);
            Regression(UserArtworkVerification.Verify);
            Regression(Week20DevPanelVerification.Verify);
            Regression(BetaVerify0ContractVerification.Verify);
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            Debug.Log("Luck-1 regression verification passed.");
        }

        private static void Regression(Action verification)
        {
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            verification();
        }

        [MenuItem("Trickal Fan Game/Item/Verify Luck-1 Luck Artifacts")]
        public static void Verify()
        {
            try
            {
                Luck.SetCurrentForTesting(null);
                ArtifactUnlocks.SetUnlockedProvider(null);
                (ItemDefinition clover, ItemDefinition flower) = ValidateAssets();
                ValidateLock(clover, flower);
                ValidateInventory(clover, flower);
            }
            finally
            {
                ArtifactUnlocks.SetUnlockedProvider(null);
                Luck.SetCurrentForTesting(null);
            }

            Debug.Log("Luck-1 verification passed: 우이의 네잎클로버 (luck +1) and 빛바랜 꽃 (luck -1, attack +25%, attack " +
                      "speed +15%, move speed +5%) are Epic treasure artifacts with no stack limit, add up per stack, " +
                      "rebuild with the artifacts and stay out of every reward draw until unlocked.");
        }

        private static (ItemDefinition Clover, ItemDefinition Flower) ValidateAssets()
        {
            Assert((int)ItemEffectType.Luck == 97, "The luck effect must keep its value 97.");
            ItemDefinition clover = Load(Luck1LuckArtifactSetup.CloverId);
            ItemDefinition flower = Load(Luck1LuckArtifactSetup.FlowerId);
            foreach ((ItemDefinition item, string name) in new[]
                     {
                         (clover, Luck1LuckArtifactSetup.CloverName), (flower, Luck1LuckArtifactSetup.FlowerName),
                     })
            {
                Assert(item.DisplayName == name && item.Kind == ItemKind.Artifact && item.Rarity == ItemRarity.Epic &&
                       item.IsActive && item.IsValid && item.MaxStacks == 0 && !item.HasExclusiveEffects &&
                       item.GetStackRule(ItemEffectType.Luck) == null,
                    $"{item.ItemId} must be a valid active Epic artifact with no stack limit or stack rule (L8).");
                Assert(item.PoolSources == ItemPoolSource.Treasure && ArtifactUnlocks.RequiresUnlock(item.ItemId),
                    $"{item.ItemId} must be a treasure artifact that needs an unlock (L10).");
                Assert(UserArtwork.Load(item.ItemId) != null, $"{item.ItemId} needs its supplied artwork.");
            }

            Assert(clover.Effects.Count == 1 && Is(clover.Effects[0], ItemEffectType.Luck, 0f, 1),
                "우이의 네잎클로버 must give luck +1 and nothing else.");
            Assert(flower.Effects.Count == 4 &&
                   Is(flower.Effects[0], ItemEffectType.AttackDamagePercent, 0.25f, 0) &&
                   Is(flower.Effects[1], ItemEffectType.AttackSpeedPercent, 0.15f, 0) &&
                   Is(flower.Effects[2], ItemEffectType.MoveSpeedPercent, 0.05f, 0) &&
                   Is(flower.Effects[3], ItemEffectType.Luck, 0f, -1),
                "빛바랜 꽃 must give attack +25%, attack speed +15%, move speed +5% and luck -1 (G1).");
            Assert(!new ItemEffectEntry(ItemEffectType.Luck).TryValidate(out _),
                "A luck effect without an amount must be invalid.");

            Assert(ArtifactEffectDescription.Build(clover) == "행운 +1" &&
                   ArtifactEffectDescription.Build(clover, 3) == "행운 +3",
                "The clover description must read 행운 +1 and add up per stack.");
            string flowerText = ArtifactEffectDescription.Build(flower);
            Assert(flowerText == "공격력 +25% · 공격속도 +15% · 이동속도 +5% · 행운 -1" &&
                   ArtifactEffectDescription.Build(flower, 2).EndsWith("행운 -2", StringComparison.Ordinal),
                "The flower description must list its stats and luck -1, adding up per stack: " + flowerText);
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            Assert(font != null && font.HasCharacters(clover.DisplayName + flower.DisplayName +
                                                      ArtifactEffectDescription.Build(clover) + flowerText),
                "The Frontend font is missing Luck-1 glyphs.");

            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            RoomGraphAssembler assembler = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<RoomGraphAssembler>(true)).Single();
            Assert(assembler.SelectionRewardPool.Contains(clover) && assembler.SelectionRewardPool.Contains(flower),
                "Both luck artifacts must be in the selection reward pool, so an unlock is all they need.");
            return (clover, flower);
        }

        private static void ValidateLock(ItemDefinition clover, ItemDefinition flower)
        {
            List<ItemDefinition> pool = new() { clover, flower, Load("item-01") };
            Assert(ArtifactUnlocks.IsLocked(clover) && ArtifactUnlocks.IsLocked(flower) &&
                   !ArtifactUnlocks.IsLocked(pool[2]),
                "Before an unlock only the luck artifacts are locked.");
            Assert(!ArtifactRewardSelector.IsEligible(clover, null) && !ArtifactRewardSelector.IsEligible(flower, null),
                "Rewards and shops must not offer a locked luck artifact.");
            for (int seed = 0; seed < 64; seed++)
            {
                foreach (ItemRewardCandidate candidate in ArtifactRewardSelector.BuildCandidates(pool, null, seed,
                             $"luck1-{seed}", null, ItemPoolSource.Treasure))
                    Assert(!candidate.IsItem || !ArtifactUnlocks.IsLocked(candidate.Definition),
                        "A reward draw offered a locked luck artifact.");
            }

            Assert(RoletMagicTool.BuildPool(pool).Count == 1,
                "롤렛의 마술도구 must not draw a locked luck artifact.");

            ArtifactUnlocks.SetUnlockedProvider(itemId => true);
            Assert(!ArtifactUnlocks.IsLocked(clover) && ArtifactRewardSelector.IsEligible(clover, null) &&
                   ArtifactRewardSelector.IsEligible(flower, null) && RoletMagicTool.BuildPool(pool).Count == 3,
                "After the unlock the luck artifacts join the draws (L10).");
            bool offered = false;
            for (int seed = 0; seed < 256 && !offered; seed++)
            {
                foreach (ItemRewardCandidate candidate in ArtifactRewardSelector.BuildCandidates(pool, null, seed,
                             $"luck1-{seed}", null, ItemPoolSource.Treasure))
                    offered |= candidate.IsItem && ArtifactUnlocks.RequiresUnlock(candidate.Definition.ItemId);
            }

            Assert(offered, "An unlocked luck artifact must be offered by a treasure draw.");
            ArtifactUnlocks.SetUnlockedProvider(null);
        }

        private static void ValidateInventory(ItemDefinition clover, ItemDefinition flower)
        {
            GameObject player = new("Luck-1 Player", typeof(Rigidbody2D), typeof(Health), typeof(PlayerSP),
                typeof(PlayerStats), typeof(PlayerInventory));
            try
            {
                player.GetComponent<Rigidbody2D>().gravityScale = 0f;
                Health health = player.GetComponent<Health>();
                health.EnableHealthUnits();
                InvokeLifecycle(health, "Awake");
                InvokeLifecycle(player.GetComponent<PlayerSP>(), "Awake");
                PlayerStats stats = player.GetComponent<PlayerStats>();
                InvokeLifecycle(stats, "Awake");
                PlayerInventory inventory = player.GetComponent<PlayerInventory>();
                InvokeLifecycle(inventory, "Awake");

                float attack = stats.AttackDamage;
                float attackSpeed = stats.AttackSpeed;
                float moveSpeed = stats.MoveSpeed;
                Assert(Luck.Current == 0 || PlayerLuck.Active != null, "The rig must start at luck 0.");

                Assert(inventory.TryAcquire(flower) && LuckOf(player) == -1 && Luck.Current == -1,
                    "빛바랜 꽃 must lower the luck the game rolls with to -1.");
                Assert(Near(stats.AttackDamage, attack * 1.25f) && Near(stats.AttackSpeed, attackSpeed * 1.15f) &&
                       Near(stats.MoveSpeed, moveSpeed * 1.05f),
                    "빛바랜 꽃 must raise attack 25%, attack speed 15% and move speed 5%.");
                Assert(inventory.TryAcquire(clover) && LuckOf(player) == 0 && Near(stats.AttackDamage, attack * 1.25f),
                    "The clover must cancel the flower's luck and leave its stats (L8).");
                Assert(inventory.TryAcquire(flower) && inventory.GetStackCount(flower.ItemId) == 2 &&
                       LuckOf(player) == -1 && Near(stats.AttackDamage, attack * 1.5f),
                    "A second flower must add its luck and stats again (no stack limit).");
                Assert(ArtifactRewardSelector.GetStackWeight(flower, 10) > 0,
                    "A luck artifact never reaches an effect cap.");

                Assert(inventory.ReplaceArtifacts(new[] { flower, flower, flower }) && LuckOf(player) == -3 &&
                       Luck.Current == -3 && Near(stats.AttackDamage, attack * 1.75f),
                    "Rebuilding into three flowers must leave luck -3 and three flowers' stats.");
                Assert(inventory.ReplaceArtifacts(new[] { clover, clover }) && LuckOf(player) == 2 &&
                       Near(stats.AttackDamage, attack) && Near(stats.MoveSpeed, moveSpeed),
                    "Rebuilding into two clovers must leave luck +2 and no flower stats.");
                Assert(inventory.ReplaceArtifacts(new[] { Load("item-01") }) && LuckOf(player) == 0,
                    "Rebuilding without a luck artifact must clear the artifact luck.");
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }

        private static int LuckOf(GameObject player) =>
            player.TryGetComponent(out PlayerLuck luck) ? luck.ArtifactLuck : 0;

        private static bool Is(ItemEffectEntry effect, ItemEffectType type, float magnitude, int amount) =>
            effect != null && effect.EffectType == type && Mathf.Approximately(effect.Magnitude, magnitude) &&
            effect.IntegerAmount == amount;

        private static bool Near(float actual, float expected) => Mathf.Abs(actual - expected) <= 0.0001f * Mathf.Max(1f, expected);

        private static ItemDefinition Load(string itemId)
        {
            ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(ArtifactSetupUtility.ItemPath(itemId));
            Assert(item != null, $"Run Luck-1 setup first: {itemId} is missing.");
            return item;
        }

        private static void InvokeLifecycle(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            method?.Invoke(target, null);
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Luck-1 verification failed: " + message);
        }
    }
}
