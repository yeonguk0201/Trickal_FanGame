using System;
using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Item;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Rarity-0 (2026-12-03, user decision): the jjangsem spells, 리스티의 게임 컨트롤러 and 아이시아의 지갑 are Epic (전설),
    // 아멜리아의 러브레터 and 갑옷축제 초대장 Common, 네티의 보물 지도 Rare; 파스텔빛 소풍 and 네티의 보물 지도 are renamed with
    // their IDs kept. Every spell draw weighs a spell by its rarity with the artifact weights (60/25/12/3), and the golden
    // chest gives one artifact of at least Rare (Week22Chest2Verification checks the chest side).
    public static class Rarity0SpellRarityVerification
    {
        private static readonly (string Id, ItemRarity Rarity, string Name)[] Expected =
        {
            ("jjangsem-bigwood-fruit", ItemRarity.Epic, null),
            ("jjangsem-ellis-fake-magic", ItemRarity.Epic, null),
            ("jjangsem-melune-card", ItemRarity.Epic, null),
            ("jjangsem-pastel-light", ItemRarity.Epic, "파스텔빛 소풍"),
            ("jjangsem-rolet-magic-tool", ItemRarity.Epic, null),
            ("jjangsem-surprise-box", ItemRarity.Epic, null),
            ("jjangsem-suspicious-potion", ItemRarity.Epic, null),
            ("jjangsem-thread-of-reason", ItemRarity.Epic, null),
            ("single-spell-listy-game-controller", ItemRarity.Epic, null),
            ("artifact-aisia-wallet", ItemRarity.Epic, null),
            ("single-spell-amelia-love-letter", ItemRarity.Common, null),
            ("single-spell-armor-festival-invitation", ItemRarity.Common, null),
            ("single-spell-netti-map", ItemRarity.Rare, "네티의 보물 지도"),
        };

        // The spell, chest, obstacle, shop and reroll paths this slice touched, and the contract and text checks.
        public static void VerifyWithRegressionsBatch()
        {
            Verify();
            Week22Chest2Verification.Verify();
            Balance1ChestRewardVerification.Verify();
            Week22Flight0Verification.Verify();
            Week23Artifact3Verification.Verify();
            Week23Obstacle5Verification.Verify();
            Shop2SpellSupplyVerification.Verify();
            Reroll0GameControllerVerification.Verify();
            Magic1RoletMagicToolVerification.Verify();
            FakeMagic0EllisFakeMagicVerification.Verify();
            Week22Jjangsem0Verification.Verify();
            Week22Jjangsem1Verification.Verify();
            Week26Jjangsem2Verification.Verify();
            Week22Spell5Verification.Verify();
            Week26Spell6Verification.Verify();
            Week13Hud7CVerification.Verify();
            Week20DevPanelVerification.Verify();
            UserArtworkVerification.Verify();
            BetaVerify0ContractVerification.Verify();
            Debug.Log("Rarity-0 regression verification passed.");
        }

        [MenuItem("Trickal Fan Game/Power/Verify Rarity-0 Spell Rarity")]
        public static void Verify()
        {
            foreach ((string id, ItemRarity rarity, string name) in Expected)
            {
                ItemDefinition item = ArtifactVerificationFixtures.LoadItem(id);
                Assert(item != null && item.Rarity == rarity && item.IsValid,
                    $"{id} must be {rarity}, not {item?.Rarity}.");
                Assert(name == null || item.DisplayName == name, $"{id} must be named {name}, not {item.DisplayName}.");
            }

            ChestContentTable table =
                AssetDatabase.LoadAssetAtPath<ChestContentTable>(Week22Chest1Setup.ChestContentTablePath);
            Assert(table != null && table.TryValidate(out _), "The chest content table is missing or invalid.");
            List<ItemDefinition> spells = table.Spells.ToList();
            Assert(spells.Select(spell => spell.Rarity).Distinct().Count() >= 3,
                "The chest spell list must mix rarities for the weights to matter.");

            // The selector itself, by unit and by hash.
            const int samples = 40000;
            Dictionary<ItemRarity, int> byUnit = new();
            Dictionary<ItemRarity, int> byHash = new();
            for (int index = 0; index < samples; index++)
            {
                Count(byUnit, spells[SpellRaritySelector.PickIndex(spells, (index + 0.5d) / samples)]);
                Count(byHash, spells[SpellRaritySelector.PickIndex(spells,
                    unchecked((uint)FloorGenerator.DeriveSeed(index * 7919 + 1, index, 0x52415249u)))]);
            }

            AssertShares(spells, byUnit, samples, 0.005f, "unit picks");
            AssertShares(spells, byHash, samples, 0.02f, "hash picks");

            // A diamond chest's normal spells now follow the weights; the jjangsem share stays 25%.
            Dictionary<ItemRarity, int> diamond = new();
            int normal = 0;
            for (int index = 0; index < samples; index++)
            {
                ChestContents contents = table.RollContents(RoomClearRewardSpawner.DeriveChestSeed(index * 104729 + 5),
                    ChestKind.Diamond);
                if (contents.Spell == null || contents.Spell.Kind == ItemKind.JjangsemSpell) continue;
                Count(diamond, contents.Spell);
                normal++;
            }

            AssertShares(spells, diamond, normal, 0.02f, "diamond chest spells");
            Debug.Log("Rarity-0 verification passed: 13 rarities and 2 names match the user decision, and chest " +
                      "spells weigh 60/25/12/3 by rarity.");
        }

        private static void Count(Dictionary<ItemRarity, int> counts, ItemDefinition spell) =>
            counts[spell.Rarity] = counts.TryGetValue(spell.Rarity, out int count) ? count + 1 : 1;

        private static void AssertShares(List<ItemDefinition> spells, Dictionary<ItemRarity, int> counts, int samples,
            float tolerance, string what)
        {
            int total = spells.Sum(SpellRaritySelector.WeightOf);
            foreach (IGrouping<ItemRarity, ItemDefinition> group in spells.GroupBy(spell => spell.Rarity))
            {
                float expected = group.Sum(SpellRaritySelector.WeightOf) / (float)total;
                float actual = (counts.TryGetValue(group.Key, out int count) ? count : 0) / (float)samples;
                Assert(Math.Abs(actual - expected) <= tolerance,
                    $"{what}: {group.Key} spells came {actual:P1}, expected {expected:P1}.");
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[Rarity-0] " + message);
        }
    }
}
