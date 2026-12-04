using System.Collections.Generic;
using System.Linq;
using TMPro;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using static TrickalFanGame.Editor.ArtifactVerificationFixtures;

namespace TrickalFanGame.Editor
{
    public static class Buff0StatusEffectsVerification
    {
        private const float Frame = 1f / 60f;

        [MenuItem("Trickal Fan Game/Buff-0/Setup and Verify Status Effect Row")]
        public static void SetupAndVerifyBatch()
        {
            Buff0StatusEffectsSetup.Setup();
            Buff0StatusEffectsSetup.Setup();
            Verify();
        }

        // The row sits on the HUD-1 canvas and borrows the Debuff-0 stack material.
        [MenuItem("Trickal Fan Game/Buff-0/Verify Status Effect Row With Regressions")]
        public static void VerifyWithRegressionsBatch()
        {
            SetupAndVerifyBatch();
            Week13Hud1Verification.Verify();
            Debuff0EnemyDebuffIconsVerification.Verify();
            Debug.Log("Buff-0 status effect row verification with regressions passed.");
        }

        [MenuItem("Trickal Fan Game/Buff-0/Verify Status Effect Row")]
        public static void Verify()
        {
            VerifyModel();
            VerifySource();
            // Reopen so the scene checks never see what another check left behind; nothing here is saved.
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            GameStatusEffectsView view = VerifyScene(scene);
            VerifyDrawing(view);
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            Debug.Log("Buff-0 verification passed: timed and room effects show at the bottom-left as 70 px rounded " +
                      "icons, six per row stacking upward, with an elapsed-time sweep, a blink in the last 3 seconds, " +
                      "a fade-out and a rarity gradient behind artifact art.");
        }

        private static void VerifyModel()
        {
            StatusEffectRowModel model = new();
            StatusEffectState Timed(string key, float remaining, int stacks = 1) =>
                new(key, null, null, true, remaining, stacks);

            model.Step(new[] { Timed("a", 10f) }, 0f);
            StatusEffectRowModel.Tile tile = model.Tiles.Single();
            Assert(tile.TotalSeconds == 10f && tile.Elapsed01 == 0f && tile.Opacity == 0f,
                "A new timed effect starts with an empty sweep and fades in from nothing.");
            model.Step(new[] { Timed("a", 5f) }, StatusEffectRowModel.AppearSeconds);
            Assert(Mathf.Approximately(tile.Elapsed01, 0.5f) &&
                   Mathf.Approximately(tile.Opacity, StatusEffectRowModel.TileOpacity) && tile.PopAge < 0f,
                "Half the time gone darkens half the sweep; after appearing the icon sits at the tile opacity.");

            model.Step(new[] { Timed("a", 8f) }, Frame);
            Assert(tile.TotalSeconds == 8f && tile.Elapsed01 == 0f && tile.PopAge == 0f && tile.Scale > 1.1f,
                "A renewed effect restarts its sweep from the renewed time and pops.");
            Assert(model.Tiles.Count == 1, "A renewed effect keeps its one icon.");

            float lowest = 1f, highest = 0f;
            for (int i = 0; i < 60; i++)
            {
                model.Step(new[] { Timed("a", 2.5f - i * Frame) }, Frame);
                lowest = Mathf.Min(lowest, tile.Opacity);
                highest = Mathf.Max(highest, tile.Opacity);
            }

            Assert(lowest < StatusEffectRowModel.TileOpacity * 0.4f && highest > StatusEffectRowModel.TileOpacity * 0.9f,
                $"The last 3 seconds blink between faint and full (got {lowest:0.00}–{highest:0.00}).");

            model.Step(new[] { Timed("a", 1f, 2) }, Frame);
            Assert(tile.PopAge == 0f, "A gained stack pops the icon.");

            model.Step(new StatusEffectState[0], Frame);
            Assert(tile.IsEnding && model.Tiles.Count == 1, "An ended effect fades before it leaves.");
            model.Step(new StatusEffectState[0], StatusEffectRowModel.FadeOutSeconds);
            Assert(model.Tiles.Count == 0, "A faded effect leaves the row.");

            StatusEffectState room = new("room", null, null, false, 0f);
            model.Step(new[] { room }, 1f);
            model.Step(new[] { room }, 30f);
            Assert(model.Tiles.Single().Elapsed01 == 0f &&
                   Mathf.Approximately(model.Tiles.Single().Opacity, StatusEffectRowModel.TileOpacity),
                "A room effect has no sweep and never blinks.");

            Assert(StatusEffectRowModel.IconSize == 70f && StatusEffectRowModel.Gap == 13f &&
                   StatusEffectRowModel.PerRow == 6, "Icons are 70 px, 13 px apart, six per row.");
            Assert(StatusEffectRowModel.SlotCenter(0) == new Vector2(35f, 35f) &&
                   StatusEffectRowModel.SlotCenter(5) == new Vector2(5 * 83f + 35f, 35f) &&
                   StatusEffectRowModel.SlotCenter(6) == new Vector2(35f, 83f + 35f),
                "The seventh icon starts a new row above the first.");
        }

        private static void VerifySource()
        {
            GameObject player = new("Buff-0 source player");
            try
            {
                List<StatusEffectState> states = new();
                PlayerStatusEffectSource.Collect(player, states);
                Assert(states.Count == 0, "A player with no effect shows nothing.");

                PlayerKillFrenzy frenzy = player.AddComponent<PlayerKillFrenzy>();
                frenzy.Configure(0.1f, 0.1f, 3, 5f, 0f);
                frenzy.RegisterKill(Time.time);
                frenzy.RegisterKill(Time.time);
                PlayerLuck luck = player.AddComponent<PlayerLuck>();
                luck.SetTemporaryLuck(PlayerSingleUseEffects.HappyBoostLuckSource, 1, TemporaryLuckExpiry.LeaveRoom);
                PlayerStatusEffectSource.Collect(player, states);

                StatusEffectState frenzyState = states.Single(s => s.Key == PlayerStatusEffectSource.KillFrenzyKey);
                Assert(frenzyState.Timed && frenzyState.Stacks == 2 &&
                       Mathf.Abs(frenzyState.RemainingSeconds - 5f) < 0.01f,
                    "The glove frenzy shows its stacks and its remaining time.");
                StatusEffectState happy = states.Single(s => s.Key == PlayerStatusEffectSource.HappyLuckKey);
                Assert(!happy.Timed && happy.ArtworkKey == "single-spell-be-happy",
                    "The happy spell shows as a room effect with its own artwork.");
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }

        private static GameStatusEffectsView VerifyScene(Scene scene)
        {
            GameStatusEffectsView[] views = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<GameStatusEffectsView>(true)).ToArray();
            Assert(views.Length == 1, $"The Game Scene needs exactly one status effect row; found {views.Length}.");
            GameStatusEffectsView view = views[0];
            RectTransform frame = Buff0StatusEffectsSetup.FindReferenceFrame(scene);
            Assert(view.Player == Buff0StatusEffectsSetup.FindPlayer(scene),
                "The status effect row reads the Game Scene player.");

            RectTransform row = view.Row;
            Assert(row != null && row.parent == frame && row.name == Buff0StatusEffectsSetup.RowName &&
                   row.gameObject == view.gameObject,
                "The row sits on the HUD ReferenceFrame.");
            Assert(row.anchorMin == new Vector2(0.5f, 0.5f) && row.anchorMax == row.anchorMin &&
                   row.pivot == Vector2.zero && row.anchoredPosition == new Vector2(-940f, -520f) &&
                   row.sizeDelta == StatusEffectRowModel.RowSize,
                "The row's bottom-left corner keeps 20 px from the screen's left and bottom edges.");

            RectTransform template = view.TileTemplate;
            Assert(template != null && template.parent == row && !template.gameObject.activeSelf &&
                   template.sizeDelta == Vector2.one * 70f,
                "The row has one hidden 70 px icon template.");
            Image background = template.GetComponent<Image>();
            Mask mask = template.GetComponent<Mask>();
            Assert(background != null && background.sprite != null && mask != null && mask.showMaskGraphic &&
                   template.GetComponent<CanvasGroup>() != null,
                "The icon background is a rounded, visible mask with its own opacity.");
            Image sweep = template.Find(GameStatusEffectsView.SweepName)?.GetComponent<Image>();
            Assert(sweep != null && sweep.type == Image.Type.Filled && sweep.fillMethod == Image.FillMethod.Radial360 &&
                   sweep.fillOrigin == (int)Image.Origin360.Top && sweep.fillClockwise && sweep.sprite != null,
                "The sweep fills clockwise from twelve o'clock.");
            TMP_Text stacks = template.Find(GameStatusEffectsView.StacksName)?.GetComponent<TMP_Text>();
            Assert(stacks != null && stacks.font == AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                       Week13FrontendSetup.FontPath) &&
                   stacks.fontSharedMaterial == AssetDatabase.LoadAssetAtPath<Material>(
                       Buff0StatusEffectsSetup.StackMaterialPath),
                "The stack count uses the frontend font with the outlined stack material.");
            string[] order = Enumerable.Range(0, template.childCount).Select(i => template.GetChild(i).name).ToArray();
            Assert(order.SequenceEqual(new[]
                {
                    GameStatusEffectsView.RarityName, GameStatusEffectsView.ArtName, GameStatusEffectsView.SweepName,
                    GameStatusEffectsView.StacksName,
                }),
                "The icon draws its rarity gradient, art, sweep and stack count in that order.");
            return view;
        }

        private static void VerifyDrawing(GameStatusEffectsView view)
        {
            ItemDefinition glove = Load("artifact-shushushushuk-glove");
            ItemDefinition poppin = Load("active-poppin-star");
            ItemDefinition happy = Load("single-spell-be-happy");
            List<StatusEffectState> states = new()
            {
                new StatusEffectState("glove", glove, null, true, 4f, 3),
                new StatusEffectState("poppin", poppin, null, true, 6f),
                new StatusEffectState("happy", happy, null, false, 0f),
            };
            view.SetStatesForTesting(states);
            view.StepForTesting(0f);
            states[0] = new StatusEffectState("glove", glove, null, true, 2f, 3);
            view.SetStatesForTesting(states);
            view.StepForTesting(StatusEffectRowModel.AppearSeconds);

            Assert(view.TryGetTileForTesting("glove", out RectTransform gloveRoot, out CanvasGroup _, out Image gloveArt,
                       out Image gloveSweep, out Image gloveRarity, out TMP_Text gloveStacks),
                "The glove shows an icon.");
            Assert(gloveArt.sprite != null && gloveArt.preserveAspect && gloveRarity.enabled &&
                   gloveRarity.sprite != null && gloveRarity.color.b > gloveRarity.color.g,
                "Artifact art keeps its shape on an epic (purple) rarity gradient.");
            Assert(Mathf.Approximately(gloveSweep.fillAmount, 0.5f) && gloveSweep.enabled && gloveStacks.text == "3",
                "The glove's sweep shows half its time gone and its count shows 3 stacks.");
            Assert(gloveRoot.anchoredPosition == StatusEffectRowModel.SlotCenter(0) && gloveRoot.gameObject.activeSelf,
                "The first effect takes the first slot.");

            Assert(view.TryGetTileForTesting("poppin", out RectTransform poppinRoot, out CanvasGroup _,
                       out Image poppinArt, out Image _, out Image poppinRarity, out TMP_Text poppinStacks),
                "The power shows an icon.");
            Assert(poppinArt.sprite != null && !poppinRarity.enabled && !poppinArt.preserveAspect &&
                   Mathf.Approximately(poppinArt.rectTransform.sizeDelta.x, 70f) &&
                   poppinArt.rectTransform.sizeDelta.y > 70f && poppinStacks.text == string.Empty,
                "A power card fills the icon width and overflows its height, with no count for one stack.");
            Assert(poppinRoot.anchoredPosition == StatusEffectRowModel.SlotCenter(1), "The second effect is next to it.");

            Assert(view.TryGetTileForTesting("happy", out _, out _, out Image happyArt, out Image happySweep, out _,
                    out _) && happyArt.sprite != null && !happySweep.enabled,
                "A room effect shows its art without a sweep.");

            view.SetStatesForTesting(states.Skip(1));
            view.StepForTesting(Frame);
            view.StepForTesting(StatusEffectRowModel.FadeOutSeconds);
            Assert(!view.TryGetTileForTesting("glove", out _, out _, out _, out _, out _, out _) &&
                   view.Row.Cast<Transform>().Count(child => child.gameObject.activeSelf) == 2,
                "An ended effect's icon is removed after it fades.");
        }

        private static ItemDefinition Load(string itemId)
        {
            ItemDefinition definition = AssetDatabase.LoadAssetAtPath<ItemDefinition>(ArtifactSetupUtility.ItemPath(itemId));
            Assert(definition != null && UserArtwork.Load(itemId) != null, $"{itemId} needs its item and artwork.");
            return definition;
        }
    }
}
