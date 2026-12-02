using System;
using System.Linq;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Exclusive-0: character-exclusive artifacts. 에르핀의 지팡이 gives every character attack +5%, maximum SP +1 and a
    // high-grade cooldown 8% shorter, and 에르핀 alone two more lower-grade projectiles. 다야의 다이아몬드 커터 gains
    // attack +8%, move speed +3% and +20% direct damage against poisoned, burning or shocked enemies. The base effects
    // come from PhaseGArtifactCatalog, so its contract verification keeps matching. Re-running rewrites the same two
    // assets (GUIDs kept) and leaves their pool sources and the reward pool alone.
    public static class Exclusive0ArtifactSetup
    {
        public const string StaffId = "item-13";
        public const string CutterId = "item-11";
        public const string JarId = "artifact-shasha-jar";
        public const string ErpinId = "erpin";

        public const string StaffDescription =
            "공격력 +5% · 최대 SP +1 · 고학년 쿨타임 -8%\n<color=" +ArtifactEffectDescription.ExclusiveColor +
            ">에르핀 전용: 저학년 투사체 +2</color>";
        public const string CutterDescription =
            "공격력 +8% · 이동속도 +3% · 적을 맞히면 그 적의 상하좌우 4방향으로 분열 (분열탄 피해 50%) · " +
            "디버프 걸린 적에게 주는 직접 피해 +20%";

        // The SP threshold stays at 1: the lower-grade skill needs 1 SP to cast, so the bonus applies to every cast.
        public static ItemEffectEntry[] StaffExclusiveEffects => new[]
        {
            new ItemEffectEntry(ItemEffectType.SkillProjectileBonusAtSP, configuredHealthThreshold: 1f,
                configuredIntegerAmount: 2),
        };

        [MenuItem("Trickal Fan Game/Exclusive-0/Setup Exclusive Artifacts")]
        public static void Setup()
        {
            ArtifactSetupUtility.RequireEditMode("Exclusive-0");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Exclusive-0 Artifacts");

            ItemDefinition staff = Configure(StaffId, ErpinId, StaffExclusiveEffects);
            ItemDefinition cutter = Configure(CutterId, null);
            ArtifactSetupUtility.EnsureGlyphs("Exclusive-0", staff, cutter, ArtifactVerificationFixtures.LoadItem(JarId));

            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(group);
            Debug.Log("Exclusive-0 setup complete: 에르핀의 지팡이 and 다야의 다이아몬드 커터 use their new contracts.");
        }

        private static ItemDefinition Configure(string itemId, string exclusiveCharacterId,
            params ItemEffectEntry[] exclusiveEffects)
        {
            PhaseGArtifactSpec spec = PhaseGArtifactCatalog.All.Single(candidate => candidate.ItemId == itemId);
            ItemDefinition definition = AssetDatabase.LoadAssetAtPath<ItemDefinition>(ArtifactSetupUtility.ItemPath(itemId));
            if (definition == null)
                throw new InvalidOperationException($"Exclusive-0 updates the existing {itemId} asset, which is missing.");

            Undo.RecordObject(definition, "Configure " + itemId);
            definition.ConfigureContract(spec.ItemId, spec.DisplayName, ItemKind.Artifact, spec.Rarity, spec.IsActive,
                spec.MaxStacks, spec.Effects);
            definition.ConfigureExclusive(exclusiveCharacterId, exclusiveEffects);
            if (!definition.IsValid)
                throw new InvalidOperationException($"{itemId} is not a valid item contract.");
            EditorUtility.SetDirty(definition);
            return definition;
        }
    }
}
