# 개발 생산성·검증 인프라 계획

> 기준일: 2026-08-25
>
> 성격: 게임 기능 로드맵과 병행하는 개발 지원 트랙
>
> 원칙: MVP 기능 구현을 막는 선행 프로젝트로 만들지 않고, 반복 비용이나 검증 위험을 실제로 줄일 때 도입한다.

---

## 1. 이 문서의 역할

이 문서는 1~6주차 개발에서 확인된 반복 작업을 자동화하고, Unity → Backend → Web 사이의 검증 누락을 줄이기 위한 도구 계획을 관리한다.

- 게임 기능의 범위와 완료 조건은 [개발 로드맵](./02-roadmap.md), [둘째 달 실행 로드맵](../done/10-second-month-plan.md), [스킬 & 메타 시스템 계획](../../reference/12-skill-system-plan.md)을 따른다.
- 이 문서는 개발 방법을 지원하는 도구의 착수 조건, 산출물과 완료 조건을 정의한다.
- 구현된 도구의 실제 실행 방법은 [개발 환경 설정 가이드](../../reference/05-development-setup.md)에 기록한다.
- 실제로 생성된 디렉터리와 책임은 [Project Structure](../../reference/08-project-structure.md)에 반영한다.

## 2. 운영 원칙

1. 같은 수동 절차가 두 번 이상 반복되거나, 누락 시 데이터 손상·회귀 위험이 있을 때 자동화를 검토한다.
2. 게임 기능과 함께 검증 가능한 작은 도구부터 만들고 범용 프레임워크를 미리 설계하지 않는다.
3. 개발 도구 작업은 현재 기능의 완료를 직접 돕는 범위로 제한한다.
4. 도구가 검출한 오류는 재현 방법과 실패 원인을 사람이 확인할 수 있게 출력한다.
5. 텍스트 입력과 출력은 UTF-8을 명시하고 Secret이나 개인 식별 정보를 로그에 남기지 않는다.
6. 구현되지 않은 도구의 디렉터리, 명령 또는 API를 확정된 사용법처럼 문서화하지 않는다.

## 3. 전체 순서와 상태

| 단계 | 항목 | 상태 | 권장 시점 | MVP 선행 조건 |
|---|---|---|---|---|
| T0 | 저장소 전용 기능 개발 스킬 | 구성 완료·적용 검증 예정 | 7주차 시작 전 | 아니오 |
| T1 | 루트 `AGENTS.md` 개발 규칙 | 완료 | 7주차 시작 전 | 아니오 |
| T2 | Unity 콘텐츠 생성기와 검증기 정리 | 완료 — Phase E-2 Setup 재실행 및 검증기 통과, 2026-08-26 | 7주차 방·몬스터 구현과 병행 | 아니오 |
| T3 | Unity ↔ Backend 계약 검사 | 예정 | 아이템 등급·메타 데이터 계약 확장 전 | 관련 계약 확장에는 권장 |
| T4 | 플레이테스트 텔레메트리 | 예정 | 전투·방 이벤트 안정 후, 8주차 밸런싱 전 | 밸런싱에는 권장 |
| T5 | Unity MCP | 조건부 | 수동 Editor 조작이 측정 가능한 병목이 된 뒤 | 아니오 |
| T6 | Web UI 상태 테스트 | 완료 — Vitest·Testing Library 6개 테스트 통과, 2026-09-04 | 12주차 통계·랭킹 마감 | 아니오 |
| T7 | 방 Layout 대량 제작 도구(맵 에디터) | 1단계(포맷·임포터·종류 고정 장애물·상자 칸·시범 방 11개) 자동 검증 완료, 2026-10-10. 3단계(함정 글자 8개·함정 방 3개) 자동 검증 완료, 2026-10-12. 화면 확인과 2·4단계는 남음 ([아래 절](#방-layout-대량-제작-도구-제안-2026-10-07)) | 방 종류 확장을 콘텐츠 범위에 넣을 때 | 아니오 |
| T8 | 사이트 아이템 아이콘 내보내기·누락 검사 | 완료 — 스크립트 `--check` 94/94, Backend 아이콘 테스트 통과, 2026-12-11 (05번 §11.6) | 아이템을 추가할 때마다 | 아니오 |

## 4. T0 — 저장소 전용 기능 개발 스킬

### 목적

계획 확인 → 영향 범위 조사 → 구현 → 검증 → 체크리스트 갱신 절차를 기능마다 일관되게 반복한다.

### 산출물

- `.agents/skills/trickal-feature-cycle/SKILL.md`

### 검증·출하 보조 스킬 (2026-10-05)

- `.agents/skills/ship/SKILL.md`: 요청된 단계까지 검증·커밋·푸시·PR 처리.
- `.agents/skills/pre-commit-check/SKILL.md`: 커밋 범위의 파일 무결성·계약·테스트 근거 확인.
- `.agents/skills/contract-drift-check/SKILL.md`: 현재 Backend 카탈로그·seed와 Unity·Web 계약 조사.
- `.agents/skills/unity-verification-runner/SKILL.md`: 현재 Editor 검증기 검색·배치 실행·수동 확인 안내.
- 상태: Codex용 절차 구성과 4개 스킬의 이름·frontmatter·참조 경로, 관련 8개 파일의 strict UTF-8 및 diff 공백 검사 통과. 실제 기능의 커밋·PR 및 Unity 배치에 적용하는 운영 검증은 예정.
- 계약 검사 스킬은 조사 절차이며 T3의 독립 자동 검사 도구 완료를 의미하지 않는다.
- Claude 스킬·훅은 유지하며, Codex의 main 보호는 브랜치·푸시 대상 직접 확인 절차로 명시한다.

### 완료 조건

- [x] 저장소에서 자동 발견 가능한 위치에 스킬이 존재한다.
- [x] Unity, Backend, Web 영향 확인과 검증 절차가 포함된다.
- [x] 검증된 항목만 계획서에서 완료 처리하도록 규정한다.
- [ ] 7주차 기능 하나에 실제 적용한 뒤 누락된 규칙을 회고한다.

## 5. T1 — 루트 AGENTS.md 개발 규칙

### 목적

특정 기능과 관계없이 모든 작업에서 지켜야 하는 저장소 불변 규칙을 짧게 유지한다.

### 포함 범위

- UTF-8
- 기존 사용자 변경 보존
- 계획 문서와 의존성 우선순위
- 안정 ID와 계층 간 계약 확인
- Unity Editor Setup과 `.meta` 안전성
- 검증 전 체크리스트 완료 금지

### 제외 범위

- 특정 주차의 세부 구현 절차
- 몬스터·아이템의 밸런스 값
- 텔레메트리 이벤트 전체 스키마
- 아직 만들지 않은 MCP 도구 명세

### 완료 조건

- [x] 저장소 루트에 `AGENTS.md`가 존재한다.
- [x] 장기 불변 규칙과 기능별 워크플로가 구분되어 있다.

## 6. T2 — Unity 콘텐츠 생성기와 검증기 정리

### 목적

기존 `Week3~6*Setup.cs`와 `Week6ItemVerification.cs`에서 반복되는 Scene, Prefab, ScriptableObject 구성과 불변조건 검사를 재사용 가능한 단위로 정리한다.

### 구현 원칙

- 7주차 방 또는 몬스터 기능을 구현하면서 필요한 공통 부분만 추출한다.
- 런타임 게임 규칙은 Editor 코드로 이동하지 않는다.
- Setup은 재실행해도 중복 생성되지 않아야 한다.
- 누락된 Prefab, Component, ID와 직렬화 참조는 명시적인 오류로 보고한다.
- Unity Test Framework로 안정적으로 검증할 수 있는 로직은 Editor 메뉴 검증보다 테스트를 우선한다.

### 후보 산출물

13주차 추가 도구(2026-09-07): `Week13FrontendSetup`, `Week13FrontendVerification`과 Play Mode 배치 검증기를 구현했다. Frontend 단독 구성, Setup 재실행·GUID 유지, 전투 Scene 보존, 잘못된 참조·중복·전투 오브젝트 거부, 해상도별 TMP 경계와 미리보기 출력을 담당한다. 실행 방법과 수동 확인 항목은 [개발 환경 설정 §17](../../reference/05-development-setup.md)에 기록한다. 실제 검증 결과는 [13주차 기록](../done/15-fourth-month-plan.md)의 Frontend 기반 구현 항목에 남긴다.

13주차 추가 도구(2026-09-08): 닉네임 등록과 재실행 흐름을 반복 검증하기 위한 로컬 프로필
초기화 도구를 추가했다. Editor 메뉴와 Development Build의 Frontend 전용 버튼을 제공하며,
`userId`와 닉네임만 삭제하고 멱등 재등록에 필요한 `clientProfileId`와 다른 로컬 설정은 보존한다.
정식 빌드에는 런타임 초기화 버튼을 포함하지 않는다.

20주차 추가 도구(2026-10-01): Special-3 수동 확인에서 비밀방 위치와 폭탄·구덩이 드롭이 플레이 중
보이지 않아, Game Scene에 개발용 패널(`DevelopmentGamePanel`, `F1`)을 추가했다. Editor와 Development
Build에서만 자동 생성되고 정식 빌드에는 포함하지 않는다. 1단계 범위는 seed 지정 재시작(1층 비밀방 seed 찾기),
폭탄·열쇠·엘리프 지급, HP·SP 회복, 무적 토글, 현재 웨이브 처치, 비밀방·숨김 통로 미니맵 표시와 벽 강조,
다음 장애물 구덩이 드롭 고정, 비밀방·인접 방 이동이다. 모든 조작은 자원 지갑·Health·방 사망 처리·방 이동의
기존 경로를 거쳐 저장·중복 지급 규칙을 우회하지 않는다. 적·장애물 배치 같은 2단계 도구는 방 상태 저장과
Layout 검증을 우회하므로 Game Scene이 아닌 별도 테스트 씬(아이템 테스트 룸 방식)에서 진행한다(사용자 결정).
- [x] 1단계 개발 패널 훅 자동 검증 (`Week20DevPanelVerification.Verify`, 2026-10-01; 패널 UI 조작은 수동 확인 대기)
- [x] 21주차 Spell-0(2026-10-02): `— Spell slot —` 섹션 추가. 보유 아이템·명상 남은 시간 표시와 일회용 아이템 `Drop` 버튼(Editor 전용, 보조 Run 표시). 픽업은 일반 슬롯 획득 경로로 줍는다. 패널 회귀 `Week20DevPanelVerification.Verify` 통과, 버튼 조작은 수동 확인 대기
- [x] 21주차 Spell-1(2026-10-02): `— Spell slot —` 보유 표시 줄에 저놈 잡아라 활성 시 `Room ATK +N%` 추가. `Drop` 목록은 일회용 에셋을 자동 수집하므로 새 버튼 코드는 없다. 패널 회귀 `Week20DevPanelVerification.Verify` 통과, 표시 확인은 수동 확인 대기
- [x] 21주차 Spell-3(2026-10-02): 보유 표시 줄에 막판 스퍼트 활성 시 `Room ASPD +N% MS +N%` 추가(저놈 잡아라 `Room ATK`와 별도 표시). Spell-2 그건 내 잔상은 `Drop` 자동 수집만 사용하며 패널 코드 변경 없음. 패널 회귀 `Week20DevPanelVerification.Verify` 통과, 표시 확인은 수동 확인 대기
- [x] 22주차 Chest-1(2026-10-03): `— Chest —` 섹션에 `Chest Normal`·`Chest Golden`·`Chest Diamond` 버튼 추가. 현재 방의 안전 위치에 `dev-chest-NN` 상자를 실제 상자 경로(방 상태 기록·1회 개봉·층 이탈 소멸)로 놓고 보조 Run으로 표시한다. 패널 회귀 `Week20DevPanelVerification.Verify`와 생성 경로 `Week22Chest1Verification` 통과, 버튼 조작은 수동 확인 대기
- [x] 22주차 Flight-0(2026-10-03): `— Chest —` 아래 `Golden exclusive` 줄에 비행 여부 표시와 황금 전용 아티팩트 `Drop` 버튼 추가(보조 Run, 일반 `ItemPickup` 획득 경로). Chest-2 전까지 가짜 날개를 얻는 유일한 경로다. 패널 회귀 `Week20DevPanelVerification.Verify`와 획득 경로 `Week22Flight0Verification` 통과, 버튼 조작은 수동 확인 대기
- [x] 23주차 Obstacle-5(2026-10-06): `— Obstacle —` 섹션 추가. 현재 방에서 플레이어와 가장 가까운 부서지지 않은 후보 슬롯의 ID·종류를 표시하고 `Make <종류>` 버튼으로 특수 장애물 표의 종류로 바꾼다(보조 Run, 방을 재구성하면 seed의 종류로 돌아간다). 패널 회귀 `Week20DevPanelVerification.Verify`와 종류 동작 `Week23Obstacle5Verification` 통과, 버튼 조작은 수동 확인 대기. Obstacle-6의 폭발 상자·랜덤박스·수집품 상자도 같은 표에 있어 버튼이 자동으로 늘어난다(패널 코드 변경 없음)
- [x] 23주차 Enemy-6(2026-10-06): `— Obstacle —`에 `Next broken random box releases enemies` 토글 추가. 켜면 적을 내보낼 수 있는 종류(셰이디의 랜덤박스)의 다음 파괴가 seed 결과 대신 쥬비 5마리를 내보내고 한 번 쓰면 꺼진다(보조 Run). 패널 회귀 `Week20DevPanelVerification.Verify`는 Enemy-6 회귀 배치에 포함, 토글 조작은 수동 확인 대기
- [x] 23주차 Passive-1(2026-10-06): `— Artifact —` 섹션 추가. `Show artifact drops (N)`을 켜면 활성 아티팩트 에셋 전체(황금 전용 제외, Editor 전용 자동 수집)의 `Drop <이름> (보유/최대)` 버튼이 나오고, 일반 `ItemPickup` 획득 경로로 줍는다(보조 Run). 새 아티팩트는 패널 코드 변경 없이 목록에 나온다. 앞으로 아티팩트·스펠 구현 조각은 개발 패널 획득 경로를 함께 넣는다(`AGENTS.md`). 패널 회귀 `Week20DevPanelVerification.Verify` 통과, 버튼 조작은 수동 확인 대기
- [x] 23주차 Obstacle-7(2026-10-06): `— Obstacle —` 맨 위에 `Hold a burn artifact (trees catch fire)` 토글과 `Nearest tree <ID>: n/4 hits [BURNING]   burned this Run N` 줄 추가. 화상 아티팩트가 아직 없어 토글이 보유를 대신한다(보조 Run, `PlayerStats.DevelopmentForceBurnSource`). 화상 아티팩트가 구현되면 `— Artifact —`의 `Drop`으로 얻어 같은 줄로 확인한다. 패널 회귀 `Week20DevPanelVerification.Verify`(플래그 기본값 꺼짐)와 `Week23Obstacle7Verification` 통과, 토글 조작은 수동 확인 대기
- [ ] 2단계: 적·장애물 배치 전용 테스트 씬

- 공통 Editor 구성 유틸리티
- 방·몬스터 콘텐츠 Setup
- 콘텐츠 참조 및 상태 불변조건 검증기
- 필요 시 Edit Mode 또는 Play Mode 테스트

후보 이름과 디렉터리는 첫 실제 사용 사례를 구현하면서 확정한다.

### 완료 조건

- [x] 7주차 콘텐츠 하나가 정리된 생성 경로를 실제로 사용한다. (Phase E-2 원거리 몬스터)
- [x] 같은 Setup을 두 번 실행해도 중복 오브젝트나 에셋이 생성되지 않는다. (사용자 Unity 확인, 2026-08-26)
- [x] 필수 참조 누락과 잘못된 설정을 검증기가 실패로 보고한다. (`RangedEnemy.prefab` 누락·잘못된 픽스처 실패 확인 후 최종 통과)
- [x] 수동으로만 확인 가능한 항목과 자동 검증 항목이 구분되어 있다. (`Scripts/README.md`의 Setup·검증기·Play Mode 절차)
- [x] Phase F 방 정의 Setup 재실행과 결정적 그래프의 seed·ID·연결·중복·누락 불변조건을 전용 검증기로 확인한다. (`Verify Phase F-1 Random Room Graph`, 2026-08-28)
- [x] Phase F 생성 그래프 바인딩 Setup 재실행과 방 정의·몬스터·보상 활성화·출입구·멱등성 불변조건을 전용 검증기로 확인한다. (`Verify Phase F-2 Generated Room Graph Binding`, 2026-08-28)
- [x] 랜덤 층과 Backend 저장에서 분리된 아이템 테스트 씬에서 시작 스택·적 Prefab·좌표를 설정하고 Play 중 아이템 추가·적 재배치를 반복할 수 있다. (`Open or Create Item Test Room`, `Verify Item Test Room` Edit Mode·Play Mode 통과, 2026-09-01)

### 중단 기준

공통화 대상이 한 곳에서만 사용되거나 기능 구현보다 추상화 비용이 크면 해당 기능에 필요한 검증만 추가하고 범용화는 연기한다.

## 7. T3 — Unity ↔ Backend 계약 검사

### 목적

Unity Asset과 Backend 데이터·DTO가 서로 다른 ID 또는 enum·필드 계약을 사용하는 문제를 실행 전에 찾는다.

### 1차 검사 범위

- Unity `ItemDefinition.itemId`와 Backend Item seed ID 집합
- Character ID 집합
- `COMMON / UNCOMMON / RARE / EPIC` 등급 값
- 중복 ID, 빈 ID와 허용되지 않은 ID 형식

### 후속 검사 범위

- Unity Run DTO와 Backend Run 생성 DTO의 필수 필드
- `clientRunId` 멱등성 계약
- 획득 순서, 획득 시각과 사망 원인 규칙

### 구현 원칙

- 읽기 전용 검사로 시작한다. 불일치를 자동 수정하지 않는다.
- 사람이 읽을 수 있는 차이와 실패 종료 코드를 함께 제공한다.
- 문서의 예시 문자열이 아니라 실제 Unity Asset과 Backend seed·코드를 비교한다.
- 로컬과 CI에서 같은 결과가 나오도록 Unity Library나 개인 환경에 의존하지 않는다.

### 완료 조건

- [ ] 정상 계약에서 종료 코드 0을 반환한다.
- [ ] 누락, 중복 또는 불일치 ID를 재현했을 때 실패한다.
- [ ] 오류가 발생한 계층과 값을 출력한다.
- [ ] 실행 명령이 `docs/reference/05-development-setup.md`에 기록된다.

## 8. T4 — 플레이테스트 텔레메트리

### 목적

8주차 밸런스를 감으로만 조정하지 않도록 Run과 전투 이벤트를 로컬 파일로 수집하고 비교 가능한 형태로 만든다.

### 도입 순서

1. 공통 피해·처치 이벤트와 방 전환 이벤트를 먼저 안정화한다.
2. 이벤트 이름, 공통 필드와 `schemaVersion`을 정의한다.
3. 개발 빌드 또는 Editor에서 로컬 JSONL 같은 append-only 형식으로 기록한다.
4. 한 Run 요약을 생성하고 여러 Run의 지표를 비교한다.
5. 필요할 때 CSV 변환이나 시각화를 추가한다.

### 최소 이벤트 후보

- Run 시작·종료
- 방 진입·클리어
- 적 생성·처치
- 플레이어 피격·사망
- 아이템 획득
- SP 획득·사용
- 저학년·고학년 스킬 사용과 피해

### 최소 공통 필드 후보

- `schemaVersion`
- 개발용 Run 식별자
- 이벤트 종류
- Run 시작 후 경과 시간
- 현재 층과 방
- 관련 Character, Item, Enemy ID
- 피해량, 회복량 또는 상태 변화 값

최종 스키마는 공통 전투 이벤트 구현 후 확정한다.

### 완료 조건

- [ ] 한 번의 전체 Run이 중단 없이 기록된다.
- [ ] 연속 두 Run의 데이터가 섞이지 않는다.
- [ ] 로그 파싱 실패 없이 Run별 핵심 지표를 계산할 수 있다.
- [ ] 로깅 실패가 게임 진행을 멈추지 않는다.
- [ ] Secret과 불필요한 개인 식별 정보를 기록하지 않는다.
- [ ] Release에서 비활성화하거나 명시적으로 제어할 수 있다.

## 9. T5 — Unity MCP

### 목적

Codex가 Unity Editor의 실제 상태를 의미 단위로 조회하고 검증 루프를 실행할 수 있게 한다.

### 착수 조건

다음 조건을 모두 만족할 때 별도 구현 계획을 확정한다.

- [ ] 코드 수정 후 Unity Editor 수동 검증이 기능마다 반복된다.
- [ ] Editor 실행, 메뉴 호출, Console 확인 또는 Game View 캡처가 한 사이클에서 10~15분 이상의 병목이 된다.
- [ ] 필요한 도구가 최소 3개 이상 실제 반복 사례로 확정된다.
- [ ] Editor Script, Unity Test Runner 또는 CLI batch mode만으로 충분히 해결되지 않는다.

### 초기 도구 후보

- Console 로그와 컴파일 오류 조회
- Edit Mode·Play Mode 테스트 실행
- Scene 열기
- Play Mode 시작·중지
- GameObject와 직렬화 필드 조회
- Game View 캡처

### 안전 원칙

- 로컬 Editor와 저장소 범위로 접근을 제한한다.
- 임의 Shell 실행 도구를 제공하지 않는다.
- 읽기 도구를 먼저 만들고 Scene 저장이나 Asset 변경은 별도 명시적 도구로 분리한다.
- Play Mode 시작·중지와 저장처럼 상태를 바꾸는 호출은 결과와 실패 상태를 명확히 반환한다.

### 완료 조건

- [ ] 착수 조건을 실제 작업 기록으로 확인한다.
- [ ] 최소 도구 집합과 권한 경계를 별도 설계한다.
- [ ] 대표적인 코드 수정 → Unity 검증 사이클 한 건을 자동화한다.
- [ ] 수동 방식보다 반복 시간 또는 누락 위험이 줄었음을 확인한다.

## 10. T6 — Web UI 상태 테스트

### 목적

실제 Database를 비우거나 API를 임의로 고장 내지 않고 통계·랭킹 화면의 빈 데이터, 전체·부분
오류, 로딩과 다시 시도 복구를 반복 검증한다.

### 구현 범위

- Vitest와 Testing Library의 `jsdom` 환경
- 통계의 0 요약과 캐릭터·아티팩트·층 빈 상태
- 통계·랭킹의 일부 API 실패와 정상 섹션 유지
- 전체 API 실패 후 로딩 표시와 다시 시도 성공
- 일부 데이터와 긴 캐릭터·아티팩트·닉네임 표시

### 완료 조건

- [x] 실제 Database를 변경하지 않는 고정 입력을 사용한다. (컴포넌트 초기 상태와 API mock, 2026-09-04)
- [x] 빈 데이터와 전체·부분 오류를 구분해 검증한다. (Web UI 테스트 6개 통과, 2026-09-04)
- [x] 다시 시도 중 로딩과 성공 복구를 검증한다. (통계·랭킹 복구 테스트, 2026-09-04)
- [x] `pnpm test`, `pnpm lint`, `pnpm build`가 통과한다. (2026-09-04)

## 11. 실행 순서

```text
7주차 기능 구현에 trickal-feature-cycle 적용
  → 방·몬스터 작업 중 Unity 생성기/검증기 정리
  → 아이템 등급·메타 계약 확장 전 계약 검사
  → 공통 전투·방 이벤트 안정 후 텔레메트리
  → 8주차 반복 플레이 데이터로 밸런스 조정
  → 12주차 통계·랭킹 빈 상태와 오류 복구를 Web UI 테스트로 고정
  → Unity 수동 검증이 병목일 때만 MCP 착수
```

## 12. 다음 점검 시점

### Boss-2 즉시 전투 테스트룸 — 2026-09-19

2층까지 진행하는 반복 비용을 줄이기 위해 `Boss2TestRoomSetup` 메뉴를 추가했다. 최초 메뉴 실행 시
ItemTestScene에서 독립된 Boss2TestScene을 생성하며, Play 시작 시 새마음금고 한 마리와 기본 플레이어로
즉시 전투한다. 체력 초기화·적 재생성 버튼은 기존 테스트룸 기능을 재사용한다. 일반 게임의 시작 흐름과
빌드 Scene 목록은 변경하지 않는다. 구성·생성 검증 메뉴를 제공하며 현재 열린 Unity의 프로젝트 잠금으로
배치 검증은 미실행 상태다. 실행 방법은 `docs/reference/05-development-setup.md`의 Boss-2 즉시 전투 항목을 따른다.

### Unity 검증기 정리 후보 — 2026-09-29

- Play-1(2026-10-01): 개발용 층별 실시간 측정·종료 기록·보조 도구 사용 표시와 `F1` 기록 복사를 추가했다.
  `Week20Play1Verification.VerifyBatch`는 시간 누적·종료 후 동결과 현재 Room-8·자원·장애물·특수방·보상
  검증을 Scene별로 분리 실행하며 수동 seed 후보를 출력한다. 실제 전체 Run 자동 플레이는 후속 후보로
  유지한다. Unity 배치 검증 통과·종료 코드 0을 확인했다. 측정·회귀 검증만으로 Play-1을 완료 처리하지 않는다.

- Floor-1(2026-10-01): `Week20Floor1Verification`에 층별 규모 검증과 관련 회귀를 묶는
  `VerifyWithRegressionsBatch`를 추가했다. Room-0의 이전 seed 해시는 활성 층별 설정을 잠시 분리한
  이전 생성 경로에서 확인하고 원래 설정을 복원한다. Special-4의 상점 추가 전후 동일성도 이전 생성
  경로에서 검사하며, Floor-1에서는 총 방 수 예약 때문에 상점 유무에 따라 일반 방 수가 달라진다.
  Difficulty-1 검증의 거리 계산은 숨김 통로를 제외하도록 현재 계약에 맞췄다. 전체 구형 검증기 정리는
  별도 후보로 유지하며 이 회귀 묶음이 전체 검증기 실행을 대체하지 않는다.

`game/Assets/Editor`에 `*Verification.cs`가 96개 쌓였다. 개수 자체는 빌드·런타임 비용이 없어 문제가 아니지만,
원래 실패하는 검증이 섞이면 새 회귀를 놓치고, 예전 Setup을 다시 실행하면 최신 카탈로그를 되돌린다.
아래는 전체 배치를 돌리지 않은 **정적 1차 분류**이며, 실제 정리 전에 전체 실행으로 확인한다.

| 분류 | 대상 | 근거 | 후속 조치 후보 |
| ---- | ---- | ---- | -------------- |
| 실패 확인 | Week14 Room-7 | 카탈로그에 `pillar-crossfire` Encounter가 없어 조회 실패 (2026-09-29 실행) | Encounter 포함 여부 결정 후 검증 갱신 |
| 실패 확인 | Week15 Enemy-0·2·3·5 | 프리팹·추적 기본값 변경으로 실패 (Obstacle-0 작업 중 확인) | 현재 값 기준으로 기대값 갱신 또는 폐기 |
| 갱신·실행 통과 | Week14 Room-8 | 예전 6~8방·폐기된 pillar-crossfire·스폰 2개 고정 기대값 | Floor-1 층별 총 방 수·현재 Encounter 네 패턴·실제 두 번째 웨이브 규모로 갱신, Play-1 준비 배치에서 통과 (2026-10-01) |
| 오래된 가정 | Week14 Encounter-1·2 | Encounter 수 `== 3` 고정 | 필수 현재 ID 포함 조건으로 갱신 검토 |
| 오래된 가정 | Week14 Encounter-3 | 웨이브·스폰 수 고정 기대값 | 실행해 확인 |
| 최신 계약 | Week16~18 (Artifact·Content·Item·Reward·Spell·Test, Resource-0·1·3, Obstacle-0·1·2·3), Hp1~5 | 이번 달 작업에서 통과 | 유지 |
| 확인 필요 | Week6~8, Phase G·H, Week13 Frontend·HUD·Setting·Flow, Week14 Room-0~6·Artwork, Week15 Boss·Enemy-1·4·RoleColor, ItemTestRoom, ErpinWalkAnimation | 최근 실행 기록 없음. Week7·8 초기 방·층 검증은 이후 Room·Encounter 계약이 대체했을 가능성이 높음 | 전체 실행 후 유지·갱신·폐기 결정 |

카탈로그를 통째로 다시 쓰는 Setup(`ConfigureTemplates`·`ConfigureEncounters`·Roster 호출):
Week14 Encounter-1·2·3, Room-4·6·7, Week15 Enemy-5, Week18 Obstacle-2. 이 중 Room-6·7과 Obstacle-2는 기존 등록을
보존하고 버전을 낮추지 않게 수정됐다(2026-09-29). 나머지는 재실행하면 이후 콘텐츠가 빠질 수 있으므로
기존 등록 보존으로 고치거나 `[MenuItem]`을 제거해 실수 실행을 막는다.

정리 시점 후보: Obstacle-3 전후 또는 20주차 Floor-1·Play-1 전. 유효한 검증만 한 번에 돌리고 통과/실패 목록을
출력하는 회귀 실행기 배치 메서드를 함께 검토한다.

- T2: 첫 7주차 방 또는 몬스터 콘텐츠 구현 직후
- T3: 아이템 등급이나 `clientRunId` 계약 구현 직전
- T4: 8주차 반복 플레이 테스트 시작 전
- T5: 8주차 회고 또는 Unity 수동 검증 시간이 누적될 때

각 점검에서는 도구를 만들었는지가 아니라 실제 개발 시간, 누락 위험 또는 재현성이 개선됐는지를 기준으로 다음 투자를 결정한다.

## 요정마을 Artwork 적용 도구 (2026-10-01)

사용자가 제공한 네 장의 타일·벽·문 이미지를 기존 방 계약에 맞춰 적용하는 Editor Setup과 검증기를 추가한다.
`FairyVillageArtworkSetup`은 모든 RoomPrefab의 시각 구성만 갱신한다. 2026-10-02 사용자 미감 피드백에 따라
공통 전경을 분리한 연결 구간으로 교체하며, 문·모서리 비율을 보존하고 긴 벽·잔디 구간을 함께 늘린다.
바닥의 반복·반전 배치를 제거하고, 방향별 문과 봉인 벽을 같은 좌표의 상태 에셋으로 구성한다.
`FairyVillageArtworkVerification`은 두 번 적용하여 중복·참조 변동과 Collider·GUID 변경을 검사하고 문 상태를 검증한다.
별도 렌더 진입점은 시각 검토용 PNG를 만든다. 세부 범위와 수동 확인은
[22-fairy-village-artwork.md](../../reference/22-fairy-village-artwork.md), 실행 메뉴는
[05-development-setup.md](../../reference/05-development-setup.md)를 따른다. 기존 콘텐츠 Setup 이후에는 Artwork 적용을 다시 실행한다.

## 일반 적 공격 Artwork 도구 (2026-10-04)

`EnemyAttackAnimationSetup`은 일반 적 4종의 준비·공격·회복 포즈와 고혈당 요정의 파 투사체를
프리팹에 연결한다. 반복 적용하며 기존 GUID와 전투 수치를 유지한다. 원본 일치 조건과 보스 경계
제거로 소환 졸개/보스가 일반 적 공격 그림을 상속하는 것을 막는다.
`EnemyAttackAnimationVerification`은 실제 전투 단계와 이동 표시의 우선순위, 물리 Transform·Collider
고정, 넉백/비활성화 복원, 졸개 제외와 실제 발사 경로의 파 Sprite·색상·방향·속도·판정 크기를 검사한다.
`ExportPreview`는 네 단계의 Unity 렌더를 `game/Logs/EnemyAttackPreview/`에 저장한다.
메뉴와 Play 확인 항목은 [개발 환경](../../reference/05-development-setup.md)의 일반 적 공격 모션을 따른다.

## 적·보스 이동 Artwork 도구 (2026-10-03)

`EnemyMovementAnimationSetup`과 `BossMovementAnimationSetup`은 기존 프리팹의 표시용 컴포넌트와
프레임·분리 레이어만 구성한다. 각각의 Verification은 반복 적용·GUID·물리 판정 보존·정지와 공격 억제·
재활성화를 검사한다. 보스 검증은 실제 새마음금고 점프의 바닥 보물 고정·착지 반동과 Boss-0~3 회귀도
확인한다. 두 렌더 진입점으로 Unity에서 주기별 PNG를 내보낸다. 자동 검증과 렌더는 통과했으며 실제
Play Mode 가독성 확인은 남아 있다. 실행 메뉴와 배치는 [개발 환경 안내](../../reference/05-development-setup.md),
범위와 체크리스트는 [요정왕국 적·보스 계획](../done/18-fairy-kingdom-enemy-boss-plan.md)을 따른다.

2026-10-04 일반 적 도구에 크레용사용 소환 졸개 4종의 전용 걷기 에셋 적용과 공통 검증을 추가했다.
별도 미리보기 메뉴로 네 포즈 주기의 Unity PNG를 생성하며, 기존 보스 소환 회귀와 함께 통과했다.

2026-10-05 `EnemyAttackAnimationSetup.SetupMinions`에 졸개 4종의 전용 공격 포즈와 화살·마법탄 연결을
추가했다. 일반 적 Setup도 함께 구성한다. 검증 대상은 8종이며 졸개 고유 그림과 실제 발사 경로를
검사한다. `Export Crayon Minion Attack Preview`는 반복 구성·전투·보스 소환 회귀와 4단계 렌더를 수행한다.
실행 메뉴와 Play 확인은 [개발 환경](../../reference/05-development-setup.md)의 졸개 공격 항목을 따른다.
2026-10-05 `ErpinProjectileArtworkSetup`을 추가했다. 기존 기본공격·저학년 프리팹의 GUID와 전투
설정을 유지하면서 Sprite·tint·표시 크기와 기본공격의 축소된 충돌 배율을 구성한다. 반복 구성 뒤
실제 SpriteRenderer 크기와 CircleCollider 크기, 공통 판정·저학년·분열탄·사거리 회귀를 검사한다.
실행 메뉴는 [개발 환경](../../reference/05-development-setup.md)의 에르핀 구체 항목을 따른다.
2026-10-05 `ErpinHighGradeArtworkSetup`은 Resources의 돌격·충돌 8포즈를 반복 가져오고
실제 `PlayerActionState` 단계에 따른 포즈 선택·좌우 전환·일시정지·회복·비활성화 복원과
본체/히트박스 보존을 검사한다. 배치는 기존 걷기·고학년·저학년 회귀를 포함한다.
고학년 테스트의 층 진입 보호창과 합성 시간 취소 검사를 분리했다. 실행 메뉴는
[개발 환경](../../reference/05-development-setup.md)의 에르핀 고학년 모션 항목을 따른다.

## 검수한 공통 전투 이펙트 검증 (2026-10-06)

`ReviewedCombatEffectsVerification`은 Resources 이미지·프레임 경계·셰이더, 실제 HP/SP 회복 이벤트,
보스 피격 표시의 원본 색상 보존과 비활성화 복원, 점프 착지 그림자 및 취소 시 제거를 검사한다.
`VerifyWithRegressionsBatch`는 저학년 스킬·크레용사용 공격·보스 및 일반 적 이동 검사도 실행한다.
Unity 6000.3.22f1 배치 종료 코드 0과 성공 로그를 확인했다. Play 화면 검수는 남아 있다.
선택 에셋과 적용 범위는 [이펙트 기록](../../art-prompts/reviewed-combat-effects.md),
실행 메뉴와 수동 확인은 [개발 환경](../../reference/05-development-setup.md)을 따른다.

## 방 Layout 대량 제작 도구 제안 (2026-10-07)

상태: **1단계 구현·자동 검증 완료(2026-10-10)**. 포맷과 임포터의 사용법은 [개발 환경](../../reference/05-development-setup.md)의
"T7 방 Layout 임포터"에 있다. **3단계 함정 글자도 구현·자동 검증 완료(2026-10-12, Trap-1)**이며 결과는 맨 아래
"3단계 구현"에 있다. 실제 화면 확인, 방별 적 구성(2단계), 에디터 창(4단계)은 남아 있다.
아래 "사용자가 원하는 것"부터 "착수 전에 정할 것"까지는 착수 전 기록이고, 정해진 결과는 맨 아래 "1단계 구현"에 있다.

### 사용자가 원하는 것 (2026-10-07)

- 장애물·구덩이 같은 방 안 배치를 여러 종류로 만들고 싶다.
- 이 게임에도 맵 에디터 같은 도구를 둘 수 있는지 확인하고 싶다.
- 작업 방식은 **에이전트가 맵을 한꺼번에 많이 만들고, 사용자가 그중에서 고르고 손보는 것**이다. 이렇게 하면 맵 종류를
  빠르게 늘릴 수 있다고 본다.
- 지금 바로 만들지는 않고 나중에 진행한다.

### 목적 (2026-10-09 추가)

- Layout 수를 늘리는 것도 목적이지만, 핵심은 **방마다 다른 느낌을 내는 것**이다. 현재는 방마다
  특색이 없다.
- 특수한 장애물이 많아 드롭을 많이 얻는 방, 적이 많은 방, 함정방, 보물상자가 있는 방 등을 만든다.
- 따라서 포맷은 장애물·구덩이 위치만이 아니라 방의 내용물(장애물 종류, 상자, 적 구성, 함정)을 방 단위로 적을 수
  있어야 한다.

### 현재 기반과 병목

- 방 템플릿(`RoomTemplateDefinition`)과 방 Prefab이 분리되어 있고 프로필별 후보에서 seed로 선택한다. 현재 템플릿은
  19개다(`game/Assets/Rooms/Templates`).
- 부서지는 장애물은 0.5 격자 위 1×1, 구덩이는 격자 정렬 직사각형이라 격자 기반 작성과 맞는다.
- `RoomObstacleLayout.TryValidate`가 문 통로 미차단, 문 사이 연결, SpawnPoint 도달 가능, 원거리 사선 확보(35% 이상)를
  검사하므로 대량 생성한 Layout 중 깨진 것을 자동으로 걸러낼 수 있다.
- 장애물 슬롯은 위치만 고정이고 종류는 `ObstacleVariantTable`이 seed로 정한다.
- 병목: Layout 하나마다 좌표를 C# Setup 코드에 직접 적고 있다(`Week22Terrain0Setup`, `Week23Obstacle6Setup` 등,
  파일당 180~350줄). 이 방식으로는 수십 개를 만들기 어렵고 사용자가 직접 고치기도 불편하다.
- 방의 내용물을 방 단위로 정할 수 없다(2026-10-09 코드 확인).
  - 특수 장애물 종류는 11개(`game/Assets/Rooms/ObstacleVariants`)가 있지만 종류는 `ObstacleVariantTable`이 seed로
    정한다. 칸마다 종류를 고정하는 경로는 나무가 쓰는 `DestructibleObstacle.ConfigureFixedKind`뿐이다.
  - 상자는 `TreasureChest`·`ChestPlacement`가 있다. Layout에 상자를 미리 적어 두는 경로가 있는지는 확인하지
    않았다(`RoomChestSpawner` 미확인).
  - Encounter는 `game/Assets/Rooms/Definitions`에 템플릿과 별개로 정의되어 있는 것으로 보인다. 템플릿별 적 구성
    지정은 확인하지 않았다.
  - 가시 같은 함정 런타임은 없다.

### 제안한 구성

1. **텍스트 방 포맷**: 방 하나를 글자 격자로 적는 파일. 에이전트가 한 번에 여러 개를 쓸 수 있고 사용자가 텍스트
   편집기로 고칠 수 있다.
2. **임포터**: 파일을 읽어 방 Prefab과 템플릿 에셋을 생성·갱신하고 `RoomObstacleLayout` 검증을 실행한다. 실패한
   방은 이유와 함께 거부한다. 재실행 시 ID 기준으로 갱신하여 중복 에셋을 만들지 않는다.
3. **Unity 에디터 창**: 격자를 클릭해 배치를 칠하고 검증 결과를 바로 표시한다. 저장 결과는 1번 포맷이다.

### 결정 (2026-10-09)

- **격자**: 한 글자는 1×1 한 칸이다. 반 칸 어긋난 배치는 쓰지 않으며 SpawnPoint도 칸 중심에만 둔다.
- **장애물 종류**: 기본 장애물 글자는 지금처럼 seed가 종류를 정하고, 특정 글자만 종류를 고정한다. 평범한 방은
  계속 무작위이고 특색 방만 손으로 정한다.
- **확장**: 포맷은 글자와 종류를 잇는 범례를 두어, 종류가 늘 때 글자 하나와 배치 함수 하나만 추가하면 되게 한다.
  처음부터 적·함정 글자를 추가할 수 있는 구조로 잡는다.
- **기존 템플릿**: 현재 19개는 포맷으로 옮기지 않는다. 새 방만 임포터로 만들어 기존 ID와 Prefab GUID를 보존한다.
- **검증 루프**: 사용자는 수동 확인할 때만 Unity 에디터를 켠다. 에이전트는 에디터가 꺼진 상태에서 배치 실행으로
  임포트·검증을 돌리고 실패 사유를 보고 고친다.
- **순서**:
  1. 포맷·임포터 + 종류 고정 장애물 + 상자 칸, 시범 방 10개 안팎. 기존 시스템만으로 금광 방·폭발 상자 방·상자
     방을 만든다.
  2. 방별 적 구성. Encounter 계약과 `encounterContentVersion`에 걸리므로 별도 조각으로 한다.
  3. 함정 런타임(가시 등)을 만든 뒤 글자를 추가한다. 도구가 아니라 새 게임플레이다.
  4. Unity 에디터 창. 칸 종류가 정해진 뒤에 만들며, 텍스트 편집이 불편하지 않으면 만들지 않는다.
- 포맷·임포터를 함정보다 먼저 만드는 이유: 임포터가 없으면 함정을 시험할 방을 다시 C# Setup 코드에 좌표로 적어야
  한다.

### 착수 전에 정할 것

- 등장 가중치: 드롭이 많은 방이 일반 방과 같은 확률로 나오면 경제가 무너진다. 템플릿별 가중치가 필요하며,
  `RoomTemplateSelector`가 지원하는지 확인한다.
- 비슷한 방 걸러내기: 좌우·상하 대칭 중복 제거와 밀도·평균 사선 확보율을 임포트 리포트에 넣을지.
- 선별 경로: `F1` 개발 패널에서 템플릿 ID를 지정해 그 방으로 들어가는 기능이 있는지 확인하고, 없으면 추가한다.
- Setup 체인 순서: `Week14Room3Setup.ConfigureLayout`이 벽을 다시 만들므로 `FairyVillageArtworkSetup.ApplyToPrefab`을
  다시 적용해야 하고, SpawnPoint 4번 이후는 `Week19Encounter4Setup`이 덧붙인다. 임포터가 이 순서를 한 곳에서
  책임진다.
- 스폰 지점의 역할(`SpawnPointPlacementRole`) 지정 방식: `RoomTemplateDefinition.BuildDefaultSpawnPointRoles`의 자동
  추정을 쓰고 수동 수정을 허용하는 안을 제안했다.
- Layout 난이도 보정: 현재 장애물 Layout은 모두 +1이다. 처음에는 +1로 두고, 수가 늘면 장애물 밀도 기반 산정
  규칙을 정한다.
- ID 계약: 템플릿 ID와 장애물 ID는 Run 저장·seed 재현에 쓰이는 안정 키다. 이미 사용된 방을 고치면 새 ID로
  추가하거나 Room 콘텐츠 버전을 올려야 한다. 대량 추가는 묶음당 한 번만 올린다.
- 프로필(basic/small/wide/tall/large)별 격자 크기와 문 위치를 포맷에서 어떻게 고정할지.
- 현재 달 필수 작업과의 우선순위.

### 한계

검증기는 Layout이 깨지지 않았는지만 확인하고 재미는 판단하지 못한다. 대량 생성한 Layout의 선별과 조정은
실제 Play 확인이 필요하다.

### 1단계 구현 (2026-10-10)

만든 것:

- 텍스트 방 포맷(`game/RoomLayouts/<방 ID>.room.txt`)과 파서 `RoomLayoutFormat`, 임포터 `RoomLayoutImporter`, 검증기
  `RoomLayoutImporterVerification`.
- 런타임: 템플릿별 등장 가중치(`RoomTemplateDefinition.SelectionWeight`)와 가중치 추첨(`RoomTemplateSelector`),
  종류 고정 장애물(`DestructibleObstacle.FixedVariant`), Layout 상자(`RoomTemplateDefinition.AuthoredChests`,
  `RoomChestSpawner.TrySpawnAuthoredChests`).
- 개발 패널 `F1`의 `— Layout —`: 현재 방의 템플릿 ID 표시와 Layout 강제.
- 시범 방 11개: Basic 4(금광·폭발 상자·상자 구석·식량 창고), Wide 2(열쇠 창고·구덩이 다리), Tall 2(과수원·상자 두 개),
  Large 2(채석장·다이아몬드 상자), Small 1(간식 구석). Room 콘텐츠 버전 11 → 12.

"착수 전에 정할 것"의 결과(사용자가 따로 정하지 않아 구현이 고른 값이다. 바꾸려면 알려 달라):

- **등장 가중치**: `RoomTemplateSelector`에 가중치가 없어서 추가했다. 기본 100이고 기존 템플릿은 모두 100이다. 시범
  방은 드롭·상자가 많을수록 낮게 잡았다(다이아몬드 상자 방 15, 상자 두 개 방 20, 상자 구석·열쇠 창고 30, 금광·식량
  창고 40, 폭발 상자·간식 구석 60, 채석장 80, 구덩이 다리·과수원 100). 가중치 추첨으로 바뀌면서 같은 seed의 방
  선택이 이전과 달라진다(콘텐츠 버전을 올린 이유 중 하나).
- **비슷한 방 걸러내기**: 같은 프로필에서 지형이 같거나 좌우·상하·반 바퀴 대칭인 방을 임포트 리포트에 경고로 낸다.
  방별 밀도도 리포트에 있다. 사선 확보율은 리포트에 넣지 않았고 35% 하한만 검사한다.
- **선별 경로**: 템플릿을 지정해 들어가는 기능이 없어서 Layout 강제를 추가했다.
- **Setup 체인 순서**: 임포터가 한 곳에서 책임진다. 방 구성 → 내용물 배치 → 요정마을 그림 재적용 → 템플릿 구성
  순서이고, SpawnPoint는 파일에 전부 적으므로 `Week19Encounter4Setup`의 덧붙임 표를 쓰지 않는다.
- **SpawnPoint 역할**: 번호로 정한다(1·2 근접 압박, 3 돌진 통로, 4 이후 근접·후방). 파일에서 역할을 따로 고치는
  기능은 넣지 않았다.
- **Layout 난이도 보정**: 지형이 있으면 +1이 기본이고 파일의 `difficulty`로 바꿀 수 있다.
- **ID 계약**: 장애물·구덩이·상자 ID는 칸 위치로 만든다(`obstacle-c03-r05`). 칸 하나를 고쳐도 다른 칸의 ID가 바뀌지
  않는다. 묶음마다 `RoomLayoutImporter.RoomContentVersion`을 한 번 올린다.
- **프로필별 격자**: Small 10×5, Basic 13×7, Wide 21×7, Tall 13×11, Large 21×11로 고정했다. 문 위치는 프로필이
  정하므로 파일에 적지 않는다. 처음에는 벽 콜라이더 안쪽(Basic 15×8)으로 잡았는데, 실제로 걸을 수 있는 바닥
  (`FairyVillageArtworkSetup.WalkableFloor`)은 벽 그림 위에 서 보이지 않게 그보다 좁혀 둔 상태라 바깥 줄 장애물이
  벽 위에 올라갔다(사용자 화면 확인). 격자를 그 바닥에 들어가는 가장 큰 1×1 격자로 바꿨다. 바닥 크기가 정수가
  아니어서(Basic 13.71×7.33) 격자 바깥에 한 칸보다 좁은 여백이 남았다.
- **벽 경계를 격자에 맞춤(2026-10-11, 사용자 결정)**: `FairyVillageArtworkSetup.WalkableFloor`가 그림에서 계산한
  바닥(`PaintedFloor`)에 들어가는 가장 큰 정수 크기 사각형을 돌려주도록 바꿨다. 벽·문 안쪽·봉인 경계가 모두 이 값을
  쓰므로 모든 방(30개)의 경계가 격자 변으로 옮겨졌고 여백이 없어졌다. Basic 기준 좌우 0.36, 위 0.36 안쪽으로
  들어왔다. 방 높이가 정수가 아니어서(6.75·9·13.5) 아래 덤불 뒤로 가려지는 깊이는 프로필마다 최대 0.25 다르다.
  `FairyVillageArtworkVerification`의 "모든 방이 같은 깊이" 조건을 그 범위로 바꿨다. 방 그림을 타일 방식으로 바꾸는
  것은 하지 않았다. 플레이어(발밑 원 0.3)와 적(몸 원 0.5)의 지형 판정 차이는 별도 조각으로 남아 있다.
- **종류 고정과 방당 특수 장애물 1개 규칙**: 종류 고정 칸은 이 규칙에 세지 않는다. 같은 방의 일반 짱돌은 지금처럼
  40% 확률로 1개가 특수 장애물이 된다.
- **Layout 상자**: 방에 처음 들어갈 때부터 놓여 있고 전투 중에도 열 수 있다. 클리어 상자(33%)와 별개라 한 방에서
  둘 다 나올 수 있다. 내용물은 방 seed와 상자 ID에서 정해지고, 재방문·층 재구성·층 이탈 규칙은 다른 상자와 같다.

알게 된 제약:

- 도달 판정이 0.25 격자라 장애물 사이 1칸 틈은 막힌 것으로 본다. SpawnPoint와 상자는 장애물의 바로 왼쪽·바로 아래
  칸과 격자의 맨 윗줄·맨 오른쪽 열에 둘 수 없다. 기존 검증 규칙을 그대로 쓴 결과이며 규칙을 바꾸지는 않았다. 임포터의
  도달 판정은 실제로 걸을 수 있는 바닥을 기준으로 한다.
- 새 방은 문이 어떤 조합으로 열려도 그 프로필의 모든 Encounter가 배치되어야 한다. 안 되면 그 방을 고른 seed의 층
  생성이 실패하므로 임포터가 방마다 검사해 거부한다.
- Small 방은 문 통로 때문에 장애물을 놓을 수 있는 칸이 좌우 한 열씩과 가운데 줄(14칸)뿐이다. Small의 특색 방은 수를 늘리기 어렵다.
- 층 생성은 호출마다 모든 템플릿의 Layout을 검사한다. 방이 수십 개로 늘면 Run 시작 시 생성 시간과 seed 수백 개를
  도는 검증기의 시간이 함께 늘어난다. 방을 크게 늘리기 전에 검사 결과를 캐시할지 정한다.

기존 검증기에서 바꾼 것: Encounter-4(`Week19Encounter4Verification`)와 Difficulty-1(`Week19Difficulty1Verification`)은
"Normal 템플릿은 모두 정해진 목록에 있다"를 전제로 했다. 임포트된 방은 그 목록 대신 임포터 검증기가 SpawnPoint 수·
역할과 난이도 보정을 확인하도록 했다.

검증: 2026-10-10 Unity 6000.3.22f1 배치에서 `RoomLayoutImporterVerification.ImportAndVerifyBatch`가 종료 코드 0으로
통과했고, `VerifyWithRegressionsBatch`(Encounter-4, Spawn-2, Difficulty-1, Terrain-0, Chest-1, Jjangsem-1, Obstacle-6과
그 회귀, Obstacle-7)도 종료 코드 0으로 통과했다. 실제 화면 확인은 하지 않았다.

격자 변경 뒤 재검증(2026-10-10): `ImportAndVerifyBatch`는 종료 코드 0으로 통과했다. `VerifyWithRegressionsBatch`는
Room Layout, Encounter-4, Spawn-2, Difficulty-1, Terrain-0, Chest-1, Jjangsem-1, Obstacle-6과 그 회귀 중 Flight-0까지
통과한 뒤 Chest-0의 "The chest Prefab must show its own normal-chest sprite."에서 멈췄다(종료 코드 1). 같은 날 병행
작업으로 `TreasureChest.prefab`의 스프라이트가 바뀐 것이 원인이고 방 Layout 변경과는 무관하다. 그 뒤 순서인 개발
패널 회귀와 Obstacle-7은 이번에 다시 돌지 못했다.

### 3단계 구현 — 함정 글자 (2026-10-12, Trap-1)

만든 것:

- 함정 글자 8개(`RoomLayoutFormat.BuildSymbols`): `^` 바닥 가시, `a`·`b` 주기 가시 A·B, `~` 장판, `w` 거미줄, `*` 불,
  `Z` 가시 돌, `P` 독버섯. 임포터는 Trap-0 Prefab의 복사본을 방의 `Traps` 아래에 놓고 칸 위치 ID(`trap-c03-r05`)와
  위상을 준다.
- 바닥 함정 배치 규칙 `RoomObstacleLayout.TryValidateFloorTraps`. 임포터의 텍스트 검사와
  `RoomTemplateDefinition.TryValidateLayout`이 함께 쓰므로 층 생성 전 카탈로그 검사에도 걸린다.
- `ChestPlacement`가 바닥 함정 칸에 걸치는 상자 자리를 건너뛴다.
- 함정 방 3개(`basic-spike-field`·`wide-fire-lane`·`large-web-garden`)와 검증기 `Week25Trap1Verification`. Room 콘텐츠
  버전 12 → 13. 기존 방 11개는 글이 바뀌지 않아 다시 만들지 않았다(`BuildRevision` 유지).

알게 된 제약:

- 불·가시 돌·독버섯은 장애물이라 문 통로·2칸 통로·SpawnPoint 왼쪽/아래 칸 금지 규칙을 그대로 받는다.
- 바닥 함정은 문마다 안전 진입점 주변 3×3칸에 둘 수 없다. Small 방은 이 구역과 SpawnPoint를 빼면 남는 칸이 거의 없다.
- 함정 없는 경로는 발밑 원 0.3 기준이라 함정 칸 사이 1칸 틈은 통과로 보지만, 대각선으로 맞닿은 칸 사이는 막힌다.

검증: 2026-10-12 Unity 6000.3.22f1 배치에서 `Week25Trap1Verification.ImportAndVerifyBatch`가 종료 코드 0으로 통과했다.
`VerifyWithRegressionsBatch`는 Trap-1, Room Layout, Encounter-4, Spawn-2, Difficulty-1, Terrain-0, Chest-1, Jjangsem-1,
Obstacle-6과 그 회귀 중 Flight-0까지 통과한 뒤 위와 같은 Chest-0의 "The chest Prefab must show its own normal-chest
sprite."에서 멈췄다(종료 코드 1, 2026-10-10부터 있던 실패이며 이번 변경과 무관). 묶음이 도달하지 못한 Trap-0과
Obstacle-7은 단독 `Verify`를 따로 돌려 둘 다 종료 코드 0으로 통과했다. 그 뒤 순서의 개발 패널 회귀는 돌지 않았다.
함정 방 3개의 실제 화면 확인은 사용자가 마쳤다(2026-10-12, 이상 없음).

## 요정왕국 에셋 연결 도구 — 2026-10-10

사용자 요청에 따라 제작 에셋 45장을 단일 프레임으로 연결했다. `FairyKingdomArtworkSetup`은 기존 게임 프리팹·씬 표시, Resources 카탈로그, 표시용 프리팹 45개와 별도 미리보기 씬을 재구성한다. `FairyKingdomArtworkVerification`은 전체 참조와 동적 표시 전환·충돌 보존을 검사하고, `FairyKingdomArtworkPlayVerification`은 실제 Play에서 표시·효과 생성과 물줄기 크기를 검사한다.

실행 경로는 `docs/reference/05-development-setup.md`의 요정왕국 에셋 절, 검증 근거는 `output/asset-integration/`에 기록한다. 함정·누루링·독가스의 게임 로직과 프레임 애니메이션은 이 도구의 완료 범위가 아니다. 사용자 미술 검수는 자동 검증과 별도로 남긴다.

### 공통 상태이상 프레임 검증 — 2026-10-10

후속 사용자 요청으로 독·화상·감전 3종의 프레임 연결을 구현했다. `StatusEffectAnimationVerification`은 72개 조각·서로 다른 위치·상승/점멸·플레이어/적/보스 배율·해제를 검사한다. Play에서 선택한 캐릭터에 세 상태를 적용하는 메뉴도 제공한다. 실행 경로와 검수용 적용 수치는 `docs/reference/05-development-setup.md`에 기록했다. 런타임·Editor 정적 컴파일 통과, Unity 배치는 다른 인스턴스 잠금으로 미실행, 실제 Play 미술 검수 미완료다. 시트·원본 프롬프트·검증 로그는 `output/status-effects/2026-10-10/`에 보존한다.

공격 모션 확대 버그를 수정하면서 공격 중 첫 상태 적용·큰 공격 그림/연출 배율 제외·실제 캐릭터 성장 반영 검사를 추가했다. 후속 Unity 배치 `StatusEffectAnimationVerification.Verify`는 잠금 없이 실행되어 공통 검증과 해당 회귀를 통과했고 성공 종료 로그 0을 남겼다(`attack-size-verification.log`). 실제 Play 미술 검수는 별도다.

### 연결형 구덩이 타일 검수 (2026-10-10)

- [x] RoomPit 표시를 연결형 사분면 타일로 구성하고 8가지 모양의 Unity 미리보기·검증 메뉴를 추가했다.
- [x] Unity 6000.3.22f1 배치 `PitTileArtworkVerification.ApplyAndVerifyBatch` 종료 코드 0, 성공 로그와 실제 PNG 렌더를 확인했다 (`output/pit-tile-unity-verified.log`). ㅁ 안쪽 모서리, 대각선 분리, 큰 직사각형 내부, 재생성 중복과 기존 Collider 범위 보존을 검사한다.
- [ ] 실제 SampleScene Play에서 사용자 미술 검수 및 보행·투사체 수동 확인.
- 실행 방법은 [개발 환경](../../reference/05-development-setup.md)의 연결형 구덩이 타일 확인과 [작업 기록](../../art-prompts/pit-tiles-v1/README.md)을 따른다.

### 구덩이 이음새 검수 v2 (2026-10-10)

- [x] 사분면 타일 대신 연속 윤곽·절벽 원화·내부 암벽 원화로 단일 표시를 구성했다. ㄹ·꽉 찬 3×3 확대 검수 메뉴와 10종 실제 Unity 렌더를 추가했다.
- [x] Unity 자동 검증에서 3×3 및 ㄱ의 Collider 분할 방식에 따른 픽셀 완전 일치, ㅁ 중앙 투명도, 3×3 내부 색상 다양성·밝기, 대각선 분리, 중복 방지 및 충돌 범위 보존을 확인했다. 최종 실행 기록은 `output/pit-contour-v2-final.log`와 [작업 기록](../../art-prompts/pit-tiles-v2/README.md)을 따른다.
- [ ] 실제 SampleScene Play 조작 확인과 사용자 최종 미술 검수.
- 사용법은 [개발 환경](../../reference/05-development-setup.md)의 구덩이 v2 항목을 따른다.

### 에셋별 공용 그림자 검수 도구 (2026-10-10)

- [x] `GroundShadowPreviewExporter.ExportBatch`로 실제 프리팹·변형·상태 76종의 Unity 합성 및 바닥/몸체/그림자 레이어를 생성했다. Unity 6000.3.22f1 성공 종료 코드 0과 이미지 생성을 확인했다 (`output/ground-shadow-review-export.log`). 원본 씬·프리팹은 저장하지 않는다.
- [x] `scripts/build-ground-shadow-review.py`로 검색·종류 필터·개별 너비/두께/위치/진하기 조절·원본 비교·초기화·값 전달용 로컬 페이지와 모음 이미지를 생성했다. 브라우저에서 검색, 진하기/위치 변경 및 초기화를 확인했다.
- [x] 사용자 제공 67종 검수 수치를 공용 JSON 및 상태별 런타임 선택으로 반영했다. 실제 Unity 재렌더와 67종 전 수치 일치, 미지정 9종 불변, 동일 오브젝트의 색상·개폐 전환과 수동 설정 보존을 검증했다 (`output/ground-shadow-profile-apply.log`, `output/ground-shadow-profile-transitions.log`, 종료 코드 0).
- 실행 및 보관 범위는 `docs/reference/05-development-setup.md`의 에셋별 그림자 검수 페이지를 따른다.

### 샤샤 실시간 물줄기 A/B 검수 (2026-10-12)

사용자 요청으로 샤샤만 비교용 대표 효과로 구현했다. F1 아티팩트 섹션에서 기존 이미지와 메시·셰이더·월드 물방울을 전환한다. `ShashaWaterPrototypeVerification.Verify` 단독 검사와 임시 Preview Scene 정지 비교 렌더 메뉴를 추가했다. C# 컴파일과 2026-10-13 커밋 전 `ShashaWaterPrototypeVerification.VerifyWithRegressionsBatch` 통과(종료 코드 0, `output/shasha-water-precommit.log`). 2026-10-13 사용자 Play 비교에서 개선을 확인하고 실시간 합성 제작 방향을 채택했다. 물다운 표현 보강·미확인 Play 조건의 검수는 남아 있다. [구성·검증 기록](../../art-prompts/shasha-realtime-v1/README.md)과 [실행법](../../reference/05-development-setup.md)의 샤샤 비교 항목을 따른다.

### 실시간 합성 효과의 Scene 뷰 미리보기 (2026-10-13)

상태: **샤샤 효과 단독 미리보기 1차 구현·UI 수동 확인 대기, 전체 기준 부분 구현**. 사용자는 프레임 시트 외의 새 효과를 전체 합성과 요소별 표시로 실시간 확인하는 방식을 선택했다.
상세 기준은 [25번 §5.D](../../reference/25-combat-effects-guide.md#d-실시간-합성-효과의-scene-뷰-미리보기-2026-10-13-확정)를 따른다.

- [ ] Scene 뷰에서 게임 Play 없이 전체 효과 재생·반복·정지·재시작·속도 조절과 시간 슬라이더를 제공한다.
- [ ] 본체·물방울·접촉 물보라 등 레이어별 표시/단독 표시와 길이·방향·굵기·시작점·끝점 조절을 제공한다.
- [ ] 실제 캐릭터·배경 크기와 기존/신규 표현을 동일 조건에서 비교한다.
- [ ] 런타임과 같은 렌더·방출·시간 제어를 사용하고, 시간 역행/재시작 때 입자를 초기 상태에서 재현한다.
- [ ] 종료·Play 전환·리로드의 임시 리소스 정리, 원본 에셋 보존, 피해/보상 로직 미실행을 확인한다.
- [ ] 구현 후 진입점과 실제 조작법을 `docs/reference/05-development-setup.md`에 기록한다.

샤샤는 `Preview Shasha Water`로 효과 단독 Scene 뷰 재생·시간·레이어·길이/방향/굵기·벽 접촉 조절을 구현했다. 같은 런타임 구성과 고정 간격 입자 재시뮬레이션을 사용한다. UI 조작·정리 수동 확인, 실제 캐릭터/배경 합성·시작점 이동·동일 조건 A/B는 남아 있어 위 전체 체크리스트는 완료 처리하지 않는다. 조작법은 `docs/reference/05-development-setup.md`의 샤샤 물결·접촉 포말 미리보기 항목을 따른다.

### 날씨는 맑음 번개 도구 (2026-10-13)

- 구현: `ClearWeatherLightningPreview` 임시 Scene 미리보기(굵기·길이·타격점·시간·반복·속도, 선택 SpriteRenderer 참조 복사).
- 구현: `ClearWeatherLightningVerification` 화면 상단 경로·끝점·하강·소멸·시간 역행과 기존 카드 규칙 검사.
- 실제 미리보기 조작과 Play 미술 검수는 대기. 실행 방법은 [개발 환경](../../reference/05-development-setup.md), 근거는 [효과 기록](../../art-prompts/clear-weather-lightning.md)에 기록한다.

### 크레용사용 회오리 미리보기 (2026-12-05)

상태: **구현, UI 수동 확인 대기**. Boss-Pattern-4 회오리(`CrayonWhirlwindEffect`)를 임시 Scene에서 세 종류·기본/황금·층별로
재생하는 `CrayonWhirlwindPreview`와 PNG 렌더 배치 `ExportFramesBatch`를 추가했다. 렌더 배치는 2026-12-05 실행해 색·윤곽 조정에
썼다. 실행법은 [개발 환경](../../reference/05-development-setup.md)의 “크레용사용 회오리 미리보기”, 근거는
[37번 §4.1](../done/37-crayon-hero-leap-patterns-plan.md)에 있다.

### 용사용 내려찍기 미리보기 (2026-10-20)

- 구현: `CrayonSlamPreview` 임시 Scene 미리보기(방·보스 위치·방향·경고 길이·검광 높이, 레이어별 표시, 시간·반복·속도, 보스 Prefab 그림 복사).
- 런타임 `SlamLightEffect` 경로 계산과 `LayeredSlamEffect.CreatePreview`를 사용한다. 검사는 `ReviewedCombatEffectsVerification`의 v22 낙하 섬광 항목.
- 사용자 수동 확인 후 효과 수용(2026-10-20). 실행 방법은 [개발 환경](../../reference/05-development-setup.md), 근거는 [효과 기록](../../art-prompts/crayon-hero-slam-v15.md)에 기록한다.

### 날먹보호막 방어막 버블 미리보기 (2026-10-20)

- 구현: `ShieldBubblePreview` 임시 Scene 미리보기(방어막 칸 수·피격 간격, 바닥 배경과 레이어별 표시, 시간·재생·속도).
- 구현: `ShieldBubbleVerification` 크기·중심·정렬, 등장·점멸·파문·터짐 시간, 권능 몫 추적, 사망 시 숨김, Random 미소비 검사. 단독 배치 통과.
- Play 미술 검수는 사용자 확인으로 수용(2026-10-20). 미리보기 창 조작 확인은 대기. 실행 방법은 [개발 환경](../../reference/05-development-setup.md)의 날먹보호막 항목.

### 광기의 가면 피해 오라 미리보기 (2026-10-20)

- 구현: `DamageAuraFieldPreview` 임시 Scene 미리보기(반경·스택·틱 간격, 바닥 배경과 레이어별 표시, 시간·재생·속도).
- 구현: `DamageAuraFieldVerification` 반경 일치·정렬·틱 링·페이드·사망 시 숨김·Random 미소비 검사. 단독 배치 통과.
- Play 미술 검수는 사용자 확인으로 수용(2026-10-20). 미리보기 창 조작 확인은 대기. 실행 방법은 [개발 환경](../../reference/05-development-setup.md)의 광기의 가면 항목.

### 바위 균열 표시 검증 (2026-10-14)

`RockDamageArtworkVerification.Verify` 구현: 3종의 피격 단계별 스프라이트, 색상·크기·바닥 기준점, 충돌 보존과 4회 타격 파괴를 검사한다. 자동 실행 결과는 [작업 기록](../../art-prompts/rock-damage-frames.md)에 남기며 실제 Play 미술 검수는 별도로 확인한다.

2026-11-05: `RockDamageArtworkVerification.VerifyBoxes` 추가. 자원 상자 8종 22프레임의 색상, 원본 대비 크기·위치, 충돌·타격 수 보존을 검사한다. 결과는 [작업 기록](../../art-prompts/box-damage-frames.md).


### 타격 피드백 도구 (2026-10-14)

- 구현: `HitSparkPreview` 임시 Scene 미리보기(반경·탄 방향·타격점·시간·반복·속도, 선택 SpriteRenderer 참조 복사).
- 구현: `HitFeedbackVerification` 착탄 스파크 방향·반경·시간 역행·소멸, 히트스톱 복원·간격·일시정지 양보, 카메라 흔들림 상한 검사.
- 구현: 개발 패널 `— Player —`의 `CRIT 100%` 버튼과 현재 치명타 확률 표시.
- Play 표시는 2026-10-14 사용자 확인으로 수용. 미리보기 창의 실제 조작 확인은 대기. 실행 방법은 [개발 환경](../../reference/05-development-setup.md), 근거는 [효과 기록](../../art-prompts/hit-spark.md)에 기록한다.
## 환경 함정 표시 검증 추가 (2026-10-17)

- `EnvironmentHazardArtworkVerification.Verify` 구현·배치 통과. 24프레임, 상태별 정지 이미지,
  가시 상태 전환, 버섯 피격, 나무 발화, 고정 충돌체, 독가스 감쇠·종료를 검사한다.
- 실행법은 `docs/reference/05-development-setup.md`, 실제 Play 미술 검수 상태는 `docs/art-prompts/environment-hazards-v1/README.md`에 기록한다.
- 후속 불 함정 검증: 48프레임·타격 단계·소멸 마지막 프레임·무충돌 잔해·피해 거절·방 복원·물/폭탄 소화 검사와 Trap-0 단독 검증을 같은 진입점에서 실행한다. 배치 통과, 상세 기록은 `docs/art-prompts/environment-hazards-v2/README.md`.

## 산사모 순수 모션 검수 도구 (2026-10-19)

- `SansamoPureMotionPreview`: 격리 Scene에서 런타임 걷기·꽃 반동의 독립 재생, 시간/속도/방향/좌우 조절 구현.
- `SansamoPureMotionVerification`: 실제 꽃 발사점, 이동 중 공격, 벽 차단, 프레임·반동·정리 단독 검사 구현 및 배치 통과.
- 개발 패널 Room에 순수 소환 버튼 추가. 미리보기 창 조작과 실제 Play 미술 검수는 사용자가 확인했다(2026-10-19).
- 실행법은 [개발 환경](../../reference/05-development-setup.md), 제작·검증 근거는 [작업 기록](../../art-prompts/sansamo-pure-motion.md).
## 효과음 합성 도구 (2026-10-19, Sound-0)

Claude는 녹음도 음원 생성 모델도 없지만 효과음은 파라미터로 합성할 수 있다. 외부 음원을 받지 않으므로
라이선스 관리 대상이 늘지 않고, 수정 요청이 와도 음원을 다시 구하는 대신 수치만 고쳐 다시 렌더한다.

- `tools/sfx-synth/sfx_synth.py`: 엔진. sfxr식 파라미터 한 벌로 WAV를 만든다. 사인·삼각·사각·노이즈,
  피치 슬라이드·아르페지오·비브라토, 저역/고역 필터와 필터 스윕, 비트 크러시, 에코를 가진다.
  여러 층을 시간차와 음량을 달리해 겹치는 `layers`가 있어 충돌음(균열 + 저역 몸통 + 파편)을 각각 조절할 수 있다.
- `tools/sfx-synth/render_sfx.py`: 소리 정의와 실행 진입점. 묶음별 후보, 자주 울리는 소리의 5연타 버전,
  게임이 실제로 터뜨리는 순서·간격으로 겹친 합성 장면, 채택본 설치(`--install`)를 담당한다.
- `tools/sfx-synth/audition_page.py`: 후보를 WAV data URI로 넣은 단일 HTML 청취 페이지를 만든다.
  파형과 재생 위치를 함께 보여줘 후보를 눈과 귀로 같이 비교한다.

판단에 필요한 것은 단독 재생이 아니라 실제 배치였다. 저학년 스킬은 시전 1 + 발사 4(0.08초 간격) + 폭발 4가
0.9초 안에 겹치는 사건이고, 기본 공격과 타격음은 0.09초 차이로 붙는다. 그래서 합성 장면과 연타 버전을 같이 만든다.

- 채택 조합과 Unity 연결은 [음원 출처](../../reference/audio-sources.md), 실행법은 [개발 환경](../../reference/05-development-setup.md)에 기록한다.
- 한계: 사람 목소리와 실제 악기·현장 녹음은 만들지 못한다. 그런 소리가 필요하면 외부 음원을 받아
  `audio-sources.md`의 라이선스 표에 추가한다.

### 저혈당 요정 활발 모션 구성·검증 (2026-10-19)

`LivelyFairyMotionSetup`은 단일 프리팹과 모션 시트의 재구성 및 단독 검증을 제공한다. 실행법은 [개발 환경](../../reference/05-development-setup.md)의 저혈당 요정 활발 모션 절, 검수 범위는 [작업 기록](../../art-prompts/lively-fairy-motion.md)에 기록한다.


### 활발 요정 그림자 검수 추가 (2026-10-20)

- [x] 현재 `LivelyLowBloodSugarFairy` 프리팹의 몸체·그림자를 검수 목록 끝에 추가하고 ID query로 직접 선택할 수 있게 했다. Unity 렌더 성공 종료 코드 0과 4개 출력 레이어를 확인했다 (`output/ground-shadow-lively-preview.log`).
- [x] 사용자 확정값 (너비 1.05, 두께 0.28, 위치 -0.02/-0.15, 진하기 0.60)을 활발 요정 전용 프로필에 반영했다. Unity 검증·재렌더 종료 코드 0과 실제 값 일치, 기존 프로필 불변을 확인했다 (`output/ground-shadow-lively-adjust.log`).
- 사용 방법은 `docs/reference/05-development-setup.md`의 저혈당 요정 - 활발 그림자 미세 조정을 따른다.


### 함정 그림자 검수 추가 (2026-10-20)

- [x] 실제 함정 프리팹 7종의 공용 그림자 연결, ID별 설정과 미리보기 82~88번·함정 필터·일곱 종류 모음 이미지를 추가했다.
- [x] Unity 단독 그림자 검증에서 주기 가시 상태별 그림자 기준점, 기존 피해 영역·Collider, 중복 방지·비활성화를 확인했고 88종 실제 렌더를 생성했다 (`output/ground-shadow-traps.log`, 종료 코드 0). 함정 28개 레이어를 확인했다.
- [x] 사용자 함정 7종 수치를 반영하고 실제 Unity 출력 35필드 일치, 기존 프로필 불변과 단독 그림자 검증/재렌더를 확인했다 (`output/ground-shadow-traps-reviewed.log`, 종료 코드 0).
- [x] 실제 Play 미술 검수: 사용자 수동 확인 완료(2026-10-20).
- 실행 및 사용법은 `docs/reference/05-development-setup.md`의 함정 7종 공용 그림자·미세 조정을 따른다.

### Verify-0 전체 검증·계약 차이·Setup 재실행 검사 (2026-11-10)

- [x] `BetaVerify0Runner`: 모든 `Verify()` 검증기를 빈 Scene에서 차례로 실행하고 통과/실패 목록을 남긴다. 195개 통과(2026-11-10).
- [x] `BetaVerify0ContractVerification`: Unity 아이템·캐릭터와 Backend 카탈로그·seed를 필드 단위로 비교한다. 차이 0(레거시 4개 참고).
- [x] `BetaVerify0SetupRunner`: Setup을 하나씩 다시 실행해 바뀐 파일과 diff를 남기고 되돌린다. 유지 85·은퇴 62·내부 ID만 2·내용 변경 0(30번 §3.3).
- [x] `RetiredSetup`: 이후 조각이 값을 관리하는 Setup의 재실행을 막는다.
- [ ] 전체 검증을 커밋 전에 자동으로 돌리는 것은 후보로 둔다(약 15분).
- 실행법은 [개발 환경](../../reference/05-development-setup.md) "Verify-0 전체 검증·Setup 재실행 검사".

### 메뉴 부품 가져오기·화면 캡처 (2026-11-10, Menu-1)

- [x] `tools/artwork/package_menu_ui.py`: 사용자 메뉴 부품(`output/menu-components-v2`)을 보이는 영역으로 자르고 UI 크기로 줄여
  `Assets/Art/UI/Menu/`에 복사한다. 테두리 강조용 흰 링 2종도 만든다.
- [x] `MenuArtSetup`: 메뉴 스프라이트 33개의 Import 설정과 9-slice 경계를 맞춘다. 재실행 시 바뀐 것만 다시 가져온다.
- [x] `MenuScreenCapture`: Play 없이 Frontend 화면을 `output/menu-review/<화면>-<해상도>.png`(1920×1080, 1280×720)로 렌더한다.
  미술 검수 자료이며 실제 Play 확인을 대신하지 않는다.
- 실행법은 [개발 환경](../../reference/05-development-setup.md) "메뉴 디자인 Menu".


### 오프라인 방 격자 편집기 (2026-11-17)

- [x] `tools/room-layout-editor/build.py`: 현재 `game/RoomLayouts/*.room.txt`와 31번 문서의 금지 칸 지도를 단일 오프라인 HTML에 포함한다. 현재 52개 방, 5개 프로필.
- [x] 붓·지우개·사각형·격자 이동, 새 방·복제·삭제·초기화, 실행 취소·다시 실행, 속성 편집, 자동 저장, 텍스트·JSON 왕복과 다운로드.
- [x] 문 금지 영역, 스폰 번호·인접 조건, 상자 간격 검사 및 금지 칸 배치 차단. 기본 연결성과 1칸 틈은 사전 검사로 표시.
- [x] 독립된 임시 Edge 프로필의 Playwright 검증 통과: 다섯 크기, 드래그·축소 이동, 금지 배치, 저장 복원, JSON·텍스트 왕복, 잘못된 입력, 다운로드, 초기화·복제·삭제. 화면 캡처 확인.
- Unity의 시야 35%, 문 조합별 Encounter, 몸/발밑 원의 실제 충돌 판정은 대체하지 않는다. 게임 파일에는 자동으로 쓰지 않는다.
- 실행법은 [개발 환경](../../reference/05-development-setup.md)의 “오프라인 방 격자 편집기”.


### 방 연결성 정책 변경 (2026-11-17)

- 사용자 요청: 불·파괴형 장애물을 부숴 길을 열거나 주기 가시 타이밍을 맞춰 반드시 통과하는 방을 허용한다.
- 런타임 계약 검증과 텍스트 임포터의 문/스폰 연결성 및 전투 시야는 파괴형 제거 후 상태로 판정한다. 구덩이·나무·상자는 남는다. 문 바로 앞 금지와 스폰/함정 중첩 금지는 유지한다.
- 바닥 함정 중 문 사이 우회로를 요구하는 것은 상시 가시 `^`뿐이다. 주기 가시 `a/b`, 장판 `~`, 거미줄 `w`, 진흙케이크 `m`은 연결성 판정에서 통과 가능하다. 실제 무피해 이동 여부와 파괴 접근·타이밍 여유는 Play 검수 대상이다.
- 스폰 번호는 서로 다른 위치 ID이며 각 번호 한 번 계약을 유지한다. 편집기 팔레트는 전용 적 종류로 오해하지 않도록 `스폰 1~6`으로 표시하고 허용 역할을 별도 설명한다.
- 브라우저 검증: 전체 높이의 `# * P Z a b ~ w m` 장벽 허용, `^ T o` 장벽 차단 및 기존 편집 기능 회귀 통과.
- Unity `RoomLayoutImporterVerification.VerifyWithRegressionsBatch` 통과: 기존 52개 방, 신규 장벽 허용/거부, Trap-1 및 Encounter·지형·상자·장애물 회귀. 로그 `tmp/room-layout-traversal-verification.log`: `Room Layout regression verification passed.`, 종료 코드 0. 실제 Play 검수는 미실시.


### 방 웨이브·몬스터 지정 (Layout-Wave, 2026-11-24)

- 사용자 요청: 방마다 웨이브 수와 웨이브별 몬스터를 지정하고, 지정하지 않으면 이전 규칙(방 크기별 Encounter)을 그대로 쓴다.
- 형식: 방 파일 머리말 `wave1`~`wave6`. `auto`는 방이 뽑은 Encounter의 같은 순번 웨이브(부족하면 반복), 직접 지정은
  `chaser*3, sniper|ranged*2`. 31번 §2.3.
- 런타임: `RoomTemplateDefinition.layoutWaves`, `TryApplyLayoutWaves`. 고정 웨이브는 `EncounterDefinition.TryResolveRules`로
  Encounter와 같은 SpawnPoint 역할·문 안전 거리·층별 등장 규칙을 따른다. 방 점수와 등급은 실제 웨이브로 다시 계산한다.
- 임포터: 방의 모든 층·문 조합에서 고정 웨이브가 놓이는지, 층보다 늦게 나오는 몬스터만 남는 항목이 없는지 검사한다.
- 편집기: 오른쪽 **웨이브 · 몬스터**. 자동/직접 지정, 몬스터 후보(또는)·마리 수, 순서 이동·삭제, 이전 규칙으로 되돌리기,
  스폰 자리·돌진 자리·등장 층 사전 검사. 내보내기·가져오기·JSON·자동 저장 왕복.
- 검증: Unity `RoomLayoutWaveVerification.Verify`(형식·편집기 몬스터 ID와 등장 층 대조·Template 적용·실제 층 생성),
  `RoomLayoutImporterVerification.VerifyWithRegressionsBatch`, `Week19Spawn2Verification` 통과. 브라우저 `test.cjs` 통과.
  Play 확인 대기.
- Layout-Wave-2 (2026-11-25, 사용자 요청 "1,2,3 해보자"):
  - 변형 지정 `!elite` 등: `RoomLayoutWaveEntry.Variant`, `EnemyVariantRules.ApplyLayoutVariants`(굴린 변형을 덮어씀, 지정
    엘리트가 있으면 굴린 엘리트 제거).
  - 자리 지정 `@5/6`: `RoomLayoutWaveEntry.SpawnPoints`, `RoomTemplateDefinition.TryResolveLayoutWave`(자리 지정 항목 먼저),
    `EncounterDefinition.TryResolveRules`의 `ruleSpawnPoints`.
  - 편집기: 항목마다 변형 선택·자리 입력, 마우스를 올리면 격자에 지정 자리 표시, 없는 자리·역할 불일치·자리 부족 검사.
  - F1 개발 패널 `— Room —`: `Wave n/m alive k (Layout waves)`, 다음 웨이브 구성(역할·변형·자리), **Skip to last wave**.
  - 검증: `RoomLayoutWaveVerification.Verify`(변형·자리 파싱 왕복·거부, 자리 고정 배치, 변형 덮어쓰기, 생성 방의 챔피언
    지정) 통과, 브라우저 `test.cjs` 통과. Play 확인 대기.

### 몬스터 없는 빈 방 (Layout-Empty, 2026-11-28)

- 사용자 결정: 일반 전투 방 자리에 가끔 나오는 몬스터 없는 방. 클리어 보상 없음(시작 방처럼 처음부터 클리어).
- 형식: 머리말 `waves: none`. 스폰을 찍지 않고 `wave1`~`wave6`·`roles`·`exclude`·`spawns`와 함께 쓸 수 없다. 31번 §2.6.
- 런타임: `RoomTemplateDefinition.IsCombatFree`(SpawnPoint 0개 허용), `GeneratedRoomNode.IsCombatFree`·`IsCombatRoom`.
  Encounter 배정은 `IsCombatRoom`만 대상으로 하고, 빈 방은 Encounter·난이도 없이 남는다(그래프 검증이 확인).
  `RoomGraphAssembler`는 빈 방을 미리 클리어하고 기록된 상자 복원·Layout 상자 배치만 한다. 전투 방 판정을 쓰는 아이템
  (`PlayerCombatRoomShield`·`PlayerPowerSlot`·`PlayerSingleUseEffects`·`PlayerSpellEffects`)도 `IsCombatRoom`을 쓴다.
- 임포터: 빈 방은 Encounter 검사를 건너뛰고 SpawnPoint 없는 Prefab을 만든다(`RoomSpawnPointAuthoring.Sync`가 0개 허용).
- 편집기: 방 속성 **몬스터 없는 빈 방**(켤 때 스폰·웨이브·자리 성격·빼기 삭제, 실행 취소 가능), 배치 검사, 내보내기·가져오기,
  `build.py`·`apply_json.py` 왕복.
- 검증기: `RoomLayoutEmptyRoomVerification.Verify`(메뉴 `Tools > Verify Room Layout Empty Rooms`, 방 레이아웃 회귀 묶음에 포함).
  "중간 방 = 전투 방"을 전제로 하던 검증기 29개는 `IsCombatRoom` 기준으로 바꿨다.
- 상태: Unity 배치 검증·브라우저 `test.cjs`·Play 확인 대기.

### 직접 찍는 스폰과 예전 규칙 정리 (Authored-Spawns, 2026-11-26)

- 사용자 결정: 스폰 자동 생성(Density-0)은 적 수 실험용이었으므로 직접 찍은 스폰만 쓴다. 기존 방은 `spawns: auto`로 예전 방식 유지,
  새로 만들거나 다시 찍는 방은 끈다.
- 형식: `1`~`9`(1부터 빈 번호 없이, 프로필 최소 이상) + 추가 스폰 `s`(읽는 순서로 10·11…), 최대 16. `roles`·`@`는 격자 뒤에서 개수를 확인한다.
- 레이아웃 방은 모두 "층·문 조합마다 맞는 Encounter 하나 이상"으로 가져온다(런타임은 seed 배치가 안 되는 Encounter를 건너뜀).
- 나무는 돌처럼 부서지므로 가져오기의 길·시야 검사에서도 부서지는 장애물로 본다(프리팹 검사와 일치). 시야 35%는 원거리 역할 자리만.
- 편집기: 추가 스폰 칸 번호 표시, `s` 추가·삭제 시 `roles`·`@` 번호 자동 보정, 자동 채움 토글, 크기별 인원 경고, 길 검사에서 나무 제외.
  저장된 방 복원이 검증 상수보다 먼저 실행되어 `roles`·웨이브·가시 타이밍이 있는 방이 새로고침에서 초기화되던 버그 수정.
- `tools/room-layout-editor/apply_json.py`: 편집기 전체 JSON → 방 파일.
- 검증: `RoomLayoutAuthoredSpawnsVerification`, 방 레이아웃 회귀(`Week25Trap1Verification.VerifyWithRegressionsBatch`), `Density0`,
  Roles·Wave·SpikeTiming·EntryDepth·Spawn1·Spawn2·Obstacle2·Terrain0·Grid1 통과, 브라우저 `test.cjs` 통과.

### 주기 가시 타이밍 (Spike-Timing, 2026-11-26)

- 사용자 결정: 주기 3초(1.5 내려감 + 1.5 올라옴), 올라오기 0.4초 전 예고(그림은 사용자가 제공 예정), 칸별 0.25초 단위
  지연으로 물결처럼 올라오는 방. 주기 길이를 방마다 바꾸는 기능은 보류.
- 런타임: `RoomTrap` 상수(`PeriodicCycleSeconds` 3, `PeriodicWarningSeconds` 0.4), `PeriodicSpikeState.Warning`(피해 없음),
  `ConfigureTiming(0~11)`. 예고 그림 `EnvironmentHazardArtwork.SpikesWarning`(`Resources/EnvironmentHazards/spikes-warning`)이
  없으면 내려간 그림에 붉은 색조.
- 형식: 격자 뒤 `spikes:` 블록(31번 §2.5). 임포터가 칸별 지연을 함정에 넣고, 블록은 가져오기 해시에 포함된다.
- 편집기: 가시 타이밍 도구(클릭·드래그 물결·우클릭 초기화, 간격 0.25~1초), 칸 표시 `+0.5`, 게임 화면 재생·시간 막대.
- 검증: `RoomLayoutSpikeTimingVerification`(블록 읽기·해시·잘못된 칸/크기/숫자 거부), `Week25Trap0Verification`(3초 주기·
  예고·지연·범위 밖 거부, 갱신), `Week25Trap1Verification`, 브라우저 `test.cjs` 통과. Play 확인과 예고 그림은 대기.

### 스폰 자리 성격과 몬스터 빼기 (Layout-Roles, 2026-11-26)

- 사용자 요청: 원거리만·근접만·돌진 여러 개처럼 자리 조합을 정하고, 자동 웨이브에서 특정 몬스터(예: 점프형)를 뺀다.
- 형식: `roles: 1=melee, 3=rear+lane`, `exclude: leaper`. 31번 §2.4.
- 런타임: `RoomTemplateDefinition.ConfigureEncounterRestrictions`(역할 덮어쓰기·제외 목록, `RestrictsEncounters`).
  `EncounterDefinition.TryResolveRules`가 Encounter 웨이브에서 제외 몬스터를 거르고(`honoursExclusions`, Layout 고정 웨이브는
  제외), 제한된 방은 seed 배치가 실패한 Encounter를 건너뛴다. 기존 방은 변화 없음.
- 임포터: 제한된 방은 모든 층(난이도 표 범위)·문 조합마다 맞고 점수가 범위 안인 Encounter가 하나 이상 있어야 한다.
- 편집기: 번호별 근접·원거리·돌진 토글(마지막 역할은 못 끔, 바꾼 줄 표시, 모두 기본값), 뺄 몬스터 칩, 돌진 자리 수 검사가
  실제 표시 수를 쓴다.
- 쥬비 1칸 틈: 작은 쥬비는 프리팹 0.5배라 실제 몸 지름 0.5칸이어서 바꿀 필요 없음. 1칸 틈 경고는 대왕쥬비 기준으로 표시.
- 검증: `RoomLayoutRolesVerification.Verify`(형식, 돌진 자리 3개에 돌진 3마리, 제외 몬스터가 Encounter에서 안 나오고 고정
  웨이브에는 남음, 모두 제외 시 임포터 거부, 원거리 전용 자리·제외로 실제 층 생성) 통과, 브라우저 `test.cjs` 통과.

### 방 편집기 게임 화면 미리보기 (Layout-Preview, 2026-11-26)

- 사용자 요청: 번호만으로는 구상이 어려우니 격자를 실제 게임에서 보일 모습으로 미리 본다.
- 그림 내보내기: `RoomEditorPreviewArtExport`(메뉴 `Tools > Export Room Editor Preview Art`). 빈 씬 Play Mode에서 방 크기별
  원본 방, 격자 글자마다 임포터와 같은 방식으로 만든 장애물·함정·상자·나무, 구덩이 1×1·3×1·1×3·3×3, 로스터의 적 17종을
  각각 세우고 timeScale 0으로 멈춘 뒤 직교 카메라로 찍는다. 방은 JPEG(48px/칸), 나머지는 PNG(96px/칸)이며
  `manifest.json`에 기준점(칸 중심·스폰·방 원점) 대비 범위를 적는다. 출력: `tools/room-layout-editor/preview-art/`.
- 편집기: **게임 화면**은 그림을 투명한 격자 아래에 깔아 편집을 그대로 허용한다. 구덩이는 이웃에 맞는 조각으로 이어 그린다.
  웨이브 목록에서 직접 지정 웨이브를 고르면 자리 지정 항목부터, 근접형은 가까운 자리·사격형은 먼 자리로 세우고(격자 번호 밖
  자동 생성 자리는 목록으로만 표시), 엘리트는 1.5배, 챔피언은 속성 색 외곽선, 후보 항목은 첫 후보와 표식으로 보인다.
  자동 웨이브는 Encounter가 정하므로 그리지 않는다.
- 문: 네 방향 모두 기본(일반) 문을 연 상태로 그린다(사용자 요청 2026-11-26). 적 위치는 seed·열린 문에 따라 실제와 조금 다를 수 있다.
- 게임 화면에서도 놓을 수 없는 칸의 빗금·오류 테두리·선택 칸을 진하게 표시한다.
- 같은 날 편집기의 "스폰·상자는 장애물 바로 왼쪽·아래, 맨 윗줄·오른쪽 열 금지" 규칙을 제거했다. 52개 방 전체에서 칸을 하나씩
  바꿔 Unity `TryValidateGeometry`를 돌린 결과, 네 방향·네 가장자리의 거부율이 같았고 거부 이유는 문 통로·시야뿐이었다.
- 검증: 내보내기 배치 실행(51장) 성공, 브라우저 `test.cjs`(그림 목록 완전성, 게임 화면 켜기·끄기, 웨이브 몬스터 수·표식·안내)
  통과. 화면 대조는 스크린샷으로 확인. Play 대조는 사용자 확인 대기.


### 클로버 보상 UI 적용·검토 메뉴 (2026-11-17)

- 목적: 기존 보상 로직을 유지하며 개별 원화와 Menu 공용 컴포넌트를 재실행 가능한 Editor 구성으로 연결한다.
- 구현: `RewardUiArtworkSetup.Setup`, `CapturePreview`, `ApplyVerifyAndCaptureBatch`. 기존 보상 검증기에 확정 버튼 포커스 중 선택 강조 유지 검사를 추가했다.
- 검증: 보상 단독 검증과 1920×1080·1280×720 정적 렌더로 확인한다. 사용자 Play 확인 완료(2026-11-18).
- 실행 메뉴와 로그 경로는 `docs/reference/05-development-setup.md`의 클로버 보상 선택 UI 항목을 참고한다.

### UI 배치 편집기와 클로버 상점 UI (2026-11-18)

- 목적: UI 시안을 레이어별로 움직여 볼 수 있는 단일 HTML 편집기로 위치를 정하고, 그 값을 Unity Setup에 그대로 옮긴다.
- 구현: 프로젝트 스킬 `ui-layout-editor`(Codex 전역 스킬에서 이동). 상점 편집기 빌드 `output/art/shop-ui-v1/editor/build.py`, Unity 내보내기 `export_unity.py` → `ShopUiArtworkLayout.cs`. `ShopUiArtworkSetup.Setup`, `Verify`, `CapturePreview`, `SetupVerifyAndCaptureBatch`.
- 검증: 상점 세 검증기와 1920×1080·1280×720 정적 렌더로 확인했다(2026-11-18). 실제 Play 미술·입력 검수는 별도이며 완료 표시하지 않는다.
- 남은 일: 설명 말풍선의 꼬리가 아래쪽에 있어, 설명이 길어지면 꼬리가 아래로 밀린다. 꼬리를 위쪽(제목 줄 높이)에 둔 말풍선 원화로 바꾸면 9-slice 테두리 값만 다시 정하면 된다. 골디 상점 전용 배경·전경 원화는 아직 시스트 것을 같이 쓴다.
- 실행 메뉴와 배치는 `docs/reference/05-development-setup.md`의 클로버 상점 UI 항목을 참고한다.

### 보스룸 포탈 v2 미리보기 (2026-11-19)
- 구현: 런타임과 동일한 스프라이트·재질을 사용하는 독립 Preview Scene 창, 재생/시간/속도/카메라 크기 제어.
- 미확인: 실제 게임 배경·캐릭터 가림에 대한 사용자 Play 미술 검수.
- 사용법: `docs/reference/05-development-setup.md`의 보스룸 포탈 v2 미리보기.

### 보스 발 판정 조정 도구 (2026-11-19, Boss-Pattern-0)
- 목적: 보스 3종의 발(폭·높이·좌우·내림, 원 또는 캡슐)을 실제 보스방·보스 프레임·그림자 위에 놓고 위·아래·옆 벽과 모서리에서 멈추는
  자리를 비교한다. 게임 규칙(`EnemyFeet.StandingRootArea`)과 같은 식으로 위치를 계산한다.
- 상태: 완료(2026-11-19). 사용자가 도구로 정한 값을 `BossPattern0Setup.BossFeet`에 반영하고 Play로 확인했다.
- 실행 방법은 `docs/reference/05-development-setup.md`의 같은 이름 항목.

- 후면 오로라 지원: 같은 런타임 메시·셰이더의 12초 시계 및 레이어별 표시, 단독 검사와 정지 화면 렌더 배치 추가. 실제 Play 미술 검수는 별도.

### 크레용사용 동작 조정 도구 (2026-11-20)
- 목적: 크레용사용 걷기 보폭·이동 속도와 변신 프레임별 길이·경직을 게임 프레임·실제 크기·실제 속도로 재생하며 사용자가 정한다.
- 상태: 도구 완료(2026-11-20, 헤드리스 Edge 렌더 확인). 변신 값 반영 완료(2026-11-20, `CrayonHeroAttackAnimationVerification.Verify` 통과). 걷기는 도구에선 정상이라 큰 방 원인 분석으로 넘김.
- 실행 방법은 `docs/reference/05-development-setup.md`의 같은 이름 항목.

### 새마음금고 기둥 전용 원화 검증 (2026-11-20)

- `SaemaeumGoldPillarArtworkVerification.Verify` 구현·배치 통과. 정상 원화와 3×2 손상·파괴 시트 로드, 1타 작은 균열·2타 큰 균열 표시, 지면 피벗 보정·공통 배율, 파괴 4셀 순서·유지·완전 감쇠, 3타 비활성화와 재타격 거부를 검사한다.
- 실행 메뉴와 실제 Play 확인 경로는 `docs/reference/05-development-setup.md`의 새마음금고 황금 기둥 원화 검증 절을 따른다. 실제 화면 검수는 대기 상태다.

### 새마음금고 메테오 원화 검증기 (2026-11-20)

- SaemaeumGoldMeteorArtworkVerification.Verify 구현 및 단독 Unity 배치 통과.
- 리소스 해상도·임포트, 낙하 셀 순서·기준점·방향, 폭발 4단계·완전 소멸을 확인한다.
- 실제 실행법: docs/reference/05-development-setup.md. Play 미술 검수는 자동 검증과 별도이며 대기 상태다.

### 황금 용사 트럭 소리 타이밍 에디터 (2026-11-30, Defeat-6 소리)

- [x] `tools/truck-defeat-editor/build.py` + `template.html`: 이전 트럭 연출 에디터(`output/crayon-hero-truck-defeat`)에
  소리 트랙(파형, 시점 이동·앞부분 자르기·길이·끝 페이드·볼륨·끄기·단독 듣기, 재생과 동기화)을 더해
  `tmp/truck-defeat-editor.html`을 만든다. 기본값은 Unity Setup 코드에서 읽는다.
- [x] 소리는 `CrayonHeroTruckDefeat.TruckSound`(기준 시점 + 오프셋, 녹음 구간, 페이드)로 Prefab에 들어가고
  `CrayonHeroTruckDefeatView`가 시점에 `CombatSfx.PlaySpan`으로 재생한다. 볼륨은 `CombatSfxSetup` 큐 볼륨이다.
- [x] 헤드리스 Edge에서 페이지 자체 검사(`#selftest`)와 4개 음원 디코딩·길이 확인. 실제 청취 판단은 사용자 확인 항목이다.

### 사운드 믹서 (2026-11-20, Sound-3)

- [x] `tools/sound-mixer/build.py`: `CombatSfxSetup.Cues`(큐·파일·볼륨·재생 간격·길이 상한)와 BGM 경로를 읽어
  `tmp/sound-mixer.html`을 만든다. 실제 `game/Assets/Audio` 파일을 상대 경로로 재생하므로 서버·인터넷이 필요 없다.
- [x] 게임 기본 설정(마스터·BGM·효과음 100%)에서 각 효과음을 Unity와 같은 선형 볼륨으로 재생, 여러 소리 동시 재생,
  게임 주기에 맞춘 반복 재생(간격 편집 가능), BGM 반복 재생과 믹스 게인, 그룹·검색 필터, 브라우저 자동 저장.
- [x] 바뀐 값만 `CombatSfxSetup.Cues` 형식으로 내보낸다. 게임 파일에는 자동으로 쓰지 않는다.
- [x] 헤드리스 Edge에서 48개 큐·6개 그룹·BGM 2곡 렌더 확인. 실제 청취 판단은 사용자 확인 항목이다.
- [x] 2026-11-21 새 후보 비교: `build.py`의 `CANDIDATES`에 적은 미반입 음원(`tmp/sound-candidates/`)을 현재 큐와 나란히
  재생하고 볼륨·시작·길이·페이드아웃·반복 간격을 조절해 내보낸다. `CANDIDATE_SCENES`는 여러 소리를 게임 타이밍대로 겹쳐
  재생하며 `editable` 장면은 겹마다 시작 시점 슬라이더가 있다. 반입이 끝난 뒤에는 장면이 실제 큐로 재생된다(54개 큐).
  헤드리스 Chrome으로 렌더와 길이 로드를 확인했다.
- 실행법은 [개발 환경](../../reference/05-development-setup.md)의 “사운드 믹서”.


### NPC·아이템 UI 외형 보정 도구 (2026-11-21)

- 구현: `InGameUiPolishSetup`은 기존 Scene·상점 Prefab의 관련 외형만 보정하며, `InGameUiPolishVerification`은 전체 화면 확인창 영역·원화 연결·입력 통과·NPC 이름 숨김·말풍선 텍스트 영역을 검사한다.
- 검증: Unity 6000.3.22f1 `SetupAndVerifyBatch` 통과. 실제 Play의 창 비율 변경·입력·미술 확인은 별도 수동 항목이다. 사용법은 `docs/reference/05-development-setup.md`의 NPC·아이템 UI 외형 보정을 참고한다.

- 말풍선 후속 수정: 리본 원화를 제거하고 작은 흰색·검정 테두리 기본 말풍선으로 변경했다. 최대 텍스트 폭 1.55 월드 단위, 자동 줄바꿈·높이 확장, `상점 열기` 안내를 적용했다. 이번 배치 검증은 같은 프로젝트를 연 Unity Editor 때문에 시작 전 종료(코드 1)되어 미실행이며, Prefab 직렬화와 코드 정적 검사만 완료했다. 기존 통과 기록은 수정 전 결과다.

- 후속 폭·문구 조정: 기본 인사가 한 줄에 들어가도록 최대 텍스트 폭을 2.0으로 변경하고 안내를 정확히 `[E]상점열기`로 표시한다. 검증기에 기본 인사의 한 줄 표시 조건을 추가했다. 이번 조정은 정적 검사만 수행했다.


### Loading-0 전용 검증 (2026-11-21)

- 목적: 인게임 진입·종료 로딩에서 승인된 배치와 비동기 전환의 입력/시간·Run 결과 보존을 함께 확인한다.
- 산출물: `RunLoadingScreenVerification.Verify`(Scene 변경 없는 UI·자산 검사), `RunLoadingScreenPlayVerification.RunBatch`(시작·재시작·홈 복귀·결과 복귀의 실제 Play 검사).
- 상태: 구현, 런타임·Editor 컴파일, 수정 후 전용 Edit 및 Play 배치 통과(`output/run-loading-screen-play-final.log`, 종료 0). 시작·재시작·홈 복귀·재진입·결과 복귀를 검사했다. 두 해상도의 시각 검수는 별도다. 실행법과 수동 경로는 [개발 환경 설정 가이드](../../reference/05-development-setup.md)의 Loading-0 절을 따른다.

### 크레용사용 검흔 미리보기 (2026-11-23)

- 목적: 28번 §10.4의 검흔을 Unity 독립 미리보기로 검수한 뒤 게임 연결 여부를 결정한다. v3는 사용자가 방향을 수용한 8프레임 이미지 시안의 검광 질감에 메시·셰이더를 합성한다.
- 구현: `CrayonRiftVisual`과 `CrayonRift.shader`의 같은 시계·레이어를 `CrayonRiftPreview`의 격리된 Scene 뷰와 배치 렌더에서 사용한다. 시간·속도·길이·폭·대각선 방향·레이어 표시를 조절한다. 원본 Scene/Prefab을 저장하거나 게임 공격을 실행하지 않는다.
- 상태: 미술 시안 구현. 사용자 미술 검수와 실제 보스 공격 연결은 대기. 실행법은 05번 문서의 “크레용사용 검흔 미리보기”.
- v1 배치: `CrayonRiftPreview.VerifyAndExportBatch` 통과(`output/crayon-rift-unity-final.log`, Unity 종료 코드 0). 사용자 외형 검수에서는 거절됐다. v2는 예고를 작게 독립 조절하고 검은 열린 공간·보랏빛 흐름·순간 섬광·파편으로 다시 구성했다. 이전 42프레임 통과 기록은 v2 검증 근거로 사용하지 않는다. Scene 뷰 직접 조작·창 수명주기·사용자 미술 검수는 별도 미확인 항목이다.
- v2 배치: 중간본은 원본 프로젝트에서 통과(`output/crayon-rift-v2-main.log`, 종료 0). 외곽 흐름 최종 조정은 원본 프로젝트의 병행 배치 잠금 때문에 같은 코드·셰이더와 참고 원화만 복사한 임시 Unity 프로젝트에서 검증·렌더했다(`output/crayon-rift-v2-isolated-final.log`, 종료 0, 85프레임). 작은 예고·레이어 토글·시간 전환·되감기 검사 통과. 셰이더 SHA-256 일치 확인. 사용자 미술 검수 대기이며 게임 공격 연결은 하지 않았다. 세부 기록은 `docs/art-prompts/crayon-rift-prototype.md`.
- v3 배치: 독립 Unity 프로젝트에서 `CrayonRiftPreview.VerifyAndExportBatch` 통과(`output/crayon-slash-v3-reviewed.log`, 종료 0). 소용돌이·중앙 벌어짐을 제거하고 시안 원화의 은백색 검광을 끝에서 끝으로 드러낸다. 작은 반투명 빨간 예고·레이어 분리·시간 전환·되감기와 85프레임 렌더를 확인했다. 소스·원화·meta 5개 파일의 SHA-256 일치 확인. 미술 검수 대기, 게임 공격에는 미연결이다.

### Blender Python 이펙트 제작 연결 (2026-11-23)

- 목적: AI가 무료 외부 제작 도구를 통해 이펙트 형태·레이어·애니메이션을 반복 제작하고 Unity 연결 전 렌더를 확인한다.
- 구현: `tools/blender/run.py`, `tools/blender/smoke_preview.py`. 공식 Blender 4.5.9 LTS 포터블은 Git 제외 경로 `tmp/blender/`에 설치하고 공식 SHA256과 대조했다. MCP 및 유료 애드온 없이 Python 배치로 실행한다.
- 상태: 연결 검증 완료. 기본 명령 종료 0, `BLENDER_CONNECTION_OK`, 레이어·키프레임이 있는 `.blend`와 512×512 투명 RGBA PNG 생성 및 알파 범위 0~255 확인. 로그는 `output/blender-smoke/blender.log`.
- 한계: 샘플은 기술 연결 확인용 도형이다. 전체 애니메이션 시퀀스, 최종 미술 승인, Unity 임포트·게임 이벤트 연결은 미수행. 실행법은 05번 문서와 `tools/blender/README.md`.

### Unity MCP·Effekseer 이펙트 제작 연결 (2026-12-05)

- 목적: AI가 이펙트를 감으로 만들지 않고 실제 Play 화면을 캡처해 보며 반복 조정하게 한다. 무료 도구만 사용한다.
- Unity MCP: MCP for Unity(CoplayDev, MIT) `v10.3.0`을 `game/Packages/manifest.json`의 git 의존성으로 추가했다. Claude Code에는 로컬 범위로 `unityMCP`(HTTP `http://localhost:8080/mcp`)를 등록했다. 서버 실행에 필요한 uv 0.13.13은 winget으로 설치했다.
- Effekseer: 무료 파티클 이펙트 에디터(MIT) 1.80.8 Windows 포터블을 Git 제외 경로 `tmp/effekseer/`에 풀었다. 샘플 이펙트 38개 포함. Unity 런타임 플러그인은 URP 2D Renderer 호환이 확인되지 않아 아직 프로젝트에 넣지 않았다.
- 상태: Unity 배치 실행으로 패키지 임포트·컴파일 통과(종료 0, `error CS` 0건). uvx로 서버 패키지 `mcpforunityserver` 실행 확인. 열린 Editor에서 서버 시작·Claude Code 연결·Game 뷰 캡처는 미확인.
- 확인된 부족점: 카메라 후처리가 꺼져 있고(`SampleScene` 카메라 `m_RenderPostProcessing: 0`) 기본 Volume의 Bloom 강도가 0이다. 빛나는 이펙트가 번지지 않는 원인 후보다. 변경은 Play A/B 확인 후 결정한다.

### 권능 타이밍 에디터

- 권능 6종의 런타임 이펙트를 Unity Edit Mode에서 미리보고, 파형과 숫자 필드로 시작점·트림·페이드·볼륨을 조절한다.
- 팝핀스타는 `Assets/Resources/PoppinStarTiming.asset`, 다른 권능은 `Assets/Resources/PowerSoundTiming.asset`에 저장한다. 게임과 Unity 미리보기가 같은 에셋을 읽는다.
- 검증 상태는 `PoppinStarTimingVerification.Verify`의 권능 6종 렌더와 오디오 믹스·재생 검사, `Week27Power1Verification.Verify`의 권능 발동·피해 검사를 통과했다. 확장된 창 조작과 게임 내 청음은 수동 확인 항목이다.
- 실행법은 [개발 환경 설정 가이드](../../reference/05-development-setup.md)의 “권능 타이밍 에디터”를 따른다.
