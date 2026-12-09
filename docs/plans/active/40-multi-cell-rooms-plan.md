# 여러 칸 방(ㄱ·ㄴ자 방) 계획

층 격자에서 한 칸만 차지하던 방에, 여러 칸을 차지하는 방을 더한다. 첫 모양은 세 칸짜리 ㄱ자 방의
네 방향이다. 필수 MVP 흐름은 아니며, 급한 작업이 없을 때 진행하는 선택 기능이다.

## 지금 구조(2026-12-08 조사)

- 방 하나는 층 격자(`RoomGridPosition`)의 한 칸이고, 실제 위치는 `칸 × (20, 13)`이다
  (`RoomLayout.RoomSpacingX/Y`). 방 크기 Profile(small·basic·wide·tall·large)은 모두 직사각형이며 한 칸에 놓인다.
  크기가 다른 방끼리 겹치지 않는지는 `RoomTemplateSelector.LayoutsOverlap`이 직사각형으로 확인한다.
- 연결은 방향마다 하나다(`GeneratedRoomNode.TryGetConnection(direction)`). 방 Prefab과 Room Template도 방향마다
  문 칸이 정확히 하나씩, 모두 네 개다(`RoomPrefab.TryValidate`, `RoomTemplateDefinition.TryValidate`).
- 문은 다음 방의 입구로 순간이동시키므로 양쪽 문이 실제로 맞닿을 필요는 없다.
- 방 원화는 5×5 조각(벽 띠, 모서리, 문 칸)을 방 크기에 맞춰 늘려 붙인다(`FairyVillageArtworkSetup`).
- 카메라는 방 사각형 안에서만 스크롤한다(`RoomCameraFraming`). 미니맵은 Profile의 `MinimapSilhouette`로 방 모양을
  그린다.
- 방향만으로 문을 찾는 코드: `RoomGraphAssembler`, `EncounterDefinition`, `ChestPlacement`,
  `RoomTemplateSelector`, `RoomTemplateDefinition`, `GameMinimapView`, `DevelopmentGamePanel`, `ChapelRoomDecor`,
  `LuckRoomDecor`, `ShopRoomDecor`, `PlayerSingleUseEffects`.

## 결정 사항

사용자 결정(2026-12-08): 큰 방의 모서리만 막는 방식이 아니라, 격자 여러 칸을 차지하는 방으로 만든다.

아래는 구현을 시작하며 정한 기본값이다. 플레이테스트 뒤 바꿀 수 있다.

- **모양**: 세 칸 ㄱ자 방 네 방향. 이름은 빈 칸의 위치가 아니라 글자 모양으로 부른다.

  | 모양 ID(안정 키) | 화면 모양 | 차지하는 칸(앵커 기준, x 오른쪽·y 위) | 빈 칸 |
  | --- | --- | --- | --- |
  | `ell-giyeok` | ㄱ | (0,1) (1,1) (1,0) | 왼쪽 아래 |
  | `ell-nieun` | ㄴ | (0,1) (0,0) (1,0) | 오른쪽 위 |
  | `ell-giyeok-flip` | ┏ | (0,1) (1,1) (0,0) | 오른쪽 아래 |
  | `ell-nieun-flip` | ┛ | (1,1) (0,0) (1,0) | 왼쪽 위 |

  앵커는 2×2 묶음의 왼쪽 아래 칸 `(0,0)`이다. 빈 칸이 앵커일 수도 있으므로, 방이 실제로 차지하는 칸은 항상
  모양의 칸 목록으로 계산한다.
- **크기**: 칸 하나가 Basic 방(16×9) 하나다. 칸 사이에 벽이 없으므로 ㄱ자 방 전체를 감싸는 사각형은 32×18이고,
  그중 한 사분면(16×9)이 막혀 있다. 방 중심은 2×2 묶음의 가운데이며, 이 크기면 이웃 칸의 어떤 Profile과도
  겹치지 않는다.
- **빈 칸**: 2×2 묶음의 빈 칸에는 한 칸짜리 일반(중간) 방만 둘 수 있다. 그 방은 ㄱ자 방의 안쪽 문이나 바깥 이웃에서
  이어진다.
  - 그 칸에는 Basic 크기까지만 들어간다. 보스·보물 후보에서 빼고, 비밀방·상점도 두지 않는다.
  - Ell-1 처음에는 빈 칸을 아예 비웠다. 보스 방이 그 칸에 놓이면 맞는 Template이 없어 층 생성이 실패했기 때문이다.
  - 그러면 안쪽 문 2곳이 늘 막혀서, 2026-12-09 사용자 결정으로 일반 방만 허용하게 바꿨다.
- **문**: 바깥을 향한 칸 변마다 문 자리가 하나씩, 모두 여덟 개다. 문은 그 칸 변의 가운데에 있다. 연결은
  "어느 칸의 어느 방향인가"로 구분한다.
- **역할**: 중간 방(Intermediate)만 여러 칸 방이 된다. 시작·보스·보물·비밀·상점 방은 지금처럼 한 칸이다.
  여러 칸 방도 방 개수와 보스 거리에서는 방 하나로 센다.
- **빈도**(2026-12-09 사용자 결정): 가지 방을 하나 붙일 때마다 15% 확률로 여러 칸 방을 먼저 시도한다
  (`FloorGenerator.MultiCellStepPercent`). 자리가 없으면 한 칸 방을 붙인다. 그래서 방이 많은 층일수록 여러 칸 방도 많다.
  - 한 층에 최대 3개(`MaximumMultiCellRoomsPerFloor`). 다른 여러 칸 방의 빈 칸은 덮지 않는다.
  - 이미 나온 모양은 가중치 1/20로 줄어 거의 다시 나오지 않는다.
  - 그 층에 쓸 수 있는 여러 칸 Room Template이 없으면 시도하지 않아, 그런 구성의 층 모양은 예전과 같다.
  - 처음(Ell-0)에는 층마다 40% 확률로 하나만 뒀다. 층이 늘어도 개수가 늘지 않아 바꿨다.
- **막힌 사분면**: 빈 칸과, 그 옆 두 칸의 벽 띠다(`RoomShapes.BlockedRects`). 안쪽 문 두 곳에는 3칸 폭의 틈이 있다.
  Prefab에는 벽 충돌체로 들어가고, Layout 검사(통로 flood fill, 시야, 상자 자리)에는
  `RoomObstacleLayout.TryCollectFootprints`가 모양에서 계산한 고정 장애물로 넣는다.
- **카메라**: 한 칸(Basic 방)이 화면에 맞는 크기로 확대하고, Large 방처럼 ㄱ자 방을 감싸는 사각형 안에서 플레이어를
  그대로 따라간다(`RoomCameraFrame.Clamp`). 안쪽 벽 가까이에서는 막힌 사분면(방 밖)이 보인다.
  - 1차: 칸 중심을 잇는 선 위로 가뒀다. 두 팔 경계 대각선에서 최대 6칸쯤 튀었다.
  - 2차: 꺾인 칸에서 각도로 두 팔을 섞었다. 끊김은 없어졌다. 하지만 모서리를 따라 위아래로 움직이면 카메라가
    대각으로 빠르게 휘었다.
  - 2026-12-09 사용자 플레이 피드백("팔 크기에 맞추려 움직여 부자연스럽다, 맵 밖이 보여도 된다")에 따라 팔에 맞추는
    처리를 없앴다.
- **권능 충전**: 큰 방과 같이 클리어 시 2칸을 충전한다(`RoomProfile.PowerClearCharge`).
- **전투**: 바닥 넓이가 Large 방과 비슷하므로 Large 방의 Encounter와 난이도(적 수, 층별 점수 범위)를 그대로 쓴다.
  `Density0Setup`이 Encounter와 난이도 표를 다시 쓸 때도 ㄱ자 방 몫을 다시 붙인다.
- **기준점**: 방 중심(0,0)은 빈 칸의 모서리라 막혀 있다. 문 없이 들어오는 위치(시작점, 개발 패널 이동)와 상자 없는
  클리어 보상은 꺾인 칸 중심을 쓰고, 클리어 상자는 원래대로 안전한 자리를 찾는다.

## Ell-0: 생성기와 그래프 계약

| 항목 | 상태 |
| --- | --- |
| `RoomShape`(모양 ID, 칸 목록, 바깥 문 자리 목록) | 완료 |
| `GeneratedRoomNode.Shape`·`Cells`, 연결에 출발 칸 추가(한 칸 방은 앵커 칸) | 완료 |
| 그래프 검증: 칸 겹침, 칸·방향별 연결과 역연결, 여러 칸 방은 중간 방만 | 완료 |
| 생성기: 여러 칸 Template이 있는 층에서만 별도 난수로 ㄱ자 방 배치, 보스·보물 후보 제외 | 완료 |
| 비밀방·상점 배치가 여러 칸 방의 모든 칸을 이웃으로 본다 | 완료 |
| 선택기: Template 모양 일치, 겹침 검사를 칸 사각형 합집합으로 | 완료(겹침 계산만 검증. Template 선택은 Ell-1 Prefab 뒤 확인) |
| 검증기 `Ell0MultiCellGenerationVerification.Verify`(메뉴 `Trickal Fan Game/Rooms/Verify Ell-0 Multi-Cell Generation`): 여러 칸 Template이 없으면 단일 칸만, 모양을 켜면 1000 시드에서 계약·비율(25~45%) 유지 | 완료 |

검증 기록(2026-12-09, 사용자 Editor 실행): 통과. 현재 카탈로그 64 시드는 모두 한 칸 방. 모양을 켠 1000 시드에서
1157/3000층(38.6%), ㄱ 314·ㄴ 277·┏ 284·┛ 282, 여러 칸에 문이 걸친 방 631, 비밀방 연결 226, 상점 연결 256.
2026-12-09 배치: `BetaVerify0Runner.RunAllBatch` 258개 중 243개 통과. 방·층 생성 검증기 33개 중 실패한 2개는 드롭
목표치(밸런스 조정 중 제외)와 그래픽 없는 배치의 RenderTexture 오류였다. 나머지 실패 13개도 아이템 작업과 그래픽 없는
배치 같은, 이번 변경과 무관한 원인이었다.
Ell-1의 빈 칸 규칙을 넣은 뒤 다시 실행해도 통과했다(1157/3000층 38.6%).

## Ell-1: 방 Prefab, 문, 카메라

| 항목 | 상태 |
| --- | --- |
| 문 자리에 칸 좌표(`RoomDoorSlot`·`RoomTemplateDoor`), 한 칸 방 기본값 `(0,0)` | 완료 |
| `Ell1MultiCellRoomSetup.Setup`(메뉴 `Trickal Fan Game/Rooms/Setup Ell-1 Multi-Cell Rooms`): 네 모양의 Profile·Prefab·`*-standard` Template을 만들고 Game Scene 카탈로그에 등록(재실행해도 GUID 유지, 방 내용 버전 19) | 완료 |
| Prefab: Basic 방의 문 슬롯을 칸 변마다 복사(문·봉인 원화와 경계 포함), 막힌 사분면과 바깥 벽 충돌체, SpawnPoint 12개 | 완료 |
| 원화(`FairyVillageArtworkSetup.ApplyMultiCell`): 바닥은 원화의 빈 잔디를 모든 칸에 한 위상으로 이어 깐다. 반사 축은 두 번째 위상으로 가린다. 벽은 외곽선의 곧은 변마다 하나로 이어 그리고, 문에서만 끊는다. 벽 조각의 잔디 가장자리는 바닥으로 흐려진다. 안쪽 모서리는 가로 벽이 세로 벽 끝을 덮고 둥근 모서리 조각으로 닫힌다 | 완료(Editor 렌더 확인. 실제 Play 확인 전) |
| `RoomGraphAssembler`가 칸·방향으로 문을 연결하고 입구를 찾는다 | 완료 |
| 방향만으로 문을 찾던 코드를 칸·방향으로 바꾼다. 상점·교단·행운방 장식은 한 칸 방 전용이라 그대로 둔다 | 완료 |
| Layout 가져오기가 코드로 만든 여러 칸 Template을 중간 방에서 빼지 않는다(Ell-2에서 Layout 파일로 옮길 때까지) | 완료 |
| 카메라: 한 칸 크기로 확대, 방을 감싸는 사각형 안에서 플레이어를 그대로 따라감 | 구현(자동 검증 재실행 전. 실제 Play 확인 전) |
| 생성기의 검증용 모양 덮어쓰기 필드는 `[NonSerialized]`다. Editor 도메인 리로드가 null을 빈 배열로 되살리면 ㄱ자 방이 전혀 나오지 않았다 | 완료 |
| 개발 패널: `F1` → `— Seed —`의 `Find ell room F1` → `Restart Run with this seed` → `Go to ell room (모양)` | 구현(화면 확인 전) |
| 클리어 상자: 방 중심(막힌 모서리) 대신 플레이어가 있는 칸의 중앙을 선호한다(`RoomChestSite.PreferredMultiCellLocal`) | 완료(자동 검증. 실제 Play 확인 전) |
| 미니맵: 2×2 외곽 사각형 대신 꺾인 칸을 지나는 두 팔 막대로 세 칸을 그린다. 연결선은 문이 있는 칸에서 나간다 | 완료(자동 검증. 실제 Play 확인 전) |
| 문: 모양마다 여덟 문이 모두 연결에 쓰인다. 안쪽 문 2곳은 빈 칸의 Basic 일반 방으로 이어진다 | 완료(자동 검증: 200 시드에서 모양마다 8곳, 빈 칸 방 40개. 회귀 묶음 전) |
| 문 통과 방향은 방 중심이 아니라 문 슬롯의 방향으로 판단한다(안쪽 문은 방 중심 바로 옆이라 중심 기준 추정이 틀렸다) | 완료(자동 검증: 조립 층에서 바깥 방향만 통과. Play 확인 전) |
| 미니맵 현재 방: 흰 테두리와 "P" 없이 파란 배경으로만 표시한다(일반 방도 같음, 2026-12-09 사용자 결정) | 완료(자동 검증: HUD-4A·HUD-4B·UX-1. Play 확인 전) |
| 검증기 `Ell1MultiCellRoomVerification.Verify`(메뉴 `Trickal Fan Game/Rooms/Verify Ell-1 Multi-Cell Rooms`) | 완료 |

검증 기록(2026-12-09 배치): `Ell1MultiCellRoomVerification.Verify` 통과.
- Setup을 두 번 실행해도 에셋 12개의 GUID가 그대로다.
- 막힌 사분면이 Layout 격자 위에 있고 칸 바닥을 가리지 않는다.
- 문 슬롯 여덟 개의 위치·원화·경계, 벽 틈과 그 양옆 벽, SpawnPoint와 상자 자리를 확인했다.
- Large Encounter·난이도를 공유한다.
- 실제 카탈로그 200 시드에서 209/600층(35%)에 ㄱ자 방이 나왔고, 모두 자기 모양 Template과 Encounter를 받았다.
- 시드 4를 조립하면 ㄱ자 방이 2×2 묶음 가운데에 놓이고, 연결된 문은 이웃 방의 반대쪽 문과 서로 이어진다.

## Ell-2: 방 Layout

| 항목 | 상태 |
| --- | --- |
| `.room.txt`에 네 Profile(29×16). 막힌 사분면은 새 기호 대신 모양에서 계산하고, 그 칸은 `.`만 허용한다(`RoomLayoutProfile.IsBlocked`) | 완료(배치 Validate) |
| 가져오기: 모양의 Ell-1 Prefab을 복사해 SpawnPoint·내용을 넣는다. 원본 Prefab이 바뀌면 다시 만든다(내용 해시) | 완료(배치 Validate의 staging 빌드) |
| 모양마다 Layout 2개 이상 | 완료(ㄱ 4·ㄴ 4·┏ 4·┛ 3, 파일 15개 중 14개 통과) |
| SpawnPoint·상자·문 통로 검사와 Encounter 검사가 여덟 문 자리(255가지 문 조합)를 쓴다 | 완료(배치 Validate) |
| 모양마다 Layout이 있으면 `<모양>-standard`는 중간 방에서 빠진다(`RoomLayoutImporter.ShouldRetire`), 방 내용 버전 20 | 완료(배치 Import·`RoomLayoutImporterVerification`) |
| 개발 패널 `Force ell-…`: 그 모양 방을 층마다 하나 꼭 둔다(그 전에는 시드에 같은 모양 방이 없으면 아무 일도 없었다) | 완료(사용자 Play 확인: Force 후 Go to) |
| 빈도를 가지 방마다 15%, 층당 최대 3개, 같은 모양 반복 억제로 바꾼다 | 완료(배치 Ell-0·Ell-1 검증) |
| 좁은 틈 검사: 두 장애물 사이를 다른 장애물이 채우면 틈이 아니다(막힌 사분면 직사각형 이음매 오탐) | 완료(배치 Validate: 기존 53개 방 그대로 통과) |

검증 기록(2026-12-09 배치):
- `RoomLayoutImporter.Import`: 68개 모두 통과(ㄱ·ㄴ 15개, `tide` 스폰 번호는 사용자가 고침).
- `RoomLayoutImporterVerification.Verify` 통과.
- `Ell0MultiCellGenerationVerification.Verify` 통과: 1000 시드 3000층 중 1433층(47.8%)에 여러 칸 방 2043개.
  1층 0.44개(방 10개), 2층 0.40개(10개), 3층 1.20개(15개). 2개 이상인 층 467개 중 같은 모양 반복 14개.
- `Ell1MultiCellRoomVerification.Verify` 통과: 실제 카탈로그 200 시드 600층 중 291층(49%), 모양마다 문 8곳 모두 쓰임.
- 커밋 전 회귀 묶음(`BetaVerify0Runner.RunAllBatch`)은 아직 돌리지 않았다.

## Ell-3: 미니맵과 원화

| 항목 | 상태 |
| --- | --- |
| 미니맵에서 ㄱ자 모양으로 그리기 | Ell-1에서 완료 |
| 막힌 사분면의 안쪽 모서리 산울타리 원화(`22-fairy-village-artwork` 기준) | 미구현 |
| 실제 Play 확인: 문 여덟 곳 이동, 카메라, 전투, 미니맵 | 미구현 |

## 남은 일

- 1×2·2×1·2×2 방은 범위 밖이다. `RoomShape`에 칸 목록을 더하면 같은 구조로 늘릴 수 있다.
