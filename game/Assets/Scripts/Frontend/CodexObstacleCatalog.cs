using System;
using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Room;
using TrickalFanGame.Resource;
using UnityEngine;

namespace TrickalFanGame.Frontend
{
    public enum CodexObstacleGroup
    {
        Obstacle = 0,
        Trap = 1,
    }

    // Codex-1 (docs/42): one entry of the 도감 장애물 tab. Codex setup fills the data references: a special obstacle
    // points at its ObstacleVariantDefinition, so its hits, break rule and drops are always the asset's; a rock, a
    // tree and an obstacle trap (불, 가시 돌, 독버섯) carry the values of the kind setup reads them from.
    [Serializable]
    public sealed class CodexObstacleEntry
    {
        [SerializeField] private string id;
        [SerializeField] private CodexObstacleGroup group;
        [SerializeField] private ObstacleVariantDefinition variant;
        [SerializeField] private ResourceDropTable dropTable;
        [Tooltip("0이면 부술 수 없는 함정입니다.")]
        [SerializeField, Min(0)] private int requiredHits;
        [SerializeField] private ObstacleBreakRule breakRule;

        public CodexObstacleEntry(string configuredId, CodexObstacleGroup configuredGroup,
            ObstacleVariantDefinition configuredVariant, ResourceDropTable configuredDropTable,
            int configuredRequiredHits, ObstacleBreakRule configuredBreakRule)
        {
            id = configuredId;
            group = configuredGroup;
            variant = configuredVariant;
            dropTable = configuredDropTable;
            requiredHits = Mathf.Max(0, configuredRequiredHits);
            breakRule = configuredBreakRule;
        }

        // A variant ID ("rock", "sist-vault") for an obstacle, the trap artwork ID ("trap-fire") for a trap.
        public string Id => id;
        public CodexObstacleGroup Group => group;
        public bool IsTrap => group == CodexObstacleGroup.Trap;
        public ObstacleVariantDefinition Variant => variant;
        public ResourceDropTable DropTable => variant != null ? variant.DropTable : dropTable;
        public int RequiredHits => variant != null ? variant.RequiredHits : requiredHits;
        public ObstacleBreakRule BreakRule => variant != null ? variant.BreakRule : breakRule;
        public bool Breakable => variant != null || requiredHits > 0;
        public string ArtworkId => IsTrap ? id : "obstacle-" + id;
        public CodexObstacleText Text => CodexObstacleCatalog.TextOf(id);
    }

    // The on-screen words of one codex obstacle or trap (docs/game/obstacles.md, shortened for the screen).
    public sealed class CodexObstacleText
    {
        public CodexObstacleText(string id, CodexObstacleGroup group, string name, string description,
            string removal = null, string breakVerb = "부서짐", params string[] effects)
        {
            Id = id;
            Group = group;
            Name = name;
            Description = description;
            Removal = removal;
            BreakVerb = breakVerb;
            Effects = effects ?? Array.Empty<string>();
        }

        public string Id { get; }
        public CodexObstacleGroup Group { get; }
        public string Name { get; }
        public string Description { get; }
        // How a trap without hits goes away; null means the line is made from the hit count and break rule.
        public string Removal { get; }
        public string BreakVerb { get; }
        public IReadOnlyList<string> Effects { get; }
    }

    // Codex-1: which kinds the 장애물 tab lists, in screen order, and their words. Names are the layout editor names
    // (the official names, docs/game/obstacles.md), except 바닥 가시, shown as 가시 함정 (user decision 2026-12-16). Drops are never written here: CodexObstacleDrops makes them from
    // the drop data. Basic obstacles come first, then the special ones in the layout legend order.
    public static class CodexObstacleCatalog
    {
        public const string TrapDividerLabel = "함정";
        public const string DropsHeading = "부수면 나오는 것";
        public const string EffectsHeading = "피해·효과";
        public const string ObstacleBadge = "장애물";
        public const string TrapBadge = "함정";
        public const string UnknownBadge = "미발견";
        public const string UnknownDescription = "아직 부순 적 없는 장애물입니다.";
        public const string NoDrops = "아무것도 나오지 않음";

        private const CodexObstacleGroup O = CodexObstacleGroup.Obstacle;
        private const CodexObstacleGroup T = CodexObstacleGroup.Trap;

        public static readonly CodexObstacleText[] Texts =
        {
            new("rock", O, "돌", "방 곳곳에서 길을 막는 돌입니다."),
            new("tree", O, "나무", "날아서도 지나갈 수 없습니다. 나무 뒤에 가려진 것은 어두운 그림자로 보입니다."),
            // Drop-1: the one-hit pot, after the basic obstacles.
            new(PumpkinBreakEffect.VariantId, O, "호박", "한 번만 쳐도 부서지는 호박입니다."),
            new("marie-bomb-box", O, "마리의 폭탄상자", "폭탄이 많이 든 상자입니다."),
            new("gold-rock", O, "황금돌", "골드가 박힌 돌입니다."),
            new("mayo-key-bundle", O, "마요의 열쇠꾸러미", "열쇠가 든 꾸러미입니다."),
            new("erpin-snack-box", O, "에르핀의 간식상자", "SP가 든 간식상자입니다."),
            new("eshur-bread-box", O, "에슈르의 빵상자", "하트가 든 빵상자입니다."),
            new("ricotta-food-box", O, "리코타의 음식상자", "하트와 SP가 넉넉히 든 음식상자입니다."),
            new("sist-vault", O, "시스트의 금고",
                "공격으로는 열리지 않습니다. 열쇠를 가지고 닿으면 열쇠 1개를 써서 열립니다."),
            new("explosive-box", O, "폭발 상자", "부서지면 폭탄처럼 터집니다. 옆의 폭발 상자도 이어서 터집니다."),
            new("shady-random-box", O, "셰이디의 랜덤박스",
                "무엇이 나올지 모르는 상자입니다. 터지거나 쥬비가 나오기도 하고, 빈 상자일 때도 있습니다."),
            new("mayo-collection-box", O, "마요의 수집품 상자", "마요가 모은 물건이 든 상자입니다. 아티팩트가 들어 있기도 합니다."),
            new("beehive", O, "벌집", "맞을 때마다 쥬비가 나옵니다."),

            new("trap-floor-spikes", T, "가시 함정", "늘 솟아 있는 가시입니다.", "없앨 수 없음", "부서짐",
                "밟으면 하트 반 칸 피해", "날고 있으면 건너뜀"),
            new("trap-periodic-spikes", T, "주기 가시", "가시가 일정한 간격으로 올라왔다 내려갑니다.", "없앨 수 없음", "부서짐",
                "올라온 가시를 밟으면 하트 반 칸 피해", "올라오기 전에 경고 그림이 보임", "날고 있으면 건너뜀"),
            new("trap-damage-puddle", T, "독 장판", "밟고 있으면 계속 피해를 입는 독 웅덩이입니다.", "없앨 수 없음", "부서짐",
                "밟고 있으면 1초마다 하트 반 칸 피해", "날고 있으면 건너뜀"),
            new("trap-spiderweb", T, "거미줄", "밟으면 발이 묶여 느려집니다.", "폭탄으로만 없앨 수 있음", "부서짐",
                "밟고 있는 동안 느려짐, 피해는 없음", "날고 있으면 건너뜀"),
            new("trap-mud-cake", T, "진흙케이크", "밟으면 터지는 진흙 덩어리입니다.", "공격 1번이나 폭탄으로 안전하게 터뜨림", "부서짐",
                "밟으면 터지며 하트 반 칸 피해", "터진 자리의 진흙 위에서 잠시 느려짐"),
            new("trap-fire", T, "불", "타오르는 불입니다. 날아서도 지나갈 수 없습니다.", null, "꺼짐",
                "닿으면 하트 반 칸 피해", "샤샤의 항아리 물줄기로도 꺼짐"),
            new("trap-spiked-rock", T, "가시 돌", "가시가 돋은 돌입니다.", null, "부서짐",
                "닿으면 하트 반 칸 피해"),
            new("trap-poison-mushroom", T, "독버섯", "부수면 잠시 독가스가 퍼지는 버섯입니다.", null, "부서짐",
                "독가스에 닿으면 하트 반 칸 피해", "독가스 속의 적은 중독됨"),
        };

        public static CodexObstacleText TextOf(string id) => Texts.FirstOrDefault(text => text.Id == id);

        public static int OrderOf(string id) => Array.FindIndex(Texts, text => text.Id == id);

        // What the 장애물 tab shows for an entry the player can see.
        public static bool IsVisible(CodexObstacleEntry entry, Func<string, bool> broken) =>
            entry != null && (entry.IsTrap || broken(entry.Id));

        // The line under the name: how the kind breaks, made from its hit count and break rule.
        public static string RemovalLine(CodexObstacleEntry entry)
        {
            if (entry == null) return string.Empty;
            CodexObstacleText text = entry.Text;
            if (!entry.Breakable) return text?.Removal ?? string.Empty;
            string verb = text?.BreakVerb ?? "부서짐";
            return entry.BreakRule == ObstacleBreakRule.BombOrKey
                ? "열쇠나 폭탄으로 열림"
                : $"공격 {entry.RequiredHits}번이나 폭탄으로 {verb}";
        }
    }
}
