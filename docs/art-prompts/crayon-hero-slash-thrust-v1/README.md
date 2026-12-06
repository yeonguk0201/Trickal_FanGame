# 크레용사용 가로 베기와 대시 찌르기

일반형은 `Boss_크레용사용.png`, 황금형은 `CrayonHero_Awakened.png`를 기준으로 삼았다. 초안 피드백을 반영해 내장 ImageGen으로 네 세트를 새로 제작했다. 가로 베기는 스탠딩의 큰 머리와 짧은 다리, 금색 무릎 갑옷과 장비 문양을 기준으로 자세를 다시 잡았다. [제작 프롬프트](./prompts.json)를 함께 보관한다.

| 형태 | 동작 | PNG 접두사 | 미리보기 |
| --- | --- | --- | --- |
| 일반 | 가로 베기 | `CrayonHero_HorizontalSlash_` | [GIF](./CrayonHero_HorizontalSlash.gif) |
| 일반 | 대시 찌르기 | `CrayonHero_Thrust_` | [GIF](./CrayonHero_Thrust.gif) |
| 황금 | 가로 베기 | `CrayonHero_Golden_HorizontalSlash_` | [GIF](./CrayonHero_Golden_HorizontalSlash.gif) |
| 황금 | 대시 찌르기 | `CrayonHero_Golden_Thrust_` | [GIF](./CrayonHero_Golden_Thrust.gif) |

프레임은 `game/Assets/Art/Bosses/FairyKingdom/Movement/`에 있으며 `0 → 1 → 2 → 3` 순서로 재생한다. 가로 베기는 허리 높이에서 준비해 옆으로 휘두르고, 마지막 프레임에서 원본 스탠딩으로 돌아온다. 대시 찌르기는 몸을 낮춰 준비한 뒤 발을 떼고, 공중에서 검을 뻗으며 전진한 후 앞발을 디뎌 제동한다. 두 동작 모두 `2`가 검을 가장 멀리 뻗는 자세다.

각 캐릭터 PNG는 1024×1024 RGBA, 중앙 피벗, PPU 400이다. 캐릭터 GIF는 가로 베기를 `155 / 65 / 115 / 110ms`, 대시 찌르기를 `135 / 65 / 70 / 145ms`로 표시한다. 대시 GIF는 바닥 눈금을 기준으로 화면 왼쪽으로 이동하며, 종료 위치에서 스탠딩으로 복귀한다. 전진량은 GIF 미리보기에만 적용했다.

## 검기 스프라이트

기존 휘두르기는 캐릭터 자세에 그려진 검광과 별도 `sword-slash` 타격 시트를 함께 사용한다. 새 검기 시트는 `game/Assets/Resources/CombatEffects/`에 있다. 가로 베기는 허리 높이의 넓은 초승달, 대시 찌르기는 검끝 앞쪽으로 길게 뻗는 직선이다. 내장 ImageGen으로 황금색 원화를 만들고 같은 형태를 청백색으로 보정해 일반형에 사용했다. [검기 제작 프롬프트](./vfx-prompts.json)를 함께 보관한다.

| 형태 | 가로 베기 | 대시 찌르기 |
| --- | --- | --- |
| 일반 | `crayon-horizontal-sweep-normal` · [합성 GIF](./CrayonHero_HorizontalSlash_VFX.gif) | `crayon-dash-thrust-normal` · [합성 GIF](./CrayonHero_Thrust_VFX.gif) |
| 황금 | `crayon-horizontal-sweep-golden` · [합성 GIF](./CrayonHero_Golden_HorizontalSlash_VFX.gif) | `crayon-dash-thrust-golden` · [합성 GIF](./CrayonHero_Golden_Thrust_VFX.gif) |

시트는 2048×192 RGBA이며 오른쪽을 향한다. 왼쪽부터 `발생 → 최대 강도 → 잔광 → 소멸` 순서로, `CombatSpriteEffect.Play`에 `columns: 4, rows: 1`을 전달해 사용할 수 있다. 합성 GIF에서는 캐릭터가 왼쪽을 향하므로 검기 시트를 반전했다. 두 동작 모두 캐릭터 포즈 `2`에서 검기가 가장 밝다. 실제 이동 거리, 타격 시점, 벽 근처 표시와 정렬은 보스 패턴 연결 후 Unity Play에서 확인한다.
