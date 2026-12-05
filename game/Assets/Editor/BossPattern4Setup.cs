using System;
using TrickalFanGame.Enemy;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Boss-Pattern-4 (37번 §3, §4): adds the crayon hero's leap whirlwind to the existing prefab, writes its values and
    // binds its leap and hover frames. The whirlwinds are drawn procedurally at run time (CrayonWhirlwindEffect), with
    // no textures. Other patterns and values are left alone, and running it again changes nothing.
    public static class BossPattern4Setup
    {
        public const string PatternId = "crayon-leap-whirlwind";
        public const float Recovery = 0.7f;
        public static readonly string[] NormalWhirlwindFrames =
        {
            "CrayonHero_WhirlwindLeap_0", "CrayonHero_WhirlwindLeap_1", "CrayonHero_WhirlwindLeap_2",
            "CrayonHero_WhirlwindLeap_3", "CrayonHero_WhirlwindLeap_4", "CrayonHero_WhirlwindHover_0",
            "CrayonHero_WhirlwindHover_1", "CrayonHero_WhirlwindHover_2",
        };
        // Golden v2: the wider pointed wings (docs/art-prompts/crayon-hero-golden-whirlwind-leap-v2).
        public static readonly string[] GoldenWhirlwindFrames =
        {
            "CrayonHero_Golden_WhirlwindLeapV2_0", "CrayonHero_Golden_WhirlwindLeapV2_1",
            "CrayonHero_Golden_WhirlwindLeapV2_2", "CrayonHero_Golden_WhirlwindLeapV2_3",
            "CrayonHero_Golden_WhirlwindLeapV2_4", "CrayonHero_Golden_WhirlwindHoverV2_0",
            "CrayonHero_Golden_WhirlwindHoverV2_1", "CrayonHero_Golden_WhirlwindHoverV2_2",
        };

        [MenuItem("Trickal Fan Game/Beta/Setup Boss-Pattern-4 Crayon Leap Whirlwind")]
        public static void Setup()
        {
            Sprite[] normal = ImportFrames(NormalWhirlwindFrames);
            Sprite[] golden = ImportFrames(GoldenWhirlwindFrames);
            GameObject contents = PrefabUtility.LoadPrefabContents(Week15Boss3Setup.BossPrefabPath);
            try
            {
                CrayonHeroBossPatternRuntime runtime = contents.GetComponent<CrayonHeroBossPatternRuntime>();
                BossController boss = contents.GetComponent<BossController>();
                BossMovementAnimator animator = contents.GetComponent<BossMovementAnimator>();
                if (runtime == null || boss == null || animator == null)
                    throw new InvalidOperationException("Boss-Pattern-4: the crayon hero prefab lost its boss components.");
                runtime.ConfigureWhirlwind(CreateSettings());
                animator.ConfigureWhirlwind(normal, golden);
                EnsurePattern(boss);
                if (PrefabUtility.SaveAsPrefabAsset(contents, Week15Boss3Setup.BossPrefabPath) == null)
                    throw new InvalidOperationException("Boss-Pattern-4: could not save the crayon hero prefab.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
            AssetDatabase.SaveAssets();
        }

        // 37번 §6 start values.
        public static CrayonWhirlwindSettings CreateSettings() => new CrayonWhirlwindSettings();

        public static BossPatternDefinition CreatePattern()
        {
            CrayonWhirlwindSettings settings = CreateSettings();
            return new BossPatternDefinition(PatternId, BossPatternExecution.CrayonHeroLeapWhirlwind, settings.takeoff,
                0.1f, Recovery, 0f);
        }

        // Adds the whirlwind leap after the other patterns when it is missing, and resets its timing when it is there.
        private static void EnsurePattern(BossController boss)
        {
            var serialized = new SerializedObject(boss);
            SerializedProperty property = serialized.FindProperty("patterns");
            SerializedProperty element = null;
            for (int index = 0; index < property.arraySize && element == null; index++)
            {
                SerializedProperty candidate = property.GetArrayElementAtIndex(index);
                if (candidate.FindPropertyRelative("patternId").stringValue == PatternId) element = candidate;
            }
            if (element == null)
            {
                property.arraySize++;
                element = property.GetArrayElementAtIndex(property.arraySize - 1);
            }
            BossPatternDefinition pattern = CreatePattern();
            element.FindPropertyRelative("patternId").stringValue = pattern.PatternId;
            element.FindPropertyRelative("execution").intValue = (int)pattern.Execution;
            element.FindPropertyRelative("telegraphDuration").floatValue = pattern.TelegraphDuration;
            element.FindPropertyRelative("additionalTelegraphDuration").floatValue = 0f;
            element.FindPropertyRelative("activeDuration").floatValue = pattern.ActiveDuration;
            element.FindPropertyRelative("recoveryDuration").floatValue = pattern.RecoveryDuration;
            element.FindPropertyRelative("reuseCooldown").floatValue = pattern.ReuseCooldown;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static Sprite[] ImportFrames(string[] names)
        {
            var frames = new Sprite[names.Length];
            for (int index = 0; index < names.Length; index++)
            {
                string path = $"{BossMovementAnimationSetup.Folder}/{names[index]}.png";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                    throw new InvalidOperationException("Boss-Pattern-4: missing frame " + path);
                // The other crayon hero frames' import (BossMovementAnimationSetup), with a size limit that keeps the
                // golden v2 canvas (1080 x 1140) whole so it is not shrunk.
                importer.GetSourceTextureWidthAndHeight(out int width, out int height);
                int maxSize = Mathf.Max(width, height) > 1024 ? 2048 : 1024;
                bool matches = importer.textureType == TextureImporterType.Sprite &&
                               importer.spriteImportMode == SpriteImportMode.Single &&
                               Mathf.Approximately(importer.spritePixelsPerUnit, 400f) && importer.alphaIsTransparency &&
                               !importer.mipmapEnabled && importer.npotScale == TextureImporterNPOTScale.None &&
                               importer.textureCompression == TextureImporterCompression.Uncompressed &&
                               importer.maxTextureSize == maxSize && importer.filterMode == FilterMode.Bilinear;
                if (!matches)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spritePixelsPerUnit = 400f;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.maxTextureSize = maxSize;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.SaveAndReimport();
                }
                frames[index] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (frames[index] == null) throw new InvalidOperationException("Boss-Pattern-4: could not load " + path);
            }
            return frames;
        }
    }
}
