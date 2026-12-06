using System;
using System.Linq;
using TrickalFanGame.Audio;
using TrickalFanGame.Enemy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TrickalFanGame.Editor
{
    // Music-1: the tracks are assigned where they are played from, and the controller routes each moment to its
    // track: rooms, a boss and its second phase, and the run's end, which nothing takes back until the next scene.
    public static class Music1Verification
    {
        [MenuItem("Trickal Fan Game/Audio/Verify Music-1 Tracks")]
        public static void Verify()
        {
            foreach (string path in Music1Setup.TrackPaths)
            {
                RequireClip(path);
                AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
                Assert(importer != null && importer.defaultSampleSettings.loadType == AudioClipLoadType.Streaming,
                    $"{path} must stream like the other BGM.");
            }

            AudioClip gameOver = RequireClip(Music1Setup.GameOverBgmPath);
            AudioClip victory = RequireClip(Music1Setup.VictoryBgmPath);
            AudioClip shop = RequireClip(Music1Setup.ShopBgmPath);
            AudioClip chapel = RequireClip(Music1Setup.ChapelBgmPath);
            ValidateScene(Week13FrontendSetup.ScenePath, gameOver, victory, shop, chapel);
            ValidateScene(Week13FrontendSetup.GameScenePath, gameOver, victory, shop, chapel);
            ValidateBosses();
            ValidateRouting(gameOver, victory, shop, chapel);
            ValidateCueTiming();
            Debug.Log("Music-1 verification passed: track assignment, room, boss phase and run-end routing.");
        }

        public static void SetupAndVerifyBatch()
        {
            Music1Setup.Setup();
            Music1Setup.Setup();
            Verify();
        }

        private static void ValidateScene(string scenePath, AudioClip gameOver, AudioClip victory, AudioClip shop,
            AudioClip chapel)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            GameAudioController[] controllers = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<GameAudioController>(true)).ToArray();
            Assert(controllers.Length == 1, $"{scenePath} must contain exactly one GameAudioController.");
            GameAudioController controller = controllers[0];
            Assert(controller.GameOverBgm == gameOver && controller.VictoryBgm == victory &&
                   controller.ShopBgm == shop && controller.ChapelBgm == chapel,
                $"{scenePath} Music-1 tracks are not assigned.");
            foreach ((string path, float volume) in Music1Setup.TrackVolumes)
                Assert(Mathf.Approximately(controller.GetMusicVolume(RequireClip(path)), volume) && volume < 1f,
                    $"{scenePath} must play {path} at {volume}.");
            Assert(controller.GetMusicVolume(RequireClip(Music1Setup.ShopBgmPath)) <
                   controller.GetMusicVolume(RequireClip(Music1Setup.ChapelBgmPath)) &&
                   controller.GetMusicVolume(RequireClip(Music1Setup.CrayonHeroBgmPath)) <
                   controller.GetMusicVolume(RequireClip(Music1Setup.CrayonHeroGoldenBgmPath)),
                $"{scenePath}: the shop track and the plain 크레용사용 track must sit under the other new tracks.");
            Assert(controller.GetMusicVolume(RequireClip(Music1Setup.BuseureogiBgmPath)) <
                   controller.GetMusicVolume(RequireClip(Music1Setup.SaemaeumVaultBgmPath)),
                $"{scenePath} must play the 부스러기 track under the other boss tracks.");
        }

        private static void ValidateBosses()
        {
            foreach ((string prefab, string music, string phaseTwo) in Music1Setup.BossTracks)
            {
                BossController boss = AssetDatabase.LoadAssetAtPath<GameObject>(prefab)?.GetComponent<BossController>();
                Assert(boss != null, $"{prefab} has no BossController.");
                Assert(boss.BossMusic == RequireClip(music), $"{prefab} ({boss.DisplayName}) has the wrong track.");
                Assert(phaseTwo == null ? boss.PhaseTwoMusic == null : boss.PhaseTwoMusic == RequireClip(phaseTwo),
                    $"{prefab} ({boss.DisplayName}) has the wrong second-phase track.");
                Assert(phaseTwo == null || boss.PhaseCount >= 2,
                    $"{prefab} has a second-phase track but only one phase.");
            }

            string[] tracks = Music1Setup.BossTracks.Select(entry => entry.Music).ToArray();
            Assert(tracks.Distinct().Count() == tracks.Length, "Each boss must have a track of its own.");
        }

        private static void ValidateRouting(AudioClip gameOver, AudioClip victory, AudioClip shop, AudioClip chapel)
        {
            AudioClip home = RequireClip(Week13Setting1ASetup.HomeBgmPath);
            AudioClip combat = RequireClip(Week13Setting1ASetup.CombatBgmPath);
            AudioClip sharedBoss = RequireClip(Week13Setting1ASetup.BossBgmPath);
            AudioClip crayon = RequireClip(Music1Setup.CrayonHeroBgmPath);
            AudioClip golden = RequireClip(Music1Setup.CrayonHeroGoldenBgmPath);
            AudioClip click = RequireClip(Week13Setting1ASetup.UiClickPath);
            GameObject root = new("Music-1 Verification");
            try
            {
                AudioSource bgm = root.AddComponent<AudioSource>();
                AudioSource sfx = root.AddComponent<AudioSource>();
                GameAudioController controller = root.AddComponent<GameAudioController>();
                controller.Configure(home, combat, click, bgm, sfx, sharedBoss);
                controller.ConfigureMusic(gameOver, victory, shop, chapel);
                controller.ApplySceneAudio(GameAudioController.GameSceneName);

                Assert(GameAudioController.ResolveRoomMusic(null, null) == GameAudioController.RoomMusicKind.Floor,
                    "An unknown room must keep the floor track.");
                foreach ((TrickalFanGame.Room.GeneratedRoomRole role, GameAudioController.RoomMusicKind expected) in new[]
                         {
                             (TrickalFanGame.Room.GeneratedRoomRole.Shop, GameAudioController.RoomMusicKind.Shop),
                             (TrickalFanGame.Room.GeneratedRoomRole.Treasure, GameAudioController.RoomMusicKind.Shop),
                             // A secret room that is not the chapel holds the 3-pick treasure reward.
                             (TrickalFanGame.Room.GeneratedRoomRole.Secret, GameAudioController.RoomMusicKind.Shop),
                             (TrickalFanGame.Room.GeneratedRoomRole.Intermediate, GameAudioController.RoomMusicKind.Floor),
                             (TrickalFanGame.Room.GeneratedRoomRole.Start, GameAudioController.RoomMusicKind.Floor),
                             (TrickalFanGame.Room.GeneratedRoomRole.Boss, GameAudioController.RoomMusicKind.Floor),
                         })
                {
                    TrickalFanGame.Room.GeneratedRoomNode node = new("F2-R2", 2, 2, role, null);
                    Assert(GameAudioController.ResolveRoomMusic(node, null) == expected,
                        $"A {role} room must play the {expected} track.");
                }
                Assert(GameAudioController.ResolveRoomMusic(new TrickalFanGame.Room.GeneratedRoomNode("F1-R3", 1, 3,
                           TrickalFanGame.Room.GeneratedRoomRole.Treasure, null), null) ==
                       GameAudioController.RoomMusicKind.Floor,
                    "The first floor's start treasure room must keep the floor track.");

                controller.ConfigureMusicVolumes(new[]
                {
                    new GameAudioController.MusicVolumeEntry { clip = shop, volume = 0.5f },
                });
                Assert(Mathf.Approximately(controller.GetMusicVolume(shop), 0.5f) &&
                       Mathf.Approximately(controller.GetMusicVolume(combat), 1f),
                    "A listed track must play at its own volume and any other at full level.");
                bgm.clip = shop;
                controller.ApplyVolumes();
                Assert(Mathf.Approximately(bgm.volume,
                           TrickalFanGame.Data.LocalSettings.MasterVolume * TrickalFanGame.Data.LocalSettings.BgmVolume *
                           controller.BgmFade * 0.5f),
                    "The track volume must multiply into the BGM volume.");
                bgm.clip = null;

                controller.SetRoomMusic(GameAudioController.RoomMusicKind.Shop);
                Assert(controller.PendingBgm == shop, "A shop or treasure room must queue the shop track.");
                controller.SetRoomMusic(GameAudioController.RoomMusicKind.Chapel);
                Assert(controller.PendingBgm == chapel, "An open chapel must queue the chapel track.");
                controller.SetRoomMusic(GameAudioController.RoomMusicKind.Floor);
                Assert(controller.PendingBgm == combat, "Any other room must queue the floor track.");

                controller.EnterBossMusic();
                controller.StartBossMusic(0f, crayon);
                Assert(controller.IsBossMusic && controller.PendingBgm == crayon, "A boss must queue its own track.");
                controller.SetRoomMusic(GameAudioController.RoomMusicKind.Shop);
                Assert(controller.PendingBgm == crayon, "A room change must not take the music from a boss.");
                controller.FollowBossPhase(golden, true, false);
                Assert(!controller.IsBgmStartPending, "Changing form must silence the first-phase track.");
                controller.FollowBossPhase(golden, false, true);
                Assert(controller.PendingBgm == golden, "The second phase must queue the second-phase track.");
                controller.FollowBossPhase(golden, false, true);
                Assert(controller.PendingBgm == golden, "Asking again must keep the second-phase track queued.");
                controller.LeaveBossMusic(0.5f, 0.5f);
                Assert(!controller.IsBossMusic && controller.PendingBgm == shop,
                    "Leaving a boss must queue the track of the room the player is in.");

                controller.EnterBossMusic();
                controller.StartBossMusic(0f);
                Assert(controller.PendingBgm == sharedBoss, "A boss without a track must queue the shared one.");

                controller.PlayRunEndMusic(false);
                Assert(controller.IsRunEndMusic && !controller.IsBossMusic && controller.PendingBgm == gameOver,
                    "A death must queue the GAME OVER track.");
                controller.PlayRunEndMusic(true);
                controller.EnterBossMusic();
                controller.StartBossMusic(0f, crayon);
                controller.SetRoomMusic(GameAudioController.RoomMusicKind.Chapel);
                Assert(controller.PendingBgm == gameOver && !controller.IsBossMusic,
                    "Nothing may take the music back from the run's end.");

                controller.ApplySceneAudio(GameAudioController.FrontendSceneName);
                Assert(!controller.IsRunEndMusic && !controller.IsBgmStartPending,
                    "The result scene must clear the run-end music.");
                controller.ApplySceneAudio(GameAudioController.GameSceneName);
                controller.PlayRunEndMusic(true, 2f);
                Assert(controller.IsRunEndMusic && controller.PendingBgm == victory,
                    "The last boss's clear must queue the VICTORY track.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // 2026-12-07: the boss track fades in under the VS cue's tail, the vault's slime throw sounds "훙 후후훙",
        // and 스피키's gold clinks like gold picked up.
        private static void ValidateCueTiming()
        {
            AudioClip vs = RequireClip(CombatSfxSetup.PathFor(CombatSfxCue.BossIntroVs));
            float delay = TrickalFanGame.Frontend.GameBossIntroView.BossMusicAfterVsSeconds;
            Assert(delay >= 2.5f && delay + GameAudioController.BossMusicFadeInSeconds <= vs.length * 0.75f,
                "The boss track must wait out the loud part of the VS cue and be up well before the cue ends.");

            float[] delays = SaemaeumVaultBossPatternRuntime.SlimeThrowSoundDelays(0.33f);
            Assert(delays.Length == 4 && Mathf.Approximately(delays[0], 0f) &&
                   Mathf.Approximately(delays[1], 0.33f) &&
                   Mathf.Approximately(delays[2] - delays[1], SaemaeumVaultBossPatternRuntime.SlimeThrowOverlapGap) &&
                   Mathf.Approximately(delays[3] - delays[2], SaemaeumVaultBossPatternRuntime.SlimeThrowOverlapGap) &&
                   SaemaeumVaultBossPatternRuntime.SlimeThrowOverlapGap < 0.33f,
                "The slime throw must play once in full, then three times overlapping.");

            int before = CombatSfx.GetRequestCount(CombatSfxCue.GoldPickup);
            TrickalFanGame.Chapel.SpeakyGift.Apply(
                new TrickalFanGame.Chapel.SpeakyGiftResult(TrickalFanGame.Chapel.SpeakyGiftKind.Gold, 3),
                null, null, null, null);
            Assert(CombatSfx.GetRequestCount(CombatSfxCue.GoldPickup) == before + 1,
                "스피키's gold gift must play the gold pickup sound.");
        }

        private static AudioClip RequireClip(string path)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) throw new InvalidOperationException($"Missing audio clip: {path}");
            return clip;
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
