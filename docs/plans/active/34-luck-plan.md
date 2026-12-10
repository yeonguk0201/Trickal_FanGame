# 행운 스탯 계획

> 기준일: 2026-12-03
> 결정 원문: [12-artifact-spell-candidates.md](./12-artifact-spell-candidates.md) "사용자 아이디어 (2026-12-02)"의 행운 스탯,
> 아티팩트(우이의 네잎클로버·빛바랜 꽃), 클로버·꽃 비밀방과 해금, 스펠(행복해져라~)
> 관련: [33-power-charge-and-reroll-plan.md](../done/33-power-charge-and-reroll-plan.md) §3.8 가짜마법 행운 보정,
> [32-chapel-plan.md](./32-chapel-plan.md) §5 해금
> 목표: **게임 전반의 확률에 적용되는 정수 행운 스탯을 만들고, 행운 아이템과 해금 비밀방을 차례로 붙인다.**

이 문서는 조각과 진행 상태를 관리한다. 규칙의 결정 내용은 12번이 기준이고, 여기서는 구현에 필요한 정리만 둔다.

## 1. 결정 요약(사용자 결정, 2026-12-03)

| # | 결정 | 비고 |
| - | ---- | ---- |
| L1 | 행운은 **정수**, 기본값 0, 자체 상한·하한 없음 | 0이 지금 게임의 확률 |
| L2 | 행운 +n은 n+1번 굴려 가장 좋은 결과, −n은 n+1번 굴려 가장 나쁜 결과 | 확률 p: +n `1 − (1−p)^(n+1)`, −n `p^(n+1)`. 가중치 표는 좋은 순서로 세운 누적 확률을 n+1제곱 |
| L3 | 확정 보상은 그대로 | 100%는 공식상 항상 100% |
| L4 | 적용 대상·제외는 §2 | 치명타 확률과 전투 발동 확률 포함 |
| L5 | 최종 행운 = 기본 0 + 아티팩트 + 일시 행운 | 일시 행운은 값과 만료 방식(방 단위·초 단위) |
| L6 | 스탯 창에 행운 표시(0일 때도) | 치명타 확률 등 스탯 창 값은 행운 반영 전 원래 값 |
| L7 | 가짜마법은 7개 스탯 묶음을 n+1번 굴려 배수 합이 가장 좋은 묶음 | 33번 §3.8. 스탯마다 따로 고르는 방식은 너무 강해서 쓰지 않음 |
| L8 | 우이의 네잎클로버(행운 +1)·빛바랜 꽃(행운 −1, 스탯 대폭 강화)은 **전설** | 초월 등급은 만들지 않음 |
| L9 | 비밀방 **행운의 연못**(제단 위 클로버)·**황무지**(빛바랜 꽃), 2층 이상, 낮은 확률, 해금 뒤에도 나옴 | 골디·교단 제외 후 각 5% (초기값) |
| L10 | 클로버나 꽃을 **Run 결과에 보유한 채** 클리어하면 둘 다 계정 해금, 다음 Run부터 일반 전설 드랍 후보 | 중간에 사라져 클리어 때 없으면 해금 안 됨 |
| L11 | 행복해져라~의 증가 방식은 그 스펠 조각에서 정함 | 일시 행운 구조(L5)만 Luck-0에서 준비 |
| L12 | 나중에 Run 기록에 행운을 남김 | DTO 계약 변경이라 별도 조각 |
| L13 | 빛바랜 꽃은 공격력 +25%·공격속도 +15%·이동속도 +5%·행운 −1(G1, 2026-12-03) | 확률 스탯(치명타 확률·치명타 피해)은 꽃 자신의 행운에 깎여 쓰지 않음. 스킬 피해는 공격력에 이미 곱해져 따로 두지 않음 |
| L14 | 클로버·꽃 모두 스택 제한 없음(2026-12-03) | 스택마다 행운·스탯이 더해짐. 롤렛의 마술도구로 한 종류로 모여 행운이 ±10이 되는 것도 재미 요소로 둠 |
| L15 | 행복해져라~는 사용 시점 행운이 0 이상이면 +1, 음수면 부호 반전(G2, 2026-12-03) | −3이면 +6이 더해져 +3. 그 방에서 이후 행운이 바뀌어도 더해진 양은 그대로 |
| L16 | 행복해져라~는 **전설** 1회용 스펠(G2) | 상자·상점 스펠 칸·희귀 장애물에서 나옴. 선택 보상 풀에는 없음 |
| L17 | 같은 방에서 다시 쓰면 그때 행운에 L15를 다시 적용해 누적(G2) | +1 → +2 → +3, −3 → +3 → +4. 방을 나가면 모두 해제 |

## 2. 적용 대상

Luck-0(2026-12-03)에서 확률을 쓰는 코드를 전수 확인해 정리했다. 모든 대상은 `Luck` 도우미(`Luck.Chance`·`BadChance`·
`PassesPercent`·`PickIndex`)를 부르고, 행운 값은 `Luck.Current`(플레이어의 `PlayerLuck`, 없으면 0)에서 읽는다.

| 대상 | 코드 위치 | 좋은 결과 |
| ---- | -------- | -------- |
| 자원 드랍 여부 | `ResourceDropTable.TryRoll`(장애물·방 클리어·엘리트 드랍 공통) | 나오는 쪽 |
| 방 클리어 상자 등장 | `ChestContentTable.TryRollChest`의 `chestChance` | 나오는 쪽 |
| 상자 내용 | `ChestContentTable.RollContents`의 소모품 개수(`countWeights`), 일반 상자 아이템(`NormalItemChance`), `spellChance`, 황금 상자 `specialRewardChance`, `normalBatteryChance`, 스펠 등급 | 많을수록·나오는 쪽·높을수록 |
| 장애물 희귀 아이템 | `DestructibleObstacle.TryRollRareItem` | 나오는 쪽 |
| 수상한 랜덤 상자 폭발 | `DestructibleObstacle.TryRollExplosion`(`Luck.BadChance`) | 폭발하지 않는 쪽. 100%는 그대로 |
| 아티팩트 등급 | `ArtifactRewardSelector`(보물방·선택 보상·상점 진열·상자·희귀 장애물·리스티의 게임 컨트롤러 다시 뽑기 공통) | 높을수록 |
| 스펠 등급 | `SpellRaritySelector`(상자·희귀 장애물·상점 스펠 칸·컨트롤러 다시 뽑기 공통) | 높을수록 |
| 롤렛의 마술도구 전부 다시 뽑기 | `RoletMagicTool.RerollAll`의 아티팩트 추첨 | 높을수록 |
| 영구 엘리프 | `PermanentElif.ShouldConvert`(4.6%)·`RollWallet` | 전환되는 쪽, 지갑은 큰 쪽 |
| 챔피언 처치 드랍 | `ChampionKillReward.Rolls` | 나오는 쪽 |
| 전투 발동 확률 | `EnemyStatusEffects`의 독·화상·감전 판정(`LuckyChance`) | 발동하는 쪽 |
| 치명타 | `DamageCalculator.Resolve` | 치명타 쪽. 100% 이상은 그대로 확정 |
| 타로카드 | `TarotCardDraw.Draw`의 2개 상승 40%·하락 발생 30%·2개 하락 30% | 상승 많고 하락 없고 적을수록. 뽑히는 스탯은 그대로 |
| 스피키 선물 | `SpeakyGift.Roll`(`IsGift`) | 선물(골드·폭탄·열쇠)이 좋고 장난(하트·SP·골드 빼앗기)이 나쁨. 같은 쪽 안의 비중은 그대로 |
| 랜덤 코인 | `PlayerSingleUseEffects.LuckyGoldRoll` | 큰 금액 |
| 가짜마법 | `EllisFakeMagicDraw.DrawLuckyMultiples` | 배수 합이 큰 묶음(L7) |

**제외**: 장애물의 적 등장(`TryRollEnemies`), 적·보스 패턴, 엘리트·챔피언 등장(`EnemyVariantRules`), 방 템플릿·방 생성
(`FloorGenerator`의 비밀방·상점·보물방 잠금, `RoomObstacleVariantSlot`의 특수 장애물), 권능 제안(`ActivePowerOffers`),
난이도.

**좋은 순서가 없는 가중치**(행운 미적용): 자원 드랍에서 어떤 자원이 나오는지, 상자 소모품 종류, 상자 종류(열쇠·폭탄 등 여는
방법이 달라 어느 쪽이 더 좋다고 정하지 않음), 일반 상자의 아티팩트·스펠 갈림, 다이아 상자의 짱셈스펠 비중, 희귀 장애물의
아티팩트·스펠 갈림, 상점 소모품·스펠 칸 여부·엘리프 가격 칸, 마술도구의 전부 다시 뽑기·하나로 모으기 갈림과 모을 아티팩트,
타로카드가 고르는 스탯, 같은 등급 안의 아이템.

**다음 판정 밀림**: 한 판정을 행운이 바꾸면 그 뒤에 같은 난수열을 쓰는 판정이 밀릴 수 있다(예: 상자 소모품 개수가 늘면 그 뒤
아이템·배터리 판정이 다른 수를 쓴다). 이는 행운 전부터 있던 순서 의존이고, 단조성은 판정 하나 단위로 보장한다. 행운 0의
결과는 바뀌지 않는다.

## 3. 구현 원칙

- **판정 기준만 바꾼다.** 단일 확률은 기준값을, 가중치 표는 분포를 공식으로 바꾸고 난수는 지금처럼 한 번 뽑는다. 행운 0이면
  결과가 지금과 완전히 같아야 하고, 같은 seed에서 행운이 오르면 결과가 나빠지지 않아야 한다. 검증기가 두 성질을 확인한다.
- 가짜마법만 실제로 n+1묶음을 뽑는다. 첫 묶음은 지금 seed 그대로, 추가 묶음은 별도 salt(`BundleSalt`)로 파생한 seed를
  쓴다. 합이 같으면 먼저 뽑은 묶음을 쓴다. `EllisFakeMagicDraw.SlopeFor` 자리는 없앴다.
- **가중치 표(`Luck.PickIndex`)**: 호출하는 쪽이 지금처럼 굴린 수를 넘기면, 그 수를 좋은 순서로 다시 놓은 목록에서의 자리로
  바꾸고, 등급별 "이 등급 이상" 누적 확률을 `Luck.Chance`로 올린 경계로 등급을 고른다. 같은 등급 안에서는 원래 비중을
  그대로 나눈다. 행운 0은 호출하는 쪽의 원래 순서 그대로 고른다.
- 행운 계산은 한 곳(예: 정적 `Luck` 도우미)에 모으고, 각 대상은 그 도우미를 부른다. 공식이 대상마다 흩어지지 않게 한다.
- 일시 행운은 출처별로 값과 만료 방식(방을 나갈 때·초 경과)을 가진다. Luck-0은 구조와 개발 패널 조절만 만들고, 실제 스펠은
  Luck-2에서 붙인다.
  - 구현(Luck-0): `PlayerLuck`(플레이어에 실행 중 붙이는 컴포넌트, Scene·Prefab 변경 없음). `ArtifactLuck`
    (`AddArtifactLuck`·`ClearArtifactLuck`, Luck-1이 `PlayerInventory` 재구성과 함께 연결), 출처 ID별 `SetTemporaryLuck`
    (같은 출처는 교체, `LeaveRoom`은 얻은 방과 다른 방에 들어가면, `Seconds`는 시간이 다 되면 끝남), 개발용 `DevelopmentLuck`.
- 스탯 창(ESC 일시정지의 상세 스탯)에 행운을 마지막 줄로 둔다(아이콘 `Art/UI/InGamePresentation/stat-luck.png`, 세잎
  클로버). 표시는 `0`·`+n`·`-n`이다.
- 화면 문구에서 Run은 "모험"이라고 쓴다(AGENTS 규칙).

## 4. 조각

| 조각 | 작업 | 선행 | 완료 기준 | 상태 |
| ---- | ---- | ---- | --------- | ---- |
| Luck-0 | 행운 기반 | — | §2 대상 전수 확인·적용, §3 원칙(행운 0 동일·단조성 검증), 가짜마법 묶음 재추첨, 일시 행운 구조, 스탯 창 행운 표시, 개발 패널 `F1`에서 행운 ±조절과 현재 행운 표시 | 완료(2026-12-03 `Luck0LuckVerification.SetupAndVerifyBatch`·`VerifyWithRegressionsBatch` 통과, 사용자 Play 확인) |
| Luck-1 | 우이의 네잎클로버·빛바랜 꽃 | Luck-0 | 전설 아티팩트 2종(`artifact-ui-four-leaf-clover`·`artifact-faded-flower`), 꽃의 스탯 강화 수치(L13), 해금 전에는 일반 드랍 후보에서 제외, 개발 패널 `— Artifact —` `Drop` 목록에 표시, Backend 카탈로그·seed 반영 | 완료(2026-12-03 `Luck1LuckArtifactVerification.SetupAndVerifyBatch`·`VerifyWithRegressionsBatch` 통과, 사용자 Play 확인) |
| Luck-2 | 행복해져라~ | Luck-0 | 증가 방식 결정, 어디서나 사용 가능, 방을 나가면 해제, 개발 패널 `— Spell slot —` `Drop` 목록에 표시 | 완료(2026-12-03 `Luck2HappySpellVerification.SetupAndVerifyBatch`·`VerifyWithRegressionsBatch` 통과, 사용자 Play 확인) |
| Field-0 | 행운의 연못·황무지와 클로버·꽃 해금 | Luck-1, 해금 저장 구조 | 2층 이상 낮은 확률 비밀방 2종, 제단 클로버·황무지 꽃 보상, Run 결과 보유 판정, 계정 해금 저장(오프라인 우선)과 해금 뒤 전설 드랍 후보 포함 | 방·고정 보상 자동 검증 통과, 비밀방 Play 확인 완료(2026-12-09 사용자), 계정 해금 미완료 |
| Luck-3 | Run 기록에 행운 남기기 | Luck-0 | Prisma·Backend DTO·Unity DTO·Web 표시, contract-drift-check | 완료(2026-12-03 Backend Jest·build, Web lint·build, `Luck3RunLuckVerification.VerifyWithRegressionsBatch` 통과, 2026-12-04 사용자 확인: 모험 저장 후 Web Run 상세에 행운 표시) |

- **Luck-0 수동 확인**(Game Scene Play): `F1` → `— Player —`의 `Luck +1`·`Luck -1`·`Luck dev 0`으로 `LUCK` 줄이 바뀌고,
  `Temp +1 (room)`은 다른 방에 들어가면, `Temp +1 (10s)`는 10초 뒤 사라지는지 본다. ESC 일시정지 `상세 스탯` 마지막 줄에
  클로버 아이콘과 `0`·`+n`·`-n`이 상자 안에 맞게 보이는지, 행운을 올려도 치명타 확률 줄은 그대로인지 본다.
- **Luck-1 구현**: 효과 97 `Luck`(`integerAmount` = 스택당 행운)을 `PlayerInventory`가 `PlayerLuck.AddArtifactLuck`으로 더하고,
  `ReplaceArtifacts`(롤렛의 마술도구)는 아티팩트 행운을 지운 뒤 다시 센다. 두 아티팩트는 선택 보상 풀·보물방 풀(Pool-0
  `Build`)에 미리 들어 있고, `ArtifactUnlocks.IsLocked`가 참인 동안 `ArtifactRewardSelector.IsEligible`과
  `RoletMagicTool.BuildPool`이 뺀다. Field-0은 `ArtifactUnlocks.SetUnlockedProvider`에 계정 해금 저장만 연결하면 된다.
- **Luck-1 수동 확인**(Game Scene Play): `F1` → `— Artifact —`의 `Drop 빛바랜 꽃`(`[LOCKED]` 표시)을 주워 `LUCK -1`과 ESC
  `상세 스탯`의 공격력·공격속도·이동속도 상승, 행운 `-1`을 본다. `Drop 우이의 네잎클로버`로 행운 `0`, 꽃을 더 주워 `-1`·`-2`를
  확인한다. 보물방·상점에 두 아티팩트가 나오지 않아야 한다.
- **Luck-2 구현**: `single-spell-be-happy`(행복해져라~), 효과 98 `CurrentRoomLuckBoost`(`integerAmount` = 0 이상일 때 더할
  행운, 1). `PlayerSingleUseEffects`가 `Luck.HappyBoostGain`으로 더할 양을 정하고 `PlayerLuck`의 일시 행운 출처
  `single-spell-be-happy`(`LeaveRoom`)에 누적한다. 사용 조건이 없어 어디서나 소비된다. 상자 표 스펠 목록·희귀 장애물
  2종에 추가(Setup `Trickal Fan Game > Item > Setup Luck-2 Happy Spell`).
- **Luck-2 수동 확인**(Game Scene Play): `F1` → `— Spell slot —`의 `Drop 행복해져라~`를 주워 클리어한 시작 방에서 사용하면
  `— Player —`의 `LUCK +1`과 `single-spell-be-happy +1 until room left` 줄이 보인다. 한 번 더 쓰면 `+2`, 다른 방에 들어가면
  `0`. `— Artifact —`의 `Drop 빛바랜 꽃`을 세 번 주워 `LUCK -3`에서 쓰면 `+3`이 돼야 한다. 슬롯 설명과 원화(개구리와 클로버를
  든 소녀)가 보이는지 확인한다.
- **Luck-3 구현**: 기록하는 값은 **Run이 끝날 때의 행운**(`PlayerLuck.Total` = 아티팩트 + 일시 행운 + 개발 행운)이다.
  Unity `CreateRunRequest.luck`(`RunSession.RunEndLuck`), 클리어·사망 요청 모두 전송. Backend `CreateRunDto.luck`
  (선택, 정수, −1000~1000 검증 범위는 게임 상한이 아님), Prisma `Run.luck`(기본 0, 마이그레이션
  `20261203000000_add_run_luck`), `GET /runs/:runId`의 `luck`, Web Run 상세의 `행운` 칸(`0`·`+n`·`-n`). 요청 지문은
  엘리프와 같은 규칙으로 0이면 행운 전과 같다(대기 중 요청 재전송이 409가 되지 않음).
- **Luck-3 수동 확인**: 로컬 Backend에 `pnpm prisma migrate deploy` 후 FrontendScene에서 프로필로 시작해 Play → `F1` `— Player —` `Luck +1`을
  두 번 누르고 모험을 끝낸다(사망 또는 클리어). Web `/runs/<runId>`에 `행운 +2`가 보이고, 행운 기록 전 Run은 `0`으로
  보이는지 확인한다. Game Scene을 바로 Play하면 seed 유저 `test-player`로 보내 `PROFILE_KEY_MISMATCH`(403)로 저장되지 않는다.
- **해금 저장 구조**: 32번 §5의 Unlock-0은 스피키 해금으로 계획돼 있다. 해금 저장은 계정 해금·도전과제 공용으로 만들기로
  했으므로(32번 §5, 2026-12-03) Field-0과 Unlock-0 중 먼저 하는 쪽이 공용 구조를 만들고, 나중 조각은 그것을 쓴다.
  공용 구조와 클로버·꽃 해금은 [41번](./41-achievements-plan.md) Achv-0·1에서 진행한다(2026-12-09).

## 5. 계약 영향

- Luck-0·Luck-2: Unity 안에서만 처리한다. Prisma·DTO 변경 없음. 행복해져라~는 새 Item ID `single-spell-be-happy`를
  카탈로그·seed에 추가했다(효과 `CurrentRoomLuckBoost`, `integerAmount` 1).
- Luck-1: 새 Item ID 2개를 카탈로그(`backend/src/contracts/item-catalog.ts`)·seed에 추가한다. 해금 전 드랍 제외는 Unity 규칙이다.
- Field-0: 계정 해금 저장이 Prisma·API·Unity DTO·Web에 걸친다. 착수 때 contract-drift-check를 한다. 해금 판정은 저장된 Run의
  보유 아이템에서 셀 수 있는지 먼저 확인한다(재전송된 Run은 한 번만 센다).
- Luck-3: Run 저장 요청·Run 상세 응답에 `luck`(정수, 선택, 기본 0)을 추가했다. Prisma `runs.luck` 열, Unity
  `CreateRunRequest.luck`, Web `RunDetailDto.luck`. 지문은 0일 때 기존과 같다. 문서 06·07번 반영.

## 6. 미결 게이트

| 게이트 | 정할 것 | 막는 조각 |
| ------ | ------- | --------- |
| ~~G1 꽃의 스탯 강화~~ | 결정(2026-12-03): L13 | — |
| ~~G2 행복해져라 스펠~~ | 결정(2026-12-03): L15~L17, 만료는 방을 나갈 때 | — |
| G3 비밀방 확률 | 2층부터 일반 비밀방 대상 단일 시드 추첨으로 황무지 5%, 행운의 연못 5%, 일반 90%. 한 층 최대 하나 | Field-0 |
| G4 해금 Run 판정 | 클리어 Run의 보유 아이템을 서버·로컬이 어떻게 확인할지 | Field-0 |


## Field-0 비밀방 적용 (2026-12-08)

- 기존 골디 상점과 교단 판정 뒤 2층 이상 일반 비밀방에만 적용한다. 길과 통로 생성은 유지한다.
- 황무지는 빛바랜 꽃, 행운의 연못은 우이의 네잎클로버를 중앙에서 상호작용으로 한 번 지급한다. 권능 및 일반 보상 선택을 열지 않는다. 골디 초대장으로 전용 제단을 교체할 수 없다.
- 두 방 모두 별도 제단 스프라이트를 사용하지 않는다. 행운의 연못은 큰 바위가 포함된 최초 원화에 맞춰 충돌 범위를 잡고 원뿔형 빛과 먼지, 가장자리 명암을 유지한다. 황무지는 장애물 없이 꽃이 떠 있고 어두운 주변부와 중앙의 희미한 빛줄기, 옅은 모래 안개와 작은 입자를 표시한다.
- 자동 검증 통과 — `Trickal Fan Game/Room/Verify Field-0 Luck Rooms`에서 생성, 고정 보상, 중복 상호작용과 층 재구성을 검사했다. 계정 해금은 L10의 별도 후속 작업이다.
- 초기 분리형 제단 회귀 검증 — `LuckRoomVerification.VerifyWithRegressionsBatch` 통과. 두 방의 Unity 정지 렌더에서 제단과 보상 배치, 빛 영역과 모래 안개를 확인했다.
- [x] Play 확인(2026-12-09 사용자 확인) — Game Scene F1 → 시드 62(행운의 연못) 또는 152(황무지) → `Restart Run with this seed` → 2층 → `Secret room` → `Go to secret room`. 통로 개방, 연못 바위 충돌, 황무지 중앙 통과, 조명·모래의 움직임과 가독성을 확인한다. 다른 시드는 `Find F2 Lucky Pond`와 `Find F2 Wasteland`로 찾는다.
