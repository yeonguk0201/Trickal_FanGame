using System;
using System.IO;
using TrickalFanGame.Audio;
using TrickalFanGame.Enemy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TrickalFanGame.Editor
{
    // Music-1 (2026-12-06): the tracks the user brought for the run's end, the shop-like rooms, the chapel and each
    // boss. Setup only assigns references: the rules for when each track plays live in GameAudioController.
    public static class Music1Setup
    {
        public const string GameOverBgmPath = "Assets/Audio/BGM/BGM_GameOver.mp3";
        public const string VictoryBgmPath = "Assets/Audio/BGM/BGM_Victory.mp3";
        public const string ShopBgmPath = "Assets/Audio/BGM/BGM_Shop.mp3";
        public const string ChapelBgmPath = "Assets/Audio/BGM/BGM_Chapel.mp3";
        public const string CrayonHeroBgmPath = "Assets/Audio/BGM/BGM_Boss_CrayonHero.mp3";
        public const string CrayonHeroGoldenBgmPath = "Assets/Audio/BGM/BGM_Boss_CrayonHero_Golden.mp3";
        public const string BuseureogiBgmPath = "Assets/Audio/BGM/BGM_Boss_Buseureogi.mp3";
        public const string SaemaeumVaultBgmPath = "Assets/Audio/BGM/BGM_Boss_SaemaeumVault.mp3";

        public static readonly string[] TrackPaths =
        {
            GameOverBgmPath, VictoryBgmPath, ShopBgmPath, ChapelBgmPath,
            CrayonHeroBgmPath, CrayonHeroGoldenBgmPath, BuseureogiBgmPath, SaemaeumVaultBgmPath,
        };

        // 2026-12-07 사용자 결정: the new tracks play a little under the BGM setting; the shop track, the plain
        // 크레용사용's track and 부스러기's track (left at full level at first, then turned down) lower again.
        public const float ReducedMusicVolume = 0.8f;
        public const float ShopMusicVolume = 0.65f;
        public const float CrayonHeroMusicVolume = 0.7f;
        public const float BuseureogiMusicVolume = 0.5f;
        public static readonly (string Path, float Volume)[] TrackVolumes =
        {
            (GameOverBgmPath, ReducedMusicVolume),
            (VictoryBgmPath, ReducedMusicVolume),
            (ShopBgmPath, ShopMusicVolume),
            (ChapelBgmPath, ReducedMusicVolume),
            (CrayonHeroBgmPath, CrayonHeroMusicVolume),
            (CrayonHeroGoldenBgmPath, ReducedMusicVolume),
            (SaemaeumVaultBgmPath, ReducedMusicVolume),
            (BuseureogiBgmPath, BuseureogiMusicVolume),
        };

        // Boss prefab, its track, its second-phase track (null keeps the first).
        public static readonly (string Prefab, string Music, string PhaseTwo)[] BossTracks =
        {
            (Week15Boss0Setup.BossPrefabPath, BuseureogiBgmPath, null),
            (Week15Boss2Setup.BossPrefabPath, SaemaeumVaultBgmPath, null),
            (Week15Boss3Setup.BossPrefabPath, CrayonHeroBgmPath, CrayonHeroGoldenBgmPath),
        };

        [MenuItem("Trickal Fan Game/Audio/Setup Music-1 Tracks")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before Music-1 setup.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            foreach (string path in TrackPaths) ConfigureImporter(path);
            AudioClip gameOver = RequireClip(GameOverBgmPath);
            AudioClip victory = RequireClip(VictoryBgmPath);
            AudioClip shop = RequireClip(ShopBgmPath);
            AudioClip chapel = RequireClip(ChapelBgmPath);

            foreach ((string prefab, string music, string phaseTwo) in BossTracks)
                ConfigureBoss(prefab, RequireClip(music), phaseTwo != null ? RequireClip(phaseTwo) : null);

            GameAudioController.MusicVolumeEntry[] volumes = new GameAudioController.MusicVolumeEntry[TrackVolumes.Length];
            for (int i = 0; i < volumes.Length; i++)
                volumes[i] = new GameAudioController.MusicVolumeEntry
                {
                    clip = RequireClip(TrackVolumes[i].Path),
                    volume = TrackVolumes[i].Volume,
                };
            ConfigureScene(Week13FrontendSetup.ScenePath, gameOver, victory, shop, chapel, volumes);
            ConfigureScene(Week13FrontendSetup.GameScenePath, gameOver, victory, shop, chapel, volumes);
            AssetDatabase.SaveAssets();
            Debug.Log("Music-1 setup completed: run-end, shop, chapel and boss tracks assigned.");
        }

        private static void ConfigureBoss(string prefabPath, AudioClip music, AudioClip phaseTwo)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                BossController boss = contents.GetComponent<BossController>();
                if (boss == null) throw new InvalidOperationException($"{prefabPath} has no BossController.");
                if (boss.BossMusic == music && boss.PhaseTwoMusic == phaseTwo) return;
                boss.ConfigureMusic(music, phaseTwo);
                if (PrefabUtility.SaveAsPrefabAsset(contents, prefabPath) == null)
                    throw new InvalidOperationException($"Could not save {prefabPath}.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void ConfigureScene(string scenePath, AudioClip gameOver, AudioClip victory, AudioClip shop,
            AudioClip chapel, GameAudioController.MusicVolumeEntry[] volumes)
        {
            if (!File.Exists(scenePath)) throw new InvalidOperationException($"Scene is missing: {scenePath}");
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            GameAudioController controller = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == Week13Setting1ASetup.AudioRootName)
                    controller = root.GetComponent<GameAudioController>();
            if (controller == null)
                throw new InvalidOperationException(
                    $"{scenePath} has no {Week13Setting1ASetup.AudioRootName}. Run Setting-1A audio setup first.");

            if (controller.GameOverBgm == gameOver && controller.VictoryBgm == victory && controller.ShopBgm == shop &&
                controller.ChapelBgm == chapel && SameVolumes(controller.MusicVolumes, volumes))
                return;
            Undo.RecordObject(controller, "Assign Music-1 tracks");
            controller.ConfigureMusic(gameOver, victory, shop, chapel);
            controller.ConfigureMusicVolumes(volumes);
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
        }

        private static bool SameVolumes(System.Collections.Generic.IReadOnlyList<GameAudioController.MusicVolumeEntry> current,
            GameAudioController.MusicVolumeEntry[] wanted)
        {
            if (current == null || current.Count != wanted.Length) return false;
            for (int i = 0; i < wanted.Length; i++)
                if (current[i].clip != wanted[i].clip || !Mathf.Approximately(current[i].volume, wanted[i].volume))
                    return false;
            return true;
        }

        private static AudioClip RequireClip(string path)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) throw new InvalidOperationException($"Audio clip is missing or failed to import: {path}");
            return clip;
        }

        // Long music streams like the other BGM.
        private static void ConfigureImporter(string path)
        {
            if (AssetImporter.GetAtPath(path) is not AudioImporter importer)
                throw new InvalidOperationException($"Audio importer is unavailable: {path}");
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            if (settings.loadType == AudioClipLoadType.Streaming &&
                settings.compressionFormat == AudioCompressionFormat.Vorbis && !settings.preloadAudioData &&
                !importer.forceToMono)
                return;
            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.preloadAudioData = false;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = false;
            importer.SaveAndReimport();
        }
    }
}
