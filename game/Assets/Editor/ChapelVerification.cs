using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using TrickalFanGame.Audio;
using TrickalFanGame.Chapel;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TrickalFanGame.Editor
{
    // Chapel-1: about 15% of secret rooms become the 교단 (never the 골디 shop) without changing the floor, and a
    // quarter of those hold 스피키 imitating 네르. Talking to 네르 shows her lines in the
    // dialogue box and then a 3택1 of artifacts, once per Run; 스피키 gives a consumable or plays a prank, once.
    // Attacking 네르 costs two hearts, moves the player out and seals that chapel for the Run, and later chapels are
    // plain secret rooms; attacking 스피키 only makes her complain. Passive damage never counts as an attack.
    public static class ChapelVerification
    {
        private const int SeedCount = 1000;
        private const int SearchLimit = 6000;

        public static void SetupAndVerifyBatch()
        {
            ChapelSetup.Setup();
            Verify();
        }

        // Also re-runs the secret room, the 골디 shop and the development panel checks.
        public static void VerifyWithRegressionsBatch()
        {
            Verify();
            Week20Special3Verification.Verify();
            Week23Shop1Verification.Verify();
            Week26Spell6Verification.Verify();
            Week20DevPanelVerification.Verify();
            ShopDecorVerification.Verify();
            UserArtworkVerification.Verify();
            GroundShadowVerification.Verify();
            Debug.Log("Chapel-1 regression verification passed.");
        }

        [MenuItem("Trickal Fan Game/Chapel/Verify Chapel-1 Chapel")]
        public static void Verify()
        {
            ValidateContract();
            ValidateAssets();
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            RoomGraphAssembler assembler = FindAll<RoomGraphAssembler>(scene).Single();
            ValidateScene(assembler);
            try
            {
                Seeds seeds = ValidateGeneration(assembler.Generator);
                PreparePlayer(assembler);
                ValidateNere(assembler, seeds.Nere);
                ValidateSpeaky(assembler, seeds.Speaky);
                ValidateExpulsion(assembler, seeds.Expulsion);
            }
            finally
            {
                // The runtime checks build floors in the Game Scene; discard them without saving.
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }

            Debug.Log("Chapel-1 verification passed: chapels roll from secret rooms without changing floors, 네르 talks " +
                      "and offers one artifact 3택1, 스피키 gives one gift or prank, attacking 네르 costs two hearts and " +
                      "seals the chapel for the Run, and passive damage is not an attack.");
        }

        private static void ValidateContract()
        {
            Assert(FloorGenerator.ChapelPercent == 15 && FloorGenerator.SpeakyChapelPercent == 25 &&
                   ChapelKeeper.ExpulsionHearts == 2,
                "Chapel-1 (2026-11-30): 15% chapels, 25% of them 스피키, two hearts for attacking 네르.");
            Assert(SpeakyGift.TotalWeight == 100 &&
                   SpeakyGift.WeightOf(SpeakyGiftKind.Gold) + SpeakyGift.WeightOf(SpeakyGiftKind.Bomb) +
                   SpeakyGift.WeightOf(SpeakyGiftKind.Key) == 60,
                "스피키 gives a consumable 60% of the time and plays a prank 40%.");
            Assert(ChapelKeeper.IsAimedPlayerDamage(DamageSourceType.PlayerAttack) &&
                   ChapelKeeper.IsAimedPlayerDamage(DamageSourceType.PlayerProjectile) &&
                   ChapelKeeper.IsAimedPlayerDamage(DamageSourceType.PlayerBomb) &&
                   !ChapelKeeper.IsAimedPlayerDamage(DamageSourceType.PlayerItemLightning) &&
                   !ChapelKeeper.IsAimedPlayerDamage(DamageSourceType.PlayerDamageAura) &&
                   !ChapelKeeper.IsAimedPlayerDamage(DamageSourceType.PlayerStatusEffect) &&
                   !ChapelKeeper.IsAimedPlayerDamage(DamageSourceType.PlayerSpell) &&
                   !ChapelKeeper.IsAimedPlayerDamage(DamageSourceType.Environment),
                "Only hits the player aims count as attacking the keeper.");

            // Pranks never take the last heart, fall to another prank, then to a gift.
            for (int seed = 0; seed < 400; seed++)
            {
                SpeakyGiftResult poor = SpeakyGift.Roll(seed, 2f, 2f, 0, 0);
                Assert(!poor.IsPrank && poor.Amount > 0, $"Seed {seed}: with nothing to take, 스피키 must give a gift.");
                SpeakyGiftResult rich = SpeakyGift.Roll(seed, 6f, 2f, 3, 10);
                Assert(rich.Amount > 0 && (rich.Kind != SpeakyGiftKind.LoseHeart || rich.Amount == 2) &&
                       (rich.Kind != SpeakyGiftKind.LoseGold || rich.Amount == SpeakyGift.PrankGold),
                    $"Seed {seed}: a prank takes one heart or {SpeakyGift.PrankGold} gold.");
                SpeakyGiftResult half = SpeakyGift.Roll(seed, 3f, 2f, 0, 0);
                Assert(half.Kind != SpeakyGiftKind.LoseHeart || half.Amount == 1,
                    $"Seed {seed}: at one and a half hearts the prank leaves exactly one heart.");
            }

            Assert(SpeakyGift.Seed(7, "f1-r9") == SpeakyGift.Seed(7, "f1-r9") &&
                   SpeakyGift.Seed(7, "f1-r9") != SpeakyGift.Seed(8, "f1-r9"),
                "스피키's roll must be fixed per Run and room.");
        }

        private static void ValidateAssets()
        {
            ChapelDefinition definition = AssetDatabase.LoadAssetAtPath<ChapelDefinition>(ChapelSetup.DefinitionPath);
            Assert(definition != null && definition.TryValidate(out _), "Run Chapel-1 setup: the definition is missing.");
            Assert(definition.SideInset > 0f && definition.KeeperPosition == ChapelSetup.KeeperPosition,
                "The chapel keeps the setup's side inset and keeper position.");
            foreach (string key in ChapelSetup.KeeperArtworkKeys)
                Assert(UserArtwork.Load(key) != null, "Missing chapel keeper artwork: " + key);

            ChapelKeeper keeper = definition.RoomPrefab.Keeper;
            Health health = keeper.GetComponent<Health>();
            Transform hurtbox = keeper.transform.Find(ChapelKeeper.HurtboxObjectName);
            Transform body = keeper.transform.Find(ChapelKeeper.BodyObjectName);
            Assert(keeper.gameObject.layer == LayerMask.NameToLayer("Pickup") && health != null &&
                   health.MaxHealth >= 100000f && !health.UsesHealthUnits,
                "The keeper's root takes hits for her hurtbox but is not an enemy target itself.");
            Assert(hurtbox != null && hurtbox.gameObject.layer == LayerMask.NameToLayer("Enemy") &&
                   hurtbox.GetComponent<Collider2D>()?.isTrigger == true && hurtbox.GetComponent<Health>() == null,
                "The keeper's hurtbox must be an Enemy-layer trigger that reports to her root Health.");
            Assert(body != null && body.gameObject.layer == LayerMask.NameToLayer("Environment") &&
                   body.GetComponent<Collider2D>()?.isTrigger == false,
                "The keeper must have a solid body the player walks around.");
            Assert(keeper.Portrait != null && keeper.Prompt != null && keeper.SpeechBubble != null &&
                   keeper.Prompt.text == ChapelScript.TalkPrompt,
                "The keeper needs her portrait, talk prompt and speech bubble.");

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            Assert(font != null && font.HasCharacters(ChapelSetup.RequiredGlyphs()),
                "Run Chapel-1 setup again: the Frontend font is missing a chapel glyph.");
        }

        private static void ValidateScene(RoomGraphAssembler assembler)
        {
            GameDialogueView view = assembler.DialogueView;
            Assert(assembler.ChapelDefinition != null &&
                   assembler.ChapelDefinition == AssetDatabase.LoadAssetAtPath<ChapelDefinition>(ChapelSetup.DefinitionPath),
                "Run Chapel-1 setup: the room assembler must use the chapel definition.");
            Assert(view != null && view.CanvasGroup != null && view.Portrait != null && view.NameText != null &&
                   view.LineText != null && view.NextIndicator != null && view.PlayerActionState != null &&
                   view.CanvasGroup.alpha == 0f && !view.CanvasGroup.blocksRaycasts,
                "Run Chapel-1 setup: the dialogue box must be connected and saved hidden.");
        }

        private readonly struct Seeds
        {
            public Seeds(int nere, int speaky, int expulsion)
            {
                Nere = nere;
                Speaky = speaky;
                Expulsion = expulsion;
            }

            public int Nere { get; }
            public int Speaky { get; }
            public int Expulsion { get; }
        }

        private static Seeds ValidateGeneration(FloorGenerator generator)
        {
            int secrets = 0, chapels = 0, speakies = 0;
            int nereSeed = 0, speakySeed = 0, expulsionSeed = 0;
            for (int seed = 1; seed <= SearchLimit; seed++)
            {
                Assert(generator.TryGenerateForSeed(seed, out GeneratedFloorGraph first, out string error), error);
                if (seed <= SeedCount)
                {
                    Assert(generator.TryGenerateForSeed(seed, out GeneratedFloorGraph repeated, out error), error);
                    foreach (GeneratedFloor floor in first.Floors)
                    {
                        GeneratedFloor again = repeated.FindFloor(floor.FloorNumber);
                        Assert(floor.Nodes.Select(node => (node.IsChapel, node.ChapelKeeper))
                                .SequenceEqual(again.Nodes.Select(node => (node.IsChapel, node.ChapelKeeper))),
                            $"Seed {seed} floor {floor.FloorNumber} must reproduce its chapel.");
                        foreach (GeneratedRoomNode node in floor.Nodes)
                        {
                            if (node.Role == GeneratedRoomRole.Secret) secrets++;
                            if (!node.IsChapel) continue;
                            chapels++;
                            if (node.ChapelKeeper == ChapelKeeperKind.Speaky) speakies++;
                            Assert(node.Role == GeneratedRoomRole.Secret && !node.IsGoldiShop &&
                                   node.RoomType == RoomType.Reward && !node.RequiresKey && node.Encounter == null &&
                                   node.DirectionalConnections.Count > 0 &&
                                   node.DirectionalConnections.All(connection => connection.IsSecret),
                                $"Seed {seed} room {node.RoomId}: the chapel must be an ordinary secret room.");
                        }
                    }
                }

                GeneratedRoomNode firstChapel = first.FindFloor(1).Nodes.FirstOrDefault(node => node.IsChapel);
                if (firstChapel == null) continue;
                if (firstChapel.ChapelKeeper == ChapelKeeperKind.Speaky)
                {
                    if (speakySeed == 0) speakySeed = seed;
                    continue;
                }

                if (nereSeed == 0) nereSeed = seed;
                if (expulsionSeed == 0 && first.Floors.Any(floor => floor.FloorNumber > 1 &&
                                                                    floor.Nodes.Any(node => node.IsChapel)))
                    expulsionSeed = seed;
                if (seed > SeedCount && speakySeed > 0 && expulsionSeed > 0) break;
            }

            float chapelRatio = secrets == 0 ? 0f : chapels / (float)secrets;
            float speakyRatio = chapels == 0 ? 0f : speakies / (float)chapels;
            Assert(chapelRatio >= 0.10f && chapelRatio <= 0.20f,
                $"About 15% of secret rooms should be chapels; observed {chapelRatio:P1} of {secrets}.");
            Assert(speakyRatio >= 0.12f && speakyRatio <= 0.38f,
                $"About 25% of chapels should hold 스피키; observed {speakyRatio:P1} of {chapels}.");
            Assert(nereSeed > 0 && speakySeed > 0 && expulsionSeed > 0,
                "Seeds must include floor-1 네르 and 스피키 chapels and a 네르 chapel with a later chapel.");
            Debug.Log($"Chapel-1 generation: {chapels}/{secrets} secret rooms ({chapelRatio:P1}) are " +
                      $"chapels, {speakies} ({speakyRatio:P1}) with 스피키. Seeds: 네르 {nereSeed}, 스피키 {speakySeed}, " +
                      $"expulsion {expulsionSeed}.");
            return new Seeds(nereSeed, speakySeed, expulsionSeed);
        }

        private static void PreparePlayer(RoomGraphAssembler assembler)
        {
            GameObject player = assembler.Graph.Player.gameObject;
            InvokeLifecycle(player.GetComponent<Health>(), "Awake");
            InvokeLifecycle(player.GetComponent<PlayerStats>(), "Awake");
            InvokeLifecycle(player.GetComponent<PlayerInventory>(), "Awake");
            InvokeLifecycle(assembler.DialogueView, "OnEnable");
        }

        private static (GeneratedRoomNode Node, RoomPrefab Room, ChapelRoom Chapel) BuildChapel(
            RoomGraphAssembler assembler, int seed)
        {
            RunProgress progress = assembler.Progress;
            progress.ResetProgress();
            assembler.Graph.Player.GetComponent<Health>().ResetHealth();
            // 네르's 3택1 draws from the Run seed, like every reward selection; the scene keeps one for all checks.
            Assert(progress.HasRunSeed || progress.TryInitializeRunSeed(seed, out _), "The Run seed must initialize.");
            Assert(assembler.TryApplyGeneratedGraphForVerification(seed, out string error), error);
            GeneratedRoomNode node = assembler.GeneratedGraph.FindFloor(1).Nodes.Single(candidate => candidate.IsChapel);
            RoomPrefab room = FindRuntimeRoom(assembler, node.RoomId);
            ChapelRoom chapel = room.GetComponentInChildren<ChapelRoom>(true);
            Assert(chapel != null && chapel.Keeper != null && chapel.KeeperKind == node.ChapelKeeper &&
                   chapel.Keeper.Portrait.sprite == UserArtwork.Load(ChapelScript.ArtworkKey(node.ChapelKeeper)),
                $"Seed {seed}: the chapel must be built with its keeper's artwork.");
            Assert(room.Controller.State == RoomState.Cleared &&
                   (room.RewardRoom == null || !room.RewardRoom.gameObject.activeSelf),
                "The chapel is a safe room without the treasure-style reward.");
            Assert(chapel.Decor != null && chapel.Decor.MapRenderer != null && chapel.Decor.MapRenderer.enabled &&
                   room.Node.ContentRoot.GetComponentsInChildren<SpriteRenderer>(true)
                       .Where(renderer => renderer.gameObject.name.StartsWith("Fairy Village", StringComparison.Ordinal))
                       .All(renderer => !renderer.enabled),
                "The chapel map must replace the village art.");
            Assert(node.DirectionalConnections.All(connection => room.FindSlot(connection.Direction).Seal.activeSelf),
                "The chapel's hidden passages must start sealed like any secret room's.");
            AssertDoorArt(chapel, room);
            Assert(!assembler.CanHoldGoldiShop(node, out _), "골디의 초대장 must not turn the chapel into the Goldi shop.");
            Assert(assembler.Graph.TryReplaceFloor(assembler.Graph.Nodes.ToArray(), room.Node, assembler.Graph.Player,
                out error), error);
            return (node, room, chapel);
        }

        private static void ValidateNere(RoomGraphAssembler assembler, int seed)
        {
            (GeneratedRoomNode node, RoomPrefab room, ChapelRoom chapel) = BuildChapel(assembler, seed);
            RunProgress progress = assembler.Progress;
            GameDialogueView dialogue = assembler.DialogueView;
            ItemRewardSelectionSession session = assembler.RewardSelectionSession;
            GameObject player = assembler.Graph.Player.gameObject;
            PlayerActionState actionState = player.GetComponent<PlayerActionState>();
            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            ChapelKeeper keeper = chapel.Keeper;

            keeper.SetPlayerPresence(true, player.GetComponent<Health>(), actionState);
            Assert(keeper.SpeechBubble.IsShown && keeper.SpeechBubble.Line == ChapelScript.NereGreeting &&
                   keeper.Prompt.gameObject.activeSelf, "네르 must greet the player and show the talk prompt.");
            int opens = CombatSfx.GetRequestCount(CombatSfxCue.DialogueOpen);
            int advances = CombatSfx.GetRequestCount(CombatSfxCue.DialogueAdvance);
            Assert(keeper.TryTalk() && dialogue.IsOpen && dialogue.LineCount == ChapelScript.NereIntro.Length &&
                   dialogue.CurrentSpeaker == ChapelScript.NereName && dialogue.NameText.text == ChapelScript.NereName &&
                   dialogue.Portrait.sprite == UserArtwork.Load(ChapelScript.NereDialogueArtworkKey) &&
                   dialogue.CanvasGroup.alpha == 1f && actionState.IsDialogueBlocked && !actionState.CanBasicAttack &&
                   GameDialogueView.AnyBlocksPause && !keeper.SpeechBubble.IsShown,
                "E at 네르 must open her lines in the dialogue box, stop the player and keep the pause menu closed.");
            Assert(dialogue.LineText.maxVisibleCharacters == 0 && dialogue.Advance() && dialogue.IsLineFullyShown &&
                   dialogue.LineIndex == 0 && dialogue.NextIndicator.activeSelf,
                "A line appears letter by letter, and advancing first shows the whole line.");
            // 2026-12-07 대화창 sounds: a pop as the box opens, one as each line is passed, none for the skip.
            Assert(CombatSfx.GetRequestCount(CombatSfxCue.DialogueOpen) == opens + 1 &&
                   CombatSfx.GetRequestCount(CombatSfxCue.DialogueAdvance) == advances,
                "Opening the box must pop once, and showing the whole line must stay silent.");
            Assert(GameDialogueView.RevealsSpokenLetter("안녕, 에르핀!", 2, 4) == false &&
                   GameDialogueView.RevealsSpokenLetter("안녕, 에르핀!", 3, 5) &&
                   !GameDialogueView.RevealsSpokenLetter("...!", 0, 4),
                "Letters blip as they appear; spaces and punctuation stay silent.");
            int lineCount = dialogue.LineCount;
            FinishDialogue(dialogue);
            Assert(CombatSfx.GetRequestCount(CombatSfxCue.DialogueAdvance) == advances + lineCount,
                "Moving to each next line and closing the box must play the advance sound.");
            Assert(!actionState.IsDialogueBlocked && dialogue.CanvasGroup.alpha == 0f && !session.IsOpen,
                "Closing the box frees the player; the 3택1 waits one frame.");
            RunPending(keeper);
            Assert(session.IsOpen && session.State.RewardId == chapel.RewardId &&
                   session.Candidates.Count == 3 && session.Candidates.All(candidate =>
                       candidate.IsItem && candidate.Definition.Kind == ItemKind.Artifact),
                "네르's lines must end in a 3택1 of artifacts.");

            // Leaving the 3택1 open and talking again goes straight back to it.
            Assert(session.TryCancel(), "The 3택1 can be closed.");
            ResetDialogueFrame(dialogue);
            Assert(keeper.TryTalk() && dialogue.LineCount == 1 && dialogue.CurrentText == ChapelScript.NereChooseAgain,
                "Talking again before choosing offers the same 3택1 with a short line.");
            FinishDialogue(dialogue);
            RunPending(keeper);
            ItemDefinition chosen = session.Candidates[0].Definition;
            int stacks = inventory.GetStackCount(chosen.ItemId);
            Assert(session.IsOpen && session.TrySelect(0) && inventory.GetStackCount(chosen.ItemId) == stacks + 1 &&
                   progress.GetRoomState(node.RoomId).HasReceivedChapelGift,
                "Taking a card gives the artifact and uses up 네르's gift.");

            ResetDialogueFrame(dialogue);
            Assert(keeper.TryTalk() && dialogue.LineCount == 1 && dialogue.CurrentText == ChapelScript.NereAfterGift,
                "After the gift 네르 only blesses the player.");
            FinishDialogue(dialogue);
            RunPending(keeper);
            Assert(!session.IsOpen, "네르 gives her 3택1 only once per Run.");

            // A floor rebuild keeps the chapel and its spent gift.
            Assert(assembler.TryLoadFloor(2, null, out string error), error);
            Assert(assembler.TryLoadFloor(1, null, out error), error);
            ChapelRoom rebuilt = FindRuntimeRoom(assembler, node.RoomId).GetComponentInChildren<ChapelRoom>(true);
            Assert(rebuilt != null && rebuilt != chapel && rebuilt.HasReceivedGift && !progress.IsExpelledFromChapel,
                "A rebuilt floor must show the same chapel with its gift already given.");
        }

        private static void ValidateSpeaky(RoomGraphAssembler assembler, int seed)
        {
            (GeneratedRoomNode node, RoomPrefab _, ChapelRoom chapel) = BuildChapel(assembler, seed);
            RunProgress progress = assembler.Progress;
            GameDialogueView dialogue = assembler.DialogueView;
            GameObject player = assembler.Graph.Player.gameObject;
            Health health = player.GetComponent<Health>();
            PlayerSP sp = player.GetComponent<PlayerSP>();
            ChapelKeeper keeper = chapel.Keeper;
            progress.TryAddResource(RunResourceType.Gold, 10);

            SpeakyGiftResult expected = chapel.RollSpeakyGift();
            float healthBefore = health.CurrentHealth;
            int gold = progress.GetResourceCount(RunResourceType.Gold);
            int bombs = progress.GetResourceCount(RunResourceType.Bomb);
            int keys = progress.GetResourceCount(RunResourceType.Key);
            int spBefore = sp != null ? sp.CurrentSP : 0;
            keeper.SetPlayerPresence(true, health, player.GetComponent<PlayerActionState>());
            Assert(keeper.SpeechBubble.Line == ChapelScript.SpeakyGreeting, "스피키 greets in her own words.");
            ResetDialogueFrame(dialogue);
            Assert(keeper.TryTalk() && dialogue.CurrentSpeaker == ChapelScript.SpeakyName &&
                   dialogue.LineCount == ChapelScript.SpeakyIntro.Length + 1 &&
                   dialogue.Portrait.sprite == UserArtwork.Load(ChapelScript.SpeakyDialogueArtworkKey),
                "스피키's conversation is her lines and the gift line.");
            FinishDialogue(dialogue);
            RunPending(keeper);
            Assert(progress.GetRoomState(node.RoomId).HasReceivedChapelGift && chapel.HasReceivedGift,
                "스피키's gift is given once.");
            bool applied = expected.Kind switch
            {
                SpeakyGiftKind.Gold => progress.GetResourceCount(RunResourceType.Gold) == gold + expected.Amount,
                SpeakyGiftKind.Bomb => progress.GetResourceCount(RunResourceType.Bomb) == bombs + 1,
                SpeakyGiftKind.Key => progress.GetResourceCount(RunResourceType.Key) == keys + 1,
                SpeakyGiftKind.LoseHeart => Mathf.Approximately(health.CurrentHealth, healthBefore - expected.Amount),
                SpeakyGiftKind.LoseSP => sp != null && sp.CurrentSP == spBefore - expected.Amount,
                SpeakyGiftKind.LoseGold => progress.GetResourceCount(RunResourceType.Gold) == gold - expected.Amount,
                _ => false,
            };
            Assert(applied, $"스피키's {expected.Kind} ({expected.Amount}) must be applied.");
            Assert(assembler.RewardSelectionSession.State == null || !assembler.RewardSelectionSession.IsOpen,
                "스피키 never opens a 3택1.");

            // The 꿀밤 sounds like an enemy hit (the camera shake needs Play Mode); the other gifts do not.
            health.ResetHealth();
            float full = health.CurrentHealth;
            int hurt = CombatSfx.GetRequestCount(CombatSfxCue.PlayerHurt);
            SpeakyGift.Apply(new SpeakyGiftResult(SpeakyGiftKind.Key, 1), keeper.gameObject, health, sp, progress);
            Assert(CombatSfx.GetRequestCount(CombatSfxCue.PlayerHurt) == hurt, "A key gift must not sound like a hit.");
            SpeakyGift.Apply(new SpeakyGiftResult(SpeakyGiftKind.LoseHeart, HealthUnits.UnitsPerHeart),
                keeper.gameObject, health, sp, progress);
            Assert(CombatSfx.GetRequestCount(CombatSfxCue.PlayerHurt) == hurt + 1 &&
                   Mathf.Approximately(health.CurrentHealth, full - HealthUnits.UnitsPerHeart),
                "스피키's 꿀밤 must take its heart with the player's hurt sound.");

            // Passive damage is not an attack; an aimed hit only makes her complain.
            Health keeperHealth = keeper.GetComponent<Health>();
            InvokeLifecycle(keeperHealth, "Awake");
            keeperHealth.TakeDamage(new DamageContext(player, DamageSourceType.PlayerItemLightning, 5f));
            Assert(keeper.AttackCount == 0 && !keeperHealth.IsDead, "Lightning must not count as attacking 스피키.");
            keeperHealth.TakeDamage(new DamageContext(player, DamageSourceType.PlayerAttack, 5f));
            Assert(keeper.AttackCount == 1 && !keeperHealth.IsDead &&
                   Mathf.Approximately(keeperHealth.CurrentHealth, keeperHealth.MaxHealth) &&
                   keeper.SpeechBubble.Line == ChapelScript.SpeakyHurt && !progress.IsExpelledFromChapel &&
                   !dialogue.IsOpen,
                "A basic attack on 스피키 makes her complain without a fight or an expulsion (Chapel-2 adds it).");
        }

        private static void ValidateExpulsion(RoomGraphAssembler assembler, int seed)
        {
            (GeneratedRoomNode node, RoomPrefab room, ChapelRoom chapel) = BuildChapel(assembler, seed);
            RunProgress progress = assembler.Progress;
            GameDialogueView dialogue = assembler.DialogueView;
            Health health = assembler.Graph.Player.GetComponent<Health>();
            ChapelKeeper keeper = chapel.Keeper;
            RoomRunState state = progress.GetRoomState(node.RoomId);
            GeneratedRoomConnection known = node.DirectionalConnections[node.DirectionalConnections.Count - 1];
            // Standing in the secret room has opened its passages already; open this one in any case.
            state.TryOpenSecretPassage(known.DestinationRoomId);
            Assert(state.IsSecretPassageOpen(known.DestinationRoomId) &&
                   !room.FindSlot(known.Direction).Seal.activeSelf, "An open passage leads into the chapel.");
            Assert(health.CurrentHealth > 2 * HealthUnits.UnitsPerHeart,
                "The player needs more than two hearts for the expulsion check.");
            float before = health.CurrentHealth;

            int hurt = CombatSfx.GetRequestCount(CombatSfxCue.PlayerHurt);
            keeper.ReportAttack();
            Assert(keeper.IsExpelling && dialogue.IsOpen && dialogue.LineCount == ChapelScript.NereExpulsion.Length &&
                   Mathf.Approximately(health.CurrentHealth, before),
                "Attacking 네르 first shows her anger in the dialogue box.");
            Sprite hurtFace = UserArtwork.Load(ChapelScript.NereHurtDialogueArtworkKey);
            Sprite angryFace = UserArtwork.Load(ChapelScript.NereAngryDialogueArtworkKey);
            Assert(hurtFace != null && angryFace != null && hurtFace != angryFace,
                "네르's hurt and angry dialogue portraits must both load.");
            for (int i = 0; i < ChapelScript.NereExpulsion.Length; i++)
            {
                Sprite expected = i == ChapelScript.NereExpulsion.Length - 1 ? angryFace : hurtFace;
                Assert(dialogue.LineIndex == i && dialogue.Portrait.sprite == expected,
                    $"Expulsion line {i} must show 네르's {(expected == angryFace ? "angry" : "hurt")} portrait.");
                if (i == ChapelScript.NereExpulsion.Length - 1) break;
                dialogue.Advance();
                if (dialogue.LineIndex == i) dialogue.Advance();
            }

            FinishDialogue(dialogue);
            typeof(RoomGraphController).GetField("nextTransitionTime", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(assembler.Graph, 0f);
            RunPending(keeper);
            // The exit is the first passage the player knows (all of them, once inside).
            GeneratedRoomConnection exit = node.DirectionalConnections
                .First(connection => state.IsSecretPassageOpen(connection.DestinationRoomId));
            RoomNode neighbor = FindRuntimeRoom(assembler, exit.DestinationRoomId).Node;
            Assert(Mathf.Approximately(health.CurrentHealth, before - 2 * HealthUnits.UnitsPerHeart) &&
                   CombatSfx.GetRequestCount(CombatSfxCue.PlayerHurt) == hurt + 1,
                "Attacking 네르 costs exactly two hearts, with the player's hurt sound once.");
            Assert(progress.IsExpelledFromChapel && progress.ChapelExpulsionRoomId == node.RoomId && !keeper.IsExpelling,
                "Attacking 네르 must throw the player out of the chapel for the Run.");
            Assert(assembler.Graph.CurrentNode == neighbor,
                $"The player must land behind a known passage ({neighbor.RoomId}), not {assembler.Graph.CurrentNode?.RoomId}.");
            Assert(ChapelRooms.Status(node, progress) == ChapelRoomStatus.Closed &&
                   node.DirectionalConnections.All(connection =>
                       room.FindSlot(connection.Direction).Seal.activeSelf &&
                       FindRuntimeRoom(assembler, connection.DestinationRoomId)
                           .FindSlot(GeneratedFloorGraph.Opposite(connection.Direction)).Seal.activeSelf),
                "Every passage of the chapel, opened or not, must seal on both sides.");
            AssertDoorArt(chapel, room);
            SecretPassageWall wall = room.FindSlot(known.Direction).Seal.GetComponent<SecretPassageWall>();
            Assert(wall != null && wall.IsClosed && !wall.IsOpen && !wall.TryOpenByBomb(),
                "A bomb must not reopen the closed chapel.");

            // A rebuilt floor keeps it sealed; later chapels of the Run are plain secret rooms with their reward.
            GeneratedFloor later = assembler.GeneratedGraph.Floors
                .First(floor => floor.FloorNumber > 1 && floor.Nodes.Any(candidate => candidate.IsChapel));
            GeneratedRoomNode laterChapel = later.Nodes.Single(candidate => candidate.IsChapel);
            Assert(assembler.TryLoadFloor(later.FloorNumber, null, out string error), error);
            RoomPrefab laterRoom = FindRuntimeRoom(assembler, laterChapel.RoomId);
            Assert(ChapelRooms.Status(laterChapel, progress) == ChapelRoomStatus.None &&
                   laterRoom.GetComponentInChildren<ChapelRoom>(true) == null &&
                   laterRoom.RewardRoom != null && laterRoom.RewardRoom.gameObject.activeSelf,
                "After an expulsion, a later chapel must be an ordinary secret room with its reward.");
            Assert(assembler.TryLoadFloor(1, null, out error), error);
            RoomPrefab rebuilt = FindRuntimeRoom(assembler, node.RoomId);
            Assert(node.DirectionalConnections.All(connection => rebuilt.FindSlot(connection.Direction).Seal.activeSelf) &&
                   (rebuilt.RewardRoom == null || !rebuilt.RewardRoom.gameObject.activeSelf),
                "The closed chapel must stay sealed, without a reward, after the floor is rebuilt.");
        }

        // Each side shows the whole wall (원본 교단) while sealed and the broken arch (교단) once connected.
        private static void AssertDoorArt(ChapelRoom chapel, RoomPrefab room)
        {
            chapel.Decor.Refresh();
            Transform content = room.Node.ContentRoot.transform;
            Transform boundaries = content.Find(ChapelRoomDecor.SideBoundaryRootName);
            foreach (string side in new[] { "Left", "Right" })
            {
                float gapTop = ChapelRoomDecor.LocalEdge(
                    boundaries.Find(side + " Upper").GetComponent<BoxCollider2D>(), content, false);
                float gapBottom = ChapelRoomDecor.LocalEdge(
                    boundaries.Find(side + " Lower").GetComponent<BoxCollider2D>(), content, true);
                Assert(Mathf.Abs(gapTop - ChapelRoomDecor.SideDoorGapTop) < 0.01f &&
                       Mathf.Abs(gapBottom - ChapelRoomDecor.SideDoorGapBottom) < 0.01f &&
                       gapTop - gapBottom > 2f * PlayerFeet.Radius + 0.2f,
                    $"The chapel's {side} door gap must sit in the painted hole and fit the player's feet " +
                    $"({gapBottom:0.00}..{gapTop:0.00}).");
            }

            foreach (RoomDoorSlot slot in room.DoorSlots)
            {
                Transform open = chapel.Decor.transform.Find($"Chapel Door {slot.Direction}");
                Transform wall = chapel.Decor.transform.Find($"Chapel Wall {slot.Direction}");
                Assert(open != null && wall != null &&
                       open.GetComponent<SpriteRenderer>().enabled == slot.IsConnected &&
                       wall.GetComponent<SpriteRenderer>().enabled == !slot.IsConnected,
                    $"The chapel's {slot.Direction} side must show its arch only while connected.");
            }
        }

        private static void FinishDialogue(GameDialogueView dialogue)
        {
            for (int guard = 0; dialogue.IsOpen && guard < 32; guard++) dialogue.Advance();
            Assert(!dialogue.IsOpen, "The dialogue box must close after its last line.");
        }

        // Edit Mode does not advance frames; let what follows a conversation run as on the next frame.
        private static void RunPending(ChapelKeeper keeper)
        {
            typeof(ChapelKeeper).GetField("pendingAfterFrame", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(keeper, -1);
            keeper.RunPendingAfterDialogue();
        }

        private static void ResetDialogueFrame(GameDialogueView dialogue) =>
            typeof(GameDialogueView).GetField("closedFrame", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(dialogue, -1);

        private static RoomPrefab FindRuntimeRoom(RoomGraphAssembler assembler, string roomId)
        {
            foreach (RoomNode node in assembler.Graph.Nodes)
                if (node.RoomId == roomId) return node.GetComponent<RoomPrefab>();
            throw new InvalidOperationException($"Runtime room {roomId} is missing.");
        }

        private static T[] FindAll<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        private static void InvokeLifecycle(object target, string methodName)
        {
            if (target == null) return;
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            method?.Invoke(target, null);
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
