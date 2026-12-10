# 이펙트 제작 도구 조사 메모

작성일: 2026-11-30. 조사 메모이며 도입 결정이나 구현 완료를 의미하지 않는다.
제작 기준은 [전투 이펙트 제작 가이드](../reference/25-combat-effects-guide.md)를 따른다.
도입하기로 정한 도구는 [개발 도구 계획](../plans/active/13-development-tooling-plan.md)과 가이드의 "외부 제작 도구 선택" 표로 옮긴다.

## 1. 조사 배경

- Claude는 이미지를 직접 생성하지 못한다. 지금까지 원화는 주로 GPT 이미지 생성을 사용했는데 품질이 만족스럽지 않았다.
- 이미지 생성 모델의 공통 약점은 투명 배경 처리, 프레임 사이의 형태 일관성, 크기·방향·기준점 지정이다.
  GPT만의 문제가 아니다.

## 2. 커뮤니티에서 확인한 흐름

Reddit은 검색 도구로 접근할 수 없어 제외했다. 출처는 Hacker News, Real Time VFX 포럼, 개발자 데브로그,
GitHub 공개 프로젝트다. 개인 경험담이며 업계 전체 조사가 아니다.

| 관찰 | 근거 |
|---|---|
| Claude Code에서 이미지를 만들 때는 Gemini(Nano Banana)를 MCP나 스킬로 연결하는 경우가 많다. 이미지 한 장에 약 7~15센트 | HN "Generate images with Claude Code", Godogen 스레드 |
| 2D 애니메이션 프레임의 형태 일관성은 아직 해결되지 않았다. Claude Code의 가장 약한 영역으로 시각 디자인을 꼽는 의견이 있다 | HN Godogen·"Claude Code is all you need" 댓글 |
| VFX 현업자는 AI를 플립북·텍스처 제작 속도를 높이는 보조 도구로 쓴다. 전문가가 방향을 잡지 않으면 결과가 평범해 보인다 | Real Time VFX 포럼 |
| 에이전트가 셰이더·에디터 스크립트를 작성하고, 엔진을 MCP로 조작해 캡처를 보며 스스로 검수하는 흐름이 생기고 있다 | HOLD THE SHOT 데브로그(Claude Code + Unreal MCP) |
| 셰이더·절차적 생성은 공개 예제가 많아 에이전트가 특히 잘한다 | Medium 분석(필자 한 명의 의견) |
| GPT Image 2.5는 투명 배경을 지원하고, Nano Banana 2.1은 JPEG로만 출력한다. 우회로는 검정·흰 배경에 각각 그린 뒤 차이로 알파를 계산하는 방법이 있다 | fal 비교, Medium 투명 배경 글 |

업체가 직접 쓴 글(Spritefy, SpriteCook, Ludo, Sprixen, GameLabs 등)은 기능 설명만 있고 품질 근거가 없어 판단에서 제외했다.

## 3. effekseer-vfx-skill 검토 (2026-11-30)

저장소: https://github.com/kanaworksai-hue/effekseer-vfx-skill
MIT, 스타 192, 2026-10-10 생성, 마지막 커밋 2026-10-29(v0.3). CI·pytest가 있고 Windows를 지원한다.

### 구성
- 절차적 제작: 브리프 → 텍스처 → Python 레시피 → EffekseerCore 빌드 → Godot 연속 캡처 → 수정 반복 → 별도 에이전트의 독립 검수.
  **Godot 전용**이다.
- 비디오 플립북(v0.3): 이미지-투-비디오 모델이 움직임을 그리고, CLI가 이를 시트로 만든다. Unity URP 패키지를 포함한다.
- 이미지 생성은 포함하지 않는다. 복잡한 형태는 외부 이미지 모델을 쓰라고 명시한다.

### 이 프로젝트와 맞지 않는 부분
- 프로젝트는 Unity 6000.3, URP 17.3, 2D다. 절차적 제작과 자동 검수를 쓰려면 Godot이 따로 필요하다.
- Unity 패키지(`com.vfx-skill.flipbook`)는 3D 전투용 자체 런타임(`ElementSkill`, `ElementProfile`, `IElementHitReceiver`, 데모 씬)이다.
  카메라 거리 기준 설정과 깊이 텍스처가 필요한 소프트 파티클을 전제한다. 기존 전투 시스템과 겹치므로 `vfx unity-install`은 쓰지 않는다.

### 가져올 만한 부분
- **비디오 → 플립북 처리**(`video-first-frame`, `video-flipbook`, `video-grade`, `texture-audit`).
  Python 3.11과 ffmpeg만 있으면 되고, 결과는 PNG 시트와 json이라 엔진과 무관하다.
- 클립 프롬프트 규칙: 카메라 고정, 순수 검정 배경, 효과만 화면에 둔다, "화면 밖으로 나가지 않음"을 명시한다,
  원하지 않는 상투적 결과를 이름으로 막는다("버섯구름 아님"), 초 단위로 움직임 단계를 나눈다,
  첫 프레임은 원화, 마지막 프레임은 검정(반복 효과는 첫 프레임과 같은 이미지).
- 시트 처리 규칙: 전체 프레임에 같은 크롭 영역을 적용해 떨림을 없앤다, 셀마다 투명 테두리를 두고 남은 알파가 있으면 실패 처리한다,
  시작 섬광 프레임은 건너뛰고 엔진에서 크기를 키운다, 밉맵을 끄고 2의 거듭제곱으로 리사이즈하지 않는다.
- 색 단계 통일(grade): 속성 하나당 하나의 명암 단계(어두운 테두리 → 본체 → 밝은 부분 → 뜨거운 중심)를 모든 시트에 적용한다.
- 독립 검수: 제작한 에이전트가 아닌 별도 에이전트가 레시피를 보지 않고 연속 캡처만 기준표로 채점한다.
  기준표는 `assets/review_rubric.json`, `assets/sequence_rubric.json`을 참고한다.

## 4. 현재 이펙트에 도입하면 개선을 기대할 수 있는 것

현재 상태: 메시 + 셰이더 + 파티클 합성(가이드 §1), Blender Python 외부 제작, Scene 뷰 미리보기, `CameraShake`·`HitStop`이 이미 있다.
AI 이미지는 원화·형태 후보로 쓰고, 프레임 애니메이션은 일부 효과(폭발, 메테오 등)에 남아 있다.

| 순위 | 도입 후보 | 해결하는 문제 | 적용 대상 예 | 비용·전제 |
|---|---|---|---|---|
| 1 | **연속 캡처 필름스트립 자동 생성** | Claude가 움직임을 볼 수 없어 "느낌"을 검수하지 못한다. 정해진 시각마다 캡처해 한 장으로 묶으면 Claude가 타이밍·소멸·가림을 직접 확인하고 반복 수정할 수 있다 | 모든 실시간 합성 효과 | Unity 배치에서 기존 Scene 뷰 미리보기 시계를 이용해 RenderTexture로 캡처하는 Editor 도구. 무료 |
| 2 | **시트 품질 자동 검사** | 셀 경계 알파 잔여, 빈 칸, 프레임별 위치 흔들림, 기준점 불일치를 지금은 눈으로 확인한다 | `Resources/CombatEffects`와 캐릭터 시트 PNG | Python 스크립트. 무료. 가이드 §6 규칙을 자동화 |
| 3 | **색 단계 통일(grade)** | AI로 만든 원화마다 색·질감이 제각각이다. 같은 속성 효과를 같은 3~4단계 명암으로 맞춘다 | 새마음 금 메테오·기둥, 크레용 금빛 공격 시트 등 | Python 처리. 무료. 원본은 보존하고 결과만 비교 |
| 4 | **비디오 모델 → 플립북** | 모양이 이어서 변하는 효과(불 → 연기, 팽창 → 붕괴)는 셰이더로 어렵고, 이미지 AI는 프레임 일관성이 없다 | 폭탄 폭발(가이드 §10의 "발생·팽창·붕괴" 보강 후보), 크럼 죽음 폭발, 머핀 폭발, 금 기둥 파괴 | 첫·마지막 프레임을 받는 이미지-투-비디오 모델(Seedance, Kling, Veo 등) 필요. 유료 가능성. 상업 이용 조건 확인 |
| 5 | **원화 모델 교체 또는 병행(Gemini)** | GPT 원화 품질 불만 | 새 원화·형태 후보 | API 키·비용. MCP 연결 시 사용자 승인. 가산 블렌딩 효과는 검정 배경 출력을 그대로 쓸 수 있다 |
| 6 | Unity MCP(Play 화면 조작·캡처) | 실제 Play 검수를 에이전트가 일부 수행한다 | 최종 Play 확인 보조 | 1번으로 대부분 대체 가능. 다중 인스턴스 잠금·권한 확인 필요 |

추천 순서: 1·2는 비용이 없고 이후 모든 작업의 검수 품질을 올리므로 먼저 한다.
3은 기존 시트에 바로 시험할 수 있다. 4는 비디오 모델 이용 여부를 정한 뒤 폭탄 폭발 하나로 시험한다.

### 도입하지 않을 것
- effekseer-vfx-skill 플러그인 전체 설치와 `vfx unity-install`: 3D 런타임이 기존 전투 시스템과 겹친다.
- Godot 기반 절차적 제작: 엔진을 하나 더 유지해야 한다. 필요한 아이디어(독립 검수, 연속 캡처)만 Unity에서 구현한다.
- 업체 MCP(Spritefy, SpriteCook 등): 픽셀아트 위주이거나 품질 근거가 없다. 필요해지면 무료 체험으로 비교한다.
- AetherFX: 미검토. 필요해지면 Unity 지원 여부부터 확인한다.

## 5. 남은 결정

- 이미지-투-비디오 모델을 쓸지, 쓴다면 어떤 서비스와 비용 범위로 할지.
- 원화 생성을 Gemini로 바꿀지, GPT와 병행 비교할지.
- 1번 필름스트립 도구를 Scene 뷰 미리보기가 있는 효과부터 적용할지.

## 출처

- [Show HN: Claude Code skills that build complete Godot games](https://news.ycombinator.com/item?id=47400868)
- [Show HN: Generate images with Claude Code](https://news.ycombinator.com/item?id=46917198)
- [Open-source harness that makes Claude better for game dev (HN)](https://news.ycombinator.com/item?id=50578508)
- [Claude Code is all you need (HN)](https://news.ycombinator.com/item?id=44864185)
- [Real Time VFX: AI is able to create super complex effects now](https://realtimevfx.com/t/ai-is-able-to-create-super-complex-effects-now/31737)
- [HOLD THE SHOT devlog #4](https://bixboy1.itch.io/hold-the-shot/devlog/1780626/devlog-4-glass-box-how-we-made-hold-the-shot-with-ai-agents)
- [AI Coding Tools for Video Game Development (Medium)](https://chierhu.medium.com/ai-coding-tools-for-video-game-development-a-first-principles-analysis-of-what-actually-works-90dfa10edd13)
- [effekseer-vfx-skill](https://github.com/kanaworksai-hue/effekseer-vfx-skill), [video-flipbook.md](https://github.com/kanaworksai-hue/effekseer-vfx-skill/blob/main/skills/effekseer-vfx/references/video-flipbook.md)
- [AetherFX](https://github.com/holokat/AetherFX)
- [Nano Banana 2.1 vs GPT Image 2.5 (fal)](https://fal.ai/learn/devs/nano-banana-2-1-vs-gpt-image-2-5)
- [Generating transparent background images with Nano Banana Pro 2](https://jidefr.medium.com/generating-transparent-background-images-with-nano-banana-pro-2-1866c88a33c5)
