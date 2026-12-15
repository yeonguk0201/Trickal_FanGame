# 아이템 분류·저장 계약 — Contract-0

> 작성일: 2026-10-02  
> 계획: [21-sixth-month-plan.md §4.1 Contract-0, §8 D0](../plans/done/21-sixth-month-plan.md)  
> 관련: [06-database.md](./06-database.md), [07-api.md](./07-api.md), [11-artifact-reference.md](./11-artifact-reference.md)  
> 범위: 여섯째 달 신규 아이템의 분류값·안정 ID·획득 경로·Run 저장·골드 enum 방식  
> 확장: 2026-10-15 Power-0 — 교주의 권능 분류·ID·저장 정책(§9, [26번 §4.4](../plans/done/26-seventh-month-plan.md))

이 문서는 **계약 결정**이다. 문서 작성 시점에 코드·에셋·API는 바뀌지 않았다. 아래 규칙은 Gold-0,
Slot-0, Spell-0~4, Chest-2, Flight-0, Jjangsem-0·1이 구현할 때 따르는 기준이며, 각 조각의 검증으로
적용 여부를 확인한다.

## 1. 현재 상태(2026-10-02 확인)

| 위치 | 현재 계약 |
|---|---|
| Unity `ItemKind` | `Artifact = 0`, `Spell = 1` |
| Unity `ItemDefinition.IsItemIdValidForKind` | Artifact는 `item-`·`artifact-`, Spell은 `spell-` 접두사만 유효 |
| Unity `ItemRarity` | `Common = 0`, `Uncommon = 1`, `Rare = 2`, `Epic = 3` |
| Unity `ItemEffectType` | 0~27. 21~23은 기존 스펠 전용(`NextCombatRoomAttackDamagePercent`, `BossRoomAttackSpeedPercent`, `BossRoomMoveSpeedPercent`) |
| Unity 획득 풀 | `SampleScene`의 `RoomGraphAssembler.selectionRewardPool` 16종에 `spell-*` 3종 포함. 상점 아이템 상품도 같은 풀을 사용 |
| Unity `RunResourceType` | `Elif = 0`, `Key = 1`, `Bomb = 2`. 픽업 Prefab에 값으로 직렬화 |
| Backend `Item` | `id`·`name`·`description`·`rarity`·`isActive`·`maxStacks`·`effectData`. **분류(kind) 컬럼 없음**. 아티팩트의 `maxStacks`는 Stack-0부터 효과 상한(§8 Stack-0) |
| Backend Run 저장 | `items[]`의 모든 ID가 존재하고 `isActive=true`여야 저장. 아니면 `ITEM_NOT_FOUND` |
| Backend 경험치 | `RunItem` 1건마다 등급별 경험치 COMMON 10 / UNCOMMON 20 / RARE 30 / EPIC 50 |
| Web | 전적 상세는 `name`, `itemId`, 등급 라벨을 표시. 아이템 통계는 `itemId` 기준 집계. 분류를 표시하지 않음 |
| Unity Run 저장 재시도 | 같은 세션 안의 `pendingRequest` 재전송만 있음. 오프라인 영구 대기열 없음 |

## 2. 분류 체계

### 2.1 `ItemKind` 값

기존 값의 숫자와 의미를 바꾸지 않고 뒤에 추가한다. 예약 번호는 다른 용도로 쓰지 않는다.

| 값 | 식별자 | 게임 표기 | ID 접두사 | 상태 |
|---|---|---|---|---|
| 0 | `Artifact` | 아티팩트 | `item-`, `artifact-` | 기존 유지 |
| 1 | `Spell` | (레거시) 스펠 | `spell-` | **레거시**. 신규 획득 풀에서 제외 |
| 2 | `SingleUseSpell` | 스펠 | `single-spell-` | Slot-0에서 추가(2026-10-02) |
| 3 | `JjangsemSpell` | 짱셈스펠 | `jjangsem-` | Slot-0에서 추가(2026-10-02, 첫 짱셈스펠과 함께 사용) |
| 4 | `Trinket` | 장신구 | `trinket-` | **예약**. 첫 장신구 구현(D7) 때 추가 |
| 5 | `Active` | 교주의 권능 | `active-` | Power-0에서 확정(2026-10-15), enum 추가는 Power-1(§9) |

- **아티팩트와 패시브는 같은 분류다.** 다른 로그라이크의 "패시브"에 해당하는 상시 효과 아이템을 이 게임에서는
  아티팩트라고 부른다. 계획 문서의 "패시브"·"공격 변화 패시브"는 `ItemKind.Artifact`이며 UI 표기도
  "아티팩트"를 유지한다. 별도 `Passive` 값을 만들지 않는다.
- 예약 값(4)은 실제 아이템이 생기기 전까지 enum에 넣지 않는다. 값 5(`Active`)도 첫 권능 에셋과 같은 조각(Power-1)에서
  넣는다. 4를 건너뛰어도 값 5를 앞당기지 않는다. 빈 분류가 검증·풀·UI에 노출되지 않게 한다.
- 접두사는 분류마다 겹치지 않는다. `single-spell-`은 `spell-`로 시작하지 않으므로 레거시 판정과 충돌하지 않는다.
  `IsItemIdValidForKind`에 새 분류의 접두사를 추가하고, 다른 분류의 접두사로 만든 ID는 무효로 처리한다.
- 황금상자 전용 같은 **획득 경로 제한은 분류값이 아니라 풀 소속으로 표현**한다. 시스트의 가짜 날개는
  `ItemKind.Artifact`(`artifact-` 접두사)이며, 전용 풀에만 들어가고 일반 선택 보상·상점 풀에는 들어가지 않는다.

### 2.2 레거시 `ItemKind.Spell` 처리

- `spell-catch-that-one`, `spell-final-sprint`, `spell-afterimage`의 ID·이름·설명·등급·효과(21~23 포함)를
  바꾸지 않는다. Unity 에셋과 GUID를 보존한다.
- **Unity**: Spell-1~3에서 `selectionRewardPool`(따라서 상점 아이템 상품)에서 제거한다. 제거 대상은
  `Editor/LegacySpellRetirement.cs` 목록으로 관리하며 Spell-1(2026-10-02)에서 `spell-catch-that-one`을, Spell-2(2026-10-02)에서 `spell-afterimage`를, Spell-3(2026-10-02)에서 `spell-final-sprint`를 제거했다. 레거시 스펠 3종이 모두 빠져 선택 보상 풀은 아티팩트만 담으며, Reward-3 Setup·검증도 "레거시 스펠 없음"을 요구하도록 바꿨다. 에셋의 `isActive`는
  바꾸지 않아 아이템 테스트 씬 로드아웃과 과거 효과 검증이 계속 동작하게 한다. 신규 풀 제외는
  `isActive`가 아니라 "획득 풀에 `ItemKind.Spell`이 없음"이라는 검증 불변조건으로 보장한다.
- **Backend**: 카탈로그의 `isActive=true`를 유지한다. `false`로 바꾸면 이전 빌드나 진행 중 재전송이
  `ITEM_NOT_FOUND`로 실패하고, 경험치 계산도 `RUN_ITEM_INACTIVE`로 거부된다.
- **Web**: 과거 전적의 `spell-*`는 기존처럼 이름·ID·등급으로 표시된다. 새 일회용 스펠과 표시 이름이
  같아도 ID가 함께 표시되므로 구분된다. 별도 화면 변경은 필요 없다.
- 레거시 효과 타입 21~23을 새 일회용 스펠에 재사용하지 않는다(§2.4).

### 2.3 신규 안정 ID

계획에 이름이 확정된 신규 아이템의 ID를 미리 정한다. 구현 순서와 무관하게 이 ID를 쓰고, 다른
의미로 재사용하지 않는다. 표에 없는 후보는 구현 조각에서 같은 규칙(소문자 kebab-case, 64자 이하)으로 정한다.

| 이름 | 분류 | ID | 조각 |
|---|---|---|---|
| 저놈 잡아라 | 스펠 | `single-spell-catch-that-one` | Spell-1 |
| 그건 내 잔상 | 스펠 | `single-spell-afterimage` | Spell-2 |
| 막판 스퍼트 | 스펠 | `single-spell-final-sprint` | Spell-3 |
| 아로마 테라피 | 스펠 | `single-spell-aroma-therapy` | Spell-0 |
| 명상의 시간 | 스펠 | `single-spell-meditation-time` | Spell-0 |
| 멤버십카드 | 스펠 | `single-spell-membership-card` | Spell-4 |
| 멜룬카드 | 짱셈스펠 | `jjangsem-melune-card` | Jjangsem-1 |
| 시스트의 가짜 날개 | 아티팩트(황금 전용) | `artifact-sist-fake-wings` | Flight-0 |
| 빅우드의 열매 | 짱셈스펠 | `jjangsem-bigwood-fruit` | Jjangsem-0 |
| 갑옷축제 초대장 | 스펠 | `single-spell-armor-festival-invitation` | Spell-5 |
| 아멜리아의 러브레터 | 스펠 | `single-spell-amelia-love-letter` | Spell-5 |
| 랜덤코인 | 스펠 | `single-spell-random-coin` | Spell-5 |
| 회심의 일격 | 스펠 | `single-spell-decisive-strike` | Spell-5 |
| 칸나의 대포 | 아티팩트 | `artifact-kanna-cannon` | Passive-1 |
| 비비의 수은 | 아티팩트 | `artifact-bibi-snot` | Passive-1 |
| 거대화 물약 | 아티팩트 | `artifact-giant-potion` | Passive-2 |
| 네르의 엘드르 깃발 | 아티팩트 | `artifact-ner-eldr-flag` | Artifact-2 |
| 긴급 보호 벨트 | 아티팩트 | `artifact-emergency-protection-belt` | Artifact-2 |
| 돈까스 모양 머리핀 | 아티팩트 | `artifact-pork-cutlet-hairpin` | Artifact-2 |
| 림의 낫 | 아티팩트 | `artifact-rim-scythe` | Artifact-2 |
| 폭발 머핀 | 아티팩트 | `artifact-explosive-muffin` | Artifact-2 |
| 활활 불타활 | 아티팩트 | `artifact-blazing-bow` | Artifact-2 |
| 앗땃따건 | 아티팩트 | `artifact-attatta-gun` | Artifact-2 |
| 베니의 꿀단지 | 아티팩트 | `artifact-beni-honey-pot` | Honey-1 |
| 엘프식 산탄총 | 아티팩트 | `artifact-elf-shotgun` | Shotgun-0 |
| 시스트의 권총 | 아티팩트 | `artifact-sist-pistol` | Pistol-0 |
| 앗따검 | 아티팩트 | `artifact-atta-sword` | Artifact-2 |
| 불타는 가지 | 아티팩트 | `artifact-burning-branch` | Artifact-2 |
| 아멜리아의 E-Pad 클래식 | 아티팩트 | `artifact-amelia-epad-classic` | Artifact-2 |
| 탐욕의 반지 | 아티팩트 | `artifact-greed-ring` | Artifact-2 |
| 실라의 바람살 | 아티팩트 | `artifact-sylla-wind-arrow` | Artifact-2 |
| 레비의 단도 | 아티팩트 | `artifact-levi-dagger` | Artifact-2 |
| 슈슈슈슉 글러브 | 아티팩트 | `artifact-shushushushuk-glove` | Artifact-2 |
| 아이시아의 지갑 | 아티팩트(황금 전용) | `artifact-aisia-wallet` | Artifact-3 |
| 칸타의 팽이 | 아티팩트 | `artifact-kanta-top` | Passive-3 |
| 샤샤의 항아리 | 아티팩트 | `artifact-shasha-jar` | Passive-4 |
| 수건 머리띠 | 아티팩트 | `artifact-towel-headband` | Pool-2 |
| 고목나무 비수 | 아티팩트 | `artifact-old-tree-dagger` | Pool-2 |
| 덧댄 지팡이 | 아티팩트 | `artifact-patched-staff` | Pool-2 |
| 안개 비수 | 아티팩트 | `artifact-mist-dagger` | Pool-2 |
| 흑요석 수리검 | 아티팩트 | `artifact-obsidian-shuriken` | Pool-2 |
| 여우 단검 | 아티팩트 | `artifact-fox-dagger` | Pool-2 |
| 전투 지침서 | 아티팩트 | `artifact-combat-manual` | Pool-2 |
| 옥빛 마법서 | 아티팩트 | `artifact-jade-grimoire` | Pool-2 |
| 날카로운 지팡이 | 아티팩트 | `artifact-sharp-staff` | Pool-2 |
| 황금 왕관 | 아티팩트 | `artifact-golden-crown` | Pool-2 |
| 벨리타의 지팡이 | 아티팩트 | `artifact-belita-staff` | Pool-2 |
| 중량 조끼 | 아티팩트 | `artifact-weighted-vest` | Pool-2 |
| 요정 로브 | 아티팩트 | `artifact-fairy-robe` | Pool-2 |
| 비늘 갑옷 | 아티팩트 | `artifact-scale-armor` | Pool-2 |
| 제이드의 비싼 만년필 | 아티팩트 | `artifact-jade-fountain-pen` | Pool-2 |
| 찬란한 티아라 | 아티팩트 | `artifact-shining-tiara` | Pool-2 |
| 제사장의 향로 | 아티팩트 | `artifact-priest-censer` | Pool-2 |
| 블랑셰의 유리 파랑새 | 아티팩트 | `artifact-blanchet-glass-bluebird` | Pool-2 |
| 파스텔빛 | 짱셈스펠 | `jjangsem-pastel-light` | Jjangsem-2 |
| 수상한 물약 | 짱셈스펠 | `jjangsem-suspicious-potion` | Jjangsem-2 |
| 이성의 끈 | 짱셈스펠 | `jjangsem-thread-of-reason` | Jjangsem-2 |
| 깜짝상자 | 짱셈스펠 | `jjangsem-surprise-box` | Jjangsem-2 |
| 네티의 지도 | 스펠 | `single-spell-netti-map` | Spell-6 |
| 에슈르의 마도서 | 스펠 | `single-spell-eshur-grimoire` | Spell-6 |
| 티그의 도전장 | 스펠 | `single-spell-tig-challenge` | Spell-6 |
| 골디의 초대장 | 스펠 | `single-spell-goldi-invitation` | Spell-6 |
| 앨리스의 타로카드 | 스펠 | `single-spell-ellis-tarot-card` | Spell-6 |
| 리스티의 게임 컨트롤러 | 스펠 | `single-spell-listy-game-controller` | Reroll-0 |
| 롤렛의 마술도구 | 짱셈스펠 | `jjangsem-rolet-magic-tool` | Magic-0(ID 확정), Magic-1(구현) |

### 2.4 등급·효과·스택

- 신규 분류도 기존 4등급(`ItemRarity`)과 Backend 문자열 `COMMON`/`UNCOMMON`/`RARE`/`EPIC`을 쓴다.
  새 등급을 추가하지 않는다. 등급은 경험치·상점 가격·선택 가중치에 쓰인다.
- 새 효과는 `ItemEffectType` 뒤(28~)에 추가한다. 기존 숫자를 재배치하거나 다른 의미로 재사용하지 않는다.
  Spell-0(2026-10-02)에서 `RestoreAllSPWithOvercharge = 28`(`integerAmount` = 최대치 위 초과 칸 수)과
  `RegenerateSPHalvesOverTime = 29`(`integerAmount` = 틱당 SP 반 칸 수, `intervalSeconds`, `durationSeconds`)를
  추가했다. 두 효과는 슬롯 사용 시에만 `PlayerSingleUseEffects`가 실행한다.
  Spell-1(2026-10-02)에서 `CurrentRoomBasicAttackDamagePercent = 30`(`magnitude` = 사용한 방의 기본 공격 피해 증가율)을
  추가했다. 레거시 21(`NextCombatRoomAttackDamagePercent`)은 재사용하지 않고, `PlayerStats`의 별도 방 한정 피해
  출처로 합산해 레거시 스펠과 서로 덮어쓰지 않는다.
  Spell-2(2026-10-02)에서 `EscapeToFloorStartRoom = 31`(수치 필드 없음)을 추가했다. 레거시 `spell-afterimage`의
  `MoveSpeedPercent`·`AttackSpeedPercent`(19·9)는 그대로 두고 일회용 스펠은 이 효과만 쓴다.
  Spell-3(2026-10-02)에서 `CurrentBossRoomSpeedPercent = 32`(`magnitude` = 공격속도, `secondaryMagnitude` = 이동속도
  증가율)를 추가했다. 레거시 22·23은 재사용하지 않고 `PlayerStats`의 별도 방 한정 속도 출처로 합산한다.
  Range-0(2026-10-02)에서 `ProjectileSpeedPercent = 33`(`magnitude` = 기본 공격 탄속 증가율)과
  `ProjectileLifetimePercent = 34`(`magnitude` = 기본 공격 체공 시간 증가율)를 추가했다. 사거리 = 체공 시간 × 탄속이므로
  둘 다 사거리를 늘린다. 탄속(33)은 **계약만** 열어둔 상태다. 체공 시간(34)은 같은 날 `item-15` 장난감 망원경의
  세 번째 효과(`magnitude` 0.3, 사거리 약 5.3 → 약 6.9)로 추가했고 Backend 카탈로그 `effectData`·설명에도 같은 값을 기록했다.
  기존 두 효과(공격력 +15%, 2~6m 거리 비례 피해)와 ID·등급·스택은 그대로다.
  Flight-0(2026-10-03)에서 `Flight = 35`(수치 필드 없음)를 추가했다. `artifact-sist-fake-wings`(Epic, 최대 1스택)만 쓰며,
  획득하면 Run이 끝날 때까지 구덩이·낮은 장애물 위를 비행한다. Backend 카탈로그에도 같은 ID·등급·효과를 기록했다.
  Jjangsem-0(2026-10-05)에서 `ReduceAndRecoverDamageTaken = 36`(`magnitude` = 피해마다 줄이는 HP 단위, `integerAmount` =
  HP 피해에 더해 회복하는 HP 단위, `intervalSeconds` = 회복 지연, `durationSeconds` = 지속)을 추가했다. HP 단위 1 = 하트 반 칸.
  `jjangsem-bigwood-fruit`(Epic·전설, 최대 1스택)만 쓰며 Backend 카탈로그에도 같은 ID·등급·효과를 기록했다.
  Spell-5(2026-10-05)에서 `GainShield = 37`(`magnitude` = 방어막 HP 단위), `SpawnHealthPickups = 38`(`integerAmount` =
  하트 픽업 수), `GainRandomGold = 39`(`integerAmount` = 최소, `magnitude` = 최대, 양 끝 포함),
  `CurrentRoomCriticalBonus = 40`(`magnitude` = 사용한 방의 치명타 피해 배율 증가분, `secondaryMagnitude` = 치명타 확률
  증가분)을 추가했다. 기존
  `CriticalChance`(8)는 재사용하지 않았다. 네 스펠의 ID·등급·효과를 Backend 카탈로그에도 기록했다.
  Jjangsem-1(2026-10-05)에서 `DuplicateRoomChestsAndPickups = 41`(수치 필드 없음)을 추가했다. `jjangsem-melune-card`
  (Rare, 최대 1스택)만 쓰며 현재 방의 미개봉 상자와 바닥 기본 소모품을 하나씩 복제한다. Backend 카탈로그에도 같은
  ID·등급·효과를 기록했다.
  Spell-4(2026-10-05)에서 `FreeCurrentShopOffers = 42`(수치 필드 없음)를 추가했다. `single-spell-membership-card`
  (Epic — 2026-12-02 상점 효율을 반영해 Rare에서 상향, 최대 1스택)만 쓰며 플레이어가 있는 상점의 남은 상품을 모두 무료로 만든다. Backend 카탈로그에도 같은
  ID·등급·효과를 기록했다.
  Passive-1(2026-10-06)에서 `ProjectileSizePercent = 43`(`magnitude` = 기본 공격 탄 크기 증가율)과
  `BasicAttackPoison = 44`(`magnitude` = 적중당 부여 확률, `secondaryMagnitude` = 중독 스택당 틱 피해의 공격력 비율,
  `durationSeconds`, `intervalSeconds` = 틱 간격, `integerAmount` = 적 한 마리의 최대 중독 스택)를 추가했다.
  `artifact-kanna-cannon`(Rare, 최대 2스택, 43 `magnitude` 0.5)과 `artifact-bibi-snot`(Rare, 최대 2스택, 44
  `magnitude` 0.15·`secondaryMagnitude` 0.15·4초·1초·3스택)만 쓰며 Backend 카탈로그에도 같은 값을 기록했다.
  레거시 비활성 ID `item-05`(투사체 크기 강화)는 재사용하지 않았다.
  Passive-2(2026-10-06)에서 `PlayerSizePercent = 45`(`magnitude` = 몸 크기 증가율)와 `BasicAttackDamagePercent = 46`
  (`magnitude` = Run 동안 유지되는 기본 공격 피해 증가율, 스킬·오라·공격력 스탯 제외)을 추가했다. `artifact-giant-potion`
  (Epic, 최대 2스택)만 쓰며 45 `magnitude` 0.3·46 `magnitude` 0.2에 기존 효과 11 `MaxHealthFlat` 6(3칸)과 20
  `MoveSpeedPenaltyPercent` 0.2를 함께 가진다. Backend 카탈로그에도 같은 값을 기록했다. 전설 등급의 최대 1스택 관례와 다른
  2스택은 시험값이며 스탯 상한 방식을 검토 중이다.
  Artifact-2(2026-10-07)에서 확정 아티팩트 14종을 위해 47~60을 추가했다. `HealOnLowerGradeSkillEveryN = 47`(`magnitude` =
  회복 HP 단위, `integerAmount` = 필요 시전 수), `ShieldOnCombatRoomEntry = 48`(`magnitude` = 방어막 HP 단위),
  `ExecuteBelowHealth = 49`(`magnitude` = 최대 HP 대비 비율), `BasicAttackHitExplosion = 50`(`integerAmount` = 적중 수,
  `magnitude` = 공격력 비율, `radius`), `BasicAttackBurn = 51`(`magnitude` = 확률, `secondaryMagnitude` = 틱 피해의 공격력
  비율, `durationSeconds`, `intervalSeconds`), `BasicAttackShock = 52`(`magnitude` = 확률, `secondaryMagnitude` = 스택당 둔화,
  `durationSeconds`, `integerAmount` = 최대 스택), `StatusTickDamagePercent = 53`, `DirectDamagePercentVsBurning = 54`,
  `SkillDamagePercentVsShocked = 55`, `CriticalBonusVsShocked = 56`(`magnitude` = 치명타 피해, `secondaryMagnitude` = 치명타
  확률, 40번과 같은 배치), `CriticalDamage = 57`, `NegateLethalDamageOnce = 58`(`durationSeconds` = 무적 시간, `magnitude` 없음),
  `KillFrenzy = 59`(`magnitude` = 스택당 기본 공격 피해, `secondaryMagnitude` = 스택당 공격속도, `integerAmount` = 최대 스택,
  `durationSeconds`, `intervalSeconds` = 쿨타임), `KillFrenzyKnockbackPercent = 60`(`magnitude` = 스택당 넉백). 값이 셋 필요한
  E-Pad와 글러브는 `effectData` 필드 형태를 바꾸지 않으려고 효과를 둘로 나눴다. 탄속(33)은 `artifact-sylla-wind-arrow`가
  처음 쓴다. 14종의 ID·등급·스택·효과는 Backend 카탈로그에도 같은 값으로 기록했다(목록은 [21번 Artifact-2](../plans/done/21-sixth-month-plan.md)).
  Artifact-3·Passive-3·Passive-4(2026-10-07)에서 `GainGoldOnAcquire = 61`(`magnitude` = 획득 시 골드, 지갑 상한 99에서 잘림),
  `BounceBetweenEnemies = 62`(`integerAmount` = 첫 스택의 튕김 횟수이며 이후 스택마다 +1, `radius` = 탐색 반경,
  `secondaryMagnitude` = 같은 적 재적중마다 남는 피해 비율, `intervalSeconds` = 같은 적 재적중 지연, `magnitude` 없음.
  2026-11-13 밸런스 조정에서 `scaleMultiplier` = 다른 적으로 튕길 때마다 남는 피해 비율, `magnitude` = 스택마다 받는 기본 공격
  피해 감소를 추가했다. 두 비율은 튕길 때마다 곱해진다),
  `WaterStreamAttack = 63`(`magnitude` = 줄기 폭, `secondaryMagnitude` = 탄 넉백 대비 비율)을 추가했다.
  `artifact-aisia-wallet`(Rare, 1스택, 61 `magnitude` 100), `artifact-kanta-top`(Rare, 2스택, 62 `integerAmount` 2·`radius` 3.5·
  `secondaryMagnitude` 0.5·`intervalSeconds` 0.15. 2026-11-13부터 스택 제한 없음, `magnitude` 0.05·`secondaryMagnitude` 0.35·
  `scaleMultiplier` 0.55, 튕긴 뒤 적중 넉백 25%), `artifact-shasha-jar`(Epic, 1스택, 63 `magnitude` 0.2·`secondaryMagnitude` 0.3)만
  쓰며 Backend 카탈로그에도 같은 값을 기록했다.
  Passive-5(2026-10-07)에서 `SplitOnHit = 64`(`integerAmount` = 방향 수 4, `secondaryMagnitude` = 분열탄 피해 비율,
  `maximumDistance` = 분열탄 사거리, `scaleMultiplier` = 기본 탄 대비 크기, `magnitude` 없음)를 추가하고 `item-11`의 효과를
  `Pierce` 1 + `SplitAfterPierce`(16)에서 64 하나(`secondaryMagnitude` 0.5·`maximumDistance` 3·`scaleMultiplier` 0.5)로 바꿨다.
  **기존 ID의 효과를 바꾼 계약 마이그레이션**이며 Unity 에셋·Backend 카탈로그·검증기·문서를 함께 갱신했다. 16번은 번호와
  의미를 그대로 둔 레거시 효과이고 쓰는 아이템이 없다.
  Power-1(2026-10-15)에서 권능 전용 65~72를 추가했다: `PowerRoomBlast = 65`(팝핀 스타), `PowerProtectiveBlanket = 66`(애착 담요),
  `PowerSmite = 67`(찐짜천벌), `PowerStunRoomEnemies = 68`·`PowerRoomEnemyVulnerability = 69`(명치 꽂기), `PowerGainShield = 70`
  (날먹보호막), `PowerOverdrive = 71`·`PowerRestoreSP = 72`(급발진). 필드 의미는 `ItemEffectType` 주석에 있다. 필요 게이지는 효과가
  아니라 `ItemDefinition.activeChargeRooms`에 둔다(Backend는 설명 문구에만 적는다).
  Jjangsem-2(2026-10-15)에서 짱셈스펠 4종의 73~77을 추가했다: `CurrentRoomPulseDamage = 73`(`magnitude` = 공격력 비율,
  `intervalSeconds`, `durationSeconds`)과 `CurrentRoomPulseHeal = 74`(`integerAmount` = 회복 HP 단위, `intervalSeconds`,
  `durationSeconds`)는 파스텔빛, `CurrentRoomEnemyDamageReduction = 75`(`magnitude` = 감소 비율, `durationSeconds`)는 수상한
  물약, `CurrentRoomDamageMultiplier = 76`(`magnitude` = 최종 배율)은 이성의 끈, `StunAndCutRandomEnemies = 77`(`magnitude` =
  최대 체력 기준 감소 비율, `secondaryMagnitude` = 보스의 최대 체력 기준 감소 비율(0이면 `magnitude`), `integerAmount` = 대상 수,
  `durationSeconds` = 스턴)은 깜짝상자만 쓴다. 같은 날 수치 조정에서 `CurrentRoomPulseSP = 78`(`integerAmount` = SP 반 칸 수,
  `intervalSeconds`, `durationSeconds`, 파스텔빛)과 `CurrentRoomEnemyPoison = 79`(`magnitude` = 중첩당 틱 공격력 비율,
  `integerAmount` = 중첩 수, `intervalSeconds`, `durationSeconds`, 수상한 물약)를 더했다. 네 ID(Rare, 최대 1스택)를 Backend
  카탈로그에도 같은 값으로 기록했다. 피해 출처 `DamageSourceType.PlayerSpell`(파스텔빛·깜짝상자)을 뒤에 추가했다.
  Spell-6(2026-10-16)에서 스펠 5종의 80~85를 추가했다: `RevealCurrentFloorMap = 80`(수치 필드 없음)과 `GainGold = 81`
  (`integerAmount` = 골드, 지갑이 가득해도 사용)은 네티의 지도, `CurrentRoomBasicAttackHoming = 82`(`magnitude` = 유도 계수,
  `radius` = 감지 범위)는 에슈르의 마도서, `TeleportToBossRoom = 83`은 티그의 도전장, `TeleportToGoldiShop = 84`는 골디의 초대장,
  `RandomStatShift = 85`는 앨리스의 타로카드가 쓴다(83~85는 수치 필드 없음, 타로카드의 확률과 능력치별 증감은 Unity
  `TarotCardDraw`에 있다). 랜덤코인의 `GainRandomGold`(39)는 골드가 가득하면 거부되므로 재사용하지 않았다. 다섯 ID(최대 1스택,
  등급은 26번 §4.3)를 Backend 카탈로그에도 같은 값으로 기록했다.
- 일회용 아이템(`SingleUseSpell`, `JjangsemSpell`)은 `maxStacks = 1`이다. 보유 중에는 **효과가 적용되지
  않고**, 사용 성공 시에만 효과를 실행한다. `PlayerInventory`의 상시 효과 적용·아티팩트 HUD·일시정지
  아티팩트 목록에 들어가지 않는다.
- Backend 카탈로그의 `effectData`는 일회용 아이템도 비어 있지 않게 기록한다(카탈로그 테스트가 활성 항목의
  효과 1개 이상을 요구). Unity와 같은 효과 타입·수치를 쓴다.

## 3. 획득 경로별 허용 분류

| 획득 경로 | Artifact | Spell(레거시) | SingleUseSpell | JjangsemSpell | 비고 |
|---|---|---|---|---|---|
| 보물방·비밀방·보스방 선택 보상(`selectionRewardPool`) | 허용 | **금지** | 금지 | 금지 | 황금 전용 아티팩트도 금지 |
| 상점 아이템 상품 | 허용 | **금지** | D5에서 결정 | D5에서 결정 | 현재는 선택 보상 풀 공유 |
| 일반상자 | 허용(보물 풀 우선, Balance-1) | **금지** | 허용(D2, Balance-1) | 금지 | 기본 소모품 중심. 3층 Run 기준 아티팩트 20%·스펠 20%, 아이템 없는 전투방 클리어 3번 뒤 다음 클리어 보장. 아티팩트 후보가 없으면 스펠 |
| 황금상자 특별 보상 | 전용 풀 먼저, 없으면 보물 풀(Balance-1) | **금지** | — | — | 항상 아티팩트 1개(Balance-1, 2026-11-24). 전용 아티팩트가 모두 최대 스택이면 선택 보상 풀에서 보물 풀 우선으로 뽑는다 |
| 다이아몬드 상자 | — | **금지** | 허용 | 허용 | 짱셈스펠은 구현된 유효 ID만 |
| 개발 패널·테스트 씬 | 허용 | 허용 | 허용 | 허용 | 정상 Run 기록과 분리 |

`Active`(교주의 권능)는 위 공용 풀에 넣지 않는다. 정상 Run에서는 1층 시작 보물방의 보장 칸, 비밀방 3택1과 상점 아이템
상품의 확률 칸(§9.3), 그리고 Power-3(2026-12-15)부터 모든 종류의 상자 5%(`ChestContentTable.PowerChance`)에서 권능 전용
목록으로 추첨하고, 개발 패널·테스트 씬에서 직접 지급한다.

검증기는 정상 Run의 모든 획득 풀에 `ItemKind.Spell`이 있으면 실패해야 하고, 각 풀에 허용되지 않은
분류나 `IsValid=false` 항목이 있으면 실패해야 한다.

## 4. Run 저장·기록 범위

### 4.1 획득 기록(사용자 결정: 획득 기록 + 경험치)

- 일회용 아이템도 **획득을 `RunItem`으로 기록**하고 등급별 경험치를 받는다. Prisma·DTO·API 변경은 없다.
- 기록 단위는 **획득 인스턴스**다. 바닥·상자에서 생긴 일회용 아이템마다 Run 안에서 유일한 인스턴스 ID를
  두고, 그 인스턴스가 처음 슬롯에 들어올 때 1번만 기록한다.
  - 슬롯 교체로 바닥에 배출된 아이템은 같은 인스턴스 ID를 유지한다. 다시 주워도 기록하지 않는다.
  - 사용·소비해도 기록을 지우지 않는다. 사용하지 않고 Run이 끝나도 기록은 남는다.
  - 서로 다른 인스턴스라면 같은 ID를 여러 번 획득해도 각각 기록한다(기존 아티팩트 스택 기록과 같음).
- `floor`는 처음 획득한 층, `acquiredAt`은 처음 획득한 시각이다. `order`는 아티팩트와 같은 순번 공간을 쓴다.
- 멜룬카드는 일회용 아이템 자체를 복제하지 않으므로(21번 §3.6) 복제를 통한 기록 증가는 없다.
- 기존 `clientRunId` 재전송 멱등성·경험치 중복 방지는 그대로 적용된다. 같은 요청 재전송은 새 기록을 만들지 않는다.

### 4.2 사용 기록

- 아이템 **사용 로그는 서버에 저장하지 않는다.** `RunItem`·`Run` 스키마를 확장하지 않는다.
- Balance-0·Play-2에 필요한 사용 횟수는 Unity 로컬 개발 기록(`DevelopmentPlaytestRecord` 계열)에만 남긴다.
  로깅 실패가 게임을 멈추지 않게 한다.
- 서버 사용 기록이 필요해지면 별도 계약 조각으로 Prisma·DTO·Web 영향을 함께 설계한다.

### 4.3 분류 정보의 서버 노출

- 이번 달에는 Backend `Item`에 분류 컬럼을 추가하지 않는다. 저장·경험치·전적 표시에 분류가 필요 없다.
- Web에서 분류 표시가 필요해지면 ID 접두사로 임시 판정하지 말고, Backend 카탈로그·Prisma `Item`에
  분류 필드를 추가하는 계약 조각을 따로 만든다.
- 새 아이템을 추가할 때는 Unity 에셋, Backend `ITEM_CATALOG`·카탈로그 테스트, seed 반영을 함께 한다.
  카탈로그에 없는 ID를 Unity가 보내면 Run 저장이 실패한다.

## 5. 콘텐츠 버전과 재현

- seed 재현은 **같은 `gameVersion`(Unity `Application.version`)과 같은 콘텐츠**에서만 보장한다.
  풀 구성·확률·드롭 표를 바꾸면 같은 seed라도 이전 버전과 결과가 달라질 수 있다.
- 과거 전적은 저장된 `itemId`·서버 카탈로그 이름·등급으로 표시하며 재현 가능성에 의존하지 않는다.
- 아이템을 더 이상 지급하지 않을 때도 카탈로그 항목을 삭제하지 않는다(`RunItem` → `Item`은 `onDelete: Restrict`).

## 6. 골드 enum 방식(사용자 결정: 이름만 변경)

- `RunResourceType.Elif = 0`을 **`Gold = 0`으로 식별자만 바꾼다.** 값 0의 의미 "Run 한정 화폐"는 유지하므로
  픽업 Prefab의 직렬화 값과 GUID가 바뀌지 않는다.
- 영구 엘리프 픽업이 필요해지면 다음 달에 새 값(`Elif = 3` 등)을 **뒤에 추가**한다. 값 0을 엘리프로 되돌리지 않는다.
  Elif-0(2026-10-21)에서 `Elif = 3`, 새 Prefab `PermanentElifPickup.prefab`, 드롭 ID `permanent-elif`로 정했다
  ([27번 §6.3](./27-permanent-elif-contract.md)).
- `RunResourceType`을 문자열로 저장하는 코드는 없다(2026-10-02 확인). 표시 문자열(HUD, 상점 `NotEnoughElif` 프롬프트,
  개발 패널, 아이템 테스트 씬, 검증기 로그)은 Gold-0에서 "골드"/`GOLD`로 함께 바꾼다.
- `ShopPurchaseResult.NotEnoughElif` 같은 보조 식별자는 Gold-0에서 `NotEnoughGold`로 바꾼다. 직렬화되지 않는 값이다.
- `Prefabs/ElifPickup.prefab`은 Editor Setup·검증기가 경로 문자열로 참조한다. Gold-0에서 파일명을 바꾸려면
  `AssetDatabase.MoveAsset`으로 GUID를 보존하고 모든 경로 상수를 함께 갱신한다. 위험 대비 이득이 작으면
  파일명은 유지하고 표시만 바꾼다. **Gold-0에서 파일명 유지로 결정했다.** 드롭 표의 드롭 ID `elif`도 데이터 키로 유지한다.
- Backend·Web·Prisma에는 엘리프/골드 계약이 없으므로 영향이 없다.

## 7. 사용 규칙 결정(D0)

- **막판 스퍼트**는 보스방에서만 사용할 수 있다. 보스방 밖에서는 사용 실패로 처리하고 **소비하지 않으며**
  슬롯에 그대로 남는다. 보스방에서 사용하면 그 방에서만 공속 +30%·이속 +5%, 방을 떠나면 해제한다.
- 사용 실패(조건 불충족·일시정지·사망 전환·Run 종료)는 아이템을 소비하지 않고 효과도 실행하지 않는다.
- D1(2026-10-02): 공용 사용 키는 Left Shift, 찬 슬롯은 닿으면 자동 교체하고 기존 아이템을 같은 인스턴스 ID로
  그 자리에 배출한다. 효과가 연결되지 않은 일회용 아이템은 사용할 수 없고 소비되지 않는다(`PlayerSingleUseEffects`).
  사용 횟수는 개발 기록(`DevelopmentPlaytestRecord`의 `item-uses`)에만 남는다.

## 8. 구현 조각별 체크

| 조각 | 이 계약에서 지켜야 할 것 |
|---|---|
| Gold-0 | §6. 값 0 유지, Prefab GUID 보존, 표시 문자열 전환, 상한 99·상점 구매 회귀 |
| Slot-0 | `SingleUseSpell`/`JjangsemSpell` 추가, 접두사 검증, 보유 중 효과 미적용, 인스턴스 ID 기반 1회 기록(§4.1), 카드 UI 분류 표기 |
| Spell-0~4 | §2.3 ID, Backend 카탈로그·테스트·seed 동시 반영, 레거시 `spell-*` 풀 제거·Backend 활성 유지 |
| Chest-1·2 | §3 경로별 허용 분류, 유효 ID만 생성. Chest-2(2026-10-05): `ChestContentTable.TryValidate`가 일반·다이아몬드의 특별 보상과 일반·황금의 짱셈스펠 비율을 거부하고, 스펠·짱셈스펠·황금 전용 아티팩트 목록을 분류별로 따로 검사한다 |
| Flight-0 | 가짜 날개는 `ItemKind.Artifact`, 전용 풀 소속으로만 획득. 풀은 `chest-content-table`의 황금 전용 아티팩트 목록이며, 전 보상 풀을 모으는 Setup(Reward-3)은 `GoldenChestExclusivePool` 목록을 제외한다 |
| Jjangsem-0·1·2 | `jjangsem-` 접두사, 일회용 아이템 비복제. Jjangsem-0(2026-10-05): `jjangsem-bigwood-fruit`는 `chest-content-table`의 짱셈스펠 목록(다이아몬드 상자)으로만 획득. Jjangsem-2(2026-10-15): 효과 73~77은 뒤에 추가, 네 ID는 짱셈스펠 목록에만 소속(선택 보상·상점 풀 금지, 검증기가 확인), Backend 카탈로그·테스트·seed 동시 반영 |
| Spell-6 | 효과 80~85는 뒤에 추가, 다섯 ID는 `single-spell-` 접두사로 상자 스펠 목록·희귀 스펠 장애물 변형에 소속(선택 보상·상점 풀 금지, 검증기가 확인), Backend 카탈로그·테스트·seed 동시 반영. DTO 형태 변경 없음 |
| Verify-0 | 풀별 분류 불변조건과 Unity↔Backend 카탈로그 ID·등급 일치 검사 |
| Range-0 | 효과 33·34는 뒤에 추가, 33은 `artifact-sylla-wind-arrow`만(Artifact-2부터)·34는 `item-15`만 사용(검증기가 확인), 아이템 추가 시 Backend 카탈로그·seed 동시 반영 |
| Passive-1 | 효과 43·44는 뒤에 추가, 43은 `artifact-kanna-cannon`·44는 `artifact-bibi-snot`만 사용(검증기가 확인), 둘 다 선택 보상 풀 소속, Backend 카탈로그·seed 동시 반영 |
| Passive-2 | 효과 45·46은 뒤에 추가, 둘 다 `artifact-giant-potion`만 사용(검증기가 확인), 선택 보상 풀 소속, Backend 카탈로그·seed 동시 반영 |
| Artifact-3 | 효과 61은 뒤에 추가, `artifact-aisia-wallet`은 `GoldenChestExclusivePool` 목록과 `chest-content-table`의 황금 전용 풀에만 소속(선택 보상·상점 풀 금지, 검증기가 확인). 전용 풀은 목록의 모든 에셋으로 구성하므로 Flight-0 Setup을 다시 실행해도 지갑이 빠지지 않는다 |
| Passive-3·4 | 효과 62·63은 뒤에 추가, 각각 `artifact-kanta-top`·`artifact-shasha-jar`만 사용, 둘 다 선택 보상 풀 소속, Backend 카탈로그·seed 동시 반영 |
| Pool-1 | 순수 스탯 6종(`item-01`·`item-12`·`item-04`·`artifact-pork-cutlet-hairpin`·`artifact-sylla-wind-arrow`·`artifact-kanna-cannon`)은 스택 제한 없음(Unity·Backend `maxStacks` 0). 무한 누적 스탯의 전체 상한·하한은 `PlayerStats`(Unity 전용, 계약 변경 없음) |
| Pool-2 | 순수 스탯 아티팩트 18종(§2.3, 설계는 [29번](../plans/done/29-pure-stat-artifacts.md)), 효과 87~89는 뒤에 추가(`ShieldGainBonus`·`UltimateDamagePercent`·`BasicAttackDamagePenaltyPercent`), 나머지는 기존 6·7·8·9·11·19·20·46·57, 보스·상점 풀(Pool-0 분류표)·스택 제한 없음(`maxStacks` 0, Pool-1 목록), Backend 카탈로그·테스트·seed 동시 반영(Backend `maxStacks` 0 = 제한 없음) |
| Dynamite-0 | 효과 90(`MariDynamite`)은 뒤에 추가, `artifact-mari-dynamite`만 사용. 희귀·1스택·보물방 풀(Pool-0 분류표 Build), 선택 보상 풀 소속, 상점 돈 아이템 아님. Backend 카탈로그·테스트·seed 동시 반영. DTO 형태 변경 없음 |
| Battery-0 | 효과 93(`PowerOvercharge`, `integerAmount` = 획득 시 충전량)은 뒤에 추가, `artifact-magitech-battery`(마도공학배터리)만 사용. 희귀·1스택·보물방+상점 풀(Pool-0 분류표), 선택 보상 풀 소속, 상점 돈 아이템 아님. Backend 카탈로그·테스트·seed 동시 반영. 과충전 게이지는 Run 진행 상태라 저장하지 않음(§9.4). DTO 형태 변경 없음 |
| Stack-0 | 아티팩트의 `maxStacks` 의미가 **획득 상한 → 효과 상한**으로 바뀐다(33번 §3.7). 아티팩트는 몇 개든 얻을 수 있고, `maxStacks`는 "이 스택 수 뒤로는 아무 효과도 변하지 않는다"는 값이다(0 = 계속 자라는 효과가 있음). 모든 효과(전용 효과 포함)에 한계가 있을 때만 그중 가장 큰 한계이고, 지금은 효과 전용 8종만 0보다 크다(가짜 날개·샤샤의 항아리·마리의 다이너마이트·아이시아의 지갑·마도공학배터리 1, 코미의 베개 2, 긴급 보호 벨트 7, 생명의 보석 12). 레거시 `spell-`·일회용·권능은 기존처럼 획득 상한 1(또는 레거시 값)이다. 효과마다 스택 규칙을 Backend `effectData[].stack`(`limit`, `magnitudePerStack`·`secondaryMagnitudePerStack`·`radiusPerStack`, `stepStartStack`·`stepInterval`·`stepCount`와 `integerAmountPerStep`(부호 있음, 최소 1)·`magnitudePerStep`·`healthThresholdPerStep`)과 Unity `ItemDefinition.stackRules`(효과 타입별)에 같은 값으로 둔다. 규칙이 없는 효과는 스택마다 그대로 반복된다. 획득 시 효과(61·86·12·93)는 한계와 무관하게 획득마다 발동한다(G6). 보상 가중치는 보유 스택마다 등급 배율(COMMON 0.75·UNCOMMON 0.7·RARE 0.6·EPIC 0.5)을 곱하고, 계속 자라는 아티팩트는 기본의 5%가 바닥, 효과 상한에 닿으면 0(Unity 전용). Prisma 컬럼·DTO 형태·Run 저장 변경 없음(Backend는 스택 수를 검사하지 않는다). Verify-0 계약 검사가 `stack`까지 대조한다 |
| Reroll-0 | 효과 94(`RerollCurrentRoomRewards`, 수치 필드 없음)는 뒤에 추가, `single-spell-listy-game-controller`(리스티의 게임 컨트롤러)만 사용. 희귀·1스택 일회용 스펠, 상자 스펠 목록·희귀 스펠 장애물 변형 소속(상점 스펠 칸도 같은 목록), 선택 보상 풀 아님, 돈 아이템 아님. Backend 카탈로그·테스트·seed 동시 반영. 다시 뽑은 횟수는 Run 진행 상태(`RoomRunState.RerollCount`)라 저장하지 않고 얻기 전 보상만 바꾼다. DTO 형태 변경 없음 |
| Magic-0 | §10 문서화만. `jjangsem-rolet-magic-tool` ID 확정. 코드·에셋·Prisma·DTO·Backend 카탈로그·Web 변경 없음 |
| Magic-1 | §10. 마술도구 자체만 인스턴스 1회 기록(§4.1), 바뀐 결과는 `RunItem`에 기록하지 않음(`PlayerInventory.ReplaceArtifacts`는 `RecordAcquisition`을 거치지 않음), 기존 기록·`recordedRarities` 유지. 효과 95(`ReplaceHeldArtifacts`, 수치 필드 없음)는 뒤에 추가, `jjangsem-rolet-magic-tool`만 사용. 희귀·1스택, 상자 표의 짱셈스펠 목록에만 소속(선택 보상·상점 풀 금지, 검증기가 확인). Backend 카탈로그·테스트·seed 동시 반영. 사용 순번(`RunProgress.MagicToolUseCount`)은 Run 진행 상태라 저장하지 않음. DTO 형태 변경 없음 |
| Rarity-0 | 33번 §3.9. 등급만 변경: 짱셈스펠 8종·`single-spell-listy-game-controller`·`artifact-aisia-wallet` EPIC, `single-spell-amelia-love-letter`·`single-spell-armor-festival-invitation` COMMON, `single-spell-netti-map` RARE. 이름만 변경: `jjangsem-pastel-light` 파스텔빛 소풍, `single-spell-netti-map` 네티의 보물 지도. ID·효과·Prisma·DTO 변경 없음. 새 기록의 등급별 경험치가 바뀐 등급을 따르고, 이미 저장된 기록은 그대로다. Backend 카탈로그·테스트·seed와 Unity 에셋·Setup 상수 동시 반영(Verify-0 계약 검사 통과) |
| FakeMagic-0 | 효과 96(`GambleBasicStats`, 수치 필드 없음)은 뒤에 추가, `jjangsem-ellis-fake-magic`(앨리스의 가짜마법)만 사용. 희귀·1스택 짱셈스펠, 상자 표의 짱셈스펠 목록에만 소속(선택 보상·상점 풀 금지, 검증기가 확인). 인스턴스 1회 기록(§4.1). 바뀐 스탯 몫과 사용 순번(`RunProgress.FakeMagicUseCount`)은 Run 진행 상태라 저장하지 않음. Backend 카탈로그·테스트·seed 동시 반영. Prisma·DTO 형태 변경 없음 |
| Luck-1 | 효과 97(`Luck`, `integerAmount` = 스택당 행운, 0 금지)은 뒤에 추가. `artifact-ui-four-leaf-clover`(우이의 네잎클로버, 행운 +1)·`artifact-faded-flower`(빛바랜 꽃, `AttackDamagePercent` 0.25·`AttackSpeedPercent` 0.15·`MoveSpeedPercent` 0.05·행운 −1). 전설·스택 제한 없음(`maxStacks` 0), 선택 보상 풀·보물방 풀 소속이지만 계정 해금 전에는 모든 추첨에서 제외(`ArtifactUnlocks`, Unity 규칙). 행운은 Run 진행 상태라 저장하지 않음(Run 기록은 Luck-3). Backend 카탈로그·테스트·seed 동시 반영. Prisma·DTO 형태 변경 없음 |
| Luck-2 | 효과 98(`CurrentRoomLuckBoost`, `integerAmount` = 행운이 0 이상일 때 더할 양, 양수 필수)은 뒤에 추가, `single-spell-be-happy`(행복해져라~)만 사용. 전설·1스택 1회용 스펠, 상자 표 스펠 목록·희귀 장애물에 소속(선택 보상 풀 금지, 상점 스펠 칸 판매 가능, 검증기가 확인). 인스턴스 1회 기록(§4.1). 일시 행운은 Run 진행 상태라 저장하지 않음. Backend 카탈로그·테스트·seed 동시 반영. Prisma·DTO 형태 변경 없음 |
| Honey-1 | 효과 99(`BasicAttackHoneySlow`, `magnitude` 감속·`durationSeconds`)·100(`ProjectileSpeedFactor`, `magnitude` 첫 스택 배율·`secondaryMagnitude` 추가 스택 배율)은 뒤에 추가, `artifact-beni-honey-pot`(베니의 꿀단지)만 사용. 고급·스택 제한 없음(`maxStacks` 0), 벌집 장애물 전용(선택 보상·상점·보상 풀 금지, `ObstacleExclusivePool`, 검증기가 확인). 꿀 감속은 Run 진행 상태라 저장하지 않음. Backend 카탈로그·테스트·seed 동시 반영. Prisma·DTO 형태 변경 없음 |
| Shotgun-0 | 효과 120(`AttackSpeedFactor`, `magnitude` = 최종 공속 배율, 상한 뒤에 곱함, 드론 발사 간격 제외)·121(`BasicShotDamageFactor`, `magnitude` = 플레이어 기본 탄·물줄기 탄당 피해 배율, 드론 제외)은 Drone-0처럼 띄워서 추가. `ProjectileSpeedFactor`(100)가 스택 규칙으로 자랄 수 있게 됨(꿀단지는 규칙 없음, 의미 그대로). `artifact-elf-shotgun`(엘프식 산탄총) 희귀·스택 제한 없음(`maxStacks` 0), 선택 보상·보물방 풀(Build). Backend 카탈로그·테스트 동시 반영. Prisma·DTO 형태 변경 없음 |
| Pistol-0 | 새 효과 타입 없음(`Pierce` 한계 1·`ProjectileSpeedPercent`·`CriticalDamage`). `artifact-sist-pistol`(시스트의 권총) 희귀·스택 제한 없음(`maxStacks` 0), 선택 보상·보물방 풀(Build). Backend 카탈로그·테스트 동시 반영. Prisma·DTO 형태 변경 없음 |
| Power-0 | §9 문서화만. 코드·에셋·Prisma·DTO·Backend 카탈로그 변경 없음 |
| Power-1 | `ItemKind.Active = 5`·`active-` 접두사 검증 추가, §9.2 ID 6종 에셋과 Backend 카탈로그·테스트·seed 동시 반영, 효과는 65부터 뒤에 추가, 인스턴스 1회 기록, 새 인스턴스 빈 게이지(Charge-0에서 가득 참으로 변경)·배출 시 게이지 유지(§9.4), 기존 풀 6곳에 `Active` 없음(검증기가 확인) |
| Power-2 | 1층 보장 칸·비밀방·상점 확률 칸은 권능 전용 목록(6종)에서 추첨, 공용 풀에 `Active`를 넣지 않음, seed 재현과 재방문 시 같은 후보 |
| Artifact-2 | 효과 47~60은 뒤에 추가, 14종 모두 `artifact-` 접두사·선택 보상 풀 소속, 화상(51)은 불타활·가지만·감전(52)은 앗땃따건만 사용(검증기가 확인), Backend 카탈로그·seed 동시 반영 |

## 9. 교주의 권능(Power-0, 2026-10-15)

효과·필요 게이지·충전·교체 규칙은 [26번 §4.4 "교주의 권능 6종"](../plans/done/26-seventh-month-plan.md)이 기준이다. 이 절은 분류·ID·
저장만 정한다. 작성 시점에 코드·에셋·API는 바뀌지 않았다.

### 9.1 분류

- `ItemKind.Active = 5`, 게임 표기 "교주의 권능"(줄여서 "권능"), 접두사 `active-`. 다른 분류의 접두사와 겹치지 않는다.
- 보유 수는 1개다. 일회용 슬롯(`PlayerSpellSlot`)과 별도인 **권능 슬롯**에 들어가며, 사용해도 소비되지 않고 게이지만 비운다.
- 보유 중 상시 효과가 없다. `PlayerInventory`의 상시 효과 적용·아티팩트 HUD·일시정지 아티팩트 목록에 넣지 않는다.
- `maxStacks = 1`. 등급은 6종 모두 `RARE`(기본값, 바꾸려면 알려 달라). 등급은 경험치(30)에만 쓰이고, 보장 칸은 6종을
  같은 가중치로 추첨한다.

### 9.2 안정 ID

| 이름 | ID | 필요 게이지 |
|---|---|---|
| 팝핀 스타 | `active-poppin-star` | 2방 |
| 애착 담요 | `active-security-blanket` | 3방 |
| 찐짜천벌 | `active-divine-punishment` | 3방 |
| 명치 꽂기 | `active-solar-plexus-strike` | 4방 |
| 날먹보호막 | `active-freeloader-shield` | 4방 |
| 급발진 | `active-sudden-acceleration` | 5방 |

일부 권능만 구현하더라도(26번 §축소 순서) 위 ID를 그대로 쓰고 다른 의미로 재사용하지 않는다.

### 9.3 획득 경로

- 1층 시작방 인접 보물방: 3택1 중 **보장 칸 1개**.
- 모든 층의 비밀방: 3택1 중 1칸이 30% 확률로 권능(사용자 결정 2026-10-15, 확률은 초기값).
- 상점: 아이템 상품 1칸이 25% 확률로 권능. 가격은 `RARE` 아이템 가격 규칙을 따른다.
- 위 칸은 `selectionRewardPool`이 아니라 **권능 전용 목록**에서 Run seed로 추첨한다. 나머지 칸은 기존 규칙 그대로다.
  2~3층 일반 보물방 등장은 조건부 후보로 남긴다.
- 공용 획득 풀(선택 보상·상점 공유 풀·일반·황금·다이아몬드 상자)에는 넣지 않는다(§3).
- 개발 패널(`F1`)과 테스트 씬은 6종 모두 직접 지급할 수 있다.

### 9.4 기록과 게이지

- **획득 기록**: 일회용 아이템(§4.1)과 같다. 권능 픽업마다 Run 안에서 유일한 인스턴스 ID를 두고, 그 인스턴스가 처음
  권능 슬롯에 들어올 때 `RunItem` 1건을 기록하고 등급별 경험치를 받는다. 교체로 바닥에 배출된 권능은 같은 인스턴스 ID를
  유지하며 다시 주워도 기록하지 않는다. `floor`·`acquiredAt`·`order` 규칙도 §4.1과 같다.
- **게이지**(사용자 결정 2026-12-02, 33번 Charge-0. 2026-10-15의 "빈 게이지(0칸) 시작"을 대체): 인스턴스가 처음 슬롯에
  들어오면 **가득 찬 게이지**로 시작한다. 배출된 인스턴스는 **그 시점의 게이지를 유지**하고, 다시 주우면 유지한 값으로 돌아온다. 게이지는 Run 진행 상태이며 서버에 저장하지 않는다.
- **과충전**(33번 Battery-0, 2026-12-02): 마도공학배터리를 가진 동안 게이지 상한은 필요 칸 × 2다. 사용하면 필요 칸만큼만
  빠지고 과충전은 다음 게이지로 남는다. 배출된 인스턴스는 과충전까지 유지하며, 배터리가 없을 때 다시 주우면 필요 칸으로
  잘린다. 배터리를 잃으면 들고 있는 게이지도 필요 칸으로 잘린다.
- **사용 기록**: 서버에 저장하지 않는다(§4.2). 사용 횟수는 Unity 로컬 개발 기록(`DevelopmentPlaytestRecord`의
  `item-uses`)에만 남는다.
- Prisma·Run 저장 DTO·API·Unity 저장 DTO는 바뀌지 않는다. 권능도 `items[]`의 한 항목으로 전송된다.

### 9.5 Backend·Web·과거 전적 호환

- Backend `ITEM_CATALOG`·카탈로그 테스트·seed에는 **Power-1에서 Unity 에셋과 같은 커밋으로** 6종을 추가한다
  (`isActive=true`, `maxStacks=1`, `rarity=RARE`, Unity와 같은 효과 타입·수치의 `effectData`). 카탈로그에 없는 ID를 Unity가
  보내면 `ITEM_NOT_FOUND`로 저장이 실패하므로 Unity만 먼저 반영하지 않는다.
- 분류 컬럼은 추가하지 않는다(§4.3). Web 전적 상세·통계는 이름·`itemId`·등급으로 권능을 표시하며 화면 변경이 없다.
- 과거 전적에는 `active-*` 항목이 없고 이전 빌드는 보내지 않으므로 기존 저장·경험치·표시에 영향이 없다.
  권능 지급을 중단하더라도 카탈로그 항목은 삭제하지 않는다(§5).
- 효과 타입은 Power-1에서 `ItemEffectType` 64 뒤(65~)에 추가한다. 감전(52)·피해 감소(36)·방어막(37) 등 기존 효과를
  런타임에서 재사용하더라도 권능 효과는 권능 전용 효과 타입으로 기록해 기존 아이템 검증 불변조건("이 효과는 이 아이템만
  사용")을 깨지 않는다.

## 10. 롤렛의 마술도구 — 아티팩트 교체 기록(Magic-0, 2026-12-02)

효과(전부 다시 뽑기·하나로 중첩, 50%)와 스택 규칙은 [33번 §3.6·§3.7](../plans/done/33-power-charge-and-reroll-plan.md)이 기준이다.
이 절은 **이미 가진 아티팩트가 바뀔 때의 저장·경험치·표시**만 정한다. 작성 시점에 코드·에셋·API는 바뀌지 않았다.

### 10.1 결정(사용자 결정 2026-12-02: 기록 안 함)

- `RunItem`은 **직접 얻은 것의 획득 로그**로 유지한다. 최종 보유 상태를 나타내지 않는다.
- 마술도구 **자체**는 다른 짱셈스펠처럼 인스턴스가 처음 슬롯에 들어올 때 1건 기록하고 등급별 경험치를 받는다(§4.1).
- 마술도구로 **바뀐 결과 아티팩트는 기록하지 않는다.** `RunItem`을 추가하지 않으므로 경험치·Web 통계에 들어가지 않는다.
- 바뀌어 **사라진 아티팩트의 기존 기록은 지우지 않는다.** 사용한 일회용 아이템 기록을 지우지 않는 것(§4.1)과 같다.
- 따라서 마술도구를 몇 번 써도 `items[]` 건수·`order`·경험치는 마술도구 획득 1건 외에는 변하지 않는다. `ArrayMaxSize(RUN_ITEMS_MAX)`(2026-12-03 100 → 500)에도
  영향이 없다.

### 10.2 계층별 영향

| 계층 | 영향 |
|---|---|
| Prisma `RunItem`·`Run` | 변경 없음. 출처 컬럼·최종 인벤토리 스냅샷을 추가하지 않는다 |
| Backend DTO·서비스·경험치 | 변경 없음. `calculateRunExperience`는 받은 `items[]`만 센다. 재전송 멱등성(`clientRunId`)도 그대로 |
| Backend 카탈로그·seed | Magic-1에서 `jjangsem-rolet-magic-tool` 1건 추가(Unity 에셋과 같은 커밋, §4.3) |
| Unity 저장 DTO(`RunItemDto`) | 변경 없음. `RunSession.BuildRunItems`는 `PlayerInventory.AcquiredItems`를 그대로 보낸다 |
| Unity `PlayerInventory` | 교체는 `TryAcquire`(내부에서 `RecordAcquisition` 호출)를 쓰지 않는 별도 경로로 한다. `acquiredItems`·`recordedRarities`(Offline-1 로컬 경험치)를 바꾸지 않는다. 스택 수·효과 적용·`ItemAcquired` 이벤트는 런타임 상태이므로 바뀐다 |
| 획득 시 효과(G6) | 기록과 별개로 발동한다(아이시아의 지갑 골드·엘리프, 풍선 갑옷 방어막, 마도공학배터리 충전). 엘리프는 영구 엘리프 계약([27번](./27-permanent-elif-contract.md))의 `elif.gained`로 서버에 가며 `RunItem`과 무관하다. 중첩으로 지갑이 늘어도 `RunSession`이 `PermanentElif.RunGainMax`(50, Backend `ELIF_RUN_GAIN_MAX`)로 잘라 보내므로 저장이 거부되지 않는다 |
| Web 전적 상세 | 변경 없음. 화면 제목이 이미 "아티팩트 획득 순서"(ACQUISITION LOG)라 획득 로그 의미와 맞는다. 바뀐 결과·최종 빌드는 표시하지 않는다 |
| Web·Backend 통계 | 변경 없음. 아티팩트 "선택률"·"획득 후 클리어율"은 직접 얻은 아티팩트만 센다 |

### 10.3 남는 것

- Run 중간 저장(이어하기)이 없으므로 교체 결과를 서버에 남길 곳이 없다. 최종 빌드 표시가 필요해지면 `Run`에 보유 스냅샷을
  추가하는 별도 계약 조각으로 Prisma·DTO·Web을 함께 설계한다(§4.3과 같은 방식).
- 앨리스의 가짜마법(33번 §3.8)처럼 아티팩트가 아닌 Run 상태만 바꾸는 짱셈스펠도 마술도구 자체 기록 외에는 저장하지 않는다.
