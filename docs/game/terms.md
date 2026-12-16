# 용어와 화면 이름

화면 문구를 쓰기 전에 먼저 보는 문서. 자주 틀리는 이름과 화면 이름 ↔ 코드 이름 대응표.

## 자주 틀리는 것

| 틀린 짐작 | 실제 | 출처 |
| --- | --- | --- |
| 코드 `Chapel` → "예배당" | 화면 이름은 **세계수 교단**. "예배당"은 쓰지 않는다 | `game/Assets/Scripts/Chapel/ChapelScript.cs` |
| 엘리프로 스킬 강화 | 엘리프는 **상점의 엘리프 상품과 상점 업그레이드(투자)**에만 쓴다. 스킬 강화는 **스킬 포인트** | `backend/src/modules/users/users.repository.ts`(스킬 레벨업은 `skillPoints` 차감), `game/Assets/Scripts/Frontend/ShopView.cs` |
| 열쇠는 문·상자만 연다 | 잠긴 방 문, 황금상자, 상점 문, **금고**를 연다 | `game/Assets/Scripts/Room/DestructibleObstacle.cs`(`BombOrKey`), `Help0Setup` `help-resources` |
| SP = 스킬 포인트 | **SP**는 모험 중 저학년 스킬에 쓰는 별(모험 한정). **스킬 포인트**는 레벨업으로 얻는 영구 포인트 | `game/Assets/Scripts/Player/PlayerSP.cs`, `game/Assets/Scripts/Frontend/FrontendSkillUpgradeView.cs` |
| 화면에 "Run" | 화면에서는 항상 **모험**(모험 끝내기, 모험당 1회). 코드·문서의 Run은 그대로 | `AGENTS.md` 아이템 설명 문구 |
| 최고 등급 "에픽"/"영웅" | 화면 등급은 **일반·고급·희귀·전설** | `ShopView.KoreanRarityLabel` |
| 오래된 문서의 "엘리프" | Gold-0 전에는 골드를 엘리프라 불렀다. 지금 엘리프는 영구 재화 | `docs/reference/03-game-design.md` 재화 절 |

## 화면 이름 ↔ 코드 이름

| 화면 이름 | 코드 이름 | 설명 | 출처 |
| --- | --- | --- | --- |
| 던전 앤 볼 | `Menu2HomeSetup.GameName`, web `SITE.gameName` | 게임·사이트 이름 | `game/Assets/Editor/Menu2HomeSetup.cs`, `web/src/lib/site-config.ts` |
| 모험 | Run (`RunSession`, `/runs/[runId]`) | 한 판 | `game/Assets/Scripts/Frontend/GamePauseArtifactView.cs`(모험 끝내기) |
| 교주 | (플레이어 호칭) | 플레이어. "교주의 권능", 사이트 "교주의 모험 기록" | `game/Assets/Scripts/Item/ItemKind.cs`, `web/src/app/search/loading.tsx` |
| 요정의 숲 · n층 | `GameFloorNameView` (`regionName`) | 층 머리글. 지역명 + 층 | `game/Assets/Scripts/Frontend/GameFloorNameView.cs` |
| 보스: 부스러기 / 새마음금고 / 크레용사용 | `TestBoss` / `SaemaeumVaultBoss` / `CrayonHeroBoss` 프리팹 | 1·2·3층 보스 | `game/Assets/Editor/Week15Boss4Setup.cs`, `RoomGraphAssembler.ResolveBossPrefab`, 각 프리팹 `displayName` |
| 에르핀 | `game/Assets/Characters/erpin.asset` | 현재 고를 수 있는 캐릭터 | 같은 파일 `displayName` |
| 저학년 스킬 (Space) / 고학년 스킬 (Q) | `PlayerSkill` / `PlayerUltimate` | 캐릭터 스킬 둘. 사이트 조작표도 같은 이름을 쓴다 | `game/Assets/Scripts/Frontend/GameControls.cs` |
| 교주의 권능 | `ItemKind.Active`, `PlayerPowerSlot` | R로 쓰는 기술. 정식 이름은 "교주의 권능"(사용자 확인 2026-12-14). 카드·상점·HUD·도움말 탭·키 표·사이트 조작표 모두 교주의 권능. 일시정지 한 줄 키 표와 도감 탭, 일시정지 아티팩트 목록 라벨만 짧게 "권능" | `ItemKind.cs`(`ItemKindText`), `GameControls.cs`(`ShortAction`), `Help0Setup` `help-power` |
| 세계수 교단 | `Chapel*` | 비밀방 종류([방과 비밀방](rooms.md)) | `ChapelScript.cs` |
| 네르 / 스피키 | `ChapelScript.NereName` / `SpeakyName` | 교단 사제장 / 네르 흉내를 내는 장난꾼 | `ChapelScript.cs` |
| 시스트의 상점 / 골디의 상점 | `ShopView.Title` / `GoldiTitle`, `ShopKeeper` | 일반 상점 / 비밀방 상점 | `ShopView.cs`, `game/Assets/Scripts/Shop/ShopKeeper.cs` |
| 상품 칸 추가 / 상점 할인 | `ShopUpgrades` | 엘리프로 사는 상점 업그레이드("투자") | `game/Assets/Scripts/Shop/ShopUpgrades.cs` |

홈·결과·일시정지 화면

| 화면 이름 | 코드 이름 | 설명 | 출처 |
| --- | --- | --- | --- |
| 게임 시작 → 캐릭터 선택 | `FrontendCharacterSelectionView` | "캐릭터를 선택해 주세요." | `game/Assets/Scripts/Frontend/FrontendHomeView.cs` |
| 스킬 강화 | `FrontendSkillUpgradeView` | 스킬 포인트로 스킬 레벨업("1 포인트로 강화") | 같은 파일 |
| 도감 | `FrontendCodexView` | 얻어 본 아이템 기록. 탭: 아티팩트·스펠(짱셈스펠 구분선)·권능·장애물(함정 구분선). 장애물은 한 번이라도 부순 것만, 함정은 처음부터 모두 보임 | `FrontendCodexView.cs`, `CodexObstacleCatalog.cs` |
| 비밀 구덩이 | `SecretPit` | 장애물을 부순 자리에 생기는 비밀방 입구. 화면 이름(도감 드롭 문구 등)은 "비밀 구덩이"(사용자 확인 2026-12-16) | `CodexObstacleDrops.SecretPitName` |
| 도움말 | `FrontendHelpView`, `HelpCatalog` | 탭: 조작·기본 공격·스킬·스펠·권능·아티팩트·체력·재화·폭탄·방과 지도·장애물 | `Help0Setup.DefaultTopics()` |
| 크레딧 | `FrontendCreditsView` | | 같은 파일 |
| 일시정지 (Esc) | `GamePauseArtifactView` | 게임 재개·설정·홈으로 나가기·처음부터 다시하기. 현재 시드·상세 스탯·찾은 아티팩트 | `game/Assets/Editor/InGamePresentationSetup.cs`, `Week13Hud7BSetup.cs` |
| 모험 끝내기 | `PendingRunAction` | 결과 보상 없이 홈으로 | `GamePauseArtifactView.cs` |
| GAME OVER → 결과 보기 | `Week25Ux0Setup` | 사망 연출 뒤 결과 화면으로 | `game/Assets/Editor/Week25Ux0Setup.cs` |
| 결과 화면 | `FrontendRunResultView` | n층 도달, 적 n마리 처치, 경험치, 스킬 포인트. 다시 도전·홈으로 | `FrontendRunResultView.cs`, `RunResultStageView.cs` |
| 오프라인 기록 | `OfflineSaveStatus` | "오프라인 기록 · 서버에 연결되면 저장돼요" | `Menu2HomeSetup.cs` |

전적 사이트: 상단 탭 홈·전적·랭킹·통계·피드백·공지사항, 다운로드·크레딧 링크(`web/src/components/site-header.tsx`,
`site-footer.tsx`). 통계 화면의 "아이템" 구역은 도감처럼 아티팩트·스펠(짱셈스펠 포함)·권능 탭으로 나뉜다
(`web/src/app/statistics/statistics-dashboard.tsx`, 분류는 ID 접두사 `itemKind`).
랭킹 화면 위쪽의 난이도 버튼 버터·기본·칸나로 난이도별 랭킹을 본다. 처음엔 기본이 골라져 있다(42번 D9, Diff-3,
`web/src/app/rankings/rankings-dashboard.tsx`). 전적 목록은 캐릭터 이름 옆에, 모험 상세는 결과 태그 옆에 "난이도 칸나"처럼
난이도를 보인다. 난이도 도입 전 모험은 기본이다. 통계 화면은 난이도를 나누지 않는다.
