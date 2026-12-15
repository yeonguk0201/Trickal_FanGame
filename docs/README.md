# 문서 색인

문서 번호는 본문에서 "26번", "28번 §10.4"처럼 부르는 이름이라 폴더를 옮겨도 바꾸지 않는다. 새 문서는 마지막 번호 다음
번호를 쓴다(지금 마지막은 42).

| 폴더 | 넣는 문서 |
| ---- | --------- |
| [`game/`](game/README.md) | 게임 대표 문서: 지금 게임에 있는 캐릭터·아이템·재화·방·적·보스·조작과 화면 이름. 기능이 바뀌면 같은 조각에서 고친다 |
| `reference/` | 지금 게임·코드의 기준이 되는 정리 문서: 설계, 계약, 제작 가이드, 실행 방법 |
| `plans/active/` | 남은 조각이 있는 계획. 남은 일이 없어지면 `plans/done/`으로 옮긴다 |
| `plans/done/` | 끝났거나 남은 일을 다른 계획으로 넘긴 계획. 구현 기록과 결정 근거로 남긴다 |

계획을 옮기면 저장소 전체에서 옛 경로(`docs/plans/active/NN-...`)와 상대 링크를 함께 고친다.

## 진행 중 계획 — `plans/active/`

| 문서 | 내용 | 남은 일 |
| ---- | ---- | ------- |
| [02 개발 로드맵](plans/active/02-roadmap.md) | 장기 범위와 Phase | Phase 7 배포, Phase 8 |
| [12 아티팩트·스펠 후보](plans/active/12-artifact-spell-candidates.md) | 아이템 아이디어와 확정 효과의 원문 | 계속 추가 |
| [13 개발 도구 계획](plans/active/13-development-tooling-plan.md) | 검증·생산성 도구 트랙 | 도구별 다음 점검 |
| [32 교단과 비밀방 특수화](plans/active/32-chapel-plan.md) | 교단, 특수 비밀방 | Chapel-2 스피키 전투, Unlock-0·1 |
| [34 행운 스탯](plans/active/34-luck-plan.md) | 행운, 클로버·꽃 | Field-0 비밀방·해금 |
| [35 사용자 아이디어 아티팩트·스펠](plans/active/35-remaining-artifacts-spells-plan.md) | 남은 아이템 4~5종 | 전부 미구현 |
| [38 베타 공개·사이트 리뉴얼](plans/active/38-beta-launch-and-site-renewal-plan.md) | 실제 빌드, 사이트, 공개 | Build-0, Site-2·3, Beta-0 |
| [40 여러 칸 방](plans/active/40-multi-cell-rooms-plan.md) | ㄱ·ㄴ자 방(격자 3칸) | Ell-0~3 전부 |
| [41 도전과제·계정 해금](plans/active/41-achievements-plan.md) | 공용 해금 구조, 클로버·꽃 해금 | Achv-0~3 전부, G1~G4 |
| [42 베타 피드백 패치](plans/active/42-beta-feedback-patch-plan.md) | 난이도 3단계(버터·기본·칸나), 도움말, 편의성 | Diff-0~3, Help-0, Codex-1, Wave-0, Tele-0~2, Occl-0, Drop-0, Art-0, QoL-0~3, Power-3 |

## 기준 문서 — `reference/`

프로젝트·구조

| 문서 | 내용 |
| ---- | ---- |
| [00 프로젝트 개요](reference/00-project-overview.md) | 목적과 범위 |
| [01 기술 스택](reference/01-tech-stack.md) | 사용 기술 |
| [04 아키텍처](reference/04-architecture.md) | 시스템 구조와 데이터 흐름 |
| [05 개발 환경 설정](reference/05-development-setup.md) | 실행 방법, 검증기·도구 사용법 |
| [06 Database](reference/06-database.md) | 데이터 모델 |
| [07 API](reference/07-api.md) | API 계약 |
| [08 Project Structure](reference/08-project-structure.md) | 디렉터리와 책임 |

게임 설계·계약

| 문서 | 내용 |
| ---- | ---- |
| [03 게임 디자인](reference/03-game-design.md) | 게임 규칙과 콘텐츠 |
| [12 스킬·메타 시스템](reference/12-skill-system-plan.md) | 시스템 의존성 순서(확정 설계) |
| [23 아이템 분류·저장 계약](reference/23-item-classification-contract.md) | 아이템 종류·ID·저장 |
| [24 공격 변화 조합 계약](reference/24-attack-modifier-contract.md) | 공격 변화·상태이상 |
| [27 영구 엘리프 계약](reference/27-permanent-elif-contract.md) | 엘리프 획득·사용·저장 |
| [16 UI 규격](reference/16-ui-spec.md) | 화면 규격 |
| [11 원작 아티팩트 참고표](reference/11-artifact-reference.md) | 원작 카드 정리(원문은 `reference/sources/`) |

제작 가이드

| 문서 | 내용 |
| ---- | ---- |
| [25 전투 이펙트 제작](reference/25-combat-effects-guide.md) | 이펙트 제작·검수 순서 |
| [31 방 Layout 작성](reference/31-room-layout-guide.md) | 텍스트 방 Layout |
| [17 캐릭터 에셋](reference/17-character-asset-guide.md) | 캐릭터 스프라이트 규칙 |
| [22 요정마을 에셋](reference/22-fairy-village-artwork.md) | 방 벽·문 에셋 |
| [인게임 연출 에셋](reference/ingame-presentation-asset-guide.md) | 배너·제단·HUD 연출 에셋 |
| [Run 결과 UI 컴포넌트](reference/run-result-component-guide.md) | 결과 화면 컴포넌트 |
| [오디오 출처](reference/audio-sources.md) | 효과음·BGM 출처와 크레딧 |

## 끝난 계획 — `plans/done/`

| 문서 | 내용 |
| ---- | ---- |
| [09 첫째 달](plans/done/09-first-month-plan.md) · [10 둘째 달](plans/done/10-second-month-plan.md) · [14 셋째 달](plans/done/14-third-month-plan.md) · [15 넷째 달](plans/done/15-fourth-month-plan.md) | 월별 실행 계획 |
| [19 다섯째 달](plans/done/19-fifth-month-plan.md) · [20 Play-1 플레이테스트](plans/done/20-fifth-month-playtest.md) | 탐색 자원, Layout, 방 난이도 |
| [21 여섯째 달](plans/done/21-sixth-month-plan.md) | 상자, 스펠·짱셈스펠, 상점 |
| [26 일곱째 달](plans/done/26-seventh-month-plan.md) | 함정, 신규 적, 권능(남은 Build-0은 38번) |
| [18 요정왕국 적·보스](plans/done/18-fairy-kingdom-enemy-boss-plan.md) | 일반 적과 층별 보스 선정 |
| [28 체급·적 구성·드롭률](plans/done/28-difficulty-enemies-drops-plan.md) | 체급 곡선, 아이템 풀, 드롭률 |
| [29 순수 스탯 아티팩트](plans/done/29-pure-stat-artifacts.md) | 순수 스탯 아이템 확정 값 |
| [30 베타 공개 전 작업](plans/done/30-beta-release-plan.md) | 서버·오프라인, 베타 조정(남은 Build-0·Beta-0은 38번) |
| [33 권능 충전·다시 뽑기](plans/done/33-power-charge-and-reroll-plan.md) | 권능 충전, 배터리, 다시 뽑기·마술도구·가짜마법 |
| [39 도감](plans/done/39-codex-plan.md) | 도감 화면과 획득 기록 |
| [36 지속 효과 HUD](plans/done/36-status-effect-hud-plan.md) | 좌하단 효과 아이콘 줄 |
| [37 크레용사용 도약 패턴](plans/done/37-crayon-hero-leap-patterns-plan.md) | 추격 조정, 도약·근접 콤보 |

## 그 밖의 폴더

| 폴더 | 내용 |
| ---- | ---- |
| `feedback/` | 공개 빌드별 플레이어 피드백 분석(원문은 로컬 전용, git 제외) |
| `troubleshooting/` | 문제 해결 기록 |
| `drafts/`, `idea-implementation/`, `temp/` | 초안·임시 메모 |
| `reference/sources/` | 나무위키 원문 보관 TXT |
| `art-prompts/`, `art-references/`, `ui-mockups/`, `media/`, `verification/` | 원화 프롬프트, 참고 이미지, UI 시안, 영상·캡처 |
