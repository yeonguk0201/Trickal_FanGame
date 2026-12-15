# 조작 키와 HUD

플레이 키, 창 안 입력, HUD 요소.

## 조작 키

플레이 입력은 모두 키보드다(`Keyboard.current` 직접 읽기). 게임패드는 보스 등장 연출 넘기기(A·Start)만 받는다.
키 목록의 기준은 `game/Assets/Scripts/Frontend/GameControls.cs`의 `Bindings`이고, 일시정지 화면 키 줄과 홈 도움말 조작 탭이
여기서 만들어진다. 전적 사이트 조작표는 `web/src/lib/site-config.ts`의 `CONTROLS`이고, 동작 이름은 게임과 같게 쓴다(2026-12-14 통일).
2026-12-15 대조로 사이트 홈 조작표에도 Esc 일시정지를 넣어 9개 키·순서가 `Bindings`와 같다(다운로드 페이지도 같은 목록).
키나 이름이 바뀌면 둘 다 고친다.

| 화면 표기 | 키 |
| --- | --- |
| 이동 | W A S D |
| 기본 공격 | 방향키 |
| 저학년 스킬 | Space |
| 고학년 스킬 | Q |
| 스펠 | Shift |
| 교주의 권능 (일시정지 키 줄은 짧게 "권능") | R |
| 폭탄 | F |
| 상호작용(상점·교단·보상·포털·사다리) | E |
| 일시정지 | Esc |

창 안 입력: 대화 넘기기 E·Space·Enter·클릭, 상점 ←→/A·D 이동·Enter/Space/E 확정·Esc 닫기, 보상 선택 Esc 취소.
상점에서는 골드·엘리프가 모자란 상품도 골라 구매 창에서 설명을 읽을 수 있다. 이때 구매 창은 `취소`가 골라진 채 열리고
`구매` 버튼은 꺼져 있으며, Enter로 `구매`를 눌러도 "골드 부족"(엘리프 상품은 "엘리프 부족")만 뜬다. 판매 완료·빈 칸은 열리지
않는다(QoL-0, `ShopView.CanReadOffer`).
개발 전용: F1 개발 패널(`DevelopmentGamePanel`). 플레이어 문구에 넣지 않는다.

## HUD

자세한 배치: [16 UI 규격](../reference/16-ui-spec.md)(일부 옛 내용, [색인의 오래된 문장](README.md#믿으면-안-되는-오래된-문장)).

| 화면 요소 | 보여주는 것 | 코드 |
| --- | --- | --- |
| 하트 | 빨간 하트는 체력, 그 뒤의 파란 하트는 보호막. 1하트는 2칸이며 둘 다 반 하트까지 표시 | `GameHudView.cs` |
| 별(SP) | 하트 아래 SP 칸. 최대 초과분은 노란 칸 | `GameHudView.cs` |
| 스킬 슬롯 SPACE / Q | 저학년·고학년 스킬, 재사용 대기 | `GameHudView.cs` |
| 스펠 칸 SHIFT | 들고 있는 스펠 | `GameSpellSlotHudView.cs` |
| 교주의 권능 칸 R | 권능 아이콘과 충전 칸 | `GamePowerHudView.cs` |
| 재화 줄 | 골드·열쇠·폭탄·엘리프 순 | `GameResourceHudView.cs` |
| 첫 방 조작 안내 | 첫 모험의 첫 방에서 화면 아래 가운데에 "WASD 이동 / 방향키 공격" 두 줄. 그 방을 나가면 사라지고 한 번만 나온다. 설정의 `첫 방 조작 안내`를 켜면 다음 모험 첫 방에 다시 나온다 | `GameFirstRunHintsView.cs`, `LocalSettings.ControlGuidePending` |
| 첫 폭탄 알림 | 폭탄을 처음 주웠을 때 "F로 폭탄 놓기"가 3초 보인다. 한 번만 나오고, 설정의 `첫 방 조작 안내`를 켜면 다시 나온다 | `GameFirstRunHintsView.cs`, `LocalSettings.BombNoticePending` |
| 지도(오른쪽 위) | 현재 방에만 밝은 회색 테두리가 있다. 미방문 방으로 이어지는 통로는 그 방의 바탕색이고, 양쪽 방을 모두 방문하면 밝은 회색이 된다. 지도 글자는 S·T·B·H·$·G·C·?다. 시스트의 상점은 노란 $, 보스방은 짙은 바탕에 빨간 B, 보물방은 흰 바탕에 파란 T | `GameMinimapView.cs`, `MinimapRoomMarkerView.cs` |
| 층 머리글 | 요정의 숲 · n층, 새 층 진입 배너 | `GameFloorNameView.cs` |
| 웨이브 표시 | 웨이브가 2개 이상인 방에서 `WAVE 2/3`처럼 번호와 전체 수를 표시한다. 첫 웨이브는 즉시 시작하고 배너는 1.8초간 보인다. 다음 웨이브부터는 배너가 0.4초간 떨어진 뒤 ‘다음 웨이브까지’ 옆에 3·2·1과 남은 시간 고리가 보인다. 카운트다운이 시작될 때부터 노란 실선 원(안을 반투명 노랑으로 채움)으로 나타날 자리를 알리고 카운트다운이 끝나면 적이 나온다. 일시정지 중에는 카운트다운도 멈춘다. | `GameWaveBannerView.cs`, `RoomController.cs`, `Art/UI/Wave` |
| 보스 체력 바 | 보스 이름, 페이즈, 체력 | `GameBossHudView.cs` |
| 아티팩트 목록 | 가진 아티팩트 전부, 마우스를 올리면 설명 | `GameArtifactHudView.cs` |
| 상태 효과 아이콘 | 시간제·방 효과 | `GameStatusEffectsView.cs` |
| 상세 스탯 | 설정에서 켜면 골드·엘리프 아래에 공격력·공격속도·이동속도·치명타율을 표시 | `GameDetailedStatsHudView.cs` |

HUD 키 글자: 스킬 칸 SPACE·Q, 스펠 칸 SHIFT, 권능 칸 R(권능을 가졌을 때만). 모두 위 키 표와 같다. 폭탄 개수 옆에는 키 글자를 두지 않는다(2026-12-15 사용자 결정).

설정(홈 설정, 일시정지 설정 같은 패널): 소리 3줄, 해상도·전체 화면, HUD 묶음의 `상세 스탯 표시`와 그 옆의 `스탯창 투명도`, `첫 방 조작 안내`, `미니맵 투명도`.

상세 스탯의 `스탯창 투명도`(기본 43%)와 `미니맵 투명도`(기본 4%)는 각각 0~100%로 조절한다.
0%면 배경이 불투명하고 100%면 배경만 사라진다. 아이콘·수치와 지도 위의 방·통로는 그대로 보인다.
변경 즉시 반영되고 다음 모험에도 유지된다(`LocalSettings.StatsTransparency`, `LocalSettings.MapTransparency`).
