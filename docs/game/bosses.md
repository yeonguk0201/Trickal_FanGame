# 보스

층 끝 보스방에서 만나는 보스 3종의 이름, 체력, 페이즈, 패턴, 소환물, 처치 보상, 등장 연출을 정리한다. 수치는 프리팹 직렬화 값과 런타임 상수를 기준으로 했고, 설계 배경은 계획 문서를 링크한다.

## 공통 규칙

- **층별 배정:** `game/Assets/Scripts/Room/RoomGraphAssembler.cs`의 `ConfigureFloorBossPrefabs`·`ResolveBossPrefab(floorNumber)`가 `floorBossPrefabs[층-1]`을 고른다. 전체 로스터는 `game/Assets/Editor/Week15Boss4Setup.cs`의 `Setup`이 `TestBoss`(1층), `SaemaeumVaultBoss`(2층), `CrayonHeroBoss`(3층) 순으로 묶는다. `Week15Boss3Setup.cs`의 같은 호출은 `[부스러기, 새마음금고, 크레용사용]` 순서로 같은 결과다.
- **체력 배율:** 프리팹의 `Health.maxHealth`에 보스 생성 시 `game/Assets/Scripts/Room/FloorDifficultyScaler.cs`의 `GetBossHealthMultiplier`(1층 1.0, 2층 1.5, 3층 2.0)와 난이도 정의(`game/Assets/Scripts/Run/DifficultyDefinition.cs`의 `bossHealth`)가 곱해진다. 아래 "실제 체력"은 난이도 배율 1.0 기준이다. 난이도의 `bossTelegraph`는 `BossPatternDefinition.GetTelegraphDuration`에, `bossCooldown`은 패턴 뒤 대기(`RecoveryDuration`)와 재사용 대기(`ReuseCooldown`)에, `bossSpeed`는 보스 이동속도에 곱해진다. 버터·칸나 값은 [42번 계획 §2.2](../plans/active/42-beta-feedback-patch-plan.md)를 본다. 칸나는 보스 체력 1.1배이고, 플레이어가 받는 모든 피해가 반 칸 늘어나 보스 공격도 반 칸 더 아프다.
- **페이즈 전환:** `game/Assets/Scripts/Enemy/BossController.cs`의 `OnHealthChanged`가 `phase = floor((1 - 현재체력/최대체력) * phaseCount) + 1`로 계산한다. 보스 3종 모두 `phaseCount: 2`라 체력이 50% 이하가 되면 2페이즈다. 전환 시간(`phaseTransitionDuration`)이 0보다 크면 진행 중 패턴을 취소하고 `PhaseTransition` 상태로 정지한 뒤 2페이즈로 들어간다. 보스별 런타임은 전환 동안 무적(`Health.SetInvulnerable`)을 건다. 2페이즈에는 `phaseTwoTempoMultiplier`가 패턴의 예고·실행·회복 시간에 곱해진다(예고 중 `additionalTelegraphDuration`은 제외).
- **패턴 선택:** `BossController.StartNextPattern`이 재사용 대기(`reuseCooldown`)가 끝난 후보 중에서 고른다. 직전 패턴은 런타임이 연속을 허용하지 않으면 후보에서 빠지고, 가중치 정책(`IBossPatternSelectionPolicy`)이 없는 보스는 균등 확률이다. 난수는 `encounterSeed`(방 콘텐츠 시드)로 정해진다.
- **피해 환산:** 보스 공격의 `EnemyDamageTier`는 `game/Assets/Scripts/Combat/HealthUnits.cs`의 `GetEnemyDamageUnits`로 층별 피해 단위(2단위 = 하트 1칸)로 바뀐다. 1층 Light 2 / Medium 3 / Heavy 4 / Critical 6, 2층은 같은 값, 3층은 2 / 4 / 6 / 7이다. 난이도 정의의 `normalDamageUnits`·`eliteBossDamageUnits`가 0이 아니면 이 값을 덮어쓴다.
- **보스 소환물:** 보스가 만든 파괴 가능 장애물은 `BossSummonedObstacle`(`game/Assets/Scripts/Enemy/BossSummonedObstacle.cs`)이다. 체력이 없고 `requiredHits`만큼 맞으면 부서진다.
- **보스방:** 보스방 템플릿은 `game/Assets/Rooms/Templates/boss-floor-1-wide.asset`, `boss-floor-2-wide.asset`, `boss-floor-3-large.asset`이고, 각 템플릿의 `roomPrefab`이 보스방 프리팹을 가리킨다(보스별 절 참고).

### 등장 연출 (보스 소개 화면)

`game/Assets/Scripts/Frontend/GameBossIntroView.cs`의 `GameBossIntroView`가 보스방에 들어갈 때 재생한다. 연출 동안 게임 시간은 0이라 아무것도 움직이지 않는다.

- 보스 패널과 플레이어 패널이 양옆에서 들어오고(`SlideInSeconds` 0.35초), 가운데에 "VS"가 찍힌다(`VsSlamSeconds` 0.22초).
- 1.6초(`SlideOutAt`)에 패널이 빠지고(`SlideOutSeconds` 0.3초), 보스 체력바가 1초(`FillSeconds`) 동안 차오른다. 전체 `TotalSeconds`는 2.9초이고, 체력바가 다 차면 전투가 시작된다.
- 보스 이름은 프리팹 `BossController.displayName`, 초상화는 `BossMovementAnimator`의 몸 스프라이트(없으면 가장 큰 스프라이트)를 쓴다.
- **넘기기:** `SkipPressed`가 Space, Enter, 마우스 왼쪽 버튼, 게임패드 남쪽 버튼·Start를 받는다. 패널 단계에서는 체력바 채우기로 건너뛰고, 채우는 중에는 즉시 끝낸다. 문을 지나며 누른 키가 우연히 넘기지 않도록 시작 후 `SkipGuardSeconds`(0.25초) 동안은 무시한다.
- **보스 음악:** 보스 개별 곡은 `BossController.bossMusic`(3종 모두 지정됨)이고, VS 소리 뒤 `BossMusicAfterVsSeconds`(3초) 지점에서 시작한다. 2페이즈 곡(`phaseTwoMusic`)은 크레용사용만 지정되어 있어 2페이즈에 곡이 바뀐다. 부스러기·새마음금고는 같은 곡이 이어진다.

### 처치 보상과 층 이동

- **권능 게이지:** 보스방을 처음 이기면 `game/Assets/Scripts/Item/PlayerPowerSlot.cs`의 `BossClearCharge`(2칸)가 충전된다. 방 크기와 상관없다.
- **아이템 보상(1·2층):** `RoomGraphAssembler.ConfigureBossDrop`이 보스에 `ItemDropSource`와 `BossItemDrop`(`game/Assets/Scripts/Item/BossItemDrop.cs`)을 붙이고, 보스가 죽으면 `ItemDropSource.TryDrop`으로 **아이템 한 개**를 보상 풀(`selectionRewardPool`)에서 뽑아 바닥에 떨어뜨린다. 선택 세션(3택1)을 열지 않는다. 같은 보스가 두 번 지급하지 않는다(`rewardRequested`). 근거는 `game/Assets/Editor/Week16Reward3Verification.cs`(보스 처치 시 "exactly one Item", "must not create or wait for a selection session")이다. `BossItemDrop`에는 선택 세션 경로(`UsesSelectionReward`, `RewardPoolSource = Boss`)가 남아 있으나 보스에 연결할 때 세션을 넘기지 않는다.
- **층 이동 포털(1·2층):** `RoomGraphAssembler.ConfigureFloorCompletion`이 보스방에 `FloorAdvancePortal`(`game/Assets/Scripts/Room/FloorAdvancePortal.cs`)을 만든다. 보스방이 `Cleared`이고 보상이 끝나면 열려서 `floor + 1`층으로 이동한다.
- **3층 보스(최종):** 포털이 없고 성장 아이템도 떨어뜨리지 않는다(`BossItemDrop.isFinalBoss`). 보스방이 `Cleared`가 되면 `RunProgress.RecordFinalBossCleared`가 호출된다.

---

## 1층 부스러기

| 항목 | 값 |
|---|---|
| 화면 이름 | 부스러기 (`BossController.displayName`) |
| 프리팹 | `game/Assets/Prefabs/TestBoss.prefab` (프로필 ID `TestBoss`) |
| 층 | 1층 |
| 보스방 프리팹 | `game/Assets/Rooms/Prefabs/room-boss-floor-1-wide.prefab` (템플릿 `boss-floor-1-wide`) |
| 체력 | 프리팹 250, 실제 250 (1층 배율 1.0) |
| 페이즈 | 2. 체력 50% 이하에서 2페이즈 |
| 전환 | `phaseTransitionDuration` 1.25초, 2페이즈 템포 0.72배 |
| 몸 접촉 피해 | `ContactDamage` Heavy, 간격 0.8초 |
| 투사체 | 크림 투사체, `projectileDamageTier` Medium |

런타임은 `game/Assets/Scripts/Enemy/BuseureogiBossPatternRuntime.cs`(`BuseureogiBossPatternRuntime`)이다. 프리팹의 패턴 3종은 균등 확률로 고르며, 직전 패턴은 연속으로 고르지 않는다.

### 패턴

| 코드 이름 (`patternId`) | 동작 | 예고 / 실행 / 회복 / 재사용 대기(초) |
|---|---|---|
| `buseureogi-approach-volley` | 플레이어에게 걸어 다가가며 크림 투사체를 쏜다. 접근 속도 2.25, 발사 간격 0.42초, 투사체 속도 5. 2페이즈에는 접근 속도가 1.35배(`phaseTwoSpeedMultiplier`)이고 발사 간격은 템포 0.72배를 받는다. | 0.6 / 1.7 / 0.75 / 0.8 |
| `buseureogi-summon-crumbs` | 멈춰서 부스러기 졸개를 소환한다(아래 소환물). | 0.9 / 0.15 / 0.85 / 4.2 |
| `buseureogi-throw-obstacle` | 낙하 위치를 표시한 뒤 크림·반죽 장애물 3개를 방 안에 떨어뜨린다. 낙하 반경 1.1 안의 플레이어는 Light 피해와 속도 7, 0.2초 밀쳐내기를 받는다. | 0.85 / 0.15 / 0.7 / 2.6 |

### 소환물

- **부스러기 졸개:** `game/Assets/Prefabs/BuseureogiCrumbMinion.prefab`(체력 30). 한 번에 `MinionsPerSummon` 4마리, 동시에 `maximumMinions` 4마리까지. 보스 주변 12개 후보 자리(반경 1.8) 중 방 안쪽이고 서로 0.65 이상 떨어진 곳에 생긴다.
- **크림·반죽 장애물:** `BuseureogiCreamObstacle.prefab`, `BuseureogiDoughObstacle.prefab`(각 `requiredHits` 2). 투척당 3개, 기존 장애물 위에 누적된다. 중앙 십자 통로(`openCrossHalfWidth` 1.45)·방 경계 여백(`arenaPadding` 0.75)·장애물 간격(`obstacleSpacing` 2.25)을 지켜 무작위 위치에 놓는다. 보스 본체가 부딪히면 부서진다. `keepsOwnedObjectsOnDefeat`가 켜져 있어 보스가 죽어도 남는다.

설계 배경: [18번 요정왕국 적·보스 계획 §2.1](../plans/done/18-fairy-kingdom-enemy-boss-plan.md).

---

## 2층 새마음금고

| 항목 | 값 |
|---|---|
| 화면 이름 | 새마음금고 (`displayName`) |
| 프리팹 | `game/Assets/Prefabs/SaemaeumVaultBoss.prefab` |
| 층 | 2층 |
| 보스방 프리팹 | `game/Assets/Rooms/Prefabs/room-wide-standard.prefab` (템플릿 `boss-floor-2-wide`, 전용 보스방 `ConfigureExclusiveBossRoom`) |
| 체력 | 프리팹 800, 실제 1200 (2층 배율 1.5) |
| 페이즈 | 2. 체력 50% 이하에서 2페이즈 |
| 전환 | `phaseTransitionDuration` 1.6초(무적, 정지), 2페이즈 템포 0.88배, 접근 속도 1.35배 |
| 몸 접촉 피해 | `ContactDamage` Light, 간격 0.8초 |
| 투사체 | 루비 투사체, `projectileDamageTier` Medium |

런타임은 `game/Assets/Scripts/Enemy/SaemaeumVaultBossPatternRuntime.cs`(`SaemaeumVaultBossPatternRuntime`)이다. 가중치 정책이 없어 선택 가능한 패턴을 균등 확률로 고른다. `CanSelect` 제한은 아래와 같다.

### 패턴

| 코드 이름 (`patternId`) | 동작과 주요 수치 | 예고 / 실행 / 회복 / 재사용 대기(초) | 선택 조건 |
|---|---|---|---|
| `saemaeum-approach-walk` | 접근 속도 1.8로 다가가며 루비 3발 부채꼴(퍼짐 30도, 투사체 속도 5.5)을 0.55초 간격으로 5회 쏜다. | 0.55 / 3 / 0.75 / 0.8 | 항상 |
| `saemaeum-rage-jump-sequence` | 크게 웅크린 뒤 플레이어 쪽으로 연속 점프한다. 1페이즈 2회, 2페이즈 3회. 점프 시간 1.5초(2페이즈 1.4), 착지 사이 휴식 1초(0.85), 점프 거리 7. 착지 반경 2.875에서 Medium 피해와 속도 7, 0.2초 밀쳐내기. 착지마다 보물 조각 12개(2페이즈 16개, Light)를 고리 모양으로 흩뿌리고 슬라임 장판을 남긴다. 점프마다 착지 그림자와 함께 반경 2.875 빨간 점선 원과 조각이 나올 자리의 작은 점선 원이 보인다(Tele-0). | 0.01+0.79 / 5.9 / 1.15 / 2.5 | 항상. 금빛 우리(`gold-cage`) 직후에는 이 패턴만 선택 |
| `saemaeum-eat-treasure` | 보물을 먹어 4번에 나눠 `healPerUse` 138 회복(실행 1.8초). 사용 횟수 제한은 없다. | 0.8 / 1.8 / 1.05 / 5.5 | 1페이즈이고 체력이 최대가 아닐 때만 |
| `saemaeum-slime-scatter` | 슬라임 덩어리를 던져 장판을 만든다. 1페이즈 큰 것 1개·작은 것 4개, 2페이즈 큰 것 2개·작은 것 5개. 장판은 피해가 없고 밟으면 이동 속도 0.55배로 느려지며, 플레이어 공격 3회로 터진다. 장판은 최대 48개이고 넘으면 오래된 것부터 마른다. | 0.8 / 1.4 / 0.8 / 4.5 | 항상 |
| `saemaeum-golden-pillars` | 방 바닥 무작위 위치에 금빛 기둥을 올린다. 1페이즈 7개(예고 0.8초), 2페이즈 9개(예고 0.7초). 세 개 중 하나는 플레이어 발밑이다. 기둥은 3번 맞으면 부서지고, 닿으면 Light 피해와 밀쳐내기. | 0.8 / 0.6 / 0.6 / 5 | 항상 |
| `saemaeum-gold-meteor` | 황금 덩어리 비. 8~10초 동안 0.45초 간격으로 떨어지며 세 번째마다 플레이어를 노리고, 노린 다음 덩어리는 이동 방향을 앞질러 떨어진다. 반경 0.9(가로 0.9·세로 0.45 타원), 예고 0.9초, Light 피해. 떨어질 자리에 실제 피해 타원 크기의 빨간 점선이 보인다(Tele-0). 비가 끝난 뒤 8초 동안 다시 쓰지 않는다. | 0.9 / 0.3 / 0.4 / 0 | 2페이즈만 |
| `saemaeum-gold-cage` | 플레이어 둘레(반경 2.4)에 기둥 14개를 둘러 가둔다(예고 0.8초, 유지 6초). 이 패턴 뒤에는 반드시 연속 점프가 이어진다. | 0.8 / 0.6 / 0.4 / 10 | 2페이즈만 |
| `saemaeum-pillar-wave` | 제자리에서 기둥 줄이 바닥을 쓸고 지나간다(한 줄, # 모양, 또는 세 갈래 부채꼴 중 하나). 간격 1.2, 속도 12, 예고 0.55초. | 0.6 / 1.4 / 0.6 / 6 | 항상 |

### 소환물

- **금빛 기둥:** `SaemaeumGoldPillar`(`BossSummonedObstacle`). 보스가 걸어서 부딪히거나 착지 근처에 있으면 부서지고, 플레이어는 3번 쳐서 부순다.
- **슬라임 장판:** `BossSlimePuddle`. 큰 장판 반지름 1.2, 작은 장판 0.5.
- 졸개는 없다.

설계 배경: [18번 요정왕국 적·보스 계획 §2.2](../plans/done/18-fairy-kingdom-enemy-boss-plan.md). 이 문서의 점프 횟수(3~5/4~6)·부채꼴 5발·점프 시간은 이후 조정으로 프리팹 값과 달라졌고, 이 절은 프리팹 값을 따랐다.

---

## 3층 크레용사용

| 항목 | 값 |
|---|---|
| 화면 이름 | 크레용사용 (`displayName`). 2페이즈 외형은 코드 주석에서 "황금 용사"로 부른다 |
| 프리팹 | `game/Assets/Prefabs/CrayonHeroBoss.prefab` |
| 층 | 3층 (최종 보스) |
| 보스방 프리팹 | `game/Assets/Rooms/Prefabs/room-boss-floor-3-large.prefab` (템플릿 `boss-floor-3-large`) |
| 체력 | 프리팹 1100, 실제 2200 (3층 배율 2.0) |
| 페이즈 | 2. 체력 50% 이하에서 2페이즈(각성) |
| 전환 | `phaseTransitionDuration` 2.9초(각성 프레임 0.3+0.7+1.0+0.25초와 비틀거림 0.65초 합, 무적). 2페이즈 템포 0.78배, 접근 속도 1.2141414배(6.01) |
| 몸 접촉 피해 | `ContactDamage` Light, 간격 0.8초 |

런타임은 `game/Assets/Scripts/Enemy/CrayonHeroBossPatternRuntime.cs`와 부분 클래스 `.Combo.cs`, `.Plunge.cs`, `.Whirlwind.cs`(`CrayonHeroBossPatternRuntime`)다. 선택 가중치(`GetSelectionWeight`)와 연속 허용(`AllowsConsecutive`: 근접 콤보만 연속 가능)을 정의한다.

### 패턴 선택 규칙

- 가중치: 근접 콤보 45, 대쉬 30(거리 가중, 가까우면 0.5배~7 이상 멀면 1.5배), 졸개 소환 10, 맵 가르기 15, 도약 내려찍기 15, 도약 회오리 15.
- **스킬**(맵 가르기, 도약 내려찍기, 도약 회오리)은 마지막 스킬 뒤 근접 콤보를 `combosBeforeSkill`(2)번 이상 끝내야 하고, 스킬 공용 대기(`skillCooldown` 6초, 2페이즈 `goldenSkillCooldown` 5초)가 지나야 후보가 된다.
- 맵 가르기는 추가로 압박 행동 `pressureActionsBeforeSlash`(3)번 뒤, 대기 9초(2페이즈 7.5초) 뒤에 후보가 된다.
- 졸개 소환은 전투당 한 번 가능하고, 마지막 소환 뒤 보스 체력이 최대 체력의 15%(`summonReactivationHealthFraction`) 이상 깎이면 다시 후보가 된다.

### 패턴

| 코드 이름 (`patternId`) | 동작과 주요 수치 | 예고 / 실행 / 회복 / 재사용 대기(초) |
|---|---|---|
| `crayon-map-cleaving-slash` | 검을 올려 충전한 뒤 플레이어 방향 직선으로 맵 끝까지 내려벤다. 길이 18, 폭 1.15, Critical 피해. 방향은 예고 끝에 고정되고 0.2초(`slashLockedDelay`) 뒤 판정한다. 2페이즈에는 폭 0.57의 3갈래(퍼짐 15도)가 된다. | 1.3+1.35 / 0.32 / 1.05 / 0 |
| `crayon-summon-soldiers` | 졸개 4마리를 보스 둘레(반경 2.5)에 소환한다. | 0.425 / 0.1 / 0.4 / 0 |
| `crayon-approach-sword-swing` | 플레이어를 추격(속도 4.95)하다가 근접 콤보를 한다. 동작은 가로 휘두르기(범위 2.75 x 폭 3, Medium), 가로베기(1.7625 x 6.25), 찌르기(5.1 x 1.68)이고, 가로베기·찌르기는 휘두르기보다 1단위 낮은 피해다. 연계는 최대 3동작(1페이즈 2번째 60%, 3번째 40%. 2페이즈 70%, 50%). 휘두르는 동안 이동은 0.55배. | 0.05 / 2.2 / 0.2 / 0 (연계 동작마다 회복 +0.15) |
| `crayon-short-dash-chain` | 플레이어 위치에 경고(0.35초, 2페이즈 0.3초)를 놓고 도약해 베는 균열 공격을 연속한다. 1페이즈 2~3회, 2페이즈 3~4회(2:1 비율). 균열 판정 4.2 x 0.9(2페이즈 1.2배), Light 피해. 각 베기가 검기(길이 8, 2페이즈 11, 속도 16)를 앞으로 보낸다. | 0.35 / 0.75 / 0.8 / 4 |
| `crayon-leap-plunge` | 순간이동으로 사라져 3초 뒤 방 한가운데에 내려찍는다(반경 2.2, 2페이즈 2.6). 피해는 층과 무관하게 하트 5칸(`plungeDamageHearts`). 착지 후 틈이 있는 충격파 고리가 퍼진다(틈 4개, 속도 4.5, 2페이즈 5.5, Light 피해). 2페이즈에는 방향이 반대인 두 번째 고리가 0.9초 뒤 이어진다. 공중에서는 피해를 받지 않는다. 기절하면 취소된다. | 0.3 / 0.1 / 0.8 / 0 |
| `crayon-leap-whirlwind` | 날개를 펼쳐 도약해 공중에서 회오리를 보낸다(체공 3초, 2페이즈 3.5초). 한 번의 도약에 동작 2회(2페이즈 3회)를 무작위 종류로 고른다. 종류는 발사형(3개, 2페이즈 4개), 지면 장판형(2개, 2페이즈 3개), 회전형(4개, 2페이즈 6개)이다. 모든 회오리는 플레이어를 중심으로 끌어당긴다(최대 4.5). Light 피해. | 0.45 / 0.1 / 0.7 / 0 |

### 소환물

- **크레용 졸개 4종:** `game/Assets/Prefabs/CrayonArcherMinion.prefab`(체력 30), `CrayonMageMinion.prefab`(30), `CrayonAxeMinion.prefab`(40), `CrayonShieldMinion.prefab`(40). 한 번에 `summonsPerPattern` 4마리, 종류마다 1마리씩.
- **죽음 연출:** `game/Assets/Scripts/Enemy/CrayonHeroTruckDefeat.cs`. 처치되면 트럭이 들어와 부딪히고 지나간다. 연출만이고 보스는 즉시 제거된다. 결과 화면은 `BossDefeatPresentation`이 정한 연출 시간을 기다린 뒤 열린다.

설계 배경: [18번 §2.3](../plans/done/18-fairy-kingdom-enemy-boss-plan.md), 대쉬 재설계 [28번 §10.4](../plans/done/28-difficulty-enemies-drops-plan.md), 도약 패턴 [37번](../plans/done/37-crayon-hero-leap-patterns-plan.md).

---

## 결정된 것

- 1·2층 보스가 3택1 없이 아이템 1개를 떨어뜨리는 것이 정상 동작이다(사용자 확인 2026-12-14).
- 2층 보스방 템플릿 `boss-floor-2-wide`는 `room-wide-standard.prefab`을 쓴다. `room-boss-floor-2-tall.prefab`은 예전 프리팹으로 지금 쓰지 않는다(사용자 확인 2026-12-14).

## 확인 필요

- **보스 초상화 에셋:** 소개 화면 초상화가 어떤 스프라이트인지(`BossMovementAnimator.BodySprite`)는 프리팹별로 확인하지 않았다.
- **패턴의 화면 표시 이름:** 보스 패턴이 화면에 이름으로 표시되는지 확인하지 못했다. 이 문서의 한국어 패턴 이름은 코드 `patternId`와 계획 문서 용어에서 옮긴 설명이다.
- **크레용사용 졸개 행동:** 18번 문서는 궁병·마법사를 저격형, 도끼병·방패병을 근접형으로 연결했다고 한다. 현재 프리팹의 행동 컴포넌트는 확인하지 않았다.
- **크레용사용 피해 단위:** Medium(휘두르기)·Critical(맵 가르기)의 3층 환산값은 `HealthUnits.GetEnemyDamageUnits` 표 기준이다. 난이도 정의의 고정 피해 단위가 켜진 경우의 실제 값은 난이도 에셋을 확인하지 않았다.
- **계획 문서와의 차이:** 18번 문서(§2.1~2.3)의 수치(새마음금고 점프 3~5/4~6회, 5발 부채꼴, 장판 상한 14개, 크레용사용 1.25초 전환·접근 속도 3.2 등)는 이후 조정과 달라졌다. 이 문서는 프리팹과 런타임 값을 따랐다.
