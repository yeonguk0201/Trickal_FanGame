# 스펠과 짱셈스펠

Shift로 쓰는 일회용 아이템인 스펠(`ItemKind.SingleUseSpell`, `single-spell-*`)과 짱셈스펠(`ItemKind.JjangsemSpell`, `jjangsem-*`)의 전체 목록.

분류 규칙은 [23 아이템 분류 계약](../reference/23-item-classification-contract.md), 설계 배경은 [03 게임 디자인](../reference/03-game-design.md),
리스티의 게임 컨트롤러·롤렛의 마술도구·앨리스의 가짜마법 결정은 [33 권능 충전과 다시 뽑기 계획](../plans/done/33-power-charge-and-reroll-plan.md)을 본다.
아이템 분류 개요는 [items.md](items.md)에 있다.

## 사용과 획득

- 스펠과 짱셈스펠은 **같은 한 칸**을 쓴다(`game/Assets/Scripts/Item/PlayerSpellSlot.cs`). 한 번에 하나만 들 수 있다.
- 사용 키는 왼쪽 Shift(`PlayerSpellSlot.UseKeyLabel`)다. 쓰는 데 성공하면 정확히 한 번 소비된다. 사용 조건이 맞지 않으면
  효과가 실행되지 않고 슬롯에 그대로 남는다(소비 안 됨). 아래 표의 "조건 실패 시 소비 안 됨"은 이 규칙의 개별 조건을 적은 것이다.
- 이미 들고 있을 때 다른 스펠을 주우면 들던 스펠은 주운 자리에 떨어지고, 새 스펠을 든다(`PlayerSpellSlot.TryCollect`).
- 스펠 보유 중에는 효과가 적용되지 않는다. 쓴 순간에만 효과가 난다(23 §2.4).
- 모든 스펠은 한 모험에서 `maxStacks = 1`로 취급한다(23 §2.4).

획득 경로(코드·에셋 기준)

| 경로 | 스펠 | 짱셈스펠 | 근거 |
| --- | --- | --- | --- |
| 일반상자 | 10% 확률로 아이템 칸에 스펠(아티팩트 우선 규칙은 계약 문서 참고) | 나오지 않음 | `Week22Chest1Setup.NormalSpellChance` = 0.1, 23 §3 |
| 다이아몬드 상자 | 항상 1개 | 그 스펠 중 25%가 짱셈스펠 | `Week22Chest2Setup.DiamondJjangsemShare` = 0.25, `chest-content-table.asset`의 `spells`·`jjangsemSpells` |
| 상점 스펠 칸 | 소모품 칸 3개가 각각 25%로 스펠(가격 10골드, 등급 가중 추첨) | 팔지 않음 | `shop-catalog.asset`의 `spellSlotPercent`·`spellPrice`, `ShopStockBuilder.TryRollSpell` |
| 희귀 스펠 장애물 | 일부 장애물 변형(`mayo-collection-box`, `sist-vault`)이 `rareSpells` 목록에서 17종 전체를 낼 수 있음 | 해당 없음 | `game/Assets/Rooms/ObstacleVariants/*.asset`의 `rareSpells`, `ObstacleVariantDefinition.RareSpells` |
| 개발 패널 | F1 패널 `— Spell slot —`의 `Drop` 목록 | 같음 | `DevelopmentGamePanel` |

- 짱셈스펠은 선택 보상(보물방·비밀방 3택1)·보스 드롭과 상점에 나오지 않고, 다이아몬드 상자 짱셈스펠 목록으로만 나온다(23 §8 Jjangsem-0·2). 다른 경로(예: 교단, 이벤트)는 코드에서 찾지 못했다 — **확인 필요**.
- 상점은 돈과 관련된 스펠을 팔지 않는다. 코드 기준은 `ShopStockBuilder.IsMoneyEffect`(`GainGold`·`GainRandomGold`·`GainGoldOnAcquire`·`GainPermanentElifRollOnAcquire`·`FreeCurrentShopOffers`)이고, 파는 스펠은 `IsSellableSpell`(`SingleUseSpell`이면서 돈 효과 없음)이다.
- 등급 표기: Common=일반, Uncommon=고급, Rare=희귀, Epic=전설(`ItemRewardCardView.cs`, `ShopView.cs`).

화면 효과 문구는 Unity에서 `game/Assets/Scripts/Frontend/ArtifactEffectDescription.cs`(`BuildEffect`)가 효과 데이터로 만들어 낸다.
아래 "효과" 열은 이 문구와 Backend 카탈로그(`backend/src/contracts/item-catalog.ts`)의 `description`을 줄여 쓴 것이다.

## 스펠 (`single-spell-*`, 17종)

| 화면 이름 | ID | 등급 | 효과 | 비고 |
| --- | --- | --- | --- | --- |
| 아로마 테라피 | `single-spell-aroma-therapy` | 고급 | SP를 최대치 +1까지 즉시 회복. 초과분은 SP를 쓰면 사라진다 | 상점 판매. 이미 초과 충전 상태면 사용 불가(소비 안 됨) |
| 명상의 시간 | `single-spell-meditation-time` | 고급 | 12초 동안 1초마다 SP 반 칸 회복 | 상점 판매. 방·층 이동해도 유지, 다시 쓰면 지속시간 갱신 |
| 저놈 잡아라 | `single-spell-catch-that-one` | 고급 | 사용한 전투방에서 기본 공격 피해 +10% | 상점 판매. 방을 떠나면 해제. 시작방·보상방·클리어한 방에서는 사용 불가(소비 안 됨) |
| 그건 내 잔상 | `single-spell-afterimage` | 고급 | 전투 중 현재 층 시작방으로 탈출. 탈출한 방은 다시 들어가면 처음부터 시작 | 상점 판매. 시작방·전투 중이 아닌 방에서는 사용 불가(소비 안 됨) |
| 회심의 일격 | `single-spell-decisive-strike` | 고급 | 사용한 전투방에서 치명타 확률 +15%p, 치명타 피해 +50%p | 상점 판매. 방을 떠나면 해제. 시작방·보상방·클리어한 방에서는 사용 불가(소비 안 됨) |
| 에슈르의 마도서 | `single-spell-eshur-grimoire` | 고급 | 클리어 전 전투방·보스방에서 기본 공격이 앞쪽 4m 안의 적을 유도(유도 계수 0.5). 같은 방에서 다시 쓰면 계수가 더해짐 | 상점 판매. 방을 떠나면 해제 |
| 갑옷축제 초대장 | `single-spell-armor-festival-invitation` | 일반 | 방어막 2칸 획득 | 상점 판매 |
| 아멜리아의 러브레터 | `single-spell-amelia-love-letter` | 일반 | 주변에 HP 1칸 회복 딸기맛 캡슐 2개 생성 | 상점 판매. HP가 가득 차도 쓸 수 있고, 캡슐은 바닥에 남는다 |
| 랜덤코인 | `single-spell-random-coin` | 일반 | 골드 2~10 무작위 획득 | **상점 판매 안 함**(돈 효과). 골드가 가득 차 있으면 사용 불가(소비 안 됨) |
| 막판 스퍼트 | `single-spell-final-sprint` | 희귀 | 클리어 전 보스방에서 공격속도 +30%, 이동속도 +5% | 상점 판매. 방을 떠나면 해제. 보스방 밖·클리어한 보스방에서는 사용 불가(소비 안 됨) |
| 네티의 보물 지도 | `single-spell-netti-map` | 희귀 | 현재 층 지도 전체 공개(비밀방은 위치만), 골드 +5 | **상점 판매 안 함**(돈 효과). 골드가 가득해도 사용 가능, 한도 99 초과분은 버려짐 |
| 티그의 도전장 | `single-spell-tig-challenge` | 희귀 | 현재 층 보스방 입구로 즉시 이동해 보스전 시작 | 상점 판매. 보스방 안에서는 사용 불가(소비 안 됨). 전투 중인 방에서 쓰면 떠난 방은 처음부터 다시 시작 |
| 골디의 초대장 | `single-spell-goldi-invitation` | 희귀 | 현재 층 비밀방을 골디 상점으로 변경 | 상점 판매. 전투 중, 비밀방이 없는 층, 보상을 이미 받은 비밀방에서는 사용 불가(소비 안 됨) |
| 앨리스의 타로카드 | `single-spell-ellis-tarot-card` | 희귀 | 무작위 능력치 1~2개 증가, 30% 확률로 다른 1~2개 감소 | 상점 판매. 감소 확률은 `TarotCardDraw.DropPercent` |
| 리스티의 게임 컨트롤러 | `single-spell-listy-game-controller` | 전설 | 현재 방에서 드롭을 포함한 획득 가능한 보상을 모두 다시 뽑음 | 상점 판매. 다시 뽑을 대상이 없는 방에서는 사용 불가(소비 안 됨). 설계는 33 §3.5 |
| 행복해져라~ | `single-spell-be-happy` | 전설 | 현재 방에서 행운 +1, 행운이 음수면 양수로 뒤집음 | 상점 판매. 방을 나가면 해제 |
| 멤버십카드 | `single-spell-membership-card` | 전설 | 현재 상점의 남은 상품이 모두 무료. 다시 방문해도 유지, 다른 상점에는 적용 안 됨 | **상점 판매 안 함**(`FreeCurrentShopOffers`). 상점 밖에서는 사용 불가(소비 안 됨) |

"상점 판매"는 `ShopStockBuilder.IsSellableSpell` 규칙(`SingleUseSpell`이고 돈 효과 없음)에서 낸 것이다. 상점 칸마다 개별 확률이 있어 실제로 매번 나오지는 않는다.

## 짱셈스펠 (`jjangsem-*`, 8종)

모두 전설 등급이고 다이아몬드 상자로만 나온다(위 표). 상점은 짱셈스펠을 팔지 않는다.

| 화면 이름 | ID | 등급 | 효과 | 비고 |
| --- | --- | --- | --- | --- |
| 빅우드의 열매 | `jjangsem-bigwood-fruit` | 전설 | 10초 동안 받는 피해가 반 칸씩 줄고, 피해를 받으면 2초 뒤 그 피해에 1칸을 더해 회복 | 방어막이 막은 피해는 회복하지 않음. 사망하면 효과 끝 |
| 멜룬카드 | `jjangsem-melune-card` | 전설 | 현재 방의 열지 않은 상자와 바닥의 딸기맛·소다맛 캡슐, 골드, 열쇠, 폭탄을 하나씩 복제 | 복제한 상자는 내용물을 따로 추첨. 복제할 것이 없는 방에서는 사용 불가(소비 안 됨) |
| 파스텔빛 소풍 | `jjangsem-pastel-light` | 전설 | 클리어 전 전투방·보스방에서 18초간 2.5초마다 모든 적에게 공격력 100% 피해, 3초마다 HP 1칸, 6초마다 SP 1칸 회복 | 방을 클리어하거나 떠나면 끝 |
| 수상한 물약 | `jjangsem-suspicious-potion` | 전설 | 클리어 전 전투방·보스방에서 10초간 그 방의 적에게 받는 피해 절반(반 칸 단위 올림, 최소 반 칸), 모든 적에게 중독 3중첩 | 중독은 10초간 1초마다 중첩당 공격력 15% |
| 이성의 끈 | `jjangsem-thread-of-reason` | 전설 | 클리어 전 전투방·보스방에서 그 방을 떠날 때까지 기본 공격·스킬·아티팩트 피해 2배 | 권능·상태이상·폭탄 피해는 제외 |
| 깜짝상자 | `jjangsem-surprise-box` | 전설 | 방의 무작위 적 2명을 2초 기절시키고 최대 체력 50% 감소(보스는 20%) | 이 효과로는 처치되지 않음. 적이 없으면 사용 불가(소비 안 됨) |
| 롤렛의 마술도구 | `jjangsem-rolet-magic-tool` | 전설 | 50% 확률로 가진 아티팩트를 모두 새로 뽑거나, 모두 그중 하나로 바꿈 | 아티팩트가 없으면 사용 불가(소비 안 됨). 설계는 33 §3.6, 기록 영향은 23 §10 |
| 앨리스의 가짜마법 | `jjangsem-ellis-fake-magic` | 전설 | 기본 능력치가 무작위로 크게 바뀜 | 이득과 손해가 섞이는 도박형(33 P9). 세부 수치는 코드 확인 필요 |

## Unity와 Backend 카탈로그 비교

비교 대상은 `game/Assets/Items/*.asset`(kind 2·3)과 `backend/src/contracts/item-catalog.ts`다.

- ID, 화면 이름, 등급: 스펠 17종, 짱셈스펠 8종 모두 일치한다(자동 대조).
- 효과 수치: 위 표에 쓴 수치(방어막 2칸, 캡슐 2개, 골드 2~10·5, 치명 +15%p·+50%p, 18초 파스텔 등)는 에셋 값과 Backend 설명이 맞는다.
- 문구가 다름: Unity 설명은 `ArtifactEffectDescription.BuildEffect`가 만든 짧은 한 줄이고, Backend `description`은 사용 조건과 예외까지 쓴 긴 문장이다. 같은 내용을 다르게 적은 것이며 수치 충돌은 찾지 못했다.
- 문서와 에셋 불일치: 23 §2.3은 빅우드의 열매를 "Rare"로 적지만 에셋과 Backend는 `EPIC`(전설)이다. 33 §2 P5·P6은 리스티의 게임 컨트롤러·롤렛의 마술도구를 희귀로 적지만 에셋과 Backend는 전설이다. 이 문서는 에셋·Backend 값을 따랐다.
- Backend 카탈로그에는 앨리스의 가짜마법·롤렛의 마술도구의 효과 파라미터가 `description` 문장으로만 있고 수치가 없다. 수치까지 비교하지 못했다.

## 확인 필요

- 짱셈스펠의 다이아몬드 상자 외 획득 경로가 있는지(교단, 이벤트, 선택 보상 예외 등).
- 앨리스의 가짜마법의 실제 능력치 변동 범위(코드: `GambleBasicStats` 실행부)와 앨리스의 타로카드 능력치별 증감 폭.
- 일부 사용 조건(예: 아로마 테라피 "초과 충전 상태")의 판정이 Unity 실행 코드(`PlayerSingleUseEffects`)와 Backend 설명 문구에서 완전히 같은지.
- 상점 소모품 칸에 스펠이 나올 때의 실제 등급 가중치(`ArtifactRewardSelector.GetWeight`) 값은 이 문서에 옮기지 않았다.
- 희귀 스펠 장애물에서 스펠이 나오는 확률(`rareItemChance`)과 그 장애물이 나오는 방·층 조건.
- 어떤 스펠이 도감에 처음 획득 기록으로 남는 시점(획득 시 vs 사용 시)은 확인하지 않았다.
