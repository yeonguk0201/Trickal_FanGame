# 아이템 분류

아티팩트·스펠·짱셈스펠·권능의 구분과 등급. 개별 목록은 [아티팩트](artifacts.md), [스펠](spells.md), [권능](powers.md).

화면 분류명은 `ItemKindText.GetDisplayName`(`game/Assets/Scripts/Item/ItemKind.cs`)이 정한다. 자세한 규칙:
[23 아이템 분류 계약](../reference/23-item-classification-contract.md), [11 아티팩트 참고표](../reference/11-artifact-reference.md),
[03 게임 디자인](../reference/03-game-design.md).

| 화면 분류 | 코드 (`ItemKind`) / ID 접두사 | 쓰는 법 | 출처 |
| --- | --- | --- | --- |
| 아티팩트 | `Artifact` / `artifact-`, `item-` | 주우면 바로 상시 효과. 키 없음. 같은 것을 또 얻으면 겹친다. 일시정지 "찾은 아티팩트"에서 확인. 코드·문서의 "패시브"도 화면에서는 아티팩트 | `Help0Setup` `help-artifact`, 23 §2 |
| 스펠 | `SingleUseSpell` / `single-spell-` | Shift로 쓰는 일회용. 쓰면 사라짐. 하나만 들고, 다른 스펠을 주우면 들던 것은 바닥에 | `Help0Setup` `help-spell` |
| 짱셈스펠 | `JjangsemSpell` / `jjangsem-` | 스펠과 같은 칸·같은 키(Shift). 도감에서는 스펠 탭 안 구분 구역 | `Help0Setup` `help-spell`, `FrontendCodexView.cs` |
| 교주의 권능 | `Active` / `active-` | R. 게이지가 가득 차야 쓰고, 쓰면 게이지만 비고 권능은 남는다. 하나만 들고, 다른 권능에 닿으면 바꿔 듦 | `Help0Setup` `help-power` |
| (옛) 스펠 | `Spell` / `spell-` | 옛 전적·테스트용. 새 모험에는 안 나옴 | 23 §2 |

얻는 곳(요약, 확률은 코드·계약 문서를 본다)

- 아티팩트: 보물방·비밀방 3택1, 교단 네르의 3택1, 1·2층 보스 처치 드롭(아이템 1개, 3택1 아님 — [보스](bosses.md))(`game/Assets/Scripts/Chapel/ChapelRoom.cs`), 상점, 상자.
- 스펠: 일반상자(코드 10%, `Week22Chest1Setup.NormalSpellChance`), 다이아몬드 상자(항상, `Week22Chest2Setup.DiamondSpellChance`), 상점 스펠 칸.
- 짱셈스펠: 다이아몬드 상자. 다른 경로는 **확인 필요**.
- 권능: 1층 첫 보물방의 보장 카드, 비밀방 3택1의 일부, 상점 아이템 칸의 일부. 공용 풀에는 없다(`game/Assets/Scripts/Item/ActivePowerOffers.cs`).

등급: `Common`=일반, `Uncommon`=고급, `Rare`=희귀, `Epic`=전설(`ShopView.KoreanRarityLabel`, `ItemRewardCardView.cs`,
`web/src/lib/site-config.ts`). 권능 6종은 지금 모두 희귀다(23 §9는 바꿀 수 있는 기본값이라고 적음).
