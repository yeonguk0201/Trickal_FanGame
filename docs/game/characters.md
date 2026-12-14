# 캐릭터

플레이 가능한 캐릭터의 이름·ID·기본 스탯·기본 공격·두 스킬·성장 규칙을 한곳에 모은 대표 문서다. 값은 런타임 코드와 에셋을 기준으로 적었고, 긴 규칙은 링크로 넘긴다.

## 1. 캐릭터 목록

현재 플레이 가능한 캐릭터는 1명이다. 캐릭터 에셋은 `game/Assets/Characters/erpin.asset` 하나뿐이고, Backend 시드(`backend/prisma/seed.ts` `character`)도 `erpin` 하나만 등록한다.

| 화면 이름 | 캐릭터 ID(안정 키) | 별칭 | 해금 | 활성 |
|---|---|---|---|---|
| 에르핀 | `erpin` | 요정의 여왕 | 처음부터 선택 가능(해금 조건 없음) | `isActive: true` |

- 화면 이름·별칭·소개: `game/Assets/Characters/erpin.asset` `displayName`, `epithet`, `introduction`.
- ID 기본값: `game/Assets/Scripts/Item/PlayerInventory.cs` `DefaultCharacterId`, `game/Assets/Scripts/Run/RunSession.cs` `characterId`.
- 캐릭터 ID는 아이템 카탈로그의 전용 효과(`backend/src/contracts/item-catalog.ts` `exclusiveCharacterId`)와 Run 저장(`characterId`)에 쓰이므로 의미를 바꾸거나 재사용하지 않는다.

## 2. 에르핀 기본 스탯

모험 시작 시 아이템이 없는 상태의 값이다. 출처는 `game/Assets/Scenes/SampleScene.unity`의 Player 컴포넌트 직렬화 값이며, 코드 기본값(`game/Assets/Scripts/Player/PlayerStats.cs`, `PlayerSP.cs`)과 같다.

| 항목 | 값 | 출처 |
|---|---|---|
| 최대 체력 | 10 (반칸 단위, 2 = 하트 1칸이므로 하트 5칸) | `PlayerStats` `baseMaxHealth` |
| 최대 SP | 3칸 (시작 SP는 `currentSP` 직렬화 값, **확인 필요**) | `PlayerSP` `maxSP` |
| 공격력 | 10 | `PlayerStats` `baseAttackDamage` |
| 공격속도 | 1 (배율) | `PlayerStats` `baseAttackSpeed` |
| 이동속도 | 5 | `PlayerStats` `baseMoveSpeed` |
| 치명타 확률 | 5% | `PlayerStats` `baseCriticalChance` |
| 치명타 피해 | 1.5배 | `PlayerStats` `baseCriticalDamageMultiplier` |

캐릭터 선택 화면의 능력치 별점은 `erpin.asset` `healthRating` 5, `skillPointRating` 3, `attackRating` 3이다. 별점은 표시용이며 실제 스탯과 연동되는지는 **확인 필요**.

## 3. 기본 공격

| 항목 | 값 | 출처 |
|---|---|---|
| 방식 | 방향키(공격 방향 입력) 방향으로 마력탄 투사체 발사 | `game/Assets/Scripts/Player/PlayerProjectileAttack.cs` |
| 발사 간격 | 0.35초 / 공격속도 | `PlayerProjectileAttack` `attackCooldown`, `AttackInterval` |
| 투사체 속도 | 8 | `baseProjectileSpeed` |
| 투사체 수명 | 2/3초 | `baseProjectileLifetime` |
| 피해 | 현재 공격력(치명타 가능) | `CurrentDamage` |

- 선택 화면 설명: "지팡이로 마력탄을 발사해 앞의 적을 공격해요."(`erpin.asset` `basicSkillDescription`).
- 일부 아티팩트(예: 샤샤의 항아리)는 기본 공격을 다른 방식으로 바꾼다(`PlayerProjectileAttack` 주석 Passive-4). 상세는 아이템 문서를 따른다.

## 4. 스킬

| 구분 | 저학년 스킬 | 고학년 스킬 |
|---|---|---|
| 화면 이름 | 마력탄 폭주 | 돌겨어어어!!! 억...? |
| 입력 | Space | Q |
| 소모 | SP 1칸 (`PlayerSP.TrySpend`) | 재사용 대기 30초 |
| 선택 화면 설명 | "SP를 써서 적을 쫓는 마력탄을 연달아 쏴요." | "무적 상태로 돌진해 부딪힌 적과 주변에 큰 피해를 줘요." |
| 출처 | `game/Assets/Scripts/Player/PlayerSkill.cs` | `game/Assets/Scripts/Player/PlayerUltimate.cs` |

### 4.1 저학년 스킬 (마력탄 폭주)

| 항목 | 값 | 출처 |
|---|---|---|
| 투사체 | 기본 4발, 0.08초 간격 연사 | `PlayerSkill` `BaseProjectileCount`, `shotInterval` |
| 배치 | 바라보는 방향 기준 12° 간격 부채꼴 슬롯 순서 | `fanSpacingAngle`, `BaseProjectileSlotOffsets` |
| 유도 | 가까운 적 순서로 표적을 정해 유도, 적이 없으면 직진 | `FindTargets` |
| 피해 | 투사체 피격 시 범위 폭발, 스킬 배율은 스킬 레벨 배율 x 스킬 피해 보너스 | `CreateDirectDamageContext`, `SkillDamageMultiplier` |
| 제약 | 연사 중 재사용 불가, SP 0이면 시전 불가 | `CanCast`, `IsFiring` |
| SP 회복 | 적 처치 시 바닥에 SP 픽업이 떨어짐(드롭 확률은 `12-skill-system-plan.md` 참고) | `game/Assets/Scripts/Player/SPPickup.cs` |

### 4.2 고학년 스킬 (돌겨어어어!!! 억...?)

| 항목 | 값 | 출처 |
|---|---|---|
| 재사용 대기 | 30초(돌진 종료 시점부터), 아이템 쿨타임 감소 배율 적용 | `PlayerUltimate` `cooldown`, `Cooldown` |
| 돌진 | 무적 돌진, 이동 속도 2배, 최대 10초 | `dashSpeedMultiplier`, `maximumDuration` |
| 충돌 | 적과 부딪히면 반경 1.5 범위 피해, 공격력 x 2 x 스킬 레벨 배율 | `impactRadius`, `damageMultiplier` |
| 넉백·경직 | 일반 적 경직 0.4초, 보스 0.15초(넉백은 보스 25%) | `enemyStunDuration`, `bossStunDuration`, `bossKnockbackMultiplier` |
| 종료 후 회복 | 충돌 0.4초, 시간 만료 0.25초 동안 행동 제한 | `impactRecoveryDuration`, `coastRecoveryDuration` |
| 취소 | 돌진 중 Q 재입력, 피해 없이 종료되며 재사용 대기는 80% | `TryCancel`, `EndDash` |

## 5. 스킬 강화 (스킬 포인트)

스킬 강화는 **스킬 포인트**(레벨업당 1)로 하며, 엘리프와 무관하다. 모험 중 쓰는 자원 SP와도 다르다. 강화 레벨은 모험 시작 시 Backend 진행 정보에서 읽어 적용하고, 조회에 실패하면 Lv.1 폴백(`12-skill-system-plan.md` H-5 참고)이다.

| 스킬 레벨 | 두 스킬 공통 피해 | 저학년 | 고학년 |
|---|---|---|---|
| Lv.1 | 기준 | 투사체 4발 | 재사용 대기 30초 |
| Lv.2~4 | 레벨당 +10%(Lv.1 대비) | 4발 | 30초 |
| Lv.5~10 | Lv.10에서 +90% | 투사체 +1(5발) | 재사용 대기 x0.85(25.5초) |

- 규칙 정의: `game/Assets/Scripts/Player/SkillProgressionRules.cs`(`DamageMultiplier`, `LowerGradeProjectileBonus`, `HighGradeCooldownMultiplier`)와 `backend/src/contracts/meta-progression.ts` `SKILL_LEVEL_CONTRACTS`. 두 값이 일치한다.
- 최대 스킬 레벨 10: `SKILL_MAX_LEVEL`.
- 강화 화면은 홈의 강화 메뉴에서 캐릭터를 고른 뒤 진입한다(`game/Assets/Scripts/Frontend/FrontendSkillUpgradeView.cs`). 포인트 부족 문구: "사용할 수 있는 스킬 포인트가 부족합니다."

## 6. 캐릭터 레벨·경험치·스킬 포인트

출처: `backend/src/contracts/meta-progression.ts`, `backend/src/domain/meta-progression.ts` `calculateRunExperience`, `applyRunExperience`.

| 규칙 | 값 |
|---|---|
| 최대 레벨 | 19 (`CHARACTER_MAX_LEVEL`), 시작 Lv.1 |
| 모험 경험치 | 도달 층 x 100 + 처치 수 x 5 + 획득 아이템 등급 경험치 |
| 아이템 등급 경험치 | COMMON 10, UNCOMMON 20, RARE 30, EPIC 50 |
| 다음 레벨 필요 경험치 | Lv.1→2 400, 이후 레벨당 +100 (Lv.18→19 2100) |
| 레벨업 보상 | 스킬 포인트 1 (한 모험에서 여러 레벨 연속 상승 가능, 초과 경험치 이월) |
| 최대 레벨 | 추가 경험치는 저장하지 않음(경험치 0) |
| 중복 방지 | 같은 모험 재전송 시 경험치·포인트 중복 지급 없음(Run 지문 `createRunRequestFingerprint`) |

레벨은 스킬 포인트를 얻는 수단이며, 레벨 자체가 기본 스탯을 올리는지는 코드에서 확인하지 못했다(**확인 필요**).

## 7. 캐릭터 선택 화면

- 홈의 "게임 시작" 또는 강화 메뉴에서 같은 선택 화면을 쓴다(`game/Assets/Scripts/Frontend/FrontendHomeView.cs` `CharacterSelectionTitle` "캐릭터 선택").
- 안내 문구: "캐릭터를 선택해 주세요.", 선택 후 "{이름} 선택 완료", 목록이 비면 "선택할 수 있는 캐릭터가 없습니다."(`game/Assets/Scripts/Frontend/FrontendCharacterSelectionView.cs`).
- 확인 버튼: 게임 시작 용도는 "게임 시작", 강화 용도는 "강화 화면으로".
- 정보 패널: 별칭 "요정의 여왕", 소개 "요정들의 여왕. / 달콤한 디저트라면 사족을 못 쓴다. / 한심해보일 때도 있고 많이 부족한 게 사실이지만, / 자기 나름대로 노력하는 요정이다. / 아무리 버릇없게 행동해도 / 미워할 수 없는 구석이 있다."(`erpin.asset` `introduction`).
- 로스터 격자의 빈 칸은 "준비중" 슬롯으로 채운다(코드 주석 Menu-3).

## 8. 관련 문서

- 스킬 규칙·SP·강화 계약: `docs/reference/12-skill-system-plan.md`
- 캐릭터 에셋 제작: `docs/reference/17-character-asset-guide.md`
- 캐릭터 선택 설계·조작: `docs/reference/03-game-design.md` (6장)

## 확인 필요

- 시작 SP 값: 최대 SP 3은 확인했으나 시작 시 `currentSP`(SampleScene 직렬화)는 확인하지 않았다.
- 캐릭터 레벨이 인게임 기본 스탯에 영향을 주는지, 선택 화면 별점(`healthRating` 등)이 실제 스탯과 연동되는지 확인하지 못했다.
- 문서 충돌: `12-skill-system-plan.md` 1.2는 고학년 스킬 "중도 취소 불가"와 "수동 취소(Q 재입력)"를 모두 적었다. 코드(`PlayerUltimate.TryCancel`)는 취소를 허용하므로 취소 가능으로 적었다.
- 문서 충돌: `12-skill-system-plan.md` 1.2의 재사용 대기 "20~40초"는 계획값이며, 코드·씬 값은 30초다.
- SP 픽업 드롭 확률의 현재 런타임 값은 문서(25%)만 확인했고 코드에서 검증하지 않았다.
- 저학년 스킬 폭발 반경·투사체 단일 피해 배율의 실제 프리팹 값은 확인하지 않았다(문서는 공격력 100%).
- 선택 화면에서 캐릭터가 잠기는 해금 로직은 코드에서 찾지 못했다. 현재는 에셋이 있으면 선택 가능한 것으로 보인다.
- 아이템 카탈로그의 에르핀 전용 효과(에르핀의 지팡이)의 현재 수치는 아이템 문서에서 별도 확인이 필요하다.
