# 크레용사용 대쉬 검기 — Blender

2026-12-05. [28번 계획 §10.4.2](../../plans/done/28-difficulty-enemies-drops-plan.md)의 대쉬 검기 전용 원화.
사용자 참고 이미지(은백색 초승달 검기, 뒤로 흩날리는 속도선, 앞쪽 가장자리의 강한 빛)를 방향만 참고했고
참고 이미지를 텍스처로 쓰지 않았다.

- v1: 은백색 초승달(호 반각 58도). Play 피드백 "빛·에너지 느낌이 약하다, 곡률을 높이자"로 교체했다.
- v2: 흰 중심·앞 가장자리에 채도 높은 색 외곽광·오라를 둘러 에너지 느낌을 냈고 호 반각을 75도로 높였다.
  용사용은 푸른색(`crayon-sword-wave-blue.png`), 황금용사용은 황금색(`crayon-sword-wave-gold.png`). 한 스크립트가 두 색을 렌더한다.
- v3(현재, 2026-12-05): 사용자 참고 이미지(주황 초승달)처럼 "초승달 모양으로, 검흔보다 작아도 되니 간지나게". 지름 5의 원을
  250도(반각 125도) 감는 가는 색 테두리, 앞쪽에만 두껍게 모인 흰 열기·찢긴 에너지 붓질, 안쪽의 어두운 색 연기. 색은 v2와 같다.

## 구성

- 진행 방향 +x. 지름 5의 초승달(검흔 그림 7.4보다 작다). 셀 5.6 × 6 월드, 448 × 480 px.
  앞 가장자리 꼭짓점이 셀 중심에서 +2.25에 있고 Unity가 이 점을 검기 판정의 앞선에 둔다. 판정 폭(4.2)은 그대로다.
- 8개 Collection으로 분리: 00 색 오라, 01 색 외곽광, 02 어두운 연기와 색 본체, 03 찢긴 에너지 붓질(고정 노이즈),
  04 흰 중심, 05 색 테두리와 앞쪽 흰 가장자리, 06 속도선, 07 바늘 불꽃. 색은 `PALETTES`에서 층마다 지정한다. 색 층은 발광 세기를
  1 가까이 두어 Standard 색 관리에서 색이 하얗게 날아가지 않게 하고, 중심·가장자리만 하얗게 타게 한다.
- 프레임 0~3: 앞쪽부터 테두리가 감기며 펼쳐짐(3에서 한 번 밝게). 4~11: 8프레임 반복(속도선·불꽃이 뒤로 흐르고
  노이즈가 닫힌 경로를 돌아 이음매 없음). 30fps.
- CPU Cycles 48 samples, Standard 색 관리, 컴포지터 Fog Glow로 빛 번짐의 알파를 따로 만든다.
- 황금 단계는 같은 원화를 검흔 배율(1.2)로 키운다.

## 잔상·벽 충돌 (2026-12-05)

Play 피드백 "프레임 하나가 움직이는 느낌, 앞으로 나아가는 느낌이 없다", "벽에 들어가는 것 같으니 닿을 때 터지게".
`source/build_trail_burst.py`가 두 색으로 렌더한다. 둘 다 초승달과 별도 레이어다.

- 잔상 띠(`crayon-sword-wave-trail-<색>.png`, 384 × 352 = 4.8 × 4.4 월드): 색 빛 띠와 속도선. 오른쪽(초승달 쪽)이 밝고 왼쪽으로
  사라진다. Unity가 출발점에서 초승달까지 늘려(최대 5) 높이 3.8로 그리고, 머리를 초승달 앞쪽 두꺼운 부분 밑에 숨긴다.
- 잔상 복제: 같은 프레임을 0.42 간격 뒤에 투명도 0.42·0.24·0.11로 세 장 더 그린다(새 그림 없음).
- 벽 충돌(`crayon-sword-wave-burst-<색>.png`, 4 × 2 칸 256 × 256 = 2 × 2 월드, 30fps): 섬광·반원 고리·파편이 벽 반대쪽으로
  튄다. 테두리가 원이라 곧은 벽에는 가운데부터 닿고 바깥으로 번진다. 판정 줄 하나 건너 하나, 테두리 안쪽 줄에서 테두리가 그
  줄의 벽에 닿는 순간 터진다.
- `trail-burst-review.png`: 잔상 띠(가로로 늘린 모습)와 충돌 시트 검수용 합성.

## 재현

저장소 루트에서:

```powershell
python tools/blender/run.py --script docs/art-prompts/crayon-sword-wave-v1/source/build_wave.py --output output/crayon-sword-wave-v1
python tools/blender/run.py --script docs/art-prompts/crayon-sword-wave-v1/source/build_trail_burst.py --output output/crayon-sword-wave-v1/extras
python docs/art-prompts/crayon-sword-wave-v1/source/package_unity.py
```

`BLENDER_WAVE_PEAK_ONLY=1`이면 두 색의 대표 프레임(4)만 렌더한다. 생성 명령은 `source/crayon-sword-wave.blend`를 덮어쓴다.
패키징은 빈 프레임·셀 경계 잘림을 실패로 처리하고 `game/Assets/Resources/CombatEffects/crayon-sword-wave-blue.png`,
`crayon-sword-wave-gold.png`(각 6 × 2)와 `output/crayon-sword-wave-v1/contact-sheet-<색>.png`를 만든다.

## 검수

- `contact-sheet-blue.png`, `contact-sheet-gold.png`: 12프레임을 바닥색 위에 합성(Pillow, Unity 캡처 아님).
- Unity 연결: `CrayonSwordWaveEffect`와 `CrayonSwordWave.shader`. 벽은 발사 순간 검기 폭을 가로지르는 평행 광선 17개로
  재고, 셰이더가 각 줄의 벽 너머 픽셀만 부드럽게 지운다(벽에 닿은 부분만 사라짐). `BossPattern1Verification`이 두 시트
  규격(6 × 2, 448 × 480)을 확인한다.
- 사용자 Play 확인·미술 승인(2026-12-05, 잔상·벽 충돌 포함).
