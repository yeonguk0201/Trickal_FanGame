# 전적 사이트 시안 v1 (Site-0)

`home.html`부터 브라우저에서 열고 헤더로 다른 탭을 오가면 된다. 공통 색·헤더·푸터·버튼은 `site.css`와 `site.js`에 있고,
에셋은 `assets/`에 있다. 제목 글꼴 ONE 모바일POP은 라이선스상 파일을 재배포할 수 없어 눈누 CDN에서 불러오므로,
오프라인에서는 기본 글꼴로 보인다. 배치는 [38번 계획 §4.2](../../plans/active/38-beta-launch-and-site-renewal-plan.md)의
2026-12-07 사용자 결정을 따른다. 데이터는 모두 시안용 예시다.

| 파일 | 탭 | 내용 |
| ---- | -- | ---- |
| `home.html` | 홈 | 아래 §홈 |
| `records.html` | 전적 | 큰 닉네임 검색창(배너 안), 결과 카드(초상·요약 칩·전적 보기), 결과 없음 상태, 기록 저장 안내 3칸. `?q=닉네임`을 받는다 |
| `user.html` | 전적 → 사용자 | 요약 5칸, 캐릭터 진행(레벨·경험치·저학년/고학년 스킬·스킬 포인트), 최근 10판 도달 층 막대(클리어 ★), 모험 전적 목록(결과·캐릭터·층·시간·아티팩트 아이콘·날짜·상세)과 페이지 |
| `rankings.html` | 랭킹 | 최고 도달 층·클리어 타임·클리어 횟수 탭, 정렬 기준 한 줄, 1~3위 시상대(1위 왕관), 4~10위 목록 |
| `statistics.html` | 통계 | 요약 6칸, 집계 기준, 캐릭터(준비 중 실루엣), 아티팩트 선택률 막대와 획득 후 클리어율, 층별 도달률·사망률·클리어율을 지표별로 따로 |
| `feedback.html` | 피드백 | 배너의 글쓰기 버튼, 종류 필터, 게시판 목록(비공개 글은 자물쇠와 `비공개 글입니다`), 알려진 문제·제보 팁. 글쓰기·비공개 열기·글 보기 창 |
| `download.html` | 헤더 다운로드 버튼 | 버전 카드와 다운로드 버튼, 설치·실행 4단계와 Windows 보호 안내, 패치 노트, 베타 전적 초기화 안내, `#guide` 플레이 가이드(조작·진행·아이템 종류) |

시안 검토용 장치: `records.html`의 `결과 있음/없음` 전환, `feedback.html#write`·`#unlock`·`#view`로 창을 바로 연다.
Run 상세 페이지는 이번 시안에 없다(목록의 `상세 →`는 자리표시).

## 홈

- **헤더(모든 탭 공통)**: 로고 | 홈 · 전적 · 랭킹 · 통계 · 피드백 | 닉네임 검색창(PC 전용) · 다운로드 강조 버튼.
  맨 위에서는 투명하고, 스크롤할수록 진해져 히어로(다른 탭은 도서관 배경 배너)가 끝나 크림 배경이 나올 즈음 불투명(남색
  92%)이 된다.
  폭 1080px 이하에서는 검색창을 빼고, 820px 이하에서는 메뉴를 햄버거로 접는다.
- **히어로**: 메뉴 도서관 배경 위에 좌측 소개 영상(16:9, YouTube 임베드 자리), 우측 로고·배지·한 줄 소개·설명·
  `Windows 다운로드`/`플레이 가이드` 버튼·대상 OS·용량.
- **본문**: 공지 한 줄 → 특징 3칸 → 기본 조작표 + 피드백 안내(전적·랭킹·통계 바로가기).
- **특징 3칸**: 방 정리는 게임 화면. 아이템 조합은 아티팩트(황금 왕관)·권능(팝핀 스타, 가운데)·스펠(멜룬카드)을 모서리
  둥근 원화 카드로 살짝 겹쳐 놓고, 배경이 투명한 원화는 색 바탕을 깐다. 보스는 카드 없이 흰 테두리를 입힌 원화만
  크레용사용(가운데, 앞)은 크게 두고 허리 정도에서 잘리게 한다. 부스러기·새마음 금고는 더 작게 뒤에서 양옆으로 기울여 겹친다. 이름은 없다.
- **푸터**: 비공식 팬게임 고지, 다운로드·크레딧·피드백 링크.
- 색은 게임 메뉴(Menu-0) 팔레트: 크림 종이, 보라 리본, 연두 주 버튼, 금 테두리. 제목 글꼴은 ONE Mobile POP.

## 자리표시

- 영상: 실제 소개 영상 공개 뒤 YouTube 주소로 바꾼다. 지금은 보스전 캡처를 포스터로 쓴다.
- 스크린샷: `docs/media/gameplay/*.gif`에서 뽑은 프레임이다. Development Build 표시와 디버그 문구가 보이므로 Build-0 빌드에서
  다시 캡처한다.
- 용량·업데이트 날짜·공지 문구는 임시 값이다.
- 다운로드 버튼은 파일 호스팅(§6 G1)이 정해지면 연결한다. 용량은 실제 빌드 뒤 채운다.
- 알려진 문제·패치 노트·게시판 글은 예시 문구다.
- 조작표는 2026-12-07 코드 기준(`PlayerSkill` Space, `PlayerUltimate` Q, `PlayerSpellSlot` Shift, `PlayerPowerSlot` R,
  `PlayerBombController` F, `PlayerAttack` 방향키, Esc 일시정지)이다. exe 이름은 `productName`(TrickalFanGame)을 따른다. Site-2에서 다시 맞춘다.

## 에셋 출처

| 파일 | 원본 |
| ---- | ---- |
| `assets/logo.png` | `game/Assets/Art/UI/Menu/UI_Menu_Title_Logo.png` (720px로 축소) |
| `assets/library-bg.jpg` | `game/Assets/Art/UI/Menu/UI_Menu_Background_Library.png` |
| `assets/room-combat.jpg`, `crumb-boss.jpg` | `docs/media/gameplay/*.gif` 프레임 |
| `assets/item-*.png` | `game/Assets/Resources/UserArtwork/` 의 `artifact-golden-crown`·`active-poppin-star`·`jjangsem-melune-card` |
| `assets/boss-*.png` | `game/Assets/Art/Bosses/FairyKingdom/` 의 `Boss_Buseureogi`·`Boss_크레용사용`·`Boss_SaemaeumGeumgo` (여백 자름, 흰 테두리 12px를 입힘) |
| `assets/icons/artifact-*.png`, `assets/erpin.png` | `game/Assets/Resources/UserArtwork/`, `game/Assets/Art/Characters/Player/Character_Erpin.png` (축소) |
| `assets/crown.png` | `game/Assets/Art/UI/Menu/UI_Menu_Icon_Crown.png` |
