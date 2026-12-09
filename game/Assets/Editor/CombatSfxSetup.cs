using System;
using System.IO;
using System.Linq;
using TrickalFanGame.Audio;
using TrickalFanGame.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TrickalFanGame.Editor
{
    // Sound-0: wires the combat sounds. The clip paths are stable keys, so
    // replacing a sound means overwriting the file at the same path and
    // running this again; nothing here names a candidate.
    public static class CombatSfxSetup
    {
        public const string ClipRoot = "Assets/Audio/SFX";

        // Sound pass 2026-11-21: cues that stay in the enum only so the numbers after them
        // do not move. They carry no clip and nothing plays them.
        public static readonly CombatSfxCue[] RetiredCues =
        {
            CombatSfxCue.SkillUpperStepLeft,
            CombatSfxCue.SkillUpperStepRight,
            CombatSfxCue.SpikeLower,
        };

        public static bool IsRetired(CombatSfxCue cue) => Array.IndexOf(RetiredCues, cue) >= 0;

        // cue, clip file, volume, minimum interval between two plays, and the
        // longest the clip may be. The length cap is per cue because it comes
        // from how often the game plays it: a sound that fires every 0.35s
        // may not run for seconds, while a one-off cast may.
        public static readonly (CombatSfxCue Cue, string File, float Volume, float Interval, float MaxSeconds)[] Cues =
        {
            (CombatSfxCue.BasicAttack, "SFX_Attack_Basic.wav", 0.25f, 0.03f, 1.5f),
            (CombatSfxCue.HitEnemy, "SFX_Hit_Punch.mp3", 0.76f, 0.05f, 1.2f),
            (CombatSfxCue.HitCritical, "SFX_Hit_Critical_Slap.mp3", 0.37f, 0.05f, 1.2f),
            // A poisoned pack ticks on the same frame, so this guard is the
            // longest of the set: one sound per tick wave, not one per enemy.
            (CombatSfxCue.EnemyTickDamage, "SFX_Enemy_Tick_Hitmarker.mp3", 0.49f, 0.12f, 1f),
            (CombatSfxCue.PlayerHurt, "SFX_Player_Hurt.wav", 0.65f, 0.1f, 1.5f),
            // The lower-grade skill read as too quiet next to the rest, so
            // its three cues sit well above the basic attack now.
            (CombatSfxCue.SkillLowerCast, "SFX_Skill_Lower_Cast.wav", 0.61f, 0.05f, 3f),
            // The four shots are 0.08s apart and the explosions land close
            // together, so these guards only drop same-frame repeats.
            (CombatSfxCue.SkillLowerShot, "SFX_Skill_Lower_Shot_Heavy.wav", 0.71f, 0.02f, 1f),
            (CombatSfxCue.SkillLowerBurst, "SFX_Skill_Lower_Burst_8Bit.mp3", 0.79f, 0.03f, 1f),
            (CombatSfxCue.SkillUpperDash, "SFX_Skill_Upper_Dash.wav", 0.49f, 0.1f, 1.5f),
            // Sound pass 2026-11-21: the running loops on a voice while the dash lasts (up
            // to ten seconds), so its length cap is only a sanity bound.
            (CombatSfxCue.SkillUpperRun, "SFX_Skill_Upper_Run.mp3", 0.7f, 0.1f, 6f),
            (CombatSfxCue.SkillUpperImpact, "SFX_Skill_Upper_Impact_Thud.mp3", 0.47f, 0.1f, 2.5f),
            // World events. Each happens once at a time, so they carry the
            // loosest guards and may run longer.
            (CombatSfxCue.BossPortal, "SFX_Boss_Portal.wav", 0.56f, 0.15f, 3f),
            (CombatSfxCue.BombExplosion, "SFX_Bomb_Explosion.wav", 0.79f, 0.06f, 3f),
            (CombatSfxCue.MuffinExplosion, "SFX_Muffin_Explosion.wav", 0.49f, 0.06f, 2f),
            // Sound pass 2026-11-21: spells, 짱셈 spells and the 권능 each have an impact of
            // their own from one family (lentikula's healing spell impacts).
            (CombatSfxCue.SpellCast, "SFX_Spell_Impact.wav", 0.83f, 0.15f, 3f),
            (CombatSfxCue.JjangsemSpellCast, "SFX_Jjangsem_Spell_Impact.wav", 0.61f, 0.15f, 3f),
            (CombatSfxCue.PowerCast, "SFX_Power_Impact.wav", 0.74f, 0.15f, 3f),
            (CombatSfxCue.SpGain, "SFX_SP_Gain.wav", 0.46f, 0.12f, 2f),
            (CombatSfxCue.Heal, "SFX_Heal.wav", 0.59f, 0.15f, 2f),
            (CombatSfxCue.DoorOpen, "SFX_Door_Open.wav", 0.7f, 0.15f, 2f),
            (CombatSfxCue.ItemDrop, "SFX_Item_Drop_Cork.mp3", 0.75f, 0.06f, 1.2f),
            // Sound-1: the 크레용사's sword. Swings and dashes come at least a
            // retarget apart, so the guard only drops same-frame repeats.
            (CombatSfxCue.BossSwordSwing, "SFX_Boss_Sword_Swing.mp3", 0.47f, 0.08f, 2f),
            // Sound pass 2026-11-21: the charged map slash is three layers: this swing, then
            // the magic burst and the clash at CrayonHeroBossPatternRuntime's
            // SlamMagicDelay and SlamClashDelay.
            (CombatSfxCue.BossSwordSlam, "SFX_Boss_Sword_Slam_Swing.mp3", 0.8f, 0.1f, 2f),
            (CombatSfxCue.BossSwordSlamMagic, "SFX_Boss_Sword_Slam_Magic.mp3", 0.6f, 0.1f, 3.5f),
            (CombatSfxCue.BossSwordSlamClash, "SFX_Boss_Sword_Slam_Clash.mp3", 0.6f, 0.1f, 2.5f),
            // The charge plays on a voice cut by the slam; the transformation
            // plays its first three seconds and fades over the last 1.5.
            (CombatSfxCue.BossCrayonCharge, "SFX_Boss_Crayon_Charge.mp3", 0.6f, 0.1f, 7.5f),
            (CombatSfxCue.BossCrayonTransform, "SFX_Boss_Crayon_Transform.mp3", 0.6f, 0.15f, 10f),
            (CombatSfxCue.BossCrayonSummon, "SFX_Boss_Crayon_Summon.mp3", 0.7f, 0.15f, 2.5f),
            (CombatSfxCue.ObstacleHit, "SFX_Obstacle_Hit.mp3", 1f, 0.05f, 1.2f),
            // A room full of enemies attacks often; keep it under the hits
            // the player lands, and fold a volley into one sound.
            (CombatSfxCue.EnemyAttack, "SFX_Enemy_Attack.mp3", 0.59f, 0.08f, 1f),
            (CombatSfxCue.EnemyDefeated, "SFX_Enemy_Defeated.mp3", 0.75f, 0.05f, 1.5f),
            // Plays once per boss, over the intro; its dark tail runs on into
            // the fight, so the cap is the clip's own length.
            (CombatSfxCue.BossIntroVs, "SFX_Boss_Intro_VS.mp3", 0.69f, 0.15f, 9f),
            // Sound-2: the 새마음금고. Pillars emerge 0.1s or more apart and
            // each is meant to be heard, so the guard stays short.
            (CombatSfxCue.VaultPillarEmerge, "SFX_Vault_Pillar_Earth.wav", 0.77f, 0.05f, 3f),
            // The whistle and the meteor wind play on voices that are cut at
            // the impact, so their length is only an upper bound.
            (CombatSfxCue.VaultJumpWhistle, "SFX_Vault_Jump_Whistle.mp3", 0.5f, 0.1f, 2.5f),
            (CombatSfxCue.VaultJumpLanding, "SFX_Vault_Jump_Landing.mp3", 0.9f, 0.1f, 2.5f),
            // Meteors land every 0.35-0.45s and overlap, so both sit lower.
            (CombatSfxCue.VaultMeteorFall, "SFX_Vault_Meteor_Fall.mp3", 0.45f, 0.1f, 2.5f),
            (CombatSfxCue.VaultMeteorImpact, "SFX_Vault_Meteor_Impact.mp3", 0.6f, 0.1f, 3.5f),
            (CombatSfxCue.BossObstacleLanding, "SFX_Boss_Obstacle_Landing.mp3", 0.85f, 0.1f, 2f),
            (CombatSfxCue.PortalAppear, "SFX_Portal_Appear.mp3", 0.9f, 0.15f, 3f),
            (CombatSfxCue.LevelUp, "SFX_Level_Up.mp3", 0.57f, 0.15f, 3f),
            (CombatSfxCue.SpellTeleport, "SFX_Spell_Teleport.wav", 0.56f, 0.15f, 2.5f),
            (CombatSfxCue.UiCancel, "SFX_UI_Cancel.wav", 1f, 0.05f, 0.5f),
            (CombatSfxCue.EnemyAppear, "SFX_Enemy_Appear.wav", 0.6f, 0.1f, 0.5f),
            // Sound-3: a held arrow key repeats every 0.09s, so the guard
            // stays below that and every step is heard.
            (CombatSfxCue.UiFocusMove, "SFX_UI_Focus_Move.wav", 0.6f, 0.03f, 0.5f),
            // A chest spills several keys and bombs that can be swept up in
            // one step; the guard folds a same-frame sweep into one sound.
            (CombatSfxCue.ItemPickup, "SFX_Item_Pickup.mp3", 0.7f, 0.05f, 2f),
            // Gold spills several coins at once; one sound per sweep.
            (CombatSfxCue.GoldPickup, "SFX_Gold_Pickup.wav", 0.7f, 0.08f, 1.5f),
            (CombatSfxCue.RoomTransition, "SFX_Room_Transition.wav", 0.7f, 0.15f, 3f),
            (CombatSfxCue.ChestOpen, "SFX_Chest_Open.mp3", 1f, 0.1f, 2f),
            // Two footfalls every 0.5s of walking: quiet, and the guard sits
            // under the 0.25s step so none is dropped.
            (CombatSfxCue.PlayerStep, "SFX_Player_Step.wav", 0.07f, 0.1f, 1f),
            // Sound pass 2026-11-21: flying beats the wings once per 0.5s walk cycle instead.
            (CombatSfxCue.PlayerWingFlap, "SFX_Player_Wing_Flap.mp3", 0.57f, 0.1f, 1f),
            // Sound pass 2026-11-21: a purchase or investment that went through in the shop.
            (CombatSfxCue.ShopPurchase, "SFX_Shop_Purchase.mp3", 0.57f, 0.1f, 2.5f),
            // The chewing plays on a voice cut when the heal ends, so its
            // length is only an upper bound.
            (CombatSfxCue.VaultEat, "SFX_Vault_Eat.mp3", 0.75f, 0.15f, 11f),
            // One per lump; lumps leave 0.08s apart, so the guard stays below that.
            (CombatSfxCue.VaultSlimeThrow, "SFX_Vault_Slime_Throw.wav", 0.8f, 0.03f, 1f),
            // One per drawn hop takeoff of the walk.
            (CombatSfxCue.VaultMove, "SFX_Vault_Move.wav", 0.73f, 0.15f, 1f),
            // Sound pass 2026-11-22 (tools/sound-mixer). The loops play on voices CombatAmbienceAudio starts and
            // stops, so their length caps are only sanity bounds. The fire and rumble loops are short seamless cuts of
            // 40-second recordings (AudioLoopCutter).
            (CombatSfxCue.JyubiMoveLoop, "SFX_Jubi_Move_Loop.mp3", 0.4f, 0.1f, 8f),
            (CombatSfxCue.AmbushMoveLoop, "SFX_Ambush_Move_Loop.wav", 0.6f, 0.1f, 7f),
            // Each walking or hopping enemy steps every CombatAmbienceAudio.EnemyStepInterval (0.35s) on its own
            // offset; the guard only folds steps landing on the same frame.
            (CombatSfxCue.EnemyStep, "SFX_Enemy_Step.mp3", 0.4f, 0.03f, 1f),
            (CombatSfxCue.AmbushEmerge, "SFX_Ambush_Emerge.mp3", 0.2f, 0.1f, 3.5f),
            // The two share one file and are kept as two cues so each can be mixed on its own.
            (CombatSfxCue.NunuringSplit, "SFX_Slime_Splatter.mp3", 0.6f, 0.1f, 1f),
            (CombatSfxCue.BossCrumbSummon, "SFX_Slime_Splatter.mp3", 0.6f, 0.15f, 1f),
            (CombatSfxCue.BossCrumbMove, "SFX_Boss_Crumb_Move.mp3", 0.89f, 0.15f, 1f),
            // The recording opens on 0.5s of silence, cut off (AudioLoopCutter) so the crumble lands with the last hit.
            (CombatSfxCue.ObstacleBreak, "SFX_Obstacle_Break.wav", 0.4f, 0.05f, 5.5f),
            (CombatSfxCue.SpikeRaise, "SFX_Spike_Raise.mp3", 0.3f, 0.1f, 1.5f),
            // Volume here is the level at CombatAmbienceAudio's near distance; the far level is its ratio of this.
            (CombatSfxCue.FireTrapLoop, "SFX_Trap_Fire_Loop.wav", 0.51f, 0.1f, 9f),
            (CombatSfxCue.PoisonGasLoop, "SFX_Poison_Gas_Loop.mp3", 0.49f, 0.1f, 6f),
            (CombatSfxCue.PoisonSwampLoop, "SFX_Poison_Swamp_Loop.mp3", 0.72f, 0.1f, 5f),
            // Defeat-6 sound (2026-11-30): the truck run-over. Each plays once per boss death, only the span
            // CrayonHeroTruckDefeatSetup.Sounds chose (the engine recording is a 13.7s acceleration of which a
            // short cut is used), so the length caps are only sanity bounds.
            (CombatSfxCue.TruckEngine, "SFX_Truck_Engine.mp3", 0.7f, 0.1f, 15f),
            (CombatSfxCue.TruckHorn, "SFX_Truck_Horn.mp3", 0.6f, 0.1f, 2.5f),
            (CombatSfxCue.TruckBrake, "SFX_Truck_Brake.mp3", 0.7f, 0.1f, 3f),
            (CombatSfxCue.TruckCrash, "SFX_Truck_Crash.mp3", 0.85f, 0.1f, 3f),
            // The engine again as the truck drives off; the same recording as TruckEngine.
            (CombatSfxCue.TruckEngineLeave, "SFX_Truck_Engine.mp3", 0.7f, 0.1f, 15f),
            (CombatSfxCue.PowerOverdrive, "SFX_Power_Overdrive.mp3", 0.65f, 0.1f, 10f),
            (CombatSfxCue.PowerSolarPlexusHit, "SFX_Power_Solar_Plexus_Hit.mp3", 0.65f, 0.1f, 10f),
            (CombatSfxCue.PowerPoppinFall, "SFX_Power_Poppin_Fall.mp3", 0.6f, 0.1f, 15f),
            (CombatSfxCue.PowerPoppinImpact, "SFX_Power_Poppin_Impact.mp3", 0.7f, 0.1f, 10f),
            (CombatSfxCue.PowerDivineStrike, "SFX_Power_Divine_Strike.mp3", 0.7f, 0.1f, 15f),
            (CombatSfxCue.PowerBlanketCast, "SFX_Power_Blanket_Cast.mp3", 0.65f, 0.1f, 10f),
            (CombatSfxCue.SkillUpperWingWind, "SFX_Skill_Upper_Wing_Wind.wav", 0.75f, 0.1f, 10.3f),
            (CombatSfxCue.ShieldAbsorb, "SFX_Shield_Absorb.mp3", 0.6f, 0.1f, 1.5f),
            // An 8-second seamless loop: a tap and a pool return jet mixed at equal loudness (docs/reference/audio-sources.md).
            (CombatSfxCue.ShashaWaterLoop, "SFX_Shasha_Water_Loop.wav", 0.5f, 0.05f, 8.5f),
            // 2026-12-06 crayon hero leaps. The landing is an 8-second blend and the tornado a 12-second loop
            // (AudioLoopCutter). The mixer's 0.31 and 0.17 were lost under the boss music in play (2026-12-06 user),
            // so the leap now sits level with the sword swing and the wind with the slam's magic layer.
            (CombatSfxCue.BossCrayonLeap, "SFX_Boss_Crayon_Leap.mp3", 0.7f, 0.1f, 2.5f),
            (CombatSfxCue.BossCrayonPlungeLand, "SFX_Boss_Crayon_Plunge_Land.wav", 1f, 0.15f, 8.5f),
            (CombatSfxCue.BossCrayonTornadoLoop, "SFX_Boss_Crayon_Tornado_Loop.wav", 0.55f, 0.1f, 12.5f),
            // 2026-12-06: a 권능 battery pickup, mixed like GoldPickup (0.9s recording supplied by the user).
            (CombatSfxCue.BatteryPickup, "SFX_Battery_Pickup.mp3", 0.7f, 0.08f, 1.5f),
            // 2026-12-07 대화창, generated by the user on ElevenLabs (blip, box pop) and Pixabay (advance), with the
            // leading silence cut. The blip's guard sets the typing rhythm: letters appear 40 a second, a blip at
            // most every 0.07s.
            (CombatSfxCue.DialogueOpen, "SFX_Dialogue_Open.wav", 0.7f, 0.1f, 1f),
            (CombatSfxCue.DialogueBlip, "SFX_Dialogue_Blip.wav", 0.45f, 0.07f, 0.5f),
            (CombatSfxCue.DialogueAdvance, "SFX_Dialogue_Advance.wav", 0.6f, 0.05f, 1f),
            // 2026-12-08: 산사모-우울's heal, loops while it heals (Pixabay #533279 by tommasomotteran, 2.5s, as supplied).
            (CombatSfxCue.SansamoHealLoop, "SFX_Sansamo_Heal_Loop.mp3", 0.5f, 0.05f, 3f),
        };

        public static string PathFor(CombatSfxCue cue)
        {
            for (int i = 0; i < Cues.Length; i++)
                if (Cues[i].Cue == cue) return $"{ClipRoot}/{Cues[i].File}";
            throw new InvalidOperationException($"No clip path is configured for {cue}.");
        }

        [MenuItem("Trickal Fan Game/Audio/Setup Combat SFX")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before Combat SFX setup.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            GameAudioController.CombatSfxEntry[] entries = BuildEntries();
            ConfigureScene(Week13FrontendSetup.ScenePath, entries, false);
            ConfigureScene(Week13FrontendSetup.GameScenePath, entries, true);
            AssetDatabase.SaveAssets();
            Debug.Log($"Combat SFX setup completed for {entries.Length} cues in both scenes.");
        }

        public static GameAudioController.CombatSfxEntry[] BuildEntries()
        {
            return Cues.Select(cue =>
            {
                string path = $"{ClipRoot}/{cue.File}";
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null)
                    throw new InvalidOperationException($"Combat SFX clip is missing or failed to import: {path}");
                ConfigureImporter(path);
                return new GameAudioController.CombatSfxEntry
                {
                    cue = cue.Cue,
                    clip = clip,
                    volume = cue.Volume,
                    minimumInterval = cue.Interval,
                };
            }).ToArray();
        }

        private static void ConfigureScene(string scenePath, GameAudioController.CombatSfxEntry[] entries,
            bool wirePlayer)
        {
            if (!File.Exists(scenePath)) throw new InvalidOperationException($"Scene is missing: {scenePath}");
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            GameAudioController controller = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<GameAudioController>(true))
                .FirstOrDefault();
            if (controller == null)
            {
                throw new InvalidOperationException(
                    $"{scenePath} has no GameAudioController. Run Setup Setting-1A Audio first.");
            }

            controller.ConfigureCombatSfx(entries);
            EditorUtility.SetDirty(controller);

            if (wirePlayer)
            {
                PlayerCombatEvents player = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<PlayerCombatEvents>(true))
                    .FirstOrDefault();
                if (player == null)
                    throw new InvalidOperationException($"{scenePath} has no player to attach PlayerCombatAudio to.");
                // Re-running must not stack a second router on the player.
                PlayerCombatAudio router = player.GetComponent<PlayerCombatAudio>();
                if (router == null) router = Undo.AddComponent<PlayerCombatAudio>(player.gameObject);
                EditorUtility.SetDirty(router);
                EditorUtility.SetDirty(player.gameObject);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
        }

        private static void ConfigureImporter(string path)
        {
            if (AssetImporter.GetAtPath(path) is not AudioImporter importer)
                throw new InvalidOperationException($"Audio importer is unavailable: {path}");
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            // Short one-shots: keep them uncompressed and resident, so a hit
            // sound never arrives a frame late.
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            settings.preloadAudioData = true;
            AudioImporterSampleSettings current = importer.defaultSampleSettings;
            if (current.loadType == settings.loadType &&
                current.compressionFormat == settings.compressionFormat &&
                current.preloadAudioData == settings.preloadAudioData &&
                !importer.forceToMono)
            {
                return;
            }

            importer.defaultSampleSettings = settings;
            importer.forceToMono = false;
            importer.SaveAndReimport();
        }
    }
}
