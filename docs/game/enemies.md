# 적

모험에 나오는 일반 적(보스 제외)과 엘리트·챔피언 변형, 층별 등장 규칙을 프리팹·코드 값 기준으로 정리한다. 보스는 별도 문서를 본다.

- 값 출처는 프리팹과 에셋(`game/Assets/Prefabs/*.prefab`, `game/Assets/Encounters/`)이다. 설계 문서(`docs/reference/03-game-design.md`, `docs/plans/*`)는 대조하지 않았다.
- 화면 이름은 `game/Assets/Scripts/Enemy/EnemyDamageName.cs`의 `EnemyDamageName.From`(피해 출처 표시 이름)이다. 프리팹 이름으로 찾는다.
- 체력은 프리팹의 `maxHealth`다. 일반 적 체력은 층에 따라 변하지 않는다(`FloorDifficultyScaler.NormalEnemyHealthMultiplier = 1.0`). 난이도 설정의 적 체력 배율(`RunDifficulty.enemyHealth`)은 따로 곱해진다.
- 피해 등급은 `HealthUnits.GetEnemyDamageUnits`의 표를 따른다. 단위는 반 칸(2단위 = 칸 1개)이다.

| 등급 | 1층 | 2층 | 3층 |
| --- | --- | --- | --- |
| Light | 2 | 2 | 2 |
| Medium | 3 | 3 | 4 |
| Heavy | 4 | 4 | 6 |
| Critical | 6 | 6 | 7 |

- 접촉 피해(`ContactDamage`)는 `halfHeartDamage`가 켜진 적은 1단위(반 칸), 꺼진 적은 `damageTier`(전부 Light)를 쓴다.

## 일반 적

등장 층은 `EncounterEnemyFloorPool.IntroductionFloor`(처음 나오는 층, 이후 층에도 계속 나옴)다. 위협도는 `game/Assets/Encounters/room-difficulty-table.asset`의 `threatScores`다. 역할은 `EncounterEnemyRole`, 프리팹 연결은 `game/Assets/Encounters/enemy-roster.asset`이다.

| 화면 이름 | 프리팹 | 역할(`EncounterEnemyRole`) | 등장 층 | 위협도 | 체력 |
| --- | --- | --- | --- | --- | --- |
| 불효자손-광기 | `TestEnemy` | `Chaser` | 1 | 2 | 35 |
| 산사모-활발 | `SansamoEnemy` | `FastChaser` | 1 | 3 | 40 |
| 고혈당 요정 | `HighBloodSugarFairy` | `Sniper` | 1 | 4 | 30 (확인 필요) |
| 쥬비 | `JyubiEnemy` | `Jyubi` | 1 | 1 | 1 |
| 불효자손-순수 | `BulhyojasonPure` | `RibbonLasher` | 1 | 2 | 50 |
| 저혈당 요정-순수 | `ChargingEnemy` | `Charging` | 2 | 4 | 70 |
| 산사모-순수 | `QuickRangedFairy` | `Ranged` | 2 | 3 | 20 |
| 저혈당 요정-활발 | `LivelyLowBloodSugarFairy` | `FourWayShooter` | 2 | 3 | 30 |
| 산사모-광기 | `SelfDestructFairy` | `SelfDestruct` | 2 | 3 | 30 |
| 불효자손-활발 | `BulhyojasonLively` | `Leaper` | 2 | 3 | 40 |
| 불효자손-우울 | `BulhyojasonGloomy` | `FanShooter` | 2 | 3 | 25 |
| 누루링-요정전사 | `NururingFairyWarrior` | `SplittingChaser` | 3 | 4 | 40 |
| 대왕쥬비 | `JyubiKing` | `JyubiKing` | 3 | 6 | 50 |
| 저혈당 요정-광기 | `LobbingFairy` | `Lobber` | 3 | 4 | 30 |
| 불효자손-냉정 | `AmbushFairy` | `Ambusher` | 3 | 4 | 35 |
| 산사모-냉정 | `SansamoCold` | `BoomerangThrower` | 3 | 3 | 30 |
| 산사모-우울 | `SansamoGloomy` | `BurrowHealer` | 3 | 3 | 25 |

생성 규칙 밖에서 나오는 적은 아래와 같다.

| 화면 이름 | 프리팹 | 나오는 경우 | 체력 |
| --- | --- | --- | --- |
| 작은 누루링 | `NururingSplit` | 누루링-요정전사가 죽을 때 | 10 |
| 부스러기 쫄따구 | `BuseureogiCrumbMinion` | 보스 부스러기가 소환(상세는 보스 문서) | 30 |

## 공격과 특이 행동

주 컨트롤러는 `game/Assets/Scripts/Enemy/` 아래 스크립트다. 시간·거리는 프리팹 직렬화 값이다.

| 화면 이름 | 컨트롤러 | 공격 방식 | 특이 행동 |
| --- | --- | --- | --- |
| 불효자손-광기 | `EnemyChase`, `MeleeEnemyAttack` | 이동 2. 1.9 안에서 0.4초 예고(타격 0.2초 전까지 플레이어를 따라가다 방향 고정) 뒤 1.2만큼 돌진 타격, Heavy | 접촉 Light |
| 산사모-활발 | `TestEnemy`의 변형(`EnemyChase`, `MeleeEnemyAttack`) | 이동 3.5. 근접 돌진 타격은 원본과 같은 구조, 피해 등급은 덮어씀(확인 필요) | 넉백 무게 0.9 |
| 고혈당 요정 | `LongRangeSniperController` | 거리 약 8을 유지, 0.7초 조준 뒤 탄 1발(탄속 11, Heavy), 후딜 0.65초. 조준은 발사 0.25초 전까지 플레이어를 따라가다 경로를 확정한다(노란 게이지 → 확정 뒤 빨강) | 탄 폭이 닿는 선이 열릴 때만 발사. 장애물을 돌아 이동 |
| 쥬비 | `EnemyChase`, `EnemyFlight` | 이동 5.2, 접촉 반 칸 | 비행. 추적 중 접촉 반동(`EnemyContactRecoil`). 쥬비 전용 조우에서만 생성 |
| 불효자손-순수 | `EnemyRibbonLashController` | 이동 2.4. 리본 채찍(범위 1.8), 예고 0.5초·타격 0.16초·후딜 0.5초, Light | 예고 중 플레이어를 따라가다 타격 0.2초 전에 방향 고정(노란 게이지 → 빨강), 고정된 띠 밖으로 피하면 회피 |
| 저혈당 요정-순수 | `ChargingEnemyController` | 1.1초 추적(이동 2.75) → 0.65초 예고 → 0.8초 돌진(속도 9.5, Heavy) → 후딜 0.75초 | 돌진선이 열린 뒤에 시작 |
| 산사모-순수 | `MobileRangedEnemyController` | 약 5.6 거리를 돌며 3발(60%) 또는 4발(40%) 연사, 간격 0.4초, 휴식 1.5초, 탄속 6.5, Light | 예측 조준(최대 0.25초). 첫 발만 시야 필요 |
| 저혈당 요정-활발 | `FourWayShooterController` | 1.2초 이동 → 0.4초 예고 → 상하좌우 각 1발(탄속 5, Light) → 후딜 0.6초 | 조준하지 않아 시야 불필요. 접촉 반 칸 |
| 산사모-광기 | `SelfDestructEnemy`, `EnemyDeathExplosion` | 이동 2.8. 거리 1.2 안에서 1초 예고 뒤 자폭(반경 1.5, Medium) | 폭발이 다른 적과 장애물도 파괴. 도중 사망 시 남은 예고 시간만큼 뒤 폭발 |
| 불효자손-활발 | `EnemyLeapController` | 3.2칸 도약만으로 이동, 착지 반경 0.85 Light (웅크림 0.22초, 공중 0.58초) | 공중에서는 맞지도 때리지도 않음. 낮은 장애물은 뛰어넘음 |
| 불효자손-우울 | `EnemyFanShooterController` | 거리 5 유지, 0.5초 예고 뒤 3발 부채꼴(퍼짐 24도, 탄속 5.5, Light), 휴식 1.6초 | - |
| 누루링-요정전사 | `EnemyChase`, `MeleeEnemyAttack`, `EnemySplitOnDeath` | 이동 2.5. 근접 돌진 타격 Medium | 사망 시 좌우에 작은 누루링 2마리. 분열체도 방 클리어에 포함, 0.3초 정지 후 행동 |
| 작은 누루링 | `EnemyChase` | 이동 3.25, 접촉 Light | 다시 분열하지 않음 |
| 대왕쥬비 | `JyubiKingController` | 직접 공격 없음(접촉 Light). 약 4칸 거리를 유지하며 벌처럼 날아다님 | 첫 소환 1.5초, 이후 3초마다 쥬비 3마리(엘리트는 4마리), 살아 있는 소환체 최대 8. 소환체는 본체가 죽어도 남음 |
| 저혈당 요정-광기 | `LobbingEnemyController` | 거리 3.5~7에서 0.4초 예고 뒤 곡사탄(비행 1초, 착탄 반경 0.75, Medium), 간격 2.4초 | 장애물 위를 넘겨 던짐. 시야 불필요 |
| 불효자손-냉정 | `AmbushEnemyController` | 땅속 이동(3.2) → 플레이어 발밑에서 0.7초 붉은 타원 예고 → 튀어나옴(Medium) → 1.5초 노출 후 다시 잠복 | 땅속에서는 맞지 않음. 노출 중 접촉 피해, 넉백 면역. 잠복 최소 1초 |
| 산사모-냉정 | `EnemyBoomerangController` | 거리 5 유지, 0.55초 예고 뒤 길쭉한 물방울 궤적 탄(사거리 1.5~7.5, 비행 2.4초, 탄속 5, Light) | 탄이 나갔다 돌아옴. 휴식 2초 |
| 산사모-우울 | `EnemyBurrowHealerController` | 공격 없음(접촉 반 칸). 아군을 따라다니다 부상 아군 곁에서 땅을 파고 들어가 치유 | 치유 반경 3.6, 지속 3초, 0.5초마다 치유(`healShare` 0.05), 재사용 3초. 다른 치유사·보스는 치유하지 않음. 파는 동안에도 맞음 |
| 부스러기 쫄따구 | `MeleeEnemyAttack`, `EnemyDeathExplosion` | 이동 2.8, 근접 Light | 사망 시 0.6초 예고 뒤 폭발(반경 1.2, 2단위), 플레이어만 피해 |

- 화면 이름은 속성(광기·순수·활발·우울·냉정) 접미로 구분된다. 같은 이름의 이펙트나 코드 주석이 쓰는 역할 이름(자폭형, 곡사형, 잠복형 등)과 다르다. 대응은 위 표의 역할 열을 따른다.
- 프리팹 `RangedEnemy`(원거리 요정)는 `QuickRangedFairy`·`HighBloodSugarFairy`의 원본이지만 `enemy-roster.asset`에 연결돼 있지 않아 모험에 나오는지 확인하지 못했다.

## 드롭

- 일반 적은 처치로 개별 드롭이 없다. 방 클리어 보상은 방 단위다(상세는 `docs/game/rooms.md`).
- 엘리트: 처치하면 항상 픽업 1개(`EliteKillReward`, 보상표 가중치는 임시값 주석이 있음).
- 챔피언: 처치 시 확률로 픽업 1개(`ChampionKillReward.DropPercent`: 1층 0%, 2층 20%, 3층 25%, 4~6층 30%, 7층 이후 35%). 행운(Luck)이 확률을 올리고, 슬롯당 한 번만 굴린다.
- 불사 챔피언은 죽음이 지연되므로 킬 보상과 방 클리어, 분열도 지연 후 처리된다.

## 엘리트와 챔피언

구현은 `EnemyVariant`(`EnemyVariantKind`), 굴림은 `game/Assets/Scripts/Room/EnemyVariantRules.cs`다. 쥬비와 보스 역할은 변형이 되지 않고, 분열체·보스 소환수는 생성 규칙을 거치지 않아 변형이 없다. 엘리트와 챔피언은 겹치지 않는다.

| 변형 | 굴림(`EnemyVariantRules`) | 효과 |
| --- | --- | --- |
| 엘리트(`Elite`) | 전투방당 최대 1마리. 확률 1~2층 0%, 3층 20%, 4~6층 30%, 7층 이후 40%. 칸나는 아래 난이도 항목 참고 | 크기 1.5배, 체력 2배, 넉백 무게 2배, 피해 등급 1단계 상승, 일반 이동 1.2배, 탄 1.5배. 공격 간격은 그대로. 대왕쥬비는 소환 4마리 |
| 챔피언(`ChampionPuddle`) 초록 윤곽 | 엘리트가 아닌 적마다 따로 굴림. 확률 1층 0%, 2층 10%, 3층 15%, 4~6층 20%, 7층 이후 25%. 칸나는 층마다 +5%p | 죽으면 독 장판(`EnemyChampionPuddle`): 0.5초 퍼진 뒤 7초 유지, 1초마다 Light |
| 챔피언(`ChampionShots`) 보라 윤곽 | 위와 같음, 속성은 슬롯별로 선택 | 죽으면 0.3초 예고(탄이 날아갈 방향마다 저혈당 요정-활발과 같은 짧은 화살표) 뒤 4방향 탄(`EnemyChampionVolley`, 탄속 5, Light, 흰 중심의 보라 구슬). 저혈당 요정-활발은 8방향 |
| 챔피언(`ChampionBlast`) 노랑 윤곽 | 위와 같음. 자폭형(산사모-광기)은 제외 | 죽으면 3x3 폭탄 9개가 1초 예고(닿는 범위 테두리가 빨간 점선) 뒤 동시에 폭발(`EnemyChampionBlast`). 적과 장애물도 파괴 |
| 챔피언(`ChampionUndying`) 흰 윤곽 | 위와 같음 | 처음 죽을 타격을 받으면 최대 체력 85%의 불사 체력으로 3초간 버팀(`EnemyChampionUndying`). 그동안 이동·공격 간격 30% 빠름. 죽음 효과 없음 |

- 방 위협도 계산에서 엘리트는 위협도 2배, 챔피언은 +1이다(`EnemyVariant.EliteThreatMultiplier`, `ChampionThreatBonus`).
- 엘리트·챔피언 값은 시험값 주석이 있는 항목이 있어(`EliteMoveSpeedMultiplier`) 조정될 수 있다.

## 등장 규칙

- 방은 조우(`EncounterDefinition`, `game/Assets/Encounters/Definitions/spawn-*.asset`)의 웨이브 목록으로 채운다. 웨이브 시작 조건은 방 입장(`RoomEntered`) 또는 이전 웨이브 클리어(`PreviousWaveCleared`)다. 조우마다 `minimumFloor`·`maximumFloor`가 있고, 방 크기별(small·basic·wide·tall·large) 자산이 따로 있다.
- 조우 계열: pressure, crossfire, swarm, elite-pair, jyubi-swarm, jyubi-nest. `elite-pair`는 이름과 달리 엘리트를 고정하지 않고(돌진형+저격형+추격형 구성), 엘리트는 위 굴림이 따로 정한다. `jyubi-nest`는 3층 전용이며 대왕쥬비가 여기서만 나온다.
- 규칙마다 후보와 가중치를 두고 층별 배율(`EncounterEnemyFloorPool`)을 곱한다: 처음 나오는 층 x1.5, 다음 층 x1, 도입 2층 이후 x0.5. 도입 1층 전에는 같은 규칙에 도입된 후보가 있을 때만 x0.5로 미리 나온다.
- 방 난이도는 위협도 합(`RoomDifficultyTable`)으로 제한한다. 방 크기별 방당·웨이브당 적 수와 층별 위협도 상한이 있다(예: basic은 방당 2~8마리, 웨이브당 최대 5, 상한 1층 24·2층 27·3층 29).
- 자리 배치: 추격형·쥬비·4방향형·자폭형·잠복형 등은 가까운 자리를, 원거리·돌진형·곡사형 등은 먼 자리를 우선한다. 곡사형은 뒤쪽 사격 자리(`RearFiring`), 잠복형은 근접 압박 자리(`MeleePressure`)에만 놓인다(`RoomTemplateDefinition`).
- 보스방의 보스와 소환수는 보스 문서를 본다.
- 범위 표시(Tele-0, 모든 난이도): 자폭·사망 폭발·챔피언 폭발·곡사형 착지는 플레이어 폭탄과 같은 빨간 점선 원(곡사형은 타원)으로
  실제 피해 범위를 보이고, 터질 때가 다가올수록 빠르게 깜빡인다(`DashedRadiusIndicator`).
- 조준 확정 표시(Tele-2): 근접 돌진·저격형·불효자손-순수의 예고 띠는 노란 게이지가 차다가 경로가 확정되는 순간 다 차고,
  게이지가 차는 동안 색이 노랑에서 빨강으로 점점 바뀌고, 다 찬 뒤 공격까지는 빨강으로 은은하게 맥박친다.
- 웨이브 예고(Wave-0, 모든 난이도): 첫 웨이브는 방에 들어서면 바로 나오고 0.8초 동안 행동하지 않는다. 두 번째 웨이브부터는 적이 나올 자리에 노란 실선 원(안을 같은 노랑 30%로 채움)을 3·2·1 카운트다운 3초 동안 보인 뒤 나온다. 처음 1초는 깜빡이지 않고, 마지막 2초에 옅게 깜빡이기 시작해 점점 빨라진다(`RoomController.WaveSpawnPreviewSeconds` = `WaveCountdownSeconds`). 보스는 표시하지 않는다. 웨이브가 2개 이상인 방은 웨이브마다 화면 위쪽에 `WAVE 2/3`을 띄운다(`GameWaveBannerView`). 플레이어가 쓰러지거나 방을 빠져나가면 예고 중인 웨이브는 취소된다.
- 난이도(`DifficultyDefinition`, `game/Assets/Resources/Difficulty/difficulty-*.asset`)가 웨이브와 적 수를 줄일 수 있다. 버터는 일반 전투방을 1웨이브로 줄이고 방 시드로 15% 확률로 1웨이브를 더 남긴다(`waveLimit`·`extraWavePercent`). 적이 4명 이상인 웨이브는 1명, 6명 이상인 웨이브는 2명을 빼되, 플레이어가 들어온 위치에서 가까운 일반 적부터 뺀다. 엘리트·챔피언·보스는 빼지 않는다(`RoomController.TrimmedSpawns`). 버터에서는 플레이어가 받는 모든 피해가 반 칸 줄고 최소 반 칸이다(`incomingDamageReductionUnits`).
- 칸나는 적 체력 1.1배이고, 플레이어가 받는 모든 피해(함정·장판·자기 폭탄 포함)가 반 칸 늘어난다(`incomingDamageIncreaseUnits`). 2웨이브 이상인 일반 전투방은 방 시드로 15% 확률로 1웨이브가 더 붙는다(최대 4웨이브, `bonusWavePercent`). 추가 웨이브의 적은 그 Encounter의 웨이브 하나를 새 시드로 다시 뽑은 것이고, 방 Layout에 웨이브가 적힌 방은 붙지 않는다(`EncounterSelector.WithBonusWave`). 엘리트는 방당 한 번이 아니라 웨이브마다 굴리고, 성공할 때마다 한 번 더 굴려 웨이브당 최대 3마리다(`elitesPerWave`). 확률은 1/2/3층 5/10/30%, 챔피언은 5/15/20%다(`eliteBonusPercent`·`championBonusPercent`). 엘리트 처치 보상은 여러 마리여도 방당 1번이다. 이동속도·예고·사거리·보상은 기본과 같다.

## 적이 받는 상태 이상

`EnemyStatusEffects`(`DebuffKind`)가 적에게 붙는 상태를 관리한다. 규칙과 수치는 `docs/reference/24-attack-modifier-contract.md`를 본다.

- 중독: 중첩, 지속 갱신. 틱 피해.
- 화상: 중첩 없음, 지속 갱신. 틱 피해.
- 감전: 중첩, 일반 이동 감속. 보스는 감속 절반.
- 꿀(Honey): 중첩 없음, 일반 이동 감속.
- 기절·넉백은 `KnockbackReceiver`가 따로 관리한다. 감속은 합쳐도 일반 적은 이동 속도의 10%, 보스는 50% 아래로 내려가지 않는다. 돌진·도약·보스 패턴의 이동은 감속을 받지 않는다.

## 확인 필요

- 고혈당 요정 체력: `HighBloodSugarFairy.prefab`은 `RangedEnemy`의 변형이고 체력 덮어쓰기가 없어 30으로 적었다. 실제 값은 Play에서 확인 필요.
- 산사모-활발(`SansamoEnemy`)의 접촉·돌진 피해 등급 덮어쓰기 값(0, 1이 저장됨)이 각각 어느 필드인지 확인 필요.
- 대왕쥬비(`JyubiKing`)는 `EnemyDamageName`에 항목이 없어 피해 출처 화면 이름이 어떻게 표시되는지 확인 필요.
- 크레용 보스 소환수(`CrayonArcherMinion`, `CrayonAxeMinion`, `CrayonMageMinion`, `CrayonShieldMinion`)는 보스 문서 범위로 보고 이 문서에서 제외했다.
- `RangedEnemy`(원거리 요정) 프리팹이 모험에서 직접 쓰이는지 확인 필요.
- `EliteKillReward`·`ChampionKillReward`가 쓰는 보상표(`ResourceDropTable`)의 실제 후보와 가중치는 읽지 않았다.
- 산사모-우울의 `healShare` 0.05가 최대 체력 비율인지 확인 필요(이름만으로 단정하지 않음).
- 방 크기별 조우 자산 전체(웨이브 수, 층 범위)는 대표 조우만 읽었다. 전체 목록은 `game/Assets/Encounters/Definitions/` 확인 필요.
- 설계 문서(`docs/reference/03-game-design.md`)와의 충돌은 대조하지 않았다.
