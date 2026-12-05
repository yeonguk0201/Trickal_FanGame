using System;
using TrickalFanGame.Combat;
using TrickalFanGame.Enemy;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Boss-Pattern-3 (37번 §3, §5): adds the crayon hero's leap plunge to the existing prefab and binds its teleport,
    // arrival and plunge frames. Its effects are drawn procedurally at run time (CrayonPlungeImpactEffect,
    // CrayonShockwaveRingEffect), with no textures. Other patterns and values are left alone, and running it again
    // changes nothing.
    public static class BossPattern3Setup
    {
        public const string PatternId = "crayon-leap-plunge";
        public const float Takeoff = 0.3f;
        public const float Recovery = 0.8f;
        public const float AirTime = 3f;
        public const int SelectionWeight = 15;
        public static readonly string[] NormalPlungeFrames =
        {
            "CrayonHero_TeleportLeap_0", "CrayonHero_TeleportLeap_1", "CrayonHero_TeleportLeap_2",
            "CrayonHero_TeleportLeap_3", "CrayonHero_SwordPlungeArrival_0", "CrayonHero_SwordPlungeArrival_1",
            "CrayonHero_SwordPlunge_0", "CrayonHero_SwordPlunge_1", "CrayonHero_SwordPlunge_2",
        };
        // Golden v2: the arrival's second frame and the plunge were redrawn with the open wings
        // (docs/art-prompts/crayon-hero-golden-teleport-plunge-v2).
        public static readonly string[] GoldenPlungeFrames =
        {
            "CrayonHero_Golden_TeleportLeap_0", "CrayonHero_Golden_TeleportLeap_1", "CrayonHero_Golden_TeleportLeap_2",
            "CrayonHero_Golden_TeleportLeap_3", "CrayonHero_Golden_SwordPlungeArrival_0",
            "CrayonHero_Golden_SwordPlungeArrivalV2_1", "CrayonHero_Golden_SwordPlungeV2_0",
            "CrayonHero_Golden_SwordPlungeV2_1", "CrayonHero_Golden_SwordPlungeV2_2",
        };
        [MenuItem("Trickal Fan Game/Beta/Setup Boss-Pattern-3 Crayon Leap Plunge")]
        public static void Setup()
        {
            Sprite[] normal = ImportFrames(NormalPlungeFrames);
            Sprite[] golden = ImportFrames(GoldenPlungeFrames);
            GameObject contents = PrefabUtility.LoadPrefabContents(Week15Boss3Setup.BossPrefabPath);
            try
            {
                CrayonHeroBossPatternRuntime runtime = contents.GetComponent<CrayonHeroBossPatternRuntime>();
                BossController boss = contents.GetComponent<BossController>();
                BossMovementAnimator animator = contents.GetComponent<BossMovementAnimator>();
                if (runtime == null || boss == null || animator == null)
                    throw new InvalidOperationException("Boss-Pattern-3: the crayon hero prefab lost its boss components.");
                ConfigureRuntime(runtime);
                animator.ConfigurePlunge(normal, golden);
                EnsurePattern(boss);
                if (PrefabUtility.SaveAsPrefabAsset(contents, Week15Boss3Setup.BossPrefabPath) == null)
                    throw new InvalidOperationException("Boss-Pattern-3: could not save the crayon hero prefab.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
            AssetDatabase.SaveAssets();
        }

        public static BossPatternDefinition CreatePattern() => new BossPatternDefinition(PatternId,
            BossPatternExecution.CrayonHeroLeapPlunge, Takeoff, 0.1f, Recovery, 0f);

        public static void ConfigureRuntime(CrayonHeroBossPatternRuntime runtime)
        {
            runtime.ConfigurePlunge(Takeoff, AirTime, 2.2f, 2.6f, 5, 0.37f, Recovery, 0.7f,
                SelectionWeight);
            runtime.ConfigureShockwave(1.1f, 0.12f, 40f, 55f, 4, 4, 60f, 0.9f, 4.5f, 5.5f, EnemyDamageTier.Light, 0.45f, 11f);
        }

        // Adds the plunge after the other patterns when it is missing, and resets its timing when it is there.
        // Only the plunge's element is written; the other patterns keep every value.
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

        private static Sprite[] ImportFrames(string[] names)
        {
            var frames = new Sprite[names.Length];
            for (int index = 0; index < names.Length; index++)
            {
                string path = $"{BossMovementAnimationSetup.Folder}/{names[index]}.png";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                    throw new InvalidOperationException("Boss-Pattern-3: missing frame " + path);
                // The same import as the other crayon hero frames (BossMovementAnimationSetup): one canvas scale.
                bool matches = importer.textureType == TextureImporterType.Sprite &&
                               importer.spriteImportMode == SpriteImportMode.Single &&
                               Mathf.Approximately(importer.spritePixelsPerUnit, 400f) && importer.alphaIsTransparency &&
                               !importer.mipmapEnabled && importer.npotScale == TextureImporterNPOTScale.None &&
                               importer.textureCompression == TextureImporterCompression.Uncompressed &&
                               importer.maxTextureSize == 1024 && importer.filterMode == FilterMode.Bilinear;
                if (!matches)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spritePixelsPerUnit = 400f;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.maxTextureSize = 1024;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.SaveAndReimport();
                }
                frames[index] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (frames[index] == null) throw new InvalidOperationException("Boss-Pattern-3: could not load " + path);
            }
            return frames;
        }
    }
}
