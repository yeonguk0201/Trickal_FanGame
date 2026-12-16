using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Meta;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using TrickalFanGame.Run;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Codex-1 (docs/42) 장애물 도감. Core invariants, each failing loudly:
    // - the codex has a fourth tab 장애물 with two groups, 장애물 then 함정 under a divider;
    // - every obstacle variant asset, the rock, the tree and every trap kind is listed once, with words and art, and
    //   the scene list matches the current assets (hits, break rule, drop table);
    // - traps show without any record; a breakable obstacle shows only once it is in ObstacleDiscoveryLog, and an
    //   unbroken one hides its name, description and drops;
    // - drop words follow the thresholds (100% 항상, 50%+ 자주, below 가끔) and agree with a seeded roll of the real
    //   drop tables; no number reaches the screen;
    // - breaking an obstacle records its kind (DestructibleObstacle.Break);
    // - repeated setup creates no duplicate objects (SetupAndVerifyBatch).
    public static class Codex1ObstacleCodexVerification
    {
        private const int Samples = 20000;
        private const float WordMargin = 0.03f;
        private const string BreakHook = "TrickalFanGame.Meta.ObstacleDiscoveryLog.Record(variantId);";

        [MenuItem("Trickal Fan Game/Codex/Verify Codex-1 Obstacle Codex")]
        public static void Verify()
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.ScenePath, OpenSceneMode.Single);
            List<CodexObstacleEntry> expected = CodexScreenSetup.CollectObstacles();
            VerifyCatalog(expected);
            VerifyWords(expected);
            VerifyBreakHook();
            FrontendHomeView home = MenuUiBuilder.FindSingle<FrontendHomeView>(scene);
            VerifySceneList(home.CodexView, expected);
            VerifyBuiltScreen(home, expected);
            Debug.Log($"Codex-1 verification passed: {expected.Count} entries ({expected.Count(e => !e.IsTrap)} " +
                      $"obstacles, {expected.Count(e => e.IsTrap)} traps), drop words match the drop tables, traps " +
                      "show without a record and unbroken obstacles stay hidden.");
            foreach (CodexObstacleEntry entry in expected.Where(entry => entry.Breakable))
                Debug.Log($"Codex-1 drops {entry.Id}: " + string.Join(" / ",
                    CodexObstacleDrops.Lines(entry).Select(line => line.Replace("<b>", "").Replace("</b>", ""))));
        }

        [MenuItem("Trickal Fan Game/Codex/Setup and Verify Codex-1 Obstacle Codex")]
        public static void SetupAndVerifyBatch() => Batch(() =>
        {
            string guid = AssetDatabase.AssetPathToGUID(Week13FrontendSetup.ScenePath);
            CodexScreenSetup.Setup();
            int transforms = CountTransforms();
            CodexScreenSetup.Setup();
            Assert(transforms == CountTransforms(), "Repeated codex setup duplicated scene objects (Codex-1).");
            Assert(guid == AssetDatabase.AssetPathToGUID(Week13FrontendSetup.ScenePath),
                "Codex setup changed the FrontendScene GUID.");
            Verify();
            Capture();
        });

        public static void VerifyBatch() => Batch(Verify);

        private static void VerifyCatalog(List<CodexObstacleEntry> expected)
        {
            string[] ids = expected.Select(entry => entry.Id).ToArray();
            Assert(ids.Distinct().Count() == ids.Length, "The 장애물 tab lists a kind twice: " + string.Join(", ", ids));
            Assert(ids.Contains("rock") && ids.Contains(DestructibleObstacle.TreeVariantId),
                "The 장애물 tab must start with the basic obstacles (rock, tree).");
            foreach (ObstacleVariantDefinition variant in CodexScreenSetup.CollectVariants())
                Assert(expected.Any(entry => entry.Variant == variant && !entry.IsTrap),
                    $"Obstacle variant {variant.VariantId} is missing from the 장애물 tab.");
            foreach (RoomTrapKind kind in Enum.GetValues(typeof(RoomTrapKind)).Cast<RoomTrapKind>())
                Assert(expected.Count(entry => entry.IsTrap && entry.Id == RoomTrap.ArtworkIdOf(kind)) == 1,
                    $"Trap {kind} is missing from the 함정 group.");
            Assert(CodexObstacleCatalog.Texts.All(text => ids.Contains(text.Id)),
                "CodexObstacleCatalog has words for a kind the tab no longer lists: " +
                string.Join(", ", CodexObstacleCatalog.Texts.Select(text => text.Id).Except(ids)));

            var names = new HashSet<string>();
            foreach (CodexObstacleEntry entry in expected)
            {
                CodexObstacleText text = entry.Text;
                Assert(text != null && text.Group == entry.Group, $"{entry.Id} has no words or the wrong group.");
                Assert(!string.IsNullOrWhiteSpace(text.Name) && names.Add(text.Name) &&
                       !string.IsNullOrWhiteSpace(text.Description), $"{entry.Id} needs a unique name and a description.");
                string all = text.Name + text.Description + text.Removal + string.Concat(text.Effects);
                Assert(!all.Contains("Run") && !all.Contains("런"), $"{entry.Id}: on-screen words say 모험, not Run.");
                if (entry.Id == RoomTrap.ArtworkIdOf(RoomTrapKind.FloorSpikes))
                    Assert(text.Name == "가시 함정", "바닥 가시 shows as 가시 함정 (user decision 2026-12-16).");
                Assert(entry.IsTrap ? text.Effects.Count > 0 : text.Effects.Count == 0,
                    $"{entry.Id}: a trap lists its damage and effects; an obstacle's drops come from data.");
                Assert(entry.Breakable || !string.IsNullOrWhiteSpace(text.Removal),
                    $"{entry.Id} cannot break, so it needs a line on how it goes away.");
                Assert(!string.IsNullOrWhiteSpace(CodexObstacleCatalog.RemovalLine(entry)),
                    $"{entry.Id} has no removal line.");
                Assert(FrontendCodexView.ObstacleSprite(entry) != null,
                    $"{entry.ArtworkId} has no artwork in the FairyKingdomArtwork catalog; its codex slot would be empty.");
                if (!entry.IsTrap)
                    Assert(entry.Breakable, $"Obstacle {entry.Id} must break, or no record could ever show it.");
            }
        }

        // The words against their thresholds, then every drop of every kind against a seeded roll of the real drop
        // table code (ResourceDropTable.TryRoll / TryPick, as DestructibleObstacle.RollDrops does).
        private static void VerifyWords(List<CodexObstacleEntry> expected)
        {
            Assert(CodexObstacleDrops.WordOf(1f) == "항상" && CodexObstacleDrops.WordOf(0.5f) == "자주" &&
                   CodexObstacleDrops.WordOf(0.9f) == "자주" && CodexObstacleDrops.WordOf(0.4999f) == "가끔" &&
                   CodexObstacleDrops.WordOf(0.01f) == "가끔",
                "Drop words must be 100% 항상, 50% or more 자주, below 50% 가끔 (user decision 2026-12-16).");
            Assert(Mathf.Approximately(RunDifficulty.Get(RunDifficulty.Normal).currencyChance, 1f),
                "The codex words assume the normal difficulty leaves drop chances unchanged.");

            Luck.SetCurrentForTesting(0);
            try
            {
                foreach (CodexObstacleEntry entry in expected)
                {
                    List<string> lines = CodexObstacleDrops.Lines(entry);
                    string plain = string.Join("\n", lines);
                    Assert(!plain.Contains('%'), $"{entry.Id}: drop lines must not show chances: {plain}");
                    if (!entry.Breakable) continue;

                    List<CodexObstacleDrops.Chance> chances = CodexObstacleDrops.Chances(entry);
                    if (chances.Count == 0)
                        Assert(lines.SequenceEqual(new[] { CodexObstacleCatalog.NoDrops }),
                            $"{entry.Id} leaves nothing and must say {CodexObstacleCatalog.NoDrops}.");
                    // Each word line: the three likeliest kinds of that word, then 등 when there are more.
                    foreach (string word in CodexObstacleDrops.WordOrder)
                    {
                        List<string> names = chances.Where(c => c.Word == word).Select(c => c.Name).Distinct().ToList();
                        string prefix = CodexObstacleDrops.Emphasis(word) + " ";
                        string[] wordLines = lines.Where(line => line.StartsWith(prefix) && !line.EndsWith(CodexObstacleDrops.CountSuffix)).ToArray();
                        if (names.Count == 0)
                        {
                            Assert(wordLines.Length == 0, $"{entry.Id}: an empty {word} line: {plain}");
                            continue;
                        }
                        string want = prefix + string.Join(", ", names.Take(CodexObstacleDrops.ListedKinds)) +
                                      (names.Count > CodexObstacleDrops.ListedKinds ? " " + CodexObstacleDrops.MoreSuffix : "");
                        Assert(wordLines.Length == 1 && wordLines[0] == want,
                            $"{entry.Id}: the {word} line must be \"{want}\": {plain}");
                        List<float> values = chances.Where(c => c.Word == word).Select(c => c.Value).ToList();
                        Assert(values.SequenceEqual(values.OrderByDescending(v => v)),
                            $"{entry.Id}: {word} kinds must go from the likeliest down.");
                    }

                    ResourceDropTable table = entry.DropTable;
                    if (table != null)
                    {
                        foreach (ResourceDropEntry candidate in table.Entries)
                            Assert(candidate.Prefab == null || CodexObstacleDrops.PickupName(candidate) != null,
                                $"{entry.Id}: drop {candidate.DropId} ({candidate.Prefab.name}) has no codex name.");
                        foreach (string name in table.Entries.Select(CodexObstacleDrops.PickupName).Where(n => n != null))
                            Assert(chances.Any(chance => chance.Name == name),
                                $"{entry.Id}: the drop {name} is missing from the codex.");
                        VerifyAgainstRolls(entry, chances);
                    }

                    float tableChance = CodexObstacleDrops.TableChance(entry);
                    bool countLine = tableChance > 0f && (CodexObstacleDrops.DropCount(entry) > 1 ||
                                                          tableChance >= CodexObstacleDrops.AlwaysThreshold);
                    Assert(countLine == lines[0].EndsWith("개 " + CodexObstacleDrops.CountSuffix) &&
                           (!countLine || lines[0].StartsWith(CodexObstacleDrops.Emphasis(CodexObstacleDrops.WordOf(tableChance)))),
                        $"{entry.Id}: the pickup count line must lead when several or always drop: {plain}");
                    ObstacleVariantDefinition variant = entry.Variant;
                    if (variant != null && variant.ExplosionChance >= 1f)
                        Assert(lines.Contains(CodexObstacleDrops.Emphasis("항상") + " " + CodexObstacleDrops.ExplosionName),
                            $"{entry.Id} always explodes and must say so.");
                    if (variant?.FeaturedArtifact != null && variant.FeaturedArtifactChance > 0f)
                        Assert(plain.Contains(variant.FeaturedArtifact.DisplayName),
                            $"{entry.Id} must name its featured artifact.");
                }
            }
            finally
            {
                Luck.SetCurrentForTesting(null);
            }
        }

        private static void VerifyAgainstRolls(CodexObstacleEntry entry, List<CodexObstacleDrops.Chance> chances)
        {
            ResourceDropTable table = entry.DropTable;
            int dropCount = CodexObstacleDrops.DropCount(entry);
            float path = CodexObstacleDrops.DropPathChance(entry);
            var hits = new Dictionary<string, int>();
            var random = new System.Random(4242);
            for (int sample = 0; sample < Samples; sample++)
            {
                int seed = unchecked(sample * 7919 + 104729);
                if (!table.TryRoll(seed, null, out ResourceDropEntry first)) continue;
                var seen = new HashSet<string>();
                Collect(first, seen, random);
                for (int index = 1; index < dropCount; index++)
                {
                    if (table.TryPick(FloorGenerator.DeriveSeed(seed, index, DestructibleObstacle.ExtraDropSeedSalt),
                            candidate => !DestructibleObstacle.IsSecretPit(candidate), out ResourceDropEntry extra))
                        Collect(extra, seen, random);
                }
                foreach (string name in seen)
                {
                    hits.TryGetValue(name, out int count);
                    hits[name] = count + 1;
                }
            }

            foreach (KeyValuePair<string, int> pair in hits)
            {
                float rolled = path * pair.Value / Samples;
                CodexObstacleDrops.Chance chance = chances.FirstOrDefault(c => c.Name == pair.Key);
                Assert(chance.Name != null, $"{entry.Id}: a roll left {pair.Key}, which the codex does not list.");
                bool nearAlways = rolled > 0.97f && rolled < 1f;
                bool nearOften = Mathf.Abs(rolled - CodexObstacleDrops.OftenThreshold) < WordMargin;
                if (nearAlways || nearOften) continue;
                Assert(CodexObstacleDrops.WordOf(rolled) == chance.Word,
                    $"{entry.Id}: {pair.Key} rolled {rolled:P1} of {Samples} breaks ({CodexObstacleDrops.WordOf(rolled)}), " +
                    $"but the codex says {chance.Word} ({chance.Value:P1}).");
            }
        }

        private static void Collect(ResourceDropEntry entry, HashSet<string> seen, System.Random random)
        {
            string name = CodexObstacleDrops.PickupName(entry);
            if (name == null) return;
            // A floor gold pickup turns into elif at PermanentElif.ConversionChance (its own hashed roll).
            if (name == "골드" && random.NextDouble() < PermanentElif.ConversionChance) name = "엘리프";
            seen.Add(name);
        }

        private static void VerifyBreakHook()
        {
            string source = File.ReadAllText("Assets/Scripts/Room/DestructibleObstacle.cs", System.Text.Encoding.UTF8);
            int breakStart = source.IndexOf("private void Break(bool byExplosion)", StringComparison.Ordinal);
            int hook = source.IndexOf(BreakHook, StringComparison.Ordinal);
            Assert(breakStart >= 0 && hook > breakStart && hook < source.IndexOf("Broken?.Invoke(this);", breakStart,
                    StringComparison.Ordinal),
                "DestructibleObstacle.Break must record the broken kind in ObstacleDiscoveryLog.");
            using (ObstacleDiscoveryLog.OverrideForVerification(new[] { "rock" }))
            {
                Assert(ObstacleDiscoveryLog.IsDiscovered("rock") && !ObstacleDiscoveryLog.IsDiscovered("tree"),
                    "The obstacle record override must answer from the chosen set.");
                Assert(!ObstacleDiscoveryLog.Record("tree") && !ObstacleDiscoveryLog.IsDiscovered("tree"),
                    "Edit Mode breaks must not fill the PC's obstacle record.");
            }
        }

        private static void VerifySceneList(FrontendCodexView view, List<CodexObstacleEntry> expected)
        {
            Assert(view != null, "The codex panel is missing.");
            Assert(FrontendCodexView.TabLabels.Length == CodexScreenSetup.TabCount &&
                   FrontendCodexView.TabLabels[(int)CodexTab.Obstacle] == "장애물" &&
                   view.TabButtons.Count == CodexScreenSetup.TabCount && view.TabButtons.All(tab => tab != null),
                "The codex needs a fourth tab 장애물.");
            Assert(view.transform.Find("CodexTabs").childCount == CodexScreenSetup.TabCount,
                "The codex tab row must hold exactly the four tabs.");
            Assert(view.Obstacles.Count == expected.Count, "The 장애물 list in FrontendScene is out of date. Run Setup Codex Screen.");
            for (int i = 0; i < expected.Count; i++)
            {
                CodexObstacleEntry want = expected[i], have = view.Obstacles[i];
                Assert(have != null && have.Id == want.Id && have.Group == want.Group && have.Variant == want.Variant &&
                       have.DropTable == want.DropTable && have.RequiredHits == want.RequiredHits &&
                       have.BreakRule == want.BreakRule,
                    $"The 장애물 entry {want.Id} in FrontendScene does not match the assets. Run Setup Codex Screen.");
            }
        }

        private static void VerifyBuiltScreen(FrontendHomeView source, List<CodexObstacleEntry> expected)
        {
            GameObject clone = Object.Instantiate(source.gameObject, source.transform.parent);
            try
            {
                clone.SetActive(true);
                FrontendHomeView home = clone.GetComponent<FrontendHomeView>();
                FrontendCodexView view = home.CodexView;
                home.HomePanel.SetActive(true);
                home.RequestCodex();

                // The view's own entries: the slots hold those instances.
                CodexObstacleEntry Entry(string id) => view.Obstacles.Single(entry => entry.Id == id);
                CodexObstacleEntry rock = Entry("rock");
                CodexObstacleEntry tree = Entry(DestructibleObstacle.TreeVariantId);
                CodexObstacleEntry vault = Entry("sist-vault");
                CodexObstacleEntry fire = Entry(RoomTrap.ArtworkIdOf(RoomTrapKind.Fire));
                CodexObstacleEntry spikedRock = Entry(RoomTrap.ArtworkIdOf(RoomTrapKind.SpikedRock));
                int traps = expected.Count(entry => entry.IsTrap);

                using (ItemDiscoveryLog.OverrideForVerification(Array.Empty<string>()))
                using (ObstacleDiscoveryLog.OverrideForVerification(new[] { rock.Id, vault.Id }))
                {
                    view.ShowTab(CodexTab.Obstacle);
                    Assert(view.CurrentTab == CodexTab.Obstacle && view.SelectedItem == null &&
                           view.SelectedObstacle != null, "The 장애물 tab selects an obstacle entry.");
                    Assert(view.Slots.Count == expected.Count, $"The 장애물 tab shows {view.Slots.Count} of {expected.Count}.");
                    Assert(view.BuiltRows.Count == 3 &&
                           view.BuiltRows[1].GetComponentInChildren<TMP_Text>(true).text == CodexObstacleCatalog.TrapDividerLabel,
                        "The 장애물 tab must show obstacles, then traps below a 함정 divider.");
                    Assert(view.BuiltRows[0].GetComponentsInChildren<CodexItemSlotView>(true).All(slot => !slot.Obstacle.IsTrap) &&
                           view.BuiltRows[2].GetComponentsInChildren<CodexItemSlotView>(true).All(slot => slot.Obstacle.IsTrap),
                        "Only traps belong below the 함정 divider.");
                    Assert(view.Slots.Select(slot => slot.Obstacle.Id).SequenceEqual(expected.Select(entry => entry.Id)),
                        "The 장애물 tab must keep the catalog order: rock and tree, the special obstacles, then traps.");
                    Assert(view.TabLabelTexts[(int)CodexTab.Obstacle].text.Contains($"{2 + traps} / {expected.Count}"),
                        "The 장애물 tab counts shown (broken obstacles and every trap) / all.");

                    foreach (CodexItemSlotView slot in view.Slots)
                    {
                        bool shown = slot.Obstacle.IsTrap || slot.Obstacle == rock || slot.Obstacle == vault;
                        Assert(slot.Discovered == shown && slot.Art.sprite != null,
                            $"{slot.Obstacle.Id} must be {(shown ? "shown" : "hidden")} with its drawing.");
                        Color group = CodexItemSlotView.ObstacleColor(slot.Obstacle.Group);
                        Assert(shown
                                ? slot.Art.color == Color.white &&
                                  slot.Background.color == new Color(group.r, group.g, group.b, CodexItemSlotView.RarityAlpha)
                                : slot.Art.color == CodexItemSlotView.SilhouetteColor &&
                                  slot.Background.color == CodexItemSlotView.GlassColor,
                            $"{slot.Obstacle.Id}: a shown kind sits on its group color; an unbroken one is a silhouette on glass.");
                        Assert(!slot.Question.gameObject.activeSelf, "Obstacle slots use the silhouette, not a question mark.");
                    }

                    view.SelectObstacle(tree);
                    Assert(view.DetailName.text == FrontendCodexView.UnknownName &&
                           view.RarityLabel.text == CodexObstacleCatalog.UnknownBadge &&
                           view.DescriptionText.text == CodexObstacleCatalog.UnknownDescription &&
                           view.KindText.text.Length == 0 && !view.StackDivider.activeSelf &&
                           !view.StackText.gameObject.activeSelf,
                        "An unbroken obstacle hides its name, how it breaks and its drops.");
                    Assert(view.DetailArt.Art.color == CodexItemSlotView.SilhouetteColor, "The detail picture is a silhouette.");

                    view.SelectObstacle(rock);
                    CodexScreenVerification.VerifyNavigation(view);
                    Assert(view.DetailName.text == rock.Text.Name && view.RarityLabel.text == CodexObstacleCatalog.ObstacleBadge &&
                           view.DescriptionText.text == rock.Text.Description &&
                           view.KindText.text == CodexObstacleCatalog.RemovalLine(rock) &&
                           view.KindText.text.Contains(rock.RequiredHits.ToString()),
                        "A broken obstacle shows its name, badge, description and hit count.");
                    Assert(view.StackDivider.activeSelf && HeadingOf(view) == CodexObstacleCatalog.DropsHeading &&
                           CodexObstacleDrops.Lines(rock).All(line => view.StackText.text.Contains(line)),
                        "A broken obstacle lists its drops under 부수면 나오는 것.");

                    view.SelectObstacle(vault);
                    Assert(view.KindText.text == "열쇠나 폭탄으로 열림", "The vault opens with a key or a bomb.");

                    view.SelectObstacle(fire);
                    Assert(view.DetailName.text == fire.Text.Name && view.RarityLabel.text == CodexObstacleCatalog.TrapBadge &&
                           HeadingOf(view) == CodexObstacleCatalog.EffectsHeading &&
                           fire.Text.Effects.All(effect => view.StackText.text.Contains(effect)),
                        "A trap shows its name, 함정 badge and its damage and effects without any record.");
                    view.SelectObstacle(spikedRock);
                    Assert(view.StackText.text.Contains(CodexObstacleCatalog.DropsHeading) &&
                           CodexObstacleDrops.Lines(spikedRock).All(line => view.StackText.text.Contains(line)),
                        "A trap that breaks into pickups lists its drops after its effects.");
                    CodexItemSlotView selected = view.SelectedSlot;
                    Assert(selected != null && selected.Obstacle == spikedRock && selected.SelectedRing.activeSelf &&
                           view.Slots.Count(slot => slot.SelectedRing.activeSelf) == 1 &&
                           view.BackButton.navigation.selectOnUp == selected.Button,
                        "Only the selected entry is ringed, and up from back returns to it.");

                    view.ShowTab(CodexTab.Artifact);
                    Assert(view.SelectedObstacle == null && HeadingOf(view) == FrontendCodexView.StackDividerLabel,
                        "Leaving the 장애물 tab restores the artifact stack heading.");
                    view.ShowTab(CodexTab.Obstacle);
                    Assert(view.SelectedObstacle == spikedRock, "The 장애물 tab remembers its selection.");
                }

                using (ObstacleDiscoveryLog.OverrideForVerification(Array.Empty<string>()))
                {
                    view.ShowTab(CodexTab.Obstacle);
                    Assert(view.Slots.Where(slot => slot.Obstacle.IsTrap).All(slot => slot.Discovered) &&
                           view.Slots.Where(slot => !slot.Obstacle.IsTrap).All(slot => !slot.Discovered),
                        "With no record every trap shows and every obstacle is hidden.");
                }
                home.ReturnHome();
            }
            finally
            {
                Object.DestroyImmediate(clone);
            }
        }

        private static string HeadingOf(FrontendCodexView view) =>
            view.StackDivider.transform.Find("Label")?.GetComponent<TMP_Text>()?.text;

        // Review images in output/menu-review: the 장애물 tab with the rock and the vault broken, the vault selected.
        [MenuItem("Trickal Fan Game/Codex/Capture Codex-1 Obstacle Codex")]
        public static void Capture()
        {
            using (ObstacleDiscoveryLog.OverrideForVerification(new[] { "rock", "sist-vault", "gold-rock" }))
            {
                MenuScreenCapture.Capture("codex-obstacles", frame => Prepare(frame, "sist-vault"));
                MenuScreenCapture.Capture("codex-traps", frame => Prepare(frame, "trap-spiked-rock"));
            }
        }

        private static void Prepare(RectTransform frame, string id)
        {
            MenuScreenCapture.ShowOnly(frame, "HomeScreen");
            FrontendHomeView home = frame.GetComponentInChildren<FrontendHomeView>(true);
            home.HomePanel.SetActive(false);
            home.DestinationPanel.SetActive(false);
            home.SettingsPanel.SetActive(false);
            home.CharacterSelectionPanel.SetActive(false);
            home.SkillUpgradePanel.SetActive(false);
            FrontendCodexView view = home.CodexView;
            view.gameObject.SetActive(true);
            FrontendHomeView.AddArtwork(view.transform, FrontendHomeView.LibraryArtworkKey);
            view.ShowTab(CodexTab.Obstacle);
            view.SelectObstacle(view.Obstacles.FirstOrDefault(entry => entry.Id == id));
        }

        private static int CountTransforms()
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.ScenePath, OpenSceneMode.Single);
            return scene.GetRootGameObjects().Sum(root => root.GetComponentsInChildren<Transform>(true).Length);
        }

        private static void Batch(Action action)
        {
            try
            {
                action();
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
