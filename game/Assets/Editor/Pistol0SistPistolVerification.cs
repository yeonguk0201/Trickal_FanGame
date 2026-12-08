using System;
using System.Linq;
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
    // Pistol-0 (docs/plans/active/35 §2.4): 시스트의 권총's contract, art, pool and description, the single pierce that
    // never grows, and the shot speed and critical damage that add up per stack.
    public static class Pistol0SistPistolVerification
    {
        private static readonly Vector2 Origin = new(-7700f, 7700f);

        [MenuItem("Trickal Fan Game/Items/Setup and Verify Pistol-0 Sist Pistol")]
        public static void SetupAndVerifyBatch()
        {
            Pistol0SistPistolSetup.Setup();
            string path = ArtifactSetupUtility.ItemPath(Pistol0SistPistolSetup.ItemId);
            string guid = AssetDatabase.AssetPathToGUID(path);
            Pistol0SistPistolSetup.Setup();
            Assert(!string.IsNullOrEmpty(guid) && guid == AssetDatabase.AssetPathToGUID(path),
                "Pistol-0 setup changed or lost the pistol GUID.");
            Verify();
        }

        [MenuItem("Trickal Fan Game/Items/Verify Pistol-0 Sist Pistol")]
        public static void Verify()
        {
            ItemDefinition item = LoadItem(Pistol0SistPistolSetup.ItemId);
            ValidateContract(item);
            ValidatePlacement(item);
            item = LoadItem(Pistol0SistPistolSetup.ItemId);
            ValidateStacks(item);
            Debug.Log("Pistol-0 verification passed: 시스트의 권총 is a Rare build artifact with its art; shots pierce " +
                      "one enemy (once), fly 10% faster and critical hits deal 25%p more per stack.");
        }

        [MenuItem("Trickal Fan Game/Items/Verify Pistol-0 With Regressions")]
        public static void VerifyWithRegressionsBatch()
        {
            SetupAndVerifyBatch();
            Regression(Pool0ItemPoolVerification.Verify);
            Regression(Stack0ArtifactStackVerification.Verify);
            Regression(Week21Range0Verification.Verify);
            Regression(Week16Reward2Verification.Verify);
            Regression(UserArtworkVerification.Verify);
            Regression(Week20DevPanelVerification.Verify);
            Regression(BetaVerify0ContractVerification.Verify);
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            Debug.Log("Pistol-0 regression verification passed.");
        }

        private static void Regression(Action verification)
        {
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            verification();
        }

        private static void ValidateContract(ItemDefinition item)
        {
            Assert(item.DisplayName == "시스트의 권총" && item.Kind == ItemKind.Artifact &&
                   item.Rarity == ItemRarity.Rare && item.MaxStacks == 0 && item.IsActive,
                "시스트의 권총 must be an active Rare artifact with no stack limit.");
            Assert(item.Effects.Count == 3 &&
                   item.Effects[0].EffectType == ItemEffectType.Pierce && item.Effects[0].IntegerAmount == 1 &&
                   item.Effects[1].EffectType == ItemEffectType.ProjectileSpeedPercent &&
                   Near(item.Effects[1].Magnitude, 0.1f) &&
                   item.Effects[2].EffectType == ItemEffectType.CriticalDamage &&
                   Near(item.Effects[2].Magnitude, 0.25f),
                "시스트의 권총 effects must be pierce 1, shot speed +10% and critical damage +25%p (no debuff).");
            ItemEffectStackRule pierce = item.GetStackRule(ItemEffectType.Pierce);
            Assert(pierce != null && pierce.StackLimit == 1 && !pierce.Grows && item.StackRules.Count == 1,
                "Only the pierce stops at one stack.");
            string one = ArtifactEffectDescription.PlainText(ArtifactEffectDescription.Build(item, 1));
            string two = ArtifactEffectDescription.PlainText(ArtifactEffectDescription.Build(item, 2));
            Assert(one.Contains("관통 +1") && one.Contains("탄속 +10%") && one.Contains("치명타 피해 +25%p") &&
                   two.Contains("관통 +1") && two.Contains("탄속 +20%") && two.Contains("치명타 피해 +50%p") &&
                   !one.Contains("Run") && !one.Contains("모험 동안"),
                $"Unexpected pistol description: '{one}' / '{two}'.");
            Assert(CodexStackSummary.HasName(ItemEffectType.Pierce), "The codex needs a short name for the pierce.");
            Assert(UserArtwork.Load(item.ItemId) != null, "시스트의 권총 needs its item artwork.");
        }

        private static void ValidatePlacement(ItemDefinition item)
        {
            Assert(item.PoolSources == Pool0ItemPoolSetup.ExpectedSources(item) &&
                   item.IsInPool(ItemPoolSource.Treasure) && !item.IsInPool(ItemPoolSource.Shop),
                "시스트의 권총 must be a build (treasure) artifact.");
            Week18Obstacle2Setup.OpenGameScene();
            RoomGraphAssembler assembler = LoadAssembler();
            Assert(assembler.SelectionRewardPool.Contains(item), "시스트의 권총 must be in the selection reward pool.");
        }

        private static void ValidateStacks(ItemDefinition item)
        {
            GameObject root = new("Pistol-0 Stack Verification");
            try
            {
                GameObject player = CreatePlayer(root.transform, Origin);
                PlayerStats stats = player.GetComponent<PlayerStats>();
                PlayerInventory inventory = player.GetComponent<PlayerInventory>();
                float shotSpeed = stats.ProjectileSpeedMultiplier;
                float critical = stats.CriticalDamageMultiplier;
                int pierce = stats.PierceCount;
                Assert(inventory.TryAcquire(item) && stats.PierceCount == pierce + 1 &&
                       Near(stats.ProjectileSpeedMultiplier, shotSpeed + 0.1f) &&
                       Near(stats.CriticalDamageMultiplier, critical + 0.25f),
                    "One pistol must add pierce 1, shot speed +10% and critical damage +25%p.");
                Assert(inventory.TryAcquire(item) && inventory.TryAcquire(item) && stats.PierceCount == pierce + 1 &&
                       Near(stats.ProjectileSpeedMultiplier, shotSpeed + 0.3f) &&
                       Near(stats.CriticalDamageMultiplier, critical + 0.75f) &&
                       ArtifactRewardSelector.GetStackWeight(item, 3) > 0,
                    "Three pistols must keep pierce 1 and add the shot speed and critical damage per stack.");
                Assert(inventory.ReplaceArtifacts(Enumerable.Repeat(item, 2).ToArray()) &&
                       stats.PierceCount == pierce + 1 && Near(stats.ProjectileSpeedMultiplier, shotSpeed + 0.2f) &&
                       Near(stats.CriticalDamageMultiplier, critical + 0.5f),
                    "Rebuilding two pistols must give the two-stack values.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
