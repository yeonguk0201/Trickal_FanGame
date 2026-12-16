# 권능

R로 쓰는 교주의 권능(`ItemKind.Active`, `active-*`) 6종의 목록과 충전·획득·교체 규칙.

카드·도감·상점·HUD 슬롯에는 "교주의 권능", 도움말 탭과 키 표에는 "권능"으로 보인다([terms.md](terms.md)). 분류 규칙은
[23 아이템 분류 계약 §9](../reference/23-item-classification-contract.md), 설계 배경은 [03 게임 디자인](../reference/03-game-design.md),
충전 개선·배터리 결정은 [33 권능 충전과 다시 뽑기 계획](../plans/done/33-power-charge-and-reroll-plan.md)을 본다.
아이템 분류 개요는 [items.md](items.md)에 있다.

## 사용과 게이지

슬롯 코드는 `game/Assets/Scripts/Item/PlayerPowerSlot.cs`다.

- 사용 키는 R(`PlayerPowerSlot.UseKeyLabel`)이다. 게이지가 필요 칸만큼 차 있어야 쓸 수 있다. 쓰면 필요 칸만큼만 줄고 권능은 남는다(소비되지 않고 다시 충전).
- 권능은 하나만 든다. 필요 칸은 권능마다 에셋의 `activeChargeRooms`다(아래 표).
- 새로 줍는 권능은 게이지가 **가득 찬 상태**로 시작한다(`Hold`, 33 P1). 한 번 들었다가 바닥에 내려놓은 같은 권능을 다시 주우면 내려놓을 때의 게이지로 돌아온다. 교체를 반복해도 게이지를 다시 채울 수 없다.
- 다른 권능에 닿으면 바꿔 든다. 들던 권능은 게이지를 그대로 가진 채 바닥에 떨어진다(`PlayerPowerSlot` 설명 주석, `ActivePowerOffers.RewardDropOffset`은 3택1 카드에서 떨어지는 위치).

충전량

| 경로 | 칸 | 근거 |
| --- | --- | --- |
| 전투방 첫 클리어 | 1칸 | `RoomProfile.DefaultPowerClearCharge` = 1 |
| 가장 큰 방(`large`) 첫 클리어 | 2칸 | `RoomProfile.PowerClearCharge`를 방 프로필별로 설정(33 P2). 다른 크기는 1칸 |
| 보스 처치 | 2칸 | `PlayerPowerSlot.BossClearCharge` = 2, 보스방 크기와 무관 |
| 배터리 줍기 | 1칸 | `PowerBatteryPickup`. 게이지가 가득이면 줍지 못하고 바닥에 남음(33 §3.3) |
| 마도공학배터리 획득 | 1칸 | 아티팩트 `artifact-magitech-battery`, `ItemEffectType.PowerOvercharge` |

- 전투방·보스방이 아닌 방(시작·보물·상점·비밀방 등)은 충전하지 않는다(`GetClearCharge`). 게이지를 넘는 몫은 버려진다.
- **과충전**: 마도공학배터리(`artifact-magitech-battery`)를 들고 있으면 게이지에 필요 칸의 2배까지 쌓인다(`ChargeCapacity`). R은 필요 칸만큼만 쓰고 나머지는 남는다. 과충전 칸은 빨간색으로 표시된다. 배터리를 잃으면 들고 있는 게이지가 필요 칸으로 잘리고, 바닥의 권능은 다시 주울 때 잘린다(33 §3.4).
- 배터리 드롭: 일반상자 10%(`Battery1PowerBatterySetup.NormalChestChance`), 기본 장애물(돌) 약 0.8%(Drop-1, 2026-12-16: 돌 드롭 5.4% 중 15%), 엘리트 처치 드롭 후보, 상점 소모품(드롭·소모품 ID `battery`). 정확한 값은 `Battery1PowerBatterySetup`과 33 §3.3을 본다.

## 얻는 곳

규칙은 `game/Assets/Scripts/Item/ActivePowerOffers.cs`다. 권능은 공용 아이템 풀에 들어 있지 않고 권능 전용 목록에서 방 콘텐츠 seed로 추첨한다.

| 경로 | 확률 | 근거 |
| --- | --- | --- |
| 1층 시작방 인접 보물방 3택1 | 보장 칸 1개 | `IsGuaranteedInTreasureRoom`(`FloorGenerator.StartTreasureFloor` = 1) |
| 비밀방 3택1(보물형 비밀방) | 30% | `SecretRoomPercent`. 골디 상점으로 바뀐 비밀방과 행운방은 제외 |
| 상점 아이템 칸 | 25% | `ShopPercent`. 가격은 희귀 아이템 가격 규칙 |
| 상자(일반·황금·다이아몬드) | 5% | `ChestContentTable.PowerChance`(`Power3ChestPowerSetup.ChestChance`). 다른 내용물과 별개로 1개 더. 2026-12-15 사용자 결정(42 Power-3) |
| 개발 패널·테스트 씬 | 6종 직접 지급 | F1 패널 |

- 추첨할 때 지금 들고 있는 권능은 다른 선택지가 남아 있으면 제외한다(`Choose`).
- 같은 권능이 비밀방·상점에 따로 나오면 서로 다른 인스턴스이므로 각각 처음 줍기로 가득 찬 게이지로 시작한다(33 §3.1).
- 선택 보상 풀에는 나오지 않는다. 상자의 권능은 처음 줍는 인스턴스라 게이지가 가득 찬 채로 시작한다.

## 권능 목록 (6종)

6종 모두 등급은 희귀(`Rare`)다.

| 화면 이름 | ID | 필요 충전 칸 | 효과 | 출처 |
| --- | --- | --- | --- | --- |
| 팝핀 스타 | `active-poppin-star` | 2 | 방의 모든 적에게 공격력 100% 피해(보스가 아닌 적은 2배). 맞힌 적 1명당 6초간 피해 +8%(최대 +40%) | 위 "얻는 곳" 전체 |
| 애착 담요 | `active-security-blanket` | 3 | 12초간 받는 피해 -반 칸(최소 반 칸), 3초마다 HP 반 칸 회복 | 위 "얻는 곳" 전체 |
| 찐짜천벌 | `active-divine-punishment` | 3 | 체력이 가장 높은 적 1명(보스 우선)에게 공격력 500% 번개와 감전 4스택. 주변 적은 공격력 90% 피해와 감전 2스택 | 위 "얻는 곳" 전체 |
| 명치 꽂기 | `active-solar-plexus-strike` | 4 | 방의 모든 적을 3초 기절(보스 포함), 6초간 받는 피해 +50% | 위 "얻는 곳" 전체 |
| 날먹보호막 | `active-freeloader-shield` | 4 | 방어막 1칸 획득, 방어막이 남아 있는 동안 이동속도 +8%(HP·방어막 합 15칸 상한) | 위 "얻는 곳" 전체 |
| 급발진 | `active-sudden-acceleration` | 5 | 15초간 공격속도 +60%·이동속도 +20%, 고학년 스킬 쿨타임 -40%, 사용 즉시 SP 1칸 회복 | 위 "얻는 곳" 전체 |

급발진의 고학년 스킬 쿨타임 -40%(에셋 `scaleMultiplier` 0.4, 42 Power-3 C, 2026-12-16 사용자 결정):

- 쓸 때 고학년 쿨타임이 돌고 있으면 전체 쿨타임(아이템 감소가 반영된 `PlayerUltimate.Cooldown`)의 40%를 즉시 뺀다. 지금보다
  앞당기지는 않는다. 고학년이 준비돼 있으면 즉시 효과는 없다.
- 15초 동안 시작한 고학년 쿨타임은 처음부터 60% 길이다(Q 취소의 80%와 곱해 48%). 급발진이 끝나도 이미 시작한 쿨타임은 그
  길이를 유지한다. 남은 쿨타임이 빨리 흐르는 방식은 없앴다.
- HUD 고학년 칸의 덮개는 전체 쿨타임(`PlayerUltimate.Cooldown`)에 대한 남은 비율이다(2026-12-16 사용자 결정). 즉시 차감은 덮개가
  바로 줄고, 급발진 중 시작한 쿨타임은 60%, Q 취소 쿨타임은 80%(급발진 중이면 48%)에서 시작한다.

필요 칸이 큰 권능일수록 1층에서 쓰기 어렵다. 기준과 수치 조정 이력은 23 §9와 33에 있다.

## 권능이 아닌 다시 뽑기 아이템

33번 계획이 같이 정한 리스티의 게임 컨트롤러(`single-spell-listy-game-controller`)와 롤렛의 마술도구(`jjangsem-rolet-magic-tool`)는 권능이 아니다. 각각 스펠·짱셈스펠이며 구현되어 있다. 목록은 [spells.md](spells.md)에 있다.

## Unity와 Backend 카탈로그 비교

비교 대상은 `game/Assets/Items/active-*.asset`과 `backend/src/contracts/item-catalog.ts`다.

- ID, 화면 이름, 등급(희귀): 6종 모두 일치한다(자동 대조).
- 필요 충전 칸: 에셋 `activeChargeRooms`(2·3·3·4·4·5)와 Backend 설명의 숫자가 같다.
- 효과 수치: 에셋 값(팝핀 스타 100%·8%·최대 5중첩, 찐짜천벌 500%·감전 4·주변 90%·감전 2, 급발진 60%·20%·40%·15초 등)과 Backend 설명이 맞는다.
- Backend 설명은 "게이지 N칸이 차면 쓸 수 있습니다", 게임 보상 카드(`ItemRewardCardView.BuildPowerChargeLabel`)는 "게이지 N칸이 차면 사용"으로 칸 단위 게이지 표현을 쓴다(2026-12-14 갱신).
- 23 §9와 `items.md`는 6종이 희귀라고 적고, 에셋·Backend도 희귀로 일치한다.

## 확인 필요

- 23 §9.4 게이지 기록 문구가 "처음 줍기 가득 참"과 Run 저장 계약에 어떻게 반영되었는지는 이 문서에서 확인하지 않았다.
- 전투방 크기별 충전량(`small`·`basic`·`wide`·`tall`·`large`)을 에셋(`RoomProfile` 에셋)에서 확인하지 않았다. 코드 기본값 1과 `large` 2만 근거로 적었다.
- 엘리트 처치 시 배터리 드롭 가중치(약 9%)는 33 §3.3 구현 메모와 `Battery1PowerBatterySetup` 주석을 옮긴 것이고 에셋 값을 직접 확인하지 않았다. 돌 0.8%는 Drop-1 검증(`Battery1PowerBatteryVerification`)으로 확인했다.
- 3층 이후 L자·ㄱ자 방 추가 시 충전량 설정.
- 일반 보물방(2~3층)에서 권능이 나오는 조건부 후보는 23 §9.3이 "후보로 남김"이라 적었고 코드에는 없다(`IsOfferedInRewardRoom`).
- 마도공학배터리 설명과 33 P3의 "획득 시 1칸 충전"이 실제 `PowerOvercharge` 효과의 `integerAmount`와 일치하는지 에셋 값 확인.
