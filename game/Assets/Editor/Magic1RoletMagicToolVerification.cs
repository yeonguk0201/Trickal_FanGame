using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using TrickalFanGame.Run;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Magic-1 (plan 33 §3.6, contract 23 §10): 롤렛의 마술도구 is a Rare jjangsem spell in the chest jjangsem list only,
    // with the user artwork. Each use rolls from the Run seed and use count: 50% every held artifact stack is drawn again
    // from every artifact (any rarity, golden exclusives included, effect-only artifacts never past their cap), else
    // every stack becomes one held artifact. Replacing the held artifacts leaves exactly the effects of a player who
    // picked the new stacks up, records nothing for the Run result, gives acquire effects only to new stacks, and lands
    // a player who lost the wings. Without an artifact the tool is refused and kept.
    public static class Magic1RoletMagicToolVerification
    {
        private const float Tolerance = 0.001f;

        public static void SetupAndVerifyBatch()
        {
            Magic1RoletMagicToolSetup.Setup();
            string guid = AssetDatabase.AssetPathToGUID(Magic1RoletMagicToolSetup.ItemPath);
            string tableGuid = AssetDatabase.AssetPathToGUID(Week22Chest1Setup.ChestContentTablePath);
            Magic1RoletMagicToolSetup.Setup();
            Assert(!string.IsNullOrWhiteSpace(guid) &&
                   guid == AssetDatabase.AssetPathToGUID(Magic1RoletMagicToolSetup.ItemPath) &&
                   tableGuid == AssetDatabase.AssetPathToGUID(Week22Chest1Setup.ChestContentTablePath),
                "Magic-1 setup changed the magic tool or the chest content table GUID.");
            Verify();
        }

        // Also re-runs what the rebuild and the new jjangsem touch: artifact stacking and weights, the battery
        // overcharge, the other jjangsem spells and chest lists, the panel, the user artwork and the Backend contract.
        public static void VerifyWithRegressionsBatch()
        {
            Verify();
            Stack0ArtifactStackVerification.Verify();
            Battery0MagitechBatteryVerification.Verify();
            Week26Jjangsem2Verification.Verify();
            Week22Chest2Verification.Verify();
            Week20DevPanelVerification.Verify();
            UserArtworkVerification.Verify();
            BetaVerify0ContractVerification.Verify();
            Debug.Log("Magic-1 regression verification passed.");
        }

        [MenuItem("Trickal Fan Game/Power/Verify Magic-1 Rolet Magic Tool")]
        public static void Verify()
        {
            ItemDefinition tool = ValidateContract();
            List<ItemDefinition> pool = ValidateAcquisitionPath(tool, out RoomGraphAssembler assembler,
                out ChestContentTable table);
            ValidateRoll(pool, table);
            ValidateRebuild(pool);
            ValidateAcquireEffectsAndSP();
            ValidatePitFall();
            ValidateUse(tool, assembler, table, pool);
            Debug.Log("Magic-1 verification passed: 롤렛의 마술도구 is an Epic jjangsem spell with its artwork in the chest " +
                      "jjangsem list only, rolls 50/50 from the Run seed and use count, rerolls every stack from every " +
                      "artifact by reward weight or stacks one held artifact, leaves exactly the effects of the new " +
                      "stacks without Run records, gives acquire effects only to new stacks, lands a player who lost " +
                      "the wings (one over a pit falls in and the Run ends) and is refused without an artifact.");
        }

        private static ItemDefinition ValidateContract()
        {
            ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(Magic1RoletMagicToolSetup.ItemPath);
            Assert(item != null, $"Run Magic-1 setup first: {Magic1RoletMagicToolSetup.ItemId} is missing.");
            Assert(item.ItemId == "jjangsem-rolet-magic-tool" && item.DisplayName == "롤렛의 마술도구" &&
                   item.Kind == ItemKind.JjangsemSpell && item.Rarity == ItemRarity.Epic && item.IsActive &&
                   item.MaxStacks == 1 && item.IsValid && item.IsSingleUse,
                "롤렛의 마술도구 must be an active Rare jjangsem spell with one stack.");
            Assert(item.Effects.Count == 1 && item.Effects[0].EffectType == ItemEffectType.ReplaceHeldArtifacts &&
                   (int)ItemEffectType.ReplaceHeldArtifacts == 95 &&
                   (int)ItemEffectType.RerollCurrentRoomRewards == 94 &&
                   new ItemEffectEntry(ItemEffectType.ReplaceHeldArtifacts).TryValidate(out _),
                "The magic tool must use ReplaceHeldArtifacts (95, appended) without value fields.");
            string description = ArtifactEffectDescription.Build(item);
            Assert(description.Contains("아티팩트") && !description.Contains("ReplaceHeldArtifacts"),
                "The magic tool needs a Korean description.");
            Assert(UserArtwork.Load(item.ItemId) != null, "The magic tool must show the user artwork.");
            return item;
        }

        private static List<ItemDefinition> ValidateAcquisitionPath(ItemDefinition tool,
            out RoomGraphAssembler assembler, out ChestContentTable table)
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            table = AssetDatabase.LoadAssetAtPath<ChestContentTable>(Week22Chest1Setup.ChestContentTablePath);
            Assert(table != null && table.TryValidate(out _), "The chest content table is missing or invalid.");
            Assert(table.JjangsemSpells.Contains(tool) && !table.Spells.Contains(tool) &&
                   !table.GoldenExclusiveArtifacts.Contains(tool),
                "The magic tool must be in the chest table's jjangsem spell list only.");
            bool diamondHolds = false;
            for (int index = 0; index < 8192 && !diamondHolds; index++)
                diamondHolds = table.RollContents(RoomClearRewardSpawner.DeriveChestSeed(index * 104729 + 7),
                    ChestKind.Diamond).Spell == tool;
            Assert(diamondHolds, "A diamond chest must be able to hold the magic tool.");
            assembler = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<RoomGraphAssembler>(true)).Single();
            Assert(!assembler.SelectionRewardPool.Contains(tool),
                "The magic tool must not join the selection reward pool or the shop stock that shares it.");

            List<ItemDefinition> pool = RoletMagicTool.BuildPool(
                assembler.SelectionRewardPool.Concat(table.GoldenExclusiveArtifacts).ToList());
            Assert(pool.Count > 20 && pool.All(item => item.Kind == ItemKind.Artifact) &&
                   table.GoldenExclusiveArtifacts.All(pool.Contains) &&
                   pool.Select(item => item.Rarity).Distinct().Count() == 4,
                "The magic tool must draw from every artifact of every rarity, golden exclusives included.");
            return pool;
        }

        private static void ValidateRoll(List<ItemDefinition> pool, ChestContentTable table)
        {
            ItemDefinition sword = ArtifactVerificationFixtures.LoadItem("item-01");
            ItemDefinition awl = ArtifactVerificationFixtures.LoadItem("item-12");
            ItemDefinition rim = ArtifactVerificationFixtures.LoadItem(Stack0ArtifactStackSetup.RimScytheId);
            ItemDefinition wings = ArtifactVerificationFixtures.LoadItem(Stack0ArtifactStackSetup.FakeWingsId);
            ItemDefinition[] held = { sword, sword, rim, wings, awl };

            Assert(RoletMagicTool.Roll(7, 0, Array.Empty<ItemDefinition>(), pool).Outcome == MagicToolOutcome.None,
                "Without an artifact the roll must change nothing.");
            int rerolls = 0;
            int stacks = 0;
            bool rarityChanged = false;
            bool goldenDrawn = false;
            for (int use = 0; use < 2000; use++)
            {
                MagicToolResult result = RoletMagicTool.Roll(12345, use, held, pool);
                MagicToolResult replay = RoletMagicTool.Roll(12345, use, held, pool);
                Assert(result.Outcome == replay.Outcome && result.After.SequenceEqual(replay.After) &&
                       result.UseIndex == use && result.Before.SequenceEqual(held),
                    "The same Run seed and use index must replay the same result.");
                Assert(result.After.Count == held.Length, "The tool keeps the number of artifact stacks.");
                if (result.Outcome == MagicToolOutcome.StackOne)
                {
                    stacks++;
                    Assert(held.Contains(result.StackedOn) && result.After.All(item => item == result.StackedOn),
                        "Stacking turns every stack into one held artifact.");
                    continue;
                }

                Assert(result.Outcome == MagicToolOutcome.RerollAll && result.StackedOn == null,
                    "Each use either rerolls everything or stacks one artifact.");
                rerolls++;
                Assert(result.After.All(pool.Contains), "Rerolled stacks must come from the artifact pool.");
                foreach (ItemDefinition item in result.After.Distinct())
                    Assert(item.MaxStacks <= 0 || result.After.Count(other => other == item) <= item.MaxStacks,
                        $"A reroll must not draw {item.ItemId} past its effect cap.");
                for (int index = 0; index < held.Length; index++)
                    rarityChanged |= result.After[index].Rarity != held[index].Rarity;
                goldenDrawn |= result.After.Any(table.GoldenExclusiveArtifacts.Contains);
            }

            Assert(rerolls > 850 && stacks > 850, $"The two effects must be 50/50 (reroll {rerolls}, stack {stacks}).");
            Assert(rarityChanged, "A reroll draws from every rarity, not the same rarity.");
            Assert(goldenDrawn, "A reroll must be able to draw a golden chest exclusive artifact.");
            Assert(RoletMagicTool.Roll(12345, 0, held, pool).After
                       .SequenceEqual(RoletMagicTool.Roll(12345, 0, held, pool.AsEnumerable().Reverse().ToList()).After),
                "The draw must not depend on the order of the pool list.");
        }

        // A player who held X and had it replaced by Y must end with exactly the effects of a player who picked up Y.
        private static void ValidateRebuild(List<ItemDefinition> pool)
        {
            ItemDefinition sword = ArtifactVerificationFixtures.LoadItem("item-01");
            ItemDefinition rim = ArtifactVerificationFixtures.LoadItem(Stack0ArtifactStackSetup.RimScytheId);
            ItemDefinition wings = ArtifactVerificationFixtures.LoadItem(Stack0ArtifactStackSetup.FakeWingsId);
            ItemDefinition dynamite = ArtifactVerificationFixtures.LoadItem(Stack0ArtifactStackSetup.MariDynamiteId);
            List<ItemDefinition> others = pool.Where(item => item != wings && item != dynamite).ToList();
            List<ItemDefinition> before = others.Where((_, index) => index % 2 == 0).ToList();
            List<ItemDefinition> after = others.Where((_, index) => index % 2 == 1).ToList();
            before.AddRange(new[] { wings, dynamite, sword, sword });
            after.AddRange(new[] { rim, rim, rim, sword });

            GameObject root = new("Magic-1 Rebuild Verification");
            try
            {
                PlayerInventory replaced = CreatePlayer(root, before);
                PlayerFlight flight = replaced.GetComponent<PlayerFlight>();
                Assert(flight != null && flight.IsFlying && replaced.GetComponent<PlayerDynamite>().IsConfigured,
                    "The wings and the dynamite must be active before the tool.");
                int records = replaced.AcquiredItems.Count;
                int replacedEvents = 0;
                replaced.ArtifactsReplaced += () => replacedEvents++;
                Assert(replaced.ReplaceArtifacts(after), "Replacing valid artifacts must succeed.");

                PlayerInventory fresh = CreatePlayer(root, after);
                AssertSameEffects(replaced, fresh, "after a replacement");
                Assert(replacedEvents == 1, "A replacement must notify the views once.");
                Assert(replaced.AcquiredItems.Count == records && records == before.Count,
                    "A replacement must not add or remove Run records (contract 23 §10).");
                foreach (ItemDefinition item in after.Except(before))
                    Assert(!replaced.TryGetRecordedRarity(item.ItemId, out _),
                        $"{item.ItemId} came from the tool, so it must not count for experience.");
                Assert(!flight.IsFlying && flight.Shadow == null && !replaced.GetComponent<PlayerDynamite>().IsConfigured,
                    "Losing the wings lands the player and losing the dynamite makes bombs ordinary.");
                Assert(replaced.GetHeldArtifactStacks().Count == after.Count &&
                       after.Distinct().All(item =>
                           replaced.GetStackCount(item.ItemId) == after.Count(other => other == item)) &&
                       before.Except(after).All(item => replaced.GetStackCount(item.ItemId) == 0),
                    "The held stacks must be exactly the new ones.");

                Assert(replaced.ReplaceArtifacts(Array.Empty<ItemDefinition>()),
                    "Replacing with no artifact must succeed.");
                AssertSameEffects(replaced, CreatePlayer(root, Array.Empty<ItemDefinition>()), "after losing everything");
                Assert(!replaced.ReplaceArtifacts(new[] { ArtifactVerificationFixtures.LoadItem(RoletMagicTool.ItemId) }),
                    "Only artifacts may replace the held artifacts.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void ValidateAcquireEffectsAndSP()
        {
            ItemDefinition balloon = ArtifactVerificationFixtures.LoadItem("item-02");
            ItemDefinition staff = ArtifactVerificationFixtures.LoadItem(Stack0ArtifactStackSetup.ErpinStaffId);
            GameObject root = new("Magic-1 Acquire Verification");
            try
            {
                PlayerInventory inventory = CreatePlayer(root, new[] { balloon });
                Health health = inventory.GetComponent<Health>();
                health.SetShield(0f);
                Assert(inventory.ReplaceArtifacts(new[] { balloon }) && Mathf.Approximately(health.CurrentShield, 0f),
                    "A stack held before the tool must not give its acquire shield again.");
                Assert(inventory.ReplaceArtifacts(new[] { balloon, balloon }) && health.CurrentShield > 0f,
                    "A stack the tool adds must give its acquire shield (G6).");

                PlayerSP sp = inventory.GetComponent<PlayerSP>();
                int baseMax = sp.MaxSP;
                Assert(inventory.ReplaceArtifacts(new[] { staff }) && sp.MaxSP == baseMax + 1,
                    "에르핀의 지팡이 from the tool must raise the SP maximum.");
                sp.TryAdd(sp.MaxSP);
                int fullSP = sp.CurrentSP;
                Assert(inventory.ReplaceArtifacts(new[] { staff, staff }) && sp.MaxSP == baseMax + 1 &&
                       sp.CurrentSP == fullSP,
                    "A staff that stays must not cut SP, and its SP bonus stops at one staff.");
                Assert(inventory.ReplaceArtifacts(Array.Empty<ItemDefinition>()) && sp.MaxSP == baseMax &&
                       sp.CurrentSP <= baseMax,
                    "Losing the staff lowers the SP maximum again.");
                float max = health.MaxHealth;
                health.SetShield(0f);
                Assert(inventory.ReplaceArtifacts(new[] { balloon }) && health.MaxHealth > max &&
                       Mathf.Approximately(health.CurrentHealth, health.MaxHealth),
                    "A higher maximum from the tool heals the added health like an acquisition.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // User decision 2026-12-02: losing the wings over a pit shrinks the player away and ends the Run, whatever
        // would otherwise save them; on solid ground the player just lands.
        private static void ValidatePitFall()
        {
            ItemDefinition wings = ArtifactVerificationFixtures.LoadItem(Stack0ArtifactStackSetup.FakeWingsId);
            ItemDefinition dagger = ArtifactVerificationFixtures.LoadItem(Stack0ArtifactStackSetup.LeviDaggerId);
            Assert(RoomPit.Layer >= 0, "The Pit layer is missing.");
            GameObject root = new("Magic-1 Pit Fall Verification");
            try
            {
                GameObject pit = new("Magic-1 Pit", typeof(BoxCollider2D));
                pit.transform.SetParent(root.transform);
                pit.transform.position = new Vector2(20f, 0f);
                pit.layer = RoomPit.Layer;
                pit.GetComponent<BoxCollider2D>().size = new Vector2(3f, 3f);

                GameObject grounded = ArtifactVerificationFixtures.CreatePlayer(root.transform, Vector2.zero,
                    typeof(PlayerDeathReason));
                GameObject hovering = ArtifactVerificationFixtures.CreatePlayer(root.transform, new Vector2(20f, 0f),
                    typeof(PlayerDeathReason));
                Physics2D.SyncTransforms();
                Assert(!PlayerPitFall.IsOverPit(grounded) && PlayerPitFall.IsOverPit(hovering),
                    "Only the player above the pit stands on it.");

                PlayerInventory groundedInventory = grounded.GetComponent<PlayerInventory>();
                Assert(groundedInventory.TryAcquire(wings) && groundedInventory.ReplaceArtifacts(Array.Empty<ItemDefinition>()),
                    "The grounded player must lose the wings.");
                Assert(!grounded.GetComponent<PlayerFlight>().IsFlying && grounded.GetComponent<PlayerPitFall>() == null &&
                       !grounded.GetComponent<Health>().IsDead,
                    "Losing the wings on solid ground only lands the player.");

                PlayerInventory inventory = hovering.GetComponent<PlayerInventory>();
                Health health = hovering.GetComponent<Health>();
                Vector3 scale = hovering.transform.localScale;
                Assert(inventory.TryAcquire(wings) && inventory.TryAcquire(dagger) &&
                       inventory.ReplaceArtifacts(new[] { dagger }),
                    "The hovering player must lose the wings and keep the dagger.");
                PlayerPitFall fall = hovering.GetComponent<PlayerPitFall>();
                Assert(fall != null && fall.IsFalling && !health.IsDead &&
                       (hovering.GetComponent<Rigidbody2D>().excludeLayers & (1 << RoomPit.Layer)) != 0,
                    "Losing the wings over a pit starts the fall, and the pit does not push the body out.");
                fall.Advance(PlayerPitFall.FallSeconds * 0.5f);
                Assert(!health.IsDead && hovering.transform.localScale.x < scale.x && hovering.transform.localScale.x > 0f,
                    "The player shrinks while falling.");
                fall.Advance(PlayerPitFall.FallSeconds);
                Assert(health.IsDead && hovering.transform.localScale == Vector3.zero &&
                       hovering.GetComponent<PlayerDeathReason>().CurrentReason == PlayerPitFall.DeathReason &&
                       health.KillingBlow.SourceDisplayName == PlayerPitFall.DeathDisplayName,
                    "The fall ends the Run as a hazard death even with 레비의 단도.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void ValidateUse(ItemDefinition tool, RoomGraphAssembler assembler, ChestContentTable table,
            List<ItemDefinition> pool)
        {
            SingleUseItemPickup prefab =
                AssetDatabase.LoadAssetAtPath<SingleUseItemPickup>(Week21Slot0Setup.PickupPrefabPath);
            Assert(prefab != null, "Run Slot-0 setup first: the single-use pickup Prefab is missing.");
            GameObject root = new("Magic-1 Use Verification");
            try
            {
                RunProgress progress = new GameObject("Magic-1 Progress", typeof(RunProgress))
                    .GetComponent<RunProgress>();
                progress.transform.SetParent(root.transform);
                GameObject player = ArtifactVerificationFixtures.CreatePlayer(root.transform, Vector2.zero,
                    typeof(PlayerSpellSlot));
                PlayerInventory inventory = player.GetComponent<PlayerInventory>();
                PlayerSpellSlot slot = player.GetComponent<PlayerSpellSlot>();
                PlayerSingleUseEffects effects = player.GetComponent<PlayerSingleUseEffects>();
                SetField(inventory, "runProgress", progress);
                SetField(effects, "chestContentTable", table);
                SetField(effects, "roomAssembler", assembler);
                slot.Configure(progress, prefab);
                ArtifactVerificationFixtures.Invoke(slot, "Awake");
                ArtifactVerificationFixtures.Invoke(effects, "Awake");
                Assert(effects.CollectMagicToolArtifactPool().SequenceEqual(pool),
                    "The executor must draw from every artifact.");

                SingleUseItemPickup pickup = Object.Instantiate(prefab, root.transform);
                pickup.Configure(tool, "magic-1-tool", false);
                Assert(slot.TryCollect(pickup) && slot.HeldDefinition == tool, "The slot must take the magic tool.");
                Assert(slot.TryUse() == SpellSlotUseResult.ConditionNotMet && slot.HeldDefinition == tool &&
                       progress.MagicToolUseCount == 0,
                    "Without an artifact the tool is refused and kept.");

                ItemDefinition[] held =
                {
                    ArtifactVerificationFixtures.LoadItem("item-01"),
                    ArtifactVerificationFixtures.LoadItem("item-12"),
                    ArtifactVerificationFixtures.LoadItem(Stack0ArtifactStackSetup.RimScytheId),
                };
                foreach (ItemDefinition item in held) Assert(inventory.TryAcquire(item), $"{item.ItemId} must be held.");
                int records = inventory.AcquiredItems.Count;
                List<ItemDefinition> stacks = inventory.GetHeldArtifactStacks();
                MagicToolResult expected = RoletMagicTool.Roll(progress.RunSeed, 0, stacks, pool);
                Assert(slot.TryUse() == SpellSlotUseResult.Used && !slot.HasItem && progress.MagicToolUseCount == 1,
                    "With an artifact the tool is used and counted.");
                MagicToolResult result = effects.LastMagicTool;
                Assert(result != null && result.Outcome == expected.Outcome && result.After.SequenceEqual(expected.After),
                    "The use must follow the Run seed and use count.");
                Assert(SameMultiset(inventory.GetHeldArtifactStacks(), expected.After),
                    "The inventory must hold exactly the rolled stacks.");
                Assert(inventory.AcquiredItems.Count == records &&
                       inventory.AcquiredItems.Count(record => record.ItemId == tool.ItemId) == 1,
                    "Only the tool itself is a Run record; the changed artifacts are not (contract 23 §10).");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static PlayerInventory CreatePlayer(GameObject root, IEnumerable<ItemDefinition> artifacts)
        {
            PlayerInventory inventory = ArtifactVerificationFixtures.CreatePlayer(root.transform, Vector2.zero)
                .GetComponent<PlayerInventory>();
            foreach (ItemDefinition item in artifacts)
                Assert(inventory.TryAcquire(item), $"The test player must acquire {item.ItemId}.");
            return inventory;
        }

        private static void AssertSameEffects(PlayerInventory actual, PlayerInventory expected, string when)
        {
            string left = Describe(actual);
            string right = Describe(expected);
            Assert(left == right, $"The replaced player's effects differ from a fresh player's {when}.\n" +
                                  $"replaced: {left}\nfresh:    {right}");
        }

        private static string Describe(PlayerInventory inventory)
        {
            PlayerStats stats = inventory.GetComponent<PlayerStats>();
            Health health = inventory.GetComponent<Health>();
            PlayerSP sp = inventory.GetComponent<PlayerSP>();
            List<string> values = new()
            {
                $"atk {stats.AttackDamage:0.###}", $"aspd {stats.AttackSpeed:0.###}", $"ms {stats.MoveSpeed:0.###}",
                $"crit {stats.CriticalChance:0.###}", $"critDmg {stats.CriticalDamageMultiplier:0.###}",
                $"shots {stats.ProjectileCount}", $"pierce {stats.PierceCount}", $"maxHp {stats.MaxHealth:0.###}",
                $"hpMax {health.MaxHealth:0.###}", $"skill {stats.SkillDamageMultiplier:0.###}",
                $"ult {stats.UltimateDamageMultiplier:0.###}", $"ultCd {stats.UltimateCooldownMultiplier:0.###}",
                $"shotSpeed {stats.ProjectileSpeedMultiplier:0.###}",
                $"range {stats.ProjectileLifetimeMultiplier:0.###}", $"size {stats.ProjectileSizeMultiplier:0.###}",
                $"body {stats.PlayerSizeMultiplier:0.###}", $"basic {stats.BasicAttackRoomDamageMultiplier:0.###}",
                $"basicPenalty {stats.BasicAttackDamagePenalty:0.###}", $"heal {stats.HealOnKill:0.###}",
                $"healPct {stats.HealOnKillMaxHealthPercent:0.###}",
                $"periodic {stats.PeriodicKillHealAmount:0.###}/{stats.PeriodicKillHealInterval}",
                $"execute {stats.ExecuteHealthThreshold:0.###}", $"tick {stats.StatusTickDamagePercentBonus:0.###}",
                $"burn {stats.BasicAttackBurn.Chance:0.###}", $"poison {stats.BasicAttackPoison.Chance:0.###}",
                $"shock {stats.BasicAttackShock.Chance:0.###}", $"bounce {stats.ProjectileBounce.BounceCount}",
                $"split {stats.ProjectileSplitSettings.IsEnabled}", $"water {stats.HasWaterStream}",
                $"burnSource {stats.HasBurnSource}", $"shieldBonus {health.ShieldGainBonus:0.###}",
                $"maxSp {sp.MaxSP}", $"synergy {inventory.IsMultiShotPierceSynergyActive}",
            };
            // A cleared component stays on the player with nothing configured, which is the same as no component.
            if (inventory.TryGetComponent(out PlayerDamageAura aura) && aura.StackCount > 0)
                values.Add($"aura {aura.StackCount}");
            if (inventory.TryGetComponent(out PlayerCombatRoomShield belt) && belt.ShieldAmount > 0f)
                values.Add($"belt {belt.ShieldAmount:0.###}");
            if (inventory.TryGetComponent(out PlayerBasicAttackLightning lightning) && lightning.IsConfigured)
                values.Add($"lightning {lightning.RequiredHitCount}/{lightning.DamageMultiplier:0.###}");
            if (inventory.TryGetComponent(out PlayerBasicAttackExplosion explosion) && explosion.IsConfigured)
                values.Add($"explosion {explosion.RequiredHitCount}/{explosion.DamageMultiplier:0.###}");
            if (inventory.TryGetComponent(out PlayerSkillCastHeal castHeal) && castHeal.IsConfigured)
                values.Add($"castHeal {castHeal.RequiredCastCount}");
            if (inventory.TryGetComponent(out PlayerKillFrenzy frenzy) && frenzy.IsConfigured)
                values.Add($"frenzy {frenzy.BasicAttackDamagePerStack:0.###}/{frenzy.AttackSpeedPerStack:0.###}");
            if (inventory.TryGetComponent(out PlayerLowHealthRecovery recovery) && recovery.IsConfigured)
                values.Add("lifeGem");
            if (inventory.TryGetComponent(out PlayerDeathWard ward) && ward.IsConfigured) values.Add("deathWard");
            if (inventory.TryGetComponent(out PlayerDynamite dynamite) && dynamite.IsConfigured) values.Add("dynamite");
            if (inventory.TryGetComponent(out PlayerWaterStream water) && water.IsConfigured) values.Add("waterStream");
            if (inventory.TryGetComponent(out PlayerFlight flight) && flight.IsFlying) values.Add("flying");
            foreach (ItemDefinition item in inventory.AcquiredDefinitions.OrderBy(item => item.ItemId, StringComparer.Ordinal))
                values.Add($"{item.ItemId}x{inventory.GetStackCount(item.ItemId)}");
            return string.Join(", ", values);
        }

        private static bool SameMultiset(IEnumerable<ItemDefinition> left, IEnumerable<ItemDefinition> right) =>
            left.OrderBy(item => item.ItemId, StringComparer.Ordinal)
                .SequenceEqual(right.OrderBy(item => item.ItemId, StringComparer.Ordinal));

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null) throw new InvalidOperationException($"Field {fieldName} was not found.");
            field.SetValue(target, value);
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[Magic-1] " + message);
        }
    }
}
