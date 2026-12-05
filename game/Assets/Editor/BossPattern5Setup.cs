using System;
using TrickalFanGame.Enemy;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Boss-Pattern-5 (37번 §7): the crayon hero's approach swing pattern becomes the melee combo (swing, horizontal
    // slash, thrust). Writes the combo values and binds the slash and thrust frames. The pattern itself, its ID and its
    // selection weight stay as they are, and running it again changes nothing.
    public static class BossPattern5Setup
    {
        public const string PatternId = "crayon-approach-sword-swing";
        public static readonly string[] NormalComboFrames =
        {
            "CrayonHero_HorizontalSlash_0", "CrayonHero_HorizontalSlash_1", "CrayonHero_HorizontalSlash_2",
            "CrayonHero_HorizontalSlash_3", "CrayonHero_Thrust_0", "CrayonHero_Thrust_1", "CrayonHero_Thrust_2",
            "CrayonHero_Thrust_3",
        };
        public static readonly string[] GoldenComboFrames =
        {
            "CrayonHero_Golden_HorizontalSlash_0", "CrayonHero_Golden_HorizontalSlash_1",
            "CrayonHero_Golden_HorizontalSlash_2", "CrayonHero_Golden_HorizontalSlash_3",
            "CrayonHero_Golden_Thrust_0", "CrayonHero_Golden_Thrust_1", "CrayonHero_Golden_Thrust_2",
            "CrayonHero_Golden_Thrust_3",
        };
        // Sword light sheets in Resources/CombatEffects (4 x 1, facing right).
        public static readonly string[] EffectSheets =
        {
            "crayon-horizontal-sweep-normal", "crayon-horizontal-sweep-golden",
            "crayon-dash-thrust-normal", "crayon-dash-thrust-golden",
        };

        [MenuItem("Trickal Fan Game/Beta/Setup Boss-Pattern-5 Crayon Melee Combo")]
        public static void Setup()
        {
            Sprite[] normal = BossPattern4Setup.ImportFrames(NormalComboFrames);
            Sprite[] golden = BossPattern4Setup.ImportFrames(GoldenComboFrames);
            GameObject contents = PrefabUtility.LoadPrefabContents(Week15Boss3Setup.BossPrefabPath);
            try
            {
                CrayonHeroBossPatternRuntime runtime = contents.GetComponent<CrayonHeroBossPatternRuntime>();
                BossMovementAnimator animator = contents.GetComponent<BossMovementAnimator>();
                if (runtime == null || animator == null)
                    throw new InvalidOperationException("Boss-Pattern-5: the crayon hero prefab lost its boss components.");
                runtime.ConfigureMeleeCombo(CreateSettings());
                animator.ConfigureCombo(normal, golden);
                if (PrefabUtility.SaveAsPrefabAsset(contents, Week15Boss3Setup.BossPrefabPath) == null)
                    throw new InvalidOperationException("Boss-Pattern-5: could not save the crayon hero prefab.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
            AssetDatabase.SaveAssets();
        }

        // 37번 §7 start values.
        public static CrayonMeleeComboSettings CreateSettings() => new CrayonMeleeComboSettings();
    }
}
