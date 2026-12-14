using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TrickalFanGame.Editor
{
    // Wave-0 (docs/plans/active/42): later waves mark their spawn points for RoomController.WaveSpawnPreviewSeconds
    // before they appear, every wave of a multi-wave room announces "WAVE n/m", and the Game HUD has the banner.
    public static class Wave0Verification
    {
        [MenuItem("Trickal Fan Game/Menu/Verify Wave-0 Wave Banner and Spawn Preview")]
        public static void Verify()
        {
            Week18Obstacle2Setup.OpenGameScene();
            VerifyBanner();
            VerifyFormat();
            RoomGraphAssembler assembler = UnityEngine.Object.FindFirstObjectByType<RoomGraphAssembler>();
            Assert(assembler != null && assembler.EnemyRoster != null, "Game Scene RoomGraphAssembler is missing.");
            VerifyPreview(assembler);
            Debug.Log("Wave-0 verification passed: WAVE n/m banner in the Game HUD, the first wave spawns at once, " +
                      "later waves show amber spawn marks for 1 s, abandoning or dying cancels the incoming wave.");
        }

        public static void SetupAndVerifyBatch()
        {
            string sceneGuid = AssetDatabase.AssetPathToGUID(Week13FrontendSetup.GameScenePath);
            Wave0Setup.Setup();
            Wave0Setup.Setup();
            Assert(sceneGuid == AssetDatabase.AssetPathToGUID(Week13FrontendSetup.GameScenePath),
                "Wave-0 Setup changed the Game Scene GUID.");
            Verify();
        }

        private static void VerifyBanner()
        {
            Scene scene = SceneManager.GetActiveScene();
            GameWaveBannerView[] views = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<GameWaveBannerView>(true)).ToArray();
            Assert(views.Length == 1, $"Game Scene needs exactly one GameWaveBannerView; found {views.Length}. " +
                                      "Run Trickal Fan Game/Menu/Setup Wave-0 Wave Banner.");
            GameWaveBannerView view = views[0];
            Assert(view.name == Wave0Setup.BannerName && view.transform.parent != null &&
                   view.transform.parent.name == "ReferenceFrame",
                "The wave banner must sit directly in the Game HUD ReferenceFrame.");
            Assert(view.CanvasGroup != null && view.Label != null && view.Label.transform.IsChildOf(view.transform),
                "The wave banner lost its CanvasGroup or label.");
            Assert(view.CanvasGroup.alpha == 0f && !view.CanvasGroup.blocksRaycasts,
                "The wave banner must start hidden and never block clicks.");
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            Assert(view.Current.font == font && view.Total.font == font && font.HasCharacters(Wave0Setup.RequiredGlyphs),
                "Multi-digit fallback requires the frontend font.");
            Assert(view.Label.sprite.name == "wave-title", "Missing WAVE artwork.");
            var art = view.GetComponentsInChildren<UnityEngine.UI.Image>(true);
            Assert(art.Length == 13 && art.All(image => image.sprite != null && !image.raycastTarget),
                "Expected the banner and four non-blocking countdown layers.");
            var copy = UnityEngine.Object.Instantiate(view);
            try
            {
                var banner = (RectTransform)copy.transform;
                var rest = banner.anchoredPosition;
                for (int n = 1; n <= 9; ++n)
                {
                    copy.Show(n, n);
                    Assert(copy.NumberArt.sprite.name == "wave-current-" + n && copy.CountArt.sprite.name == "wave-total-" + n &&
                           !copy.Current.enabled && !copy.Total.enabled && copy.NumberArt.enabled && copy.CountArt.enabled,
                        "Incorrect artwork for wave " + n);
                }
                copy.Show(10, 12);
                Assert(copy.Current.enabled && copy.Total.enabled && copy.Current.text == "10" && copy.Total.text == "/12" &&
                       !copy.NumberArt.enabled && !copy.CountArt.enabled, "Multi-digit fallback failed.");
                copy.Show(2, 3);
                Assert(banner.anchoredPosition.y > 540f && copy.CanvasGroup.alpha == 1,
                    "The banner must fall in from above the frame.");
                copy.Advance(0.30f);
                Assert(banner.anchoredPosition.y > rest.y + 90f && banner.localScale.y > banner.localScale.x,
                    "Expected downward stretch during the drop.");
                copy.Advance(0.155f);
                Assert(banner.anchoredPosition.y < rest.y && banner.localScale.x > 1.7f &&
                       banner.localScale.y < 1.2f, "Expected squash on contact.");
                var rect = copy.Current.rectTransform;
                Assert(copy.NumberArt.sprite.name == "wave-current-2" && copy.CountArt.sprite.name == "wave-total-3" &&
                       Mathf.Approximately(rect.pivot.y, 0.76f) && Mathf.Approximately(rect.localScale.x, 1.34f),
                    "Wrong number, pivot or initial scale.");
                copy.Advance(0.12f);
                Assert(banner.anchoredPosition.y > rest.y + 20f, "Expected a rebound.");
                copy.Advance(0.165f);
                Assert(banner.anchoredPosition == rest && Mathf.Approximately(banner.localScale.x, 1.45f),
                    "The banner must settle at 145% without position drift.");
                Assert(Mathf.Approximately(rect.localScale.x, 1f) && Quaternion.Angle(rect.localRotation,
                    Quaternion.identity) < 0.01f, "The number must settle 340 ms after impact.");
                copy.Advance(0.1625f);
                float first = Mathf.DeltaAngle(0, rect.localEulerAngles.z);
                copy.Advance(0.325f);
                float second = Mathf.DeltaAngle(0, rect.localEulerAngles.z);
                Assert(Mathf.Abs(first + 8.20f) < 0.05f && Mathf.Abs(second - 5.52f) < 0.05f,
                    "Expected a damped 10 degree swing with a 650 ms period.");
                copy.Show(1, 2);
                Assert(copy.Countdown.alpha == 0f, "The entry banner must not count down.");
                copy.Advance(1.7f);
                Assert(Mathf.Abs(copy.CanvasGroup.alpha - 0.5f) < 0.01f, "Expected a 200 ms fade-out.");
                copy.Advance(0.11f);
                Assert(banner.anchoredPosition == rest && !copy.IsShowing && copy.CanvasGroup.alpha == 0 && rect.localScale == Vector3.one &&
                       rect.localRotation == Quaternion.identity, "Hidden banner must reset its pose.");
            }
            finally { UnityEngine.Object.DestroyImmediate(copy.gameObject); }
            Transform overlay = view.transform.parent.Find(Week13Hud3CSetup.OverlayName);
            Assert(overlay == null || overlay.GetSiblingIndex() > view.transform.GetSiblingIndex(),
                "The pause overlay must draw over the wave banner.");
        }

        private static void VerifyFormat()
        {
            Assert(GameWaveBannerView.Format(2, 3) == "WAVE 2/3", "The banner format must read WAVE 2/3.");
            Assert(Mathf.Approximately(RoomController.WaveSpawnPreviewSeconds, RoomController.WaveCountdownSeconds),
                "The spawn marks show with the countdown (2026-12-15 user decision).");
            // Steady first, then a shallow blink that speeds up near the spawn.
            float countdown = RoomController.WaveCountdownSeconds;
            Assert(Mathf.Approximately(DashedRadiusIndicator.SolidAlphaAt(0f, countdown), 1f) &&
                   Mathf.Approximately(DashedRadiusIndicator.SolidAlphaAt(
                       countdown - DashedRadiusIndicator.SolidBlinkSeconds - 0.01f, countdown), 1f),
                "Spawn marks must stay steady until the blink starts.");
            float lowest = 1f;
            for (float time = countdown - DashedRadiusIndicator.SolidBlinkSeconds; time <= countdown; time += 0.005f)
                lowest = Mathf.Min(lowest, DashedRadiusIndicator.SolidAlphaAt(time, countdown));
            Assert(lowest < 0.8f && lowest >= 1f - DashedRadiusIndicator.SolidBlinkEndDepth - 0.001f,
                "Spawn marks must blink, but only shallowly.");
        }

        private static void VerifyPreview(RoomGraphAssembler assembler)
        {
            GameObject root = new("Wave-0 Verification");
            var announced = new List<(RoomController room, int wave, int count)>();
            void Record(RoomController room, int wave, int count) => announced.Add((room, wave, count));
            RoomController.WaveAnnounced += Record;
            bool previousPreview = RoomController.PreviewWavesOutsidePlayForVerification;
            RoomController.PreviewWavesOutsidePlayForVerification = true;
            try
            {
                Health player = new GameObject("Wave-0 Player").AddComponent<Health>();
                player.transform.SetParent(root.transform);
                Transform[] points = Enumerable.Range(0, 5).Select(index =>
                {
                    Transform point = new GameObject($"Wave-0 Spawn {index + 1}").transform;
                    point.SetParent(root.transform);
                    point.position = new Vector3(index * 2f - 4f, 1f, 0f);
                    return point;
                }).ToArray();
                Assert(assembler.EnemyRoster.TryResolve(EncounterEnemyRole.Chaser, out GameObject chaser,
                    out string error), error);
                EncounterRuntimeWave[] waves =
                {
                    new(new[] { chaser, chaser }, new[] { points[0], points[1] }),
                    new(new[] { chaser, chaser, chaser }, new[] { points[2], points[3], points[4] }),
                };

                // Single-wave rooms announce nothing.
                RoomController single = CreateRoom(root.transform, "Single", new[] { waves[0] });
                single.BeginCombat(player);
                Assert(announced.Count == 0, "A one-wave room showed a wave banner.");

                RoomController room = CreateRoom(root.transform, "Two Waves", waves);
                List<GameObject> spawned = new();
                room.EnemySpawned += spawned.Add;
                room.BeginCombat(player);
                Assert(room.CurrentWaveNumber == 1 && spawned.Count == 2 && !room.IsWaveIncoming,
                    "The first wave must spawn on entry without a preview (it has the entry hold).");
                Assert(announced.Count == 1 && announced[0] == (room, 1, 2), "Entering did not announce WAVE 1/2.");

                foreach (GameObject enemy in spawned.ToArray()) Kill(enemy);
                Assert(room.IsWaveIncoming && room.IncomingWaveNumber == 2 && room.CurrentWaveNumber == 1 &&
                       room.AliveEnemyCount == 0 && spawned.Count == 2 && room.State == RoomState.Combat,
                    "Clearing the first wave must hold the second behind its preview, doors still locked.");
                Assert(announced.Count == 2 && announced[1] == (room, 2, 2),
                    "The second wave must announce WAVE 2/2 as its preview starts.");
                Assert(Mathf.Abs(room.IncomingWaveRemaining - 3.4f) < 0.001f, "Expected 400 ms drop plus three seconds.");
                var banner = UnityEngine.Object.Instantiate(UnityEngine.Object.FindFirstObjectByType<GameWaveBannerView>(),
                    root.transform);
                banner.Show(2, 2, room);
                banner.Advance(0.35f);
                Assert(banner.Countdown.alpha == 0f, "Countdown appeared before landing.");
                banner.Advance(0.25f);
                Assert(banner.Countdown.alpha == 1f && banner.Digit.sprite.name == "wave-countdown-3" &&
                       banner.Ring.fillAmount > 0.9f, "Countdown must start at 3 after landing.");
                banner.Advance(1f);
                Assert(banner.Digit.sprite.name == "wave-countdown-2" &&
                       Mathf.Abs(banner.Ring.fillAmount - 0.6f) < 0.001f, "Incorrect second tick.");
                room.TickIncomingWaveForVerification(RoomController.WaveCountdownSeconds + 0.01f);
                Assert(room.IncomingSpawnMarkers.Count == 0, "Spawn markers appeared during the drop, before the countdown.");
                room.TickIncomingWaveForVerification(RoomController.WaveCountdownSeconds);
                room.TickIncomingWaveForVerification(RoomController.WaveCountdownSeconds - 1f);
                Assert(room.IncomingSpawnMarkers.Count == 3, "The countdown must show the spawn marks once, from its start.");
                banner.Advance(1f);
                banner.Advance(0f);
                Assert(banner.Digit.sprite.name == "wave-countdown-1" &&
                       Mathf.Abs(banner.Ring.fillAmount - 0.8f / 3f) < 0.001f, "Incorrect final tick.");
                IReadOnlyList<DashedRadiusIndicator> marks = room.IncomingSpawnMarkers;
                Assert(marks.Count == 3 && marks.All(mark => mark != null && mark.name == RoomController.SpawnMarkerName &&
                           mark.Solid && mark.RingColor == RoomController.SpawnMarkerColor &&
                           mark.FillColor == RoomController.SpawnMarkerColor &&
                           Mathf.Approximately(mark.FillAlpha, RoomController.SpawnMarkerFillAlpha) &&
                           mark.Radius >= RoomController.SpawnMarkerMinimumRadius &&
                           mark.transform.IsChildOf(room.transform)),
                    "Each second-wave spawn point needs one amber spawn mark inside the room.");
                for (int index = 0; index < 3; index++)
                    Assert(Vector2.Distance(marks[index].transform.position, points[index + 2].position) < 0.001f,
                        "A spawn mark is not on its spawn point.");

                List<DashedRadiusIndicator> markObjects = marks.ToList();
                room.TickIncomingWaveForVerification(0.01f);
                Assert(spawned.Count == 2, "The second wave spawned early.");
                room.TickIncomingWaveForVerification(0f);
                banner.Advance(0.81f);
                Assert(!banner.IsShowing && banner.Countdown.alpha == 0, "Countdown remained after spawn.");
                Assert(room.CurrentWaveNumber == 2 && spawned.Count == 5 && !room.IsWaveIncoming &&
                       room.IncomingSpawnMarkers.Count == 0 && markObjects.All(mark => mark == null),
                    "The incoming wave must spawn and remove its marks.");
                foreach (GameObject enemy in spawned.Skip(2).ToArray()) Kill(enemy);
                Assert(room.State == RoomState.Cleared && announced.Count == 2,
                    "The last wave must clear the room without another banner.");

                // Leaving mid-preview (그건 내 잔상) cancels the incoming wave and its marks.
                RoomController abandoned = CreateRoom(root.transform, "Abandoned", waves);
                List<GameObject> abandonedSpawns = new();
                abandoned.EnemySpawned += abandonedSpawns.Add;
                abandoned.BeginCombat(player);
                foreach (GameObject enemy in abandonedSpawns.ToArray()) Kill(enemy);
                Assert(abandoned.IsWaveIncoming && abandoned.TryAbandonCombat() && !abandoned.IsWaveIncoming &&
                       abandoned.IncomingSpawnMarkers.Count == 0 &&
                       !abandoned.GetComponentsInChildren<DashedRadiusIndicator>().Any(),
                    "Abandoning combat must cancel the incoming wave and remove its marks.");
                Assert(!abandoned.SpawnIncomingWaveForDevelopment() && abandonedSpawns.Count == 2,
                    "A cancelled wave spawned anyway.");

                // The player falling during the preview stops it as well.
                RoomController fallen = CreateRoom(root.transform, "Fallen", waves);
                List<GameObject> fallenSpawns = new();
                fallen.EnemySpawned += fallenSpawns.Add;
                Health fallingPlayer = new GameObject("Wave-0 Falling Player").AddComponent<Health>();
                fallingPlayer.transform.SetParent(root.transform);
                fallen.BeginCombat(fallingPlayer);
                foreach (GameObject enemy in fallenSpawns.ToArray()) Kill(enemy);
                fallen.TickIncomingWaveForVerification(0.9f);
                fallingPlayer.TakeDamage(fallingPlayer.MaxHealth + 1f);
                Assert(fallingPlayer.IsDead && !fallen.IsWaveIncoming && fallen.IncomingSpawnMarkers.Count == 0 &&
                       fallenSpawns.Count == 2,
                    "The player's death must cancel the incoming wave.");
            }
            finally
            {
                RoomController.PreviewWavesOutsidePlayForVerification = previousPreview;
                RoomController.WaveAnnounced -= Record;
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static RoomController CreateRoom(Transform parent, string name, EncounterRuntimeWave[] waves)
        {
            GameObject room = new("Wave-0 " + name);
            room.transform.SetParent(parent);
            room.AddComponent<BoxCollider2D>();
            RoomController controller = room.AddComponent<RoomController>();
            controller.Configure(1, 2, null, null, Array.Empty<Transform>(), Array.Empty<DoorController>());
            controller.ConfigureEncounterWaves(waves);
            controller.BindRunState(new RoomRunState("wave-0-" + name), false);
            Assert(controller.TryValidateEncounterConfiguration(out string error), error);
            return controller;
        }

        private static void Kill(GameObject enemy)
        {
            Health health = enemy != null ? enemy.GetComponent<Health>() : null;
            Assert(health != null && !health.IsDead, "An expected enemy is missing or already dead.");
            health.TakeDamage(health.MaxHealth + health.CurrentShield + 1f);
            Assert(health.IsDead, "An enemy did not die during Wave-0 verification.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
